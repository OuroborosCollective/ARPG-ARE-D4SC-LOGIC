using System;
using System.Collections.Generic;
using AreArpg.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace AreArpg.UnityClient
{
    /// <summary>
    /// Art for the three Rift floors. Only the Core selects the body, side encounter, phase and strike footprint.
    /// Each floor owns its own materials, warnings and inactive body. Actor roots belong to ArenaRuntime.
    /// </summary>
    public sealed class RiftPresentation : MonoBehaviour
    {
        private sealed class Figure
        {
            public Transform Root, Body, Brute, Shield;
            public Transform[] Phases;
            public LineRenderer Edge, Fuse;
            public bool Warned;
            public int Phase, WarningTicks;
            public long CentreX, CentreZ, Radius;
        }

        private readonly Dictionary<int, Figure> _figures = new Dictionary<int, Figure>();
        private readonly List<Material> _owned = new List<Material>();
        private Func<float, float, float> _height;
        private Material _iron, _coal, _brass, _ash, _ember, _flame, _arcane;
        private GameObject _awakened;
        private ParticleSystem _cinders;
        private const float HostOffset = .6f; // ArenaRuntime positions a unit host this far above the floor.

        internal static RiftPresentation Build(int floor, Func<float, float, float> height, Func<Color, float, Material> make)
        {
            var stage = new GameObject("Rift_Floor_" + floor).AddComponent<RiftPresentation>();
            stage._height = height;
            Material Surface(Color tint, float metal = 0f, float glow = 0f)
            {
                var surface = make(tint, metal);
                stage._owned.Add(surface);
                if (glow > 0f && surface.HasProperty("_EmissionColor"))
                {
                    surface.EnableKeyword("_EMISSION");
                    surface.SetColor("_EmissionColor", tint * glow);
                }
                return surface;
            }

            stage._iron = Surface(new Color(.29f, .29f, .32f), .55f);
            stage._coal = Surface(new Color(.14f, .12f, .15f));
            stage._brass = Surface(new Color(.76f, .44f, .17f), .5f, .16f);
            stage._ash = Surface(new Color(.59f, .58f, .69f), .15f, .13f);
            stage._ember = Surface(new Color(.94f, .18f, .035f), .1f, 1.65f);
            stage._flame = Surface(new Color(1f, .71f, .17f), 0f, 1.8f);
            stage._arcane = Surface(new Color(.43f, .32f, 1f), .1f, 1.9f);
            stage.Dress(floor);
            return stage;
        }

        private void OnDestroy()
        {
            foreach (var surface in _owned) if (surface != null) Destroy(surface);
            if (_cinders != null) Destroy(_cinders.gameObject);
        }

        private static Transform Group(Transform parent, string name, Vector3 at)
        {
            var child = new GameObject(name).transform;
            child.SetParent(parent, false);
            child.localPosition = at;
            return child;
        }

        private static Transform Piece(Transform parent, string name, PrimitiveType type,
            Vector3 at, Vector3 size, Material surface, Vector3 rotation = default)
        {
            var obj = GameObject.CreatePrimitive(type);
            obj.name = name;
            var collider = obj.GetComponent<Collider>();
            if (collider != null) { collider.enabled = false; Destroy(collider); }
            var part = obj.transform;
            part.SetParent(parent, false);
            part.localPosition = at;
            part.localScale = size;
            part.localEulerAngles = rotation;
            var renderer = obj.GetComponent<Renderer>();
            renderer.sharedMaterial = surface;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return part;
        }

        private Transform Slate(Transform parent, string label, Vector3 at, Vector3 size, float yaw = 0)
        {
            var t = Piece(parent, label, PrimitiveType.Cube, at, size, _coal, Vector3.up * yaw);
            WorldSurfacePresentation.TryApply(t.GetComponent<Renderer>(), "Ember_Rift_Basalt_Stone");
            return t;
        }

        private void Dress(int floor)
        {
            // One, two or three rungs in the entry seal and gate. The north road is always warm gold.
            for (int i = 0; i < floor; i++)
            {
                Piece(transform, "Threshold", PrimitiveType.Cube, new Vector3(0, -.018f, -19f + i * .38f),
                    new Vector3(3.2f - i * .55f, .018f, .12f), _brass);
                Piece(transform, "Gate tooth", PrimitiveType.Cube, new Vector3(i - (floor - 1) * .5f, 3.2f, 23.51f),
                    new Vector3(.35f, .35f, .1f), _flame, Vector3.forward * 45f);
            }
            for (int side = -1; side <= 1; side += 2)
            {
                for (int z = -16; z < 22; z += 6)
                    Piece(transform, "Pilgrim inlay", PrimitiveType.Cube, new Vector3(side * 4.65f, -.018f, z),
                        new Vector3(.09f, .018f, 4.8f), _brass);
                // The lit stones sit on existing pillars, clear of the playable floor.
                foreach (int z in new[] { -7, 7 })
                {
                    Vector3 centre = new Vector3(side * 7f, 2.4f, z);
                    Piece(transform, "Split vein", PrimitiveType.Cube, centre - Vector3.right * (side * 1.13f),
                        new Vector3(.065f, 3.85f, .10f), floor == 2 ? _arcane : _ember);
                    Piece(transform, "Basalt collar", PrimitiveType.Cylinder, centre - Vector3.up * 1.8f,
                        new Vector3(2.45f, .09f, 2.45f), _iron);
                }
            }
            if (floor == 1)
            {
                // A blackened fan of basalt teeth frames the first descent from behind the south lip.
                for (int i = -4; i <= 4; i++)
                {
                    float height = 1.5f + Mathf.Abs(i) * 1.25f;
                    var tooth = Slate(transform, "Scoria", new Vector3(i * 3.2f, height * .38f, -30),
                        new Vector3(3.3f, height, 2.6f), i * 19f);
                    tooth.Rotate(0, 0, -i * 3f);
                }
            }
            else if (floor == 2)
            {
                // The broken ritual seals are flush with the road. They are never warning circles.
                var ruins = Group(transform, "Rift_Sundered_Altar", new Vector3(0, -.02f, 10));
                for (int i = 0; i < 12; i++)
                {
                    if (i == 1 || i == 6 || i == 9) continue;
                    float a = i * 30f;
                    Vector3 direction = Quaternion.Euler(0, a, 0) * Vector3.forward;
                    Piece(ruins, "Fractured seal", PrimitiveType.Cube, direction * 3.8f,
                        new Vector3(1.74f, .025f, .4f), _iron, Vector3.up * a);
                    Piece(ruins, "Glyph", PrimitiveType.Cube, direction * 4.2f,
                        new Vector3(.1f, .02f, .5f), _arcane, Vector3.up * a);
                }
            }
            else if (floor == 3) EasternSpur();
        }

        private void EasternSpur()
        {
            // The dark road stays level with the eastern plain. The bright chevrons point away from the main exit.
            var spur = Group(transform, "Rift_East_Spur", new Vector3(0, 0, 4.5f));
            Slate(spur, "Eastern road", new Vector3(9.8f, -.15f, 0), new Vector3(9.6f, .105f, 3.3f));
            for (int side = -1; side <= 1; side += 2)
            {
                Piece(spur, "Smouldering edge", PrimitiveType.Cube, new Vector3(9.7f, -.08f, side * 1.54f),
                    new Vector3(9.4f, .024f, .09f), _ember);
                for (int i = 0; i < 4; i++)
                    Piece(spur, "Barb", PrimitiveType.Cube, new Vector3(2.2f + i * 2.7f, -.01f, side * .32f),
                        new Vector3(.95f, .025f, .13f), _ember, Vector3.up * (side * 45f));
            }
            var arch = Group(spur, "Rift_East_Arch", Vector3.right * 12f);
            for (int side = -1; side <= 1; side += 2)
            {
                Slate(arch, "Jamb", new Vector3(0, 1.65f, side * 2.65f), new Vector3(.93f, 3.6f, .9f));
                Piece(arch, "Arch seam", PrimitiveType.Cube, new Vector3(-.48f, 1.65f, side * 2.65f),
                    new Vector3(.06f, 2.96f, .11f), _ember);
                var span = Slate(arch, "Arch shoulder", new Vector3(0, 4f, side * 1.41f), new Vector3(1f, .72f, 3.29f));
                span.Rotate(side * 22f, 0, 0);
            }
            Piece(arch, "Keystone", PrimitiveType.Cube, new Vector3(0, 4.5f, 0),
                new Vector3(1.15f, .82f, .82f), _brass, Vector3.right * 45f);

            var dais = Group(spur, "Rift_Warlord_Dais", Vector3.right * 18.5f);
            Piece(dais, "Black glass", PrimitiveType.Cylinder, Vector3.down * .17f, new Vector3(8.5f, .078f, 8.5f), _coal);
            _awakened = Group(dais, "Rift_Awakened", Vector3.zero).gameObject;
            for (int i = 0; i < 8; i++)
            {
                Vector3 p = Quaternion.Euler(0, 45f * i, 0) * Vector3.forward * 3.95f;
                Piece(dais, "Dais clasp", PrimitiveType.Cube, p - Vector3.up * .075f,
                    new Vector3(.4f, .02f, .65f), _iron, Vector3.up * (i * 45f));
                Piece(_awakened.transform, "Dais scar", PrimitiveType.Cube, p - Vector3.up * .054f,
                    new Vector3(.095f, .018f, .56f), _flame, Vector3.up * (i * 45f));
            }
            _awakened.SetActive(false);
        }

        internal Transform Spawn(MonsterState monster)
        {
            Vector3 at = new Vector3(monster.Xmm * .001f, 0, monster.Zmm * .001f);
            at.y = _height(at.x, at.z) + HostOffset;
            var figure = new Figure { Root = Group(null, "Enemy_" + monster.Id, at) };
            _figures.Add(monster.Id, figure);
            figure.Body = Body(figure.Root, monster.Rift);
            if (monster.Rift == RiftFoe.LittleDemon)
            {
                // Warm the other form now. Park it outside the actor, so locomotion, hit-stop,
                // flinch, expression and death caches only see the skeleton that is on screen.
                figure.Brute = Body(transform, RiftFoe.HellBrute);
                figure.Brute.gameObject.SetActive(false);
            }
            if (monster.Rift == RiftFoe.DeathKnight) MountShield(figure);
            if (monster.Rift == RiftFoe.Warlord) ForgeCrown(figure, monster.RiftPhase);
            figure.Edge = Ring("Rift_Warning_" + monster.Id, true);
            figure.Fuse = Ring("Rift_Countdown_" + monster.Id, false);
            return figure.Root;
        }

        private Transform Body(Transform parent, RiftFoe foe)
        {
            Transform body = Group(parent, "Rift_" + foe, -Vector3.up * HostOffset);
            if (!PassiveArtVisuals.TryBindGrounded(body, "Rift" + foe, body.position.y))
                BuildFallback(body, foe);
            return body;
        }

        // A public build still shows the size change, horns and the different combat silhouettes.
        private void BuildFallback(Transform body, RiftFoe foe)
        {
            bool small = foe == RiftFoe.LittleDemon;
            bool caster = foe == RiftFoe.Archmage;
            bool heavy = foe == RiftFoe.Destroyer || foe == RiftFoe.HellBrute;
            var puppet = Group(body, "Fallback", Vector3.zero);
            float h = small ? 1.18f : heavy || foe == RiftFoe.Warlord ? 2.6f : 2f;
            float w = h * (caster ? .27f : heavy ? .52f : .38f);
            Material skin = small ? _brass : caster ? _ash : _iron;
            Material accent = caster ? _arcane : _ember;
            Piece(puppet, "Mantle", PrimitiveType.Capsule, Vector3.up * h * .47f,
                new Vector3(w, h * .47f, w * .84f), skin);
            Piece(puppet, "Mask", PrimitiveType.Sphere, new Vector3(0, h * .84f, w * .26f),
                Vector3.one * h * .3f, _coal);
            Piece(puppet, "Visor", PrimitiveType.Cube, new Vector3(0, h * .85f, w * .26f + h * .145f),
                new Vector3(h * .21f, h * .037f, .045f), accent);
            for (int s = -1; s <= 1; s += 2)
            {
                Piece(puppet, "Horn", PrimitiveType.Cube, new Vector3(h * s * .13f, h * .975f, w * .25f),
                    new Vector3(h * .07f, h * .19f, h * .07f), _brass, Vector3.forward * (-s * 24));
                Piece(puppet, "Pauldron", PrimitiveType.Sphere, new Vector3(w * s * .49f, h * .65f, 0),
                    Vector3.one * w * .56f, _coal);
            }
            if (caster || foe == RiftFoe.Destroyer)
            {
                Piece(puppet, "Haft", PrimitiveType.Cylinder, new Vector3(w * .7f, h * .5f, .2f),
                    new Vector3(.075f, h * .47f, .075f), _brass);
                Piece(puppet, "Head", caster ? PrimitiveType.Sphere : PrimitiveType.Cube, new Vector3(w * .7f, h * .98f, .2f),
                    caster ? Vector3.one * .25f : new Vector3(.51f, .44f, .73f), caster ? _arcane : _iron);
            }
        }

        private Transform _leftHand;
        private Figure _knight;

        private void MountShield(Figure figure)
        {
            _knight = figure;
            var rig = figure.Body.GetComponentInChildren<Animator>();
            if (rig != null && rig.isHuman) _leftHand = rig.GetBoneTransform(HumanBodyBones.LeftHand);
            var grip = Group(figure.Body, "Rift_Guard", new Vector3(-.32f, 1.14f, .61f));
            figure.Shield = grip;
            Piece(grip, "Rim", PrimitiveType.Cylinder, Vector3.zero, new Vector3(1.03f, .058f, 1.25f), _brass, Vector3.right * 90f);
            Piece(grip, "Plate", PrimitiveType.Cylinder, Vector3.forward * .04f, new Vector3(.94f, .054f, 1.15f), _iron, Vector3.right * 90f);
            Piece(grip, "Boss", PrimitiveType.Cube, Vector3.forward * .104f, new Vector3(.29f, .29f, .047f), _ember, Vector3.forward * 45f);
        }

        private void LateUpdate()
        {
            // Use the animated hand for the centre and the Core's bearing for the plate normal.
            if (_leftHand != null && _knight.Shield != null)
                _knight.Shield.position = _leftHand.position + _knight.Shield.forward * .16f;
        }

        private void ForgeCrown(Figure figure, int active)
        {
            // Closed iron, incandescent, then three split shards. The cue survives reduced effects.
            figure.Phases = new Transform[3];
            for (int phase = 1; phase <= 3; phase++)
            {
                var crest = Group(figure.Body, "Rift_Phase_" + phase, Vector3.up * 3.03f);
                for (int i = 0; i < phase; i++)
                {
                    float offset = i - (phase - 1) * .5f;
                    Piece(crest, "Prong", PrimitiveType.Cube, new Vector3(offset * .22f, -.07f * Mathf.Abs(offset), 0),
                        new Vector3(.11f, .34f, .11f), phase == 1 ? _brass : phase == 2 ? _flame : _ember,
                        new Vector3(0, 45, -offset * 31));
                }
                figure.Phases[phase - 1] = crest;
                crest.gameObject.SetActive(phase == active);
            }
            figure.Phase = active;
            WarlordArmour(figure, active);
        }

        // Use the private bake's emissive atlas without modifying its shared materials. The
        // fallback signals the same change through its shell and crest. Keep the rig and skin intact.
        private void WarlordArmour(Figure figure, int phase)
        {
            var block = new MaterialPropertyBlock();
            Color heat = phase == 2 ? new Color(2.4f, .52f, .04f) :
                phase == 3 ? new Color(.86f, .09f, .01f) : Color.black;
            foreach (var skin in figure.Body.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (!skin.name.StartsWith("Armor_", StringComparison.Ordinal)) continue;
                if (skin.name == "Armor_Forearms") skin.enabled = phase != 3;
                skin.GetPropertyBlock(block);
                block.SetColor("_EmissionColor", heat);
                skin.SetPropertyBlock(block);
            }
            var mantle = figure.Body.Find("Fallback/Mantle");
            if (mantle != null)
            {
                mantle.GetComponent<Renderer>().sharedMaterial = phase == 2 ? _ember : _iron;
                foreach (Transform child in mantle.parent)
                    if (child.name == "Pauldron") child.gameObject.SetActive(phase != 3);
            }
        }


        private const int Segments = 64;
        private LineRenderer Ring(string label, bool loop)
        {
            var line = Group(transform, label, Vector3.zero).gameObject.AddComponent<LineRenderer>();
            line.useWorldSpace = false;
            line.loop = loop;
            line.positionCount = Segments;
            line.widthMultiplier = loop ? .13f : .065f;
            line.generateLightingData = true;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.sharedMaterial = loop ? _ember : _flame;
            line.gameObject.SetActive(false);
            return line;
        }

        private void ShowWarning(Figure figure, MonsterState enemy)
        {
            bool active = enemy.RiftWarning;
            if (active != figure.Warned)
            {
                figure.Edge.gameObject.SetActive(active);
                figure.Fuse.gameObject.SetActive(active);
                figure.Warned = active;
            }
            if (!active) { figure.WarningTicks = 0; return; }
            // The centre and radius are locked when this enemy commits. Skip unchanged render frames.
            if (figure.WarningTicks == enemy.RiftWarningTicks && figure.CentreX == enemy.RiftTargetXmm &&
                figure.CentreZ == enemy.RiftTargetZmm && figure.Radius == enemy.RiftRadiusMm) return;
            figure.CentreX = enemy.RiftTargetXmm;
            figure.CentreZ = enemy.RiftTargetZmm;
            figure.Radius = enemy.RiftRadiusMm;
            figure.WarningTicks = enemy.RiftWarningTicks;

            // The outer edge never shrinks and never tracks a fleeing target. The gold arc burns down once per tick.
            Vector3 centre = new Vector3(enemy.RiftTargetXmm * .001f, 0f, enemy.RiftTargetZmm * .001f);
            float radius = enemy.RiftRadiusMm * .001f;
            int total = Mathf.Max(1, enemy.RiftWarningTotalTicks);
            int left = Mathf.Clamp(Mathf.CeilToInt(Segments * (float)enemy.RiftWarningTicks / total), 2, Segments);
            figure.Edge.transform.position = figure.Fuse.transform.position = centre;
            figure.Edge.sharedMaterial = enemy.RiftCasting ? _arcane : enemy.RiftTransforming ? _flame : _ember;
            figure.Fuse.sharedMaterial = enemy.RiftTransforming ? _ember : _flame;
            figure.Fuse.positionCount = left;
            for (int i = 0; i < Segments; i++)
            {
                float angle = 2f * Mathf.PI * i / Segments;
                Vector3 v = new Vector3(Mathf.Sin(angle), 0, Mathf.Cos(angle));
                figure.Edge.SetPosition(i, OnSurface(v * radius));
                if (i < left) figure.Fuse.SetPosition(i, OnSurface(v * (radius - .18f)));
            }
            Vector3 OnSurface(Vector3 p)
            {
                p.y = _height(centre.x + p.x, centre.z + p.z) + .125f;
                return p;
            }
        }

        private void Burst(Figure figure, AshenAtmosphere air)
        {
            if (air == null || air.ReducedEffects) return;
            if (_cinders == null)
            {
                _cinders = air.CreateEffect("Rift_Cinders", 32, .13f, new Color(1f, .47f, .08f, .9f), .7f);
                var shape = _cinders.shape;
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.rotation = Vector3.left * 90f;
                shape.angle = 39f;
                shape.radius = .64f;
                var main = _cinders.main;
                main.startSpeed = new ParticleSystem.MinMaxCurve(1.8f, 3.4f);
            }
            _cinders.transform.position = figure.Root.position;
            _cinders.Emit(24);
        }

        // At the start of a swing the regular clip code faces today's target. The knight's
        // protected half-plane and the spell, however, remain locked even when the target dodges.
        internal static void FaceStrike(MonsterState enemy, Transform actor)
        {
            if (!enemy.RiftWarning || !(enemy.RiftCasting || enemy.Rift == RiftFoe.DeathKnight)) return;
            var direction = new Vector3(enemy.RiftTargetXmm - enemy.Xmm, 0, enemy.RiftTargetZmm - enemy.Zmm);
            if (direction.sqrMagnitude > 0) actor.rotation = Quaternion.LookRotation(direction);
        }

        // True only when the caller must refresh its cached animators.
        internal bool Project(MonsterState enemy, bool awake, AshenAtmosphere air)
        {
            if (!_figures.TryGetValue(enemy.Id, out var figure)) return false;
            ShowWarning(figure, enemy);
            bool changed = enemy.Rift == RiftFoe.HellBrute && figure.Brute != null;
            if (changed)
            {
                figure.Body.gameObject.SetActive(false);
                figure.Body.SetParent(transform, false);
                figure.Body = figure.Brute;
                figure.Brute = null;
                figure.Body.SetParent(figure.Root, false);
                figure.Body.gameObject.SetActive(true);
                if (!enemy.IsDead) Burst(figure, air);
            }
            if (figure.Shield != null)
            {
                figure.Shield.localRotation = Quaternion.Euler(enemy.RecoveryTicksLeft > 0 ? 70f : 0f, -7f, 0f);
                if (enemy.IsDead) figure.Shield.gameObject.SetActive(false);
            }
            if (figure.Phases != null)
            {
                if (_awakened != null && _awakened.activeSelf != (awake && !enemy.IsDead))
                    _awakened.SetActive(awake && !enemy.IsDead);
                if (figure.Phase != enemy.RiftPhase || enemy.IsDead)
                {
                    figure.Phases[figure.Phase - 1].gameObject.SetActive(false);
                    if (!enemy.IsDead)
                    {
                        figure.Phase = enemy.RiftPhase;
                        WarlordArmour(figure, figure.Phase);
                        figure.Phases[figure.Phase - 1].gameObject.SetActive(true);
                        Burst(figure, air);
                    }
                }
            }
            return changed;
        }
    }
}
