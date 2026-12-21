using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace AreArpg.EditorTools
{
    /// <summary>Build optional private dungeon meshes and a cosmetic melee controller without vendor behaviours.</summary>
    public static class EntryCombatArtBuilder
    {
        private const string Catalog = "Assets/PrivateArt/entry-combat-art.json";
        private const string Output = "Assets/Resources/ARE/Visuals/";
        private const string AdventurerFolder = "Assets/PrivateArt/AshenAdventurer/";
        private const string AdventurerPrefab = AdventurerFolder + "AdventurerHero.prefab";
        private static string MotionFolder(Inputs input) => input.hero == AdventurerPrefab ? AdventurerFolder : Output;
        [Serializable] private sealed class Inputs
        {
            public string floor, wall, pillar, arch, palette, melee, hero, idle, move, weapon;
            public string idleClip, moveClip, meleeClip;
            public Vector3 weaponPosition;
            public Vector3 weaponEuler;
            public Vector3 weaponModelEuler;
            public float weaponLength, weaponGripFromBase;
            public bool stabilizeWeaponGrip;
            /// <summary>Keep the avatar's reviewed materials, including its normal maps and alpha cutouts.</summary>
            public bool keepHeroMaterials;
        }
        private static bool _enabled;
        private static AnimatorController _controller;

        /// <summary>Missing optional catalog retains the established art; malformed configured inputs fail closed.</summary>
        public static void Prepare()
        {
            _enabled = false;
            _controller = null;
            if (!File.Exists(Catalog)) return;
            var input = JsonUtility.FromJson<Inputs>(File.ReadAllText(Catalog));
            if (input == null) throw new InvalidOperationException("Missing combat art inputs");
            string[] paths = { input.floor, input.wall, input.pillar, input.arch, input.palette, input.melee, input.hero, input.idle, input.move, input.weapon };
            foreach (string path in paths) ValidatePath(path);
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(input.palette);
            if (texture == null) throw new InvalidOperationException("Missing dungeon palette");
            var material = AssetDatabase.LoadAssetAtPath<Material>(Output + "DungeonPalette.mat");
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, Output + "DungeonPalette.mat");
            }
            material.mainTexture = texture;
            material.color = Color.white;
            material.SetFloat("_Smoothness", .15f);
            EditorUtility.SetDirty(material);
            string[] keys = { "Floor", "Wall", "Pillar", "Arch" };
            // Visuals of the reworked crypt sets are built by DarkFantasyCryptArt and HivemindCryptArt; this builder keeps them.
            for (int i = 0; i < keys.Length; i++)
                if (!DarkFantasyCryptArt.Owns("Dungeon" + keys[i]) && !HivemindCryptArt.Owns("Dungeon" + keys[i]))
                    MeshPrefab(paths[i], "Dungeon" + keys[i], material);
            BuildController(input);
            BuildWeapon(input);
            BuildHero(input);
            _enabled = true;
        }

        /// <summary>
        /// Rebuild only the hero prefab from the configured source and keep the existing controller with all its
        /// states (melee, guard, cast, bow). Used when the hero figure changes but its animation set does not.
        /// </summary>
        public static void RebuildHero()
        {
            if (!File.Exists(Catalog)) throw new InvalidOperationException("Missing combat art inputs");
            var input = JsonUtility.FromJson<Inputs>(File.ReadAllText(Catalog));
            if (input == null) throw new InvalidOperationException("Missing combat art inputs");
            ValidatePath(input.hero);
            string folder = MotionFolder(input);
            _controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(folder + "EntryMelee.controller");
            if (_controller == null) throw new InvalidOperationException("Missing the existing hero controller");
            if (input.stabilizeWeaponGrip && AssetDatabase.LoadAssetAtPath<AnimationClip>(folder + "EntryIdle.anim") == null)
                throw new InvalidOperationException("EntryIdle.anim fehlt für die Griffstabilisierung; zuerst den vollständigen Build ausführen.");
            BuildHero(input);
            _enabled = true;
        }

        /// <summary>
        /// Material copies made for an earlier hero stay in Resources and would be shipped together with that hero's
        /// textures. Remove the copies neither hero prefab uses any more.
        /// </summary>
        public static int RemoveUnusedHeroMaterials()
        {
            var used = new HashSet<string>();
            foreach (string key in new[] { "EntryCombatHero", "EntryHero", "EntryWatchman" })
                if (File.Exists(Output + key + ".prefab"))
                    foreach (string dependency in AssetDatabase.GetDependencies(Output + key + ".prefab", true)) used.Add(dependency);
            int removed = 0;
            foreach (string guid in AssetDatabase.FindAssets("EntryHeroMaterial_ t:Material", new[] { Output.TrimEnd('/') }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!Path.GetFileName(path).StartsWith("EntryHeroMaterial_", StringComparison.Ordinal) || used.Contains(path)) continue;
                if (AssetDatabase.DeleteAsset(path)) removed++;
            }
            return removed;
        }

        /// <summary>Return a prepared private key or the previous revision's visual.</summary>
        public static string Key(string part, string previous) { return _enabled ? "Dungeon" + part : previous; }

        /// <summary>Rotate modular wall fronts without changing the previous art profile.</summary>
        public static float WallYaw { get { return _enabled ? 90f : 0f; } }

        public static string HeroKey { get { return _enabled ? "EntryCombatHero" : "Hero"; } }
        public static bool HasHero { get { return _enabled; } }

        /// <summary>Bind only the hero's reviewed humanoid rig; animation never moves the authority host.</summary>
        public static void BindHero(GameObject hero)
        {
            if (!_enabled) return;
            var animator = hero.GetComponentInChildren<Animator>(true);
            if (animator == null || animator.avatar == null || !animator.avatar.isHuman)
                throw new InvalidOperationException("Melee projection requires a humanoid hero");
            animator.runtimeAnimatorController = _controller;
            animator.applyRootMotion = false;
        }

        /// <summary>Reject external paths before loading any locally licensed asset.</summary>
        private static void ValidatePath(string path)
        {
            if (string.IsNullOrEmpty(path) || path.Contains("..") ||
                !(path.StartsWith("Assets/PrivateArt/", StringComparison.Ordinal) ||
                  path.StartsWith("Assets/PrivateVendor/", StringComparison.Ordinal) ||
                  path.StartsWith(Output, StringComparison.Ordinal)))
                throw new InvalidOperationException("Combat art input must be private");
        }

        /// <summary>Copy mesh data only; no source prefab is instantiated or allowed to execute.</summary>
        private static void MeshPrefab(string path, string key, Material material)
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (source == null) throw new InvalidOperationException("Missing dungeon mesh: " + key);
            var root = new GameObject(key);
            try
            {
                var highest = new System.Collections.Generic.HashSet<Renderer>();
                var lower = new System.Collections.Generic.HashSet<Renderer>();
                foreach (var group in source.GetComponentsInChildren<LODGroup>(true))
                {
                    var lods = group.GetLODs();
                    for (int level = 0; level < lods.Length; level++)
                        foreach (var renderer in lods[level].renderers)
                            if (renderer != null) (level == 0 ? highest : lower).Add(renderer);
                }
                // A renderer may be shared between levels; retain anything explicitly used at LOD0.
                lower.ExceptWith(highest);
                var meshes = source.GetComponentsInChildren<MeshFilter>(true)
                    .Where(m => m.GetComponent<MeshRenderer>() != null && !lower.Contains(m.GetComponent<MeshRenderer>())).ToArray();
                if (meshes.Length == 0) throw new InvalidOperationException("Empty dungeon mesh: " + key);
                foreach (var mesh in meshes)
                {
                    var part = new GameObject(mesh.name);
                    part.transform.SetParent(root.transform, false);
                    var relative = source.transform.worldToLocalMatrix * mesh.transform.localToWorldMatrix;
                    part.transform.localPosition = relative.GetColumn(3);
                    part.transform.localRotation = relative.rotation;
                    part.transform.localScale = relative.lossyScale;
                    if (mesh.sharedMesh == null) throw new InvalidOperationException("Missing mesh data: " + key);
                    part.AddComponent<MeshFilter>().sharedMesh = mesh.sharedMesh;
                    part.AddComponent<MeshRenderer>().sharedMaterials = Enumerable.Repeat(material, mesh.sharedMesh.subMeshCount).ToArray();
                }
                if (PrefabUtility.SaveAsPrefabAsset(root, Output + key + ".prefab") == null)
                    throw new IOException("Could not save dungeon visual: " + key);
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        internal static void SelectAdventurer()
        {
            const string clips = AdventurerFolder + "Source/Animations/";
            var input = JsonUtility.FromJson<Inputs>(File.ReadAllText(Catalog));
            if (input == null || string.IsNullOrEmpty(input.weapon))
                throw new InvalidOperationException("Missing the approved private weapon configuration");
            input.hero = AdventurerPrefab;
            input.idleClip = "A_Idle01";
            input.moveClip = "A_Walk01";
            input.meleeClip = "A_Attack01";
            input.idle = clips + input.idleClip + ".anim";
            input.move = clips + input.moveClip + ".anim";
            input.melee = clips + input.meleeClip + ".anim";
            input.keepHeroMaterials = true;
            input.stabilizeWeaponGrip = true;
            File.WriteAllText(Catalog, JsonUtility.ToJson(input, true) + "\n");
            AssetDatabase.ImportAsset(Catalog);
        }

        /// <summary>
        /// The villagers, companion and road hunter still load ARE/Visuals/EntryMelee. Copy its state machine
        /// for the player, keep the other combat takes, and preserve the EntryStrike name for the bow override.
        /// </summary>
        internal static void PrepareAdventurerClips()
        {
            const string animations = AdventurerFolder + "Source/Animations/";
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(Output + "EntryMelee.controller");
            if (!controller || controller.layers.Length == 0 || !controller.layers[0].iKPass ||
                !controller.parameters.Any(p => p.name == AreArpg.UnityClient.EntryWeaponGrip.WeightParameter &&
                                                p.type == AnimatorControllerParameterType.Float))
                throw new InvalidOperationException("The private EntryMelee controller with weapon IK is required");

            var bindings = new[] {
                (state: "Idle", take: "A_Idle01", key: "EntryIdle", loop: true, grip: 0f),
                (state: "Move", take: "A_Walk01", key: "EntryMove", loop: true, grip: 1f),
                (state: "Melee", take: "A_Attack01", key: "EntryStrike", loop: false, grip: 0f)
            };
            // Validate every incoming take and live state before changing any asset referenced by the controller.
            var states = controller.layers[0].stateMachine.states;
            var sources = new AnimationClip[bindings.Length];
            for (int i = 0; i < bindings.Length; i++)
            {
                var b = bindings[i];
                var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(animations + b.take + ".anim");
                if (!clip || !clip.humanMotion || clip.legacy || clip.frameRate <= 0f || clip.length * clip.frameRate <= 1.5f)
                    throw new InvalidOperationException("Missing or invalid Adventurer humanoid animation: " + b.take);
                var shared = AssetDatabase.LoadAssetAtPath<AnimationClip>(Output + b.key + ".anim");
                if (!shared || shared == clip || !states.Any(s => s.state.name == b.state && s.state.motion == shared))
                    throw new InvalidOperationException("Unbound shared clip: " + b.key);
                sources[i] = clip;
            }
            const string path = AdventurerFolder + "EntryMelee.controller";
            // CopyAsset duplicates the nested states, unlike a shallow copy of the controller's references.
            if (!File.Exists(path) && !AssetDatabase.CopyAsset(Output + "EntryMelee.controller", path))
                throw new IOException("Cannot copy the hero controller");
            var hero = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (!hero || hero == controller || hero.layers.Length == 0 || !hero.layers[0].iKPass ||
                hero.layers[0].stateMachine == controller.layers[0].stateMachine)
                throw new InvalidOperationException("The hero requires an independent animator state machine");
            var targets = bindings.Select(b => hero.layers[0].stateMachine.states.Single(s => s.state.name == b.state).state).ToArray();
            if (targets.Any(state => AssetDatabase.GetAssetPath(state) != path))
                throw new InvalidOperationException("Refusing to edit a shared animator state");
            for (int i = 0; i < bindings.Length; i++)
            {
                var b = bindings[i];
                var clip = WriteClip(sources[i], b.key, b.loop, AdventurerFolder);
                GripCurve(clip, b.grip);
                targets[i].motion = clip;
                EditorUtility.SetDirty(targets[i]);
            }
            EditorUtility.SetDirty(hero);
            _controller = hero;
        }

        /// <summary>Keep the existing movement parameter contract, with the selected rig's own clips.</summary>
        private static void BuildController(Inputs input)
        {
            // Validate every source before touching clips or a controller already used by the hero.
            var idleSource = SourceClip(input.idle, input.idleClip, "EntryIdle");
            var moveSource = SourceClip(input.move, input.moveClip, "EntryMove");
            var attackSource = SourceClip(input.melee, input.meleeClip, "EntryStrike");
            if (input.hero == AdventurerPrefab)
            {
                // A full world rebuild must respect the same isolation as the hero-only bake.
                PrepareAdventurerClips();
                return;
            }
            // Every licensed combat take is found before anything is written: a missing take stops the build while the
            // previous clips and controller are still whole (review on #135).
            AnimationClip[] combatTakes = CombatClipsAvailable() ? ResolveCombatTakes() : null;
            var idleClip = Clip(idleSource, "EntryIdle", true);
            var moveClip = Clip(moveSource, "EntryMove", true);
            var attackClip = Clip(attackSource, "EntryStrike", false);
            string path = Output + "EntryMelee.controller";
            _controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (_controller == null) _controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            var machine = _controller.layers[0].stateMachine;
            foreach (var transition in machine.anyStateTransitions) machine.RemoveAnyStateTransition(transition);
            foreach (var state in machine.states) machine.RemoveState(state.state);
            _controller.parameters = new AnimatorControllerParameter[0];
            _controller.AddParameter("MoveMagnitude", AnimatorControllerParameterType.Float);
            _controller.AddParameter("Melee", AnimatorControllerParameterType.Trigger);
            var layers = _controller.layers;
            layers[0].iKPass = input.stabilizeWeaponGrip;
            _controller.layers = layers;
            if (input.stabilizeWeaponGrip)
            {
                _controller.AddParameter(AreArpg.UnityClient.EntryWeaponGrip.WeightParameter, AnimatorControllerParameterType.Float);
                GripCurve(idleClip, 0f); GripCurve(moveClip, 1f); GripCurve(attackClip, 0f);
            }
            var idle = machine.AddState("Idle"); idle.motion = idleClip;
            var move = machine.AddState("Move"); move.motion = moveClip;
            var attack = machine.AddState("Melee"); attack.motion = attackClip;
            machine.defaultState = idle;
            var walk = idle.AddTransition(move); walk.AddCondition(AnimatorConditionMode.Greater, .1f, "MoveMagnitude");
            var stop = move.AddTransition(idle); stop.AddCondition(AnimatorConditionMode.Less, .1f, "MoveMagnitude");
            foreach (var transition in new[] { walk, stop })
            { transition.hasExitTime = false; transition.hasFixedDuration = true; transition.duration = .12f; }
            var enter = machine.AddAnyStateTransition(attack);
            enter.AddCondition(AnimatorConditionMode.If, 0, "Melee");
            enter.hasExitTime = false; enter.duration = .04f; enter.hasFixedDuration = true;
            enter.canTransitionToSelf = true;
            var resume = attack.AddTransition(move);
            resume.AddCondition(AnimatorConditionMode.Greater, .1f, "MoveMagnitude");
            var leave = attack.AddTransition(idle);
            foreach (var transition in new[] { resume, leave })
            { transition.hasExitTime = true; transition.exitTime = .9f; transition.duration = .08f; transition.hasFixedDuration = true; }
            // Real clips where the licensed starter pack is installed; the generated poses only as the fallback.
            if (combatTakes == null) AddAbilityStates(_controller, idleClip);
            else AddCombatStates(_controller, combatTakes);
            EditorUtility.SetDirty(_controller);
        }

        private const string StarterPack = Output + "Vendor/AnimationsStarterPack/";

        /// <summary>
        /// The hero's combat states and the licensed takes they play (issue #48, block 3): state, model below the starter
        /// pack, take, the game's clip, looping. Guard and Cast replace the generated poses of the same name.
        /// </summary>
        private static readonly (string State, string Model, string Take, string Key, bool Loop)[] CombatClips =
        {
            ("Guard", "Combat/BlockingLoop.fbx", "BlockingLoop", "EntryGuard", true),
            ("Cast", "Combat/SpellCast.fbx", "SpellCast", "EntryCast", false),
            ("Hit", "Combat/GetHit.fbx", "GetHit", "EntryHit", false),
            ("Death", "Combat/Death.fbx", "Death", "EntryDeath", false),
            ("Dodge", "Movement/RollForward.fbx", "RollForward", "EntryDodge", false),
            ("Drink", "Combat/Buff.fbx", "Buff", "EntryDrink", false),
        };

        private static bool CombatClipsAvailable()
        {
            return CombatClips.All(entry => AssetDatabase.LoadMainAssetAtPath(StarterPack + entry.Model) != null);
        }

        /// <summary>
        /// Give the existing private hero controller real clips for guard, cast, hit, death, dodge and drink, taken from
        /// the licensed animation starter pack. Idempotent; the other clips, the weapon and the bow export stay as they are.
        /// </summary>
        [MenuItem("ARE ARPG/Art/Add Hero Combat Clips")]
        public static void AddCombatClips()
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(Output + "EntryMelee.controller");
            if (controller == null) throw new InvalidOperationException("Missing private hero controller; run the full entry combat build first");
            if (!CombatClipsAvailable()) throw new InvalidOperationException("The licensed animation starter pack is not installed below " + StarterPack);
            AddCombatStates(controller, ResolveCombatTakes()); // all six takes are resolved before the first clip is written
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            Debug.Log("ENTRY_COMBAT_CLIPS " + string.Join(",", controller.layers[0].stateMachine.states.Select(s => s.state.name + "=" + (s.state.motion != null ? s.state.motion.name : "-"))));
        }

        /// <summary>Exactly one moving humanoid take of that name; a reference pose or a legacy clip is refused.</summary>
        private static AnimationClip LicensedTake(string model, string take)
        {
            var takes = AssetDatabase.LoadAllAssetsAtPath(StarterPack + model).OfType<AnimationClip>().Where(c => string.Equals(c.name, take, StringComparison.Ordinal)).ToArray();
            if (takes.Length != 1) throw new InvalidOperationException("Expected exactly one take '" + take + "' in " + StarterPack + model);
            if (!takes[0].humanMotion || takes[0].legacy || takes[0].frameRate <= 0 || takes[0].length * takes[0].frameRate <= 1.5f)
                throw new InvalidOperationException(take + " must be a moving humanoid take");
            return takes[0];
        }

        /// <summary>The six takes in the order of <see cref="CombatClips"/>; throws before anything was written.</summary>
        private static AnimationClip[] ResolveCombatTakes()
        {
            return CombatClips.Select(entry => LicensedTake(entry.Model, entry.Take)).ToArray();
        }

        /// <summary>
        /// Copy the licensed takes into the game's clips and wire their states. Triggers start cast, hit, dodge and drink;
        /// the guard is held by the bool Guarding and death by the bool Dead; nothing but getting up leaves death. Cast,
        /// dodge and drink play at the speed ActionSpeed, which the game sets so the clip spans the Core's action.
        /// </summary>
        private static void AddCombatStates(AnimatorController controller, AnimationClip[] takes)
        {
            var machine = controller.layers[0].stateMachine;
            bool grip = controller.parameters.Any(parameter => parameter.name == AreArpg.UnityClient.EntryWeaponGrip.WeightParameter);
            var clips = new System.Collections.Generic.Dictionary<string, AnimationClip>();
            for (int i = 0; i < CombatClips.Length; i++)
            {
                var entry = CombatClips[i];
                var clip = Clip(takes[i], entry.Key, entry.Loop);
                if (grip) GripCurve(clip, 0f);
                clips[entry.State] = clip;
            }
            var names = new System.Collections.Generic.HashSet<string>(CombatClips.Select(entry => entry.State));
            foreach (var transition in machine.anyStateTransitions)
                if (transition.destinationState != null && names.Contains(transition.destinationState.name)) machine.RemoveAnyStateTransition(transition);
            foreach (var child in machine.states)
                if (names.Contains(child.state.name)) machine.RemoveState(child.state);
            var owned = new System.Collections.Generic.HashSet<string> { "Guard", "Cast", "Hit", "Dodge", "Drink", "Guarding", "Dead", "ActionSpeed" };
            foreach (var parameter in controller.parameters)
                if (owned.Contains(parameter.name)) controller.RemoveParameter(parameter);
            foreach (string trigger in new[] { "Guard", "Cast", "Hit", "Dodge", "Drink" }) controller.AddParameter(trigger, AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Guarding", AnimatorControllerParameterType.Bool);
            controller.AddParameter("Dead", AnimatorControllerParameterType.Bool);
            controller.AddParameter(new AnimatorControllerParameter { name = "ActionSpeed", type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
            var idleState = machine.states.First(s => s.state.name == "Idle").state;
            var moveState = machine.states.First(s => s.state.name == "Move").state;
            foreach (var entry in CombatClips)
            {
                var state = machine.AddState(entry.State);
                state.motion = clips[entry.State];
                if (entry.State == "Cast" || entry.State == "Dodge" || entry.State == "Drink") { state.speedParameterActive = true; state.speedParameter = "ActionSpeed"; }
                var enter = machine.AddAnyStateTransition(state);
                if (entry.State == "Death") enter.AddCondition(AnimatorConditionMode.If, 0, "Dead");
                else { enter.AddCondition(AnimatorConditionMode.If, 0, entry.State); enter.AddCondition(AnimatorConditionMode.IfNot, 0, "Dead"); }
                enter.hasExitTime = false; enter.hasFixedDuration = true; enter.duration = entry.State == "Hit" ? .04f : .08f;
                enter.canTransitionToSelf = false;
                if (entry.State == "Death")
                {
                    var rise = state.AddTransition(idleState);
                    rise.AddCondition(AnimatorConditionMode.IfNot, 0, "Dead");
                    rise.hasExitTime = false; rise.hasFixedDuration = true; rise.duration = .1f;
                }
                else if (entry.State == "Guard")
                {
                    var lowerMoving = state.AddTransition(moveState);
                    lowerMoving.AddCondition(AnimatorConditionMode.IfNot, 0, "Guarding");
                    lowerMoving.AddCondition(AnimatorConditionMode.Greater, .1f, "MoveMagnitude");
                    var lower = state.AddTransition(idleState);
                    lower.AddCondition(AnimatorConditionMode.IfNot, 0, "Guarding");
                    foreach (var transition in new[] { lowerMoving, lower })
                    { transition.hasExitTime = false; transition.hasFixedDuration = true; transition.duration = .1f; }
                }
                else
                {
                    var resume = state.AddTransition(moveState);
                    resume.AddCondition(AnimatorConditionMode.Greater, .1f, "MoveMagnitude");
                    var leave = state.AddTransition(idleState);
                    foreach (var transition in new[] { resume, leave })
                    { transition.hasExitTime = true; transition.exitTime = .85f; transition.duration = .1f; transition.hasFixedDuration = true; }
                }
            }
            // A strike never gets a fallen hero up again.
            foreach (var transition in machine.anyStateTransitions)
                if (transition.destinationState != null && transition.destinationState.name == "Melee" && !transition.conditions.Any(c => c.parameter == "Dead"))
                    transition.AddCondition(AnimatorConditionMode.IfNot, 0, "Dead");
        }

        /// <summary>
        /// Add the guard and cast poses to the existing private hero controller without rebuilding its other clips, the
        /// weapon or the bow export. Idempotent: earlier ability states are replaced.
        /// </summary>
        [MenuItem("ARE ARPG/Art/Add Hero Ability Poses")]
        public static void AddAbilityPoses()
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(Output + "EntryMelee.controller");
            var idle = AssetDatabase.LoadAssetAtPath<AnimationClip>(Output + "EntryIdle.anim");
            if (controller == null || idle == null || !idle.humanMotion) throw new InvalidOperationException("Missing private hero controller or humanoid idle");
            AddAbilityStates(controller, idle);
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            Debug.Log("ENTRY_ABILITY_POSES " + string.Join(",", controller.layers[0].stateMachine.states.Select(s => s.state.name)));
        }

        /// <summary>
        /// Guard raises both forearms in front of the face; Cast lifts the arms overhead and slams them forward. Both start
        /// and end in the reviewed combat idle, so they blend into the existing locomotion.
        /// </summary>
        private static void AddAbilityStates(AnimatorController controller, AnimationClip idle)
        {
            var guard = PoseClip(idle, "EntryGuard", .75f, new[] { 0f, .12f, .5f, .75f }, new[]
            {
                new Pose("Arm Down-Up", 0f, .35f, .35f, 0f), new Pose("Arm Front-Back", 0f, .55f, .55f, 0f),
                new Pose("Forearm Stretch", 0f, -.7f, -.7f, 0f), new Pose("Spine Front-Back", 0f, .15f, .15f, 0f, false),
                new Pose("Chest Front-Back", 0f, .1f, .1f, 0f, false)
            });
            var cast = PoseClip(idle, "EntryCast", .8f, new[] { 0f, .28f, .45f, .8f }, new[]
            {
                new Pose("Arm Down-Up", 0f, .9f, -.1f, 0f), new Pose("Arm Front-Back", 0f, .4f, .9f, 0f),
                new Pose("Forearm Stretch", 0f, .3f, .6f, 0f), new Pose("Spine Front-Back", 0f, -.25f, .35f, 0f, false),
                new Pose("Chest Front-Back", 0f, -.15f, .25f, 0f, false)
            });
            var machine = controller.layers[0].stateMachine;
            foreach (var transition in machine.anyStateTransitions)
                if (transition.destinationState != null && (transition.destinationState.name == "Guard" || transition.destinationState.name == "Cast"))
                    machine.RemoveAnyStateTransition(transition);
            foreach (var child in machine.states)
                if (child.state.name == "Guard" || child.state.name == "Cast") machine.RemoveState(child.state);
            foreach (var parameter in controller.parameters)
                if (parameter.name == "Guard" || parameter.name == "Cast") controller.RemoveParameter(parameter);
            AnimatorState idleState = null, moveState = null;
            foreach (var child in machine.states) { if (child.state.name == "Idle") idleState = child.state; if (child.state.name == "Move") moveState = child.state; }
            if (idleState == null || moveState == null) throw new InvalidOperationException("Hero controller lacks idle or move state");
            foreach (var (name, clip) in new[] { ("Guard", guard), ("Cast", cast) })
            {
                controller.AddParameter(name, AnimatorControllerParameterType.Trigger);
                var state = machine.AddState(name); state.motion = clip;
                var enter = machine.AddAnyStateTransition(state);
                enter.AddCondition(AnimatorConditionMode.If, 0, name);
                enter.hasExitTime = false; enter.duration = .05f; enter.hasFixedDuration = true; enter.canTransitionToSelf = true;
                var resume = state.AddTransition(moveState); resume.AddCondition(AnimatorConditionMode.Greater, .1f, "MoveMagnitude");
                var leave = state.AddTransition(idleState);
                foreach (var transition in new[] { resume, leave })
                { transition.hasExitTime = true; transition.exitTime = .9f; transition.duration = .08f; transition.hasFixedDuration = true; }
            }
        }

        /// <summary>Muscle offset keyed at four times on both sides (or once for a centred muscle).</summary>
        private readonly struct Pose
        {
            public readonly string Muscle; public readonly float[] Offsets; public readonly bool Mirrored;
            public Pose(string muscle, float a, float b, float c, float d, bool mirrored = true) { Muscle = muscle; Offsets = new[] { a, b, c, d }; Mirrored = mirrored; }
        }

        /// <summary>Copy every curve of the combat idle at its first frame, then key the pose offsets on top.</summary>
        private static AnimationClip PoseClip(AnimationClip idle, string key, float length, float[] times, Pose[] poses)
        {
            string path = Output + key + ".anim";
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (clip == null) { clip = new AnimationClip(); AssetDatabase.CreateAsset(clip, path); }
            clip.ClearCurves();
            var offsets = new System.Collections.Generic.Dictionary<string, float[]>();
            foreach (var pose in poses)
                foreach (string side in pose.Mirrored ? new[] { "Left ", "Right " } : new[] { "" })
                    offsets[side + pose.Muscle] = pose.Offsets;
            int matched = 0;
            foreach (var binding in AnimationUtility.GetCurveBindings(idle))
            {
                float baseValue = AnimationUtility.GetEditorCurve(idle, binding).Evaluate(0f);
                var curve = new AnimationCurve();
                if (offsets.TryGetValue(binding.propertyName, out var o))
                {
                    matched++;
                    for (int i = 0; i < times.Length; i++) curve.AddKey(new Keyframe(times[i], Mathf.Clamp(baseValue + o[i], -1f, 1f)));
                }
                else { curve.AddKey(0f, baseValue); curve.AddKey(length, baseValue); }
                AnimationUtility.SetEditorCurve(clip, binding, curve);
            }
            if (matched < offsets.Count) throw new InvalidOperationException("Idle clip lacks muscles for " + key + ": " + matched + "/" + offsets.Count);
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = false;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            AnimationUtility.SetAnimationEvents(clip, new AnimationEvent[0]);
            EditorUtility.SetDirty(clip);
            return clip;
        }

        /// <summary>Animation owns only the visual IK blend; no clock or animation event enters gameplay.</summary>
        private static void GripCurve(AnimationClip clip, float weight)
        {
            AnimationUtility.SetEditorCurve(clip,
                EditorCurveBinding.FloatCurve("", typeof(Animator), AreArpg.UnityClient.EntryWeaponGrip.WeightParameter),
                AnimationCurve.Constant(0f, clip.length, weight));
            EditorUtility.SetDirty(clip);
        }

        /// <summary>Resolve exactly the reviewed humanoid take without writing any generated asset.</summary>
        private static AnimationClip SourceClip(string sourcePath, string sourceName, string key)
        {
            if (string.IsNullOrEmpty(sourceName)) throw new InvalidOperationException("Missing reviewed clip name: " + key);
            var clips = AssetDatabase.LoadAllAssetsAtPath(sourcePath).OfType<AnimationClip>()
                .Where(c => string.Equals(c.name, sourceName, StringComparison.Ordinal)).ToArray();
            if (clips.Length != 1 || !clips[0].humanMotion)
                throw new InvalidOperationException("Expected exactly one humanoid clip: " + key);
            return clips[0];
        }

        /// <summary>Preserve private clip identities and strip events that could execute vendor gameplay.</summary>
        internal static AnimationClip Clip(AnimationClip source, string key, bool loop)
            => WriteClip(source, key, loop, Output);

        private static AnimationClip WriteClip(AnimationClip source, string key, bool loop, string folder)
        {
            string path = folder + key + ".anim";
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (clip == null) { clip = new AnimationClip(); AssetDatabase.CreateAsset(clip, path); }
            EditorUtility.CopySerialized(source, clip);
            clip.name = key;
            AnimationUtility.SetAnimationEvents(clip, new AnimationEvent[0]);
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = loop;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            EditorUtility.SetDirty(clip);
            return clip;
        }

        /// <summary>Preserve the rigid weapon's proportions and put its reviewed grip at the hand origin.</summary>
        private static void BuildWeapon(Inputs input)
        {
            if (!(input.weaponLength > 0f) || float.IsInfinity(input.weaponLength) ||
                !(input.weaponGripFromBase >= 0f && input.weaponGripFromBase < input.weaponLength))
                throw new InvalidOperationException("Invalid reviewed weapon dimensions");
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(input.weapon);
            if (source == null) throw new InvalidOperationException("Missing reviewed weapon");
            foreach (var component in source.GetComponentsInChildren<Component>(true))
                if (!(component is Transform || component is MeshFilter || component is MeshRenderer))
                    throw new InvalidOperationException("Weapon must be a passive rigid mesh");
            var root = new GameObject("EntryWeapon");
            try
            {
                var art = UnityEngine.Object.Instantiate(source, root.transform, false);
                art.transform.localPosition = Vector3.zero;
                art.transform.localRotation = Quaternion.Euler(input.weaponModelEuler);
                var renderers = art.GetComponentsInChildren<Renderer>();
                if (renderers.Length == 0) throw new InvalidOperationException("Weapon has no visible mesh");
                Bounds bounds = renderers[0].bounds;
                foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
                if (bounds.size.y <= 0f) throw new InvalidOperationException("Weapon needs a reviewed vertical blade axis");
                art.transform.localScale *= input.weaponLength / bounds.size.y;
                bounds = renderers[0].bounds;
                foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
                art.transform.localPosition = new Vector3(-bounds.center.x, -bounds.min.y - input.weaponGripFromBase, -bounds.center.z);
                if (PrefabUtility.SaveAsPrefabAsset(root, Output + "EntryWeapon.prefab") == null)
                    throw new IOException("Could not save reviewed weapon");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        /// <summary>Keep the selected passive rig and original texture slots; do not replace them with the old palette.</summary>
        private static void BuildHero(Inputs input)
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(input.hero);
            if (source == null) throw new InvalidOperationException("Missing configured hero");
            foreach (var component in source.GetComponentsInChildren<Component>(true))
                if (!(component is Transform || component is SkinnedMeshRenderer || component is MeshRenderer ||
                      component is MeshFilter || component is Animator || component is LODGroup))
                    throw new InvalidOperationException("Hero source contains a non-visual component");
            var root = UnityEngine.Object.Instantiate(source);
            try
            {
                root.name = "EntryCombatHero";
                var animators = root.GetComponentsInChildren<Animator>(true);
                if (animators.Length != 1 || animators[0].avatar == null || !animators[0].avatar.isHuman || !animators[0].avatar.isValid)
                    throw new InvalidOperationException("Expected one valid humanoid hero rig");
                var animator = animators[0];
                animator.runtimeAnimatorController = _controller;
                animator.applyRootMotion = false;
                if (!input.keepHeroMaterials)
                    foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
                        renderer.sharedMaterials = renderer.sharedMaterials.Select(HeroMaterial).ToArray();
                var hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
                if (hand == null) throw new InvalidOperationException("Hero has no right-hand weapon attachment");
                var socket = new GameObject("EntryWeaponSocket").transform;
                socket.SetParent(hand, false); socket.localPosition = input.weaponPosition;
                socket.localRotation = Quaternion.Euler(input.weaponEuler);
                if (input.stabilizeWeaponGrip) BuildReadyGrip(root, animator, MotionFolder(input));
                if (PrefabUtility.SaveAsPrefabAsset(root, Output + "EntryCombatHero.prefab") == null)
                    throw new IOException("Could not save configured hero");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        /// <summary>Author torso-relative targets from the reviewed humanoid idle, then restore the source pose.</summary>
        private static void BuildReadyGrip(GameObject root, Animator animator, string folder)
        {
            var chest = animator.GetBoneTransform(HumanBodyBones.UpperChest) ?? animator.GetBoneTransform(HumanBodyBones.Chest);
            var hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            var elbow = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            if (chest == null || hand == null || elbow == null)
                throw new InvalidOperationException("Armed projection requires chest, hand and elbow bones");
            var transforms = root.GetComponentsInChildren<Transform>(true);
            var positions = transforms.Select(t => t.localPosition).ToArray();
            var rotations = transforms.Select(t => t.localRotation).ToArray();
            var scales = transforms.Select(t => t.localScale).ToArray();
            try
            {
                // A humanoid clip poses the object that carries the Animator; that may be a child of the prefab root.
                AssetDatabase.LoadAssetAtPath<AnimationClip>(folder + "EntryIdle.anim").SampleAnimation(animator.gameObject, 0f);
                var grip = new GameObject("EntryReadyGrip").transform;
                grip.SetParent(chest, false); grip.SetPositionAndRotation(hand.position, hand.rotation);
                var hint = new GameObject("EntryReadyElbow").transform;
                hint.SetParent(chest, false); hint.position = elbow.position;
            }
            finally
            {
                for (int i = 0; i < transforms.Length; i++)
                { transforms[i].localPosition = positions[i]; transforms[i].localRotation = rotations[i]; transforms[i].localScale = scales[i]; }
            }
        }

        /// <summary>Persist URP copies of the source's base, normal, metal and occlusion maps without altering originals.</summary>
        private static Material HeroMaterial(Material source)
        {
            if (source == null || source.mainTexture == null) throw new InvalidOperationException("Hero material requires its real base texture");
            if (!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(source, out string guid, out long localId) || string.IsNullOrEmpty(guid))
                throw new InvalidOperationException("Hero material has no stable source identity");
            string path = Output + "EntryHeroMaterial_" + guid + "_" + localId.ToString(System.Globalization.CultureInfo.InvariantCulture) + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) throw new InvalidOperationException("Missing pinned URP Lit shader");
            if (material == null) { material = new Material(shader); AssetDatabase.CreateAsset(material, path); }
            material.shader = shader; material.shaderKeywords = new string[0];
            material.mainTexture = source.mainTexture; material.mainTextureScale = source.mainTextureScale;
            material.mainTextureOffset = source.mainTextureOffset; material.color = source.color;
            foreach (string property in new[] { "_BumpMap", "_MetallicGlossMap", "_OcclusionMap" })
                material.SetTexture(property, source.HasProperty(property) ? source.GetTexture(property) : null);
            if (material.GetTexture("_BumpMap") != null) material.EnableKeyword("_NORMALMAP");
            if (material.GetTexture("_MetallicGlossMap") != null) material.EnableKeyword("_METALLICSPECGLOSSMAP");
            if (material.GetTexture("_OcclusionMap") != null) material.EnableKeyword("_OCCLUSIONMAP");
            material.SetFloat("_Smoothness", source.HasProperty("_GlossMapScale") ? source.GetFloat("_GlossMapScale") : .3f);
            material.SetFloat("_Metallic", source.HasProperty("_Metallic") ? source.GetFloat("_Metallic") : 0f);
            bool cutout = source.HasProperty("_Mode") && source.GetFloat("_Mode") == 1f;
            if (source.HasProperty("_Mode") && source.GetFloat("_Mode") > 1f)
                throw new InvalidOperationException("Hero transparency requires an explicit reviewed conversion");
            material.SetFloat("_AlphaClip", cutout ? 1f : 0f);
            if (cutout) material.EnableKeyword("_ALPHATEST_ON");
            material.SetFloat("_Cutoff", source.HasProperty("_Cutoff") ? source.GetFloat("_Cutoff") : .5f);
            material.renderQueue = cutout ? 2450 : 2000;
            EditorUtility.SetDirty(material);
            return material;
        }
    }
}
