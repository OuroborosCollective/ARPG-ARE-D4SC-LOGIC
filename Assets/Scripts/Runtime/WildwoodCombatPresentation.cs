using System;
using AreArpg.Core;
using UnityEngine.SceneManagement;
using UnityEngine;

namespace AreArpg.UnityClient
{
    public sealed partial class ArenaRuntime
    {
        private sealed class WildwoodGuardView
        {
            public Transform Root;
            public Animator[] Rigs;
            public Vector3 From, To;
            public bool Warned;
            public float FallUntil;
            public int Health;
        }
        private WildwoodGuardView[] _wildwoodViews;
        private Transform _wildwoodActorRoot;
        private GameObject _wildwoodMansionLamp;
        private Material _wildwoodWickMaterial, _wildwoodBracketMaterial;
        private BoxCollider[] _wildwoodBoards = Array.Empty<BoxCollider>();
        private bool LiveWildwoodScene => _resourceScene.IsValid() && _resourceScene.isLoaded &&
            SceneManager.GetActiveScene() == _resourceScene && _wildwoodActorRoot != null;

        private bool WaitForWildwoodScene()
        {
            if (_resourceLand == null || _resourceBusy || LiveWildwoodScene) return false;
            // Another scene may temporarily own the camera. Never tick or save against its unloaded objects.
            if (_resourceScene.IsValid() && _resourceScene.isLoaded) return true;
            if (!_resourceDepartureScene.IsValid() || !_resourceDepartureScene.isLoaded || SceneManager.GetActiveScene() != _resourceDepartureScene) return true;
            // The village owner survived an external unload. Stream the same real checkpoint through the normal entry again.
            if (!_resourceLand.SuspendForSceneReload(_game)) return true;
            SaveCharacter(); _resourceLand = null; _resourceRequested = !_storageFault;
            if (_sun != null) _sun.enabled = _resourceSunWasEnabled;
            if (_hudCanvas != null) _hudCanvas.enabled = _resourceHudWasEnabled;
            if (_camera != null) _camera.farClipPlane = _resourceFarPlane;
            if (_hero != null) _hero.SetPositionAndRotation(_resourceDeparturePosition, _resourceDepartureRotation);
            return true;
        }

        private void WildwoodSceneUnloaded(Scene scene)
        {
            if (scene == _resourceScene) ReleaseWildwoodViews();
        }

        // The acquired mansion's boards are a separate mesh above the Wildwood DEM. Its own floor colliders define the visible feet.
        private float VisibleWildwoodFloor(float x, float z, float terrain)
        {
            if (_resourceLand == null || !_resourceLand.InMansion) return terrain;
            float top = float.NegativeInfinity;
            foreach (var board in _wildwoodBoards)
            {
                if (board == null || !board.enabled || !board.gameObject.activeInHierarchy) continue;
                Bounds box = board.bounds;
                if (x < box.min.x || x > box.max.x || z < box.min.z || z > box.max.z) continue;
                var ray = new Ray(new Vector3(x, box.max.y + .2f, z), Vector3.down);
                if (board.Raycast(ray, out RaycastHit hit, box.size.y + .4f)) top = Mathf.Max(top, hit.point.y);
            }
            return float.IsNegativeInfinity(top) ? terrain : top;
        }
        private LineRenderer _wildwoodWarning;
        private Material _wildwoodRingMaterial;
        private bool _wildwoodStrike, _wildwoodDodge;
        private string _wildwoodNotice;
        private float _wildwoodNoticeUntil;

        private bool QueueWildwoodStrike()
        {
            if (_storageFault || _resourceBusy || _resourceLand == null || _resourceLand.ActiveEncounterIndex < 0 || _wildwoodStrike) return false;
            _wildwoodStrike = true; return true;
        }
        private bool QueueWildwoodDodge()
        {
            if (_storageFault || _resourceBusy || _resourceLand == null || _resourceLand.ActiveEncounterIndex < 0 || _wildwoodDodge) return false;
            _wildwoodDodge = true; return true;
        }

        private bool TryWildwoodTouch(ArenaHudLayout layout, Vector2 point, TouchPhase phase)
        {
            if (phase != TouchPhase.Began) return false;
            if (layout.SkillRect(0).Contains(point)) return QueueWildwoodStrike();
            return layout.DodgeRect.Contains(point) && QueueWildwoodDodge();
        }

        private void CreateWildwoodViews()
        {
            var host = new GameObject("Wildwood · Revierwachen");
            if (host.scene != _resourceScene) SceneManager.MoveGameObjectToScene(host, _resourceScene);
            _wildwoodActorRoot = host.transform;
            SceneManager.sceneUnloaded -= WildwoodSceneUnloaded;
            SceneManager.sceneUnloaded += WildwoodSceneUnloaded;
            foreach (var sceneRoot in _resourceScene.GetRootGameObjects())
            {
                if (sceneRoot.name != "Bauwerke") continue;
                var mansion = sceneRoot.transform.Find("HauntedMansion_Seitenpfad");
                if (mansion != null) InstallMansionWatchLamp(mansion.Find("Mansion_ZweitesZimmerSeitenkammer"));
                if (mansion != null) _wildwoodBoards = Array.FindAll(mansion.GetComponentsInChildren<BoxCollider>(true),
                    box => box.name.StartsWith("SM_Wood_Internal_Floor", StringComparison.Ordinal));
            }
            Physics.SyncTransforms();
            _wildwoodViews = new WildwoodGuardView[_resourceLand.EncounterCount];
            _wildwoodStrike = _wildwoodDodge = false; _wildwoodNotice = null;
            RefreshWildwoodViews();
        }

        private WildwoodGuardView BuildGuard(int i, Vector3 ground)
        {
            var guard = _resourceLand.EncounterAt(i);
            string label = "Wildwood · " + guard.Name;
            var host = new GameObject(label).transform;
            host.position = ground + Vector3.up * .94f;
            if (!PassiveArtVisuals.TryBindGrounded(host, guard.Art, ground.y) &&
                !PassiveArtVisuals.TryBindGrounded(host, "Enemy" + guard.Kind, ground.y))
            {
                var body = Shape(PrimitiveType.Capsule, label + " · Körper", host.position,
                    new Vector3(.68f, .94f, .68f), new Color(.36f, .19f, .14f));
                body.SetParent(host, true);
            }
            host.SetParent(_wildwoodActorRoot, true);
            var view = new WildwoodGuardView { Root = host, Rigs = host.GetComponentsInChildren<Animator>(true),
                To = host.position, From = host.position, Health = _resourceLand.EncounterHealth(i) };
            _wildwoodViews[i] = view; return view;
        }

        private static bool GuardParameter(Animator rig, int key, AnimatorControllerParameterType type)
        {
            if (rig == null || rig.runtimeAnimatorController == null) return false;
            foreach (var parameter in rig.parameters) if (parameter.nameHash == key && parameter.type == type) return true;
            return false;
        }

        // Fixed-tick state turns into animation commands here. Clips never decide movement, damage or rewards.
        private void RefreshWildwoodViews()
        {
            if (_wildwoodViews == null || !LiveWildwoodScene) return;
            if (_wildwoodMansionLamp != null)
            {
                var watch = _resourceLand.EncounterAt(5);
                long dx = _resourceLand.Xmm - watch.HomeX, dz = _resourceLand.Zmm - watch.HomeZ;
                bool near = _resourceLand.InMansion && dx * dx + dz * dz <= 13000L * 13000;
                if (_wildwoodMansionLamp.activeSelf != near) _wildwoodMansionLamp.SetActive(near);
            }
            for (int i = 0; i < _wildwoodViews.Length; i++)
            {
                var guard = _resourceLand.EncounterAt(i); var view = _wildwoodViews[i];
                if (view != null && view.Root == null) { _wildwoodViews[i] = null; view = null; }
                long dx = _resourceLand.EncounterX(i) - _resourceLand.Xmm, dz = _resourceLand.EncounterZ(i) - _resourceLand.Zmm;
                bool near = guard.Mansion == _resourceLand.InMansion && dx * dx + dz * dz < 78000L * 78000;
                int health = _resourceLand.EncounterHealth(i);
                if (!near || health == 0)
                {
                    if (view == null) continue;
                    if (near && health == 0 && view.Health > 0)
                    {
                        view.FallUntil = Time.unscaledTime + 1.15f;
                        foreach (var rig in view.Rigs)
                            if (GuardParameter(rig, EnemyDeadParameter, AnimatorControllerParameterType.Bool)) rig.SetBool(EnemyDeadParameter, true);
                    }
                    view.Health = health;
                    if (!near || Time.unscaledTime >= view.FallUntil) view.Root.gameObject.SetActive(false);
                    continue;
                }
                Vector3 ground = ResourceLandOffset + new Vector3(_resourceLand.EncounterX(i) * .001f,
                    _resourceLand.EncounterHeight(i) * .001f, _resourceLand.EncounterZ(i) * .001f);
                ground.y = VisibleWildwoodFloor(ground.x, ground.z, ground.y);
                if (view == null) view = BuildGuard(i, ground);
                view.Root.gameObject.SetActive(true); view.From = view.To; view.To = ground + Vector3.up * .94f;
                var step = view.To - view.From; step.y = 0;
                bool moving = step.sqrMagnitude > .00001f;
                int windup = _resourceLand.ActiveEncounterIndex == i ? _resourceLand.EncounterWindup : 0;
                if (moving) view.Root.rotation = Quaternion.LookRotation(step);
                else if (windup > 0 && !view.Warned && (dx != 0 || dz != 0)) view.Root.rotation = Quaternion.LookRotation(new Vector3(-dx, 0, -dz));
                foreach (var rig in view.Rigs)
                {
                    if (rig == null || rig.runtimeAnimatorController == null) continue;
                    if (GuardParameter(rig, WildwoodMove, AnimatorControllerParameterType.Float)) rig.SetFloat(WildwoodMove, moving ? 1f : 0f);
                    if (windup > 0 && !view.Warned && rig.HasState(0, EnemyAttackState))
                    {
                        if (GuardParameter(rig, EnemyAttackSpeedParameter, AnimatorControllerParameterType.Float)) rig.SetFloat(EnemyAttackSpeedParameter, Mathf.Clamp(10f / windup, .5f, 4f));
                        rig.CrossFadeInFixedTime(EnemyAttackState, .05f, 0);
                    }
                    else if (health < view.Health && windup == 0 && rig.HasState(0, EnemyHitState)) rig.CrossFadeInFixedTime(EnemyHitState, .04f, 0);
                }
                view.Health = health; view.Warned = windup > 0;
            }
            RefreshWildwoodWarning();
        }
        private void InstallMansionWatchLamp(Transform chamber)
        {
            if (chamber == null) return;
            // Authored local coordinates: a bracket on the east wall puts the lantern above head height, clear of the doorway and dialogue.
            _wildwoodMansionLamp = new GameObject("Mansion · Wandleuchte der Wache");
            Transform hook = _wildwoodMansionLamp.transform;
            hook.SetParent(chamber, false);
            hook.localPosition = new Vector3(11.25f, 2.37f, 22.88f);
            if (!PassiveArtVisuals.TryBind(hook, "OldMillLantern")) PassiveArtVisuals.TryBind(hook, "DungeonLantern");

            var bracket = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bracket.name = "Eisenarm an der Ostwand"; bracket.transform.SetParent(hook, false);
            bracket.transform.localPosition = new Vector3(.45f, .05f, 0f);
            bracket.transform.localScale = new Vector3(.95f, .08f, .09f);
            bracket.GetComponent<Collider>().enabled = false;
            _wildwoodBracketMaterial = Material(new Color(.16f, .115f, .075f), .48f);
            bracket.GetComponent<Renderer>().sharedMaterial = _wildwoodBracketMaterial;

            var wick = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            wick.name = "Docht hinter Laternenglas"; wick.transform.SetParent(hook, false);
            wick.transform.localPosition = new Vector3(0f, -.34f, 0f);
            wick.transform.localScale = new Vector3(.082f, .15f, .082f);
            wick.GetComponent<Collider>().enabled = false;
            var wickRenderer = wick.GetComponent<Renderer>();
            wickRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; wickRenderer.receiveShadows = false;
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            if (shader != null)
            {
                _wildwoodWickMaterial = new Material(shader);
                var ember = new Color(2.4f, 1.08f, .31f);
                if (_wildwoodWickMaterial.HasProperty("_BaseColor")) _wildwoodWickMaterial.SetColor("_BaseColor", ember);
                if (_wildwoodWickMaterial.HasProperty("_Color")) _wildwoodWickMaterial.SetColor("_Color", ember);
                wickRenderer.sharedMaterial = _wildwoodWickMaterial;
            }
            // Single local point source for the two fighters and the boards. No moving light, cameras, ambient or shadows are involved.
            var light = wick.AddComponent<Light>();
            light.type = LightType.Point; light.renderMode = LightRenderMode.ForcePixel; light.shadows = LightShadows.None;
            light.color = new Color(1f, .68f, .38f); light.range = 7.4f; light.intensity = 24f; light.bounceIntensity = 0f;
            _wildwoodMansionLamp.SetActive(false);
        }

        private static readonly int WildwoodMove = Animator.StringToHash("MoveMagnitude");

        private void RefreshWildwoodWarning()
        {
            int active = _resourceLand.ActiveEncounterIndex;
            if (active < 0 || _resourceLand.EncounterWindup <= 0)
            {
                if (_wildwoodWarning != null) _wildwoodWarning.enabled = false;
                return;
            }
            if (_wildwoodWarning == null)
            {
                var host = new GameObject("Wildwood · Schlagradius"); host.transform.SetParent(_wildwoodActorRoot, false);
                _wildwoodWarning = host.AddComponent<LineRenderer>();
                var shader = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
                if (shader != null) { _wildwoodRingMaterial = new Material(shader); _wildwoodWarning.sharedMaterial = _wildwoodRingMaterial; }
                _wildwoodWarning.useWorldSpace = false; _wildwoodWarning.loop = true; _wildwoodWarning.positionCount = 40;
                float radius = CombatV2Rules.EnemyImpactReachMm * .001f;
                for (int j = 0; j < 40; j++)
                {
                    float angle = 2f * Mathf.PI * j / 40f;
                    _wildwoodWarning.SetPosition(j, new Vector3(radius * Mathf.Sin(angle), 0, radius * Mathf.Cos(angle)));
                }
                _wildwoodWarning.startColor = _wildwoodWarning.endColor = new Color(1f, .32f, .12f, .9f);
            }
            _wildwoodWarning.startWidth = _wildwoodWarning.endWidth = _resourceLand.EncounterWindup <= 2 ? .14f : .07f;
            var view = _wildwoodViews[active];
            if (view != null) _wildwoodWarning.transform.position = view.To - Vector3.up * .84f;
            _wildwoodWarning.enabled = true;
        }

        private void InterpolateWildwood()
        {
            if (_wildwoodViews == null) return;
            float alpha = Mathf.Clamp01(_resourceAccumulator / TickSeconds);
            foreach (var view in _wildwoodViews)
                if (view != null && view.Root != null && view.Root.gameObject.activeSelf && view.Health > 0)
                    view.Root.position = Vector3.Lerp(view.From, view.To, alpha);
        }

        private bool AdvanceWildwoodCombat(long steerX, long steerZ)
        {
            int target = _resourceLand.ActiveEncounterIndex;
            var events = _resourceLand.StepEncounters(_wildwoodStrike, _wildwoodDodge, steerX, steerZ);
            _wildwoodStrike = _wildwoodDodge = false;
            if (target < 0) target = _resourceLand.ActiveEncounterIndex;
            if ((events & WildwoodCombatEvent.Swing) != 0 && _hero != null && target >= 0)
            {
                var dir = new Vector3(_resourceLand.EncounterX(target) - _resourceLand.Xmm, 0, _resourceLand.EncounterZ(target) - _resourceLand.Zmm);
                if (dir.sqrMagnitude > 0f) _hero.rotation = Quaternion.LookRotation(dir);
                SetHeroActionSpeed("EntryMelee", CombatV2Rules.Primary(_game.Progression.Equipment.Weapon?.Definition).Total);
                _heroActions.Enqueue("Melee"); PumpHeroActions();
            }
            if ((events & WildwoodCombatEvent.Dodge) != 0) PlayHeroClip(DodgeTrigger, "EntryDodge", CombatV2Rules.Dodge.Total);
            if ((events & WildwoodCombatEvent.HurtHero) != 0)
            {
                if (_cameraRig != null) _cameraRig.Shake(.07f, .16f);
                foreach (var rig in _heroMeleeAnimations) if (HeroHas(rig, HitTrigger)) rig.SetTrigger(HitTrigger);
            }
            if ((events & WildwoodCombatEvent.Reward) != 0 && target >= 0)
            {
                var guard = _resourceLand.EncounterAt(target);
                _wildwoodNotice = guard.Name + " besiegt\n+" + guard.Experience + " EP · +" + guard.Coins + " Münzen · +" + guard.Rations + " Proviant";
                _wildwoodNoticeUntil = Time.unscaledTime + 4f;
            }
            if ((events & WildwoodCombatEvent.Routed) != 0)
            {
                _resourcePreviousXmm = _resourceLand.Xmm; _resourcePreviousZmm = _resourceLand.Zmm; _resourcePreviousYmm = _resourceLand.Ymm;
                _wildwoodNotice = "Am Dorfweg wieder zu dir gekommen"; _wildwoodNoticeUntil = Time.unscaledTime + 4f;
                if (_cameraRig != null) { ShowResourceLandHero(); _cameraRig.SnapToTarget(); }
            }
            RefreshWildwoodViews();
            return (events & (WildwoodCombatEvent.Reward | WildwoodCombatEvent.Routed | WildwoodCombatEvent.Retreated |
                WildwoodCombatEvent.HurtHero | WildwoodCombatEvent.HurtGuard | WildwoodCombatEvent.Spotted)) != 0;
        }

        private bool WildwoodControlAt(ArenaHudLayout layout, Vector2 point) => _resourceLand != null &&
            (layout.QuestTrackerRect.Contains(point) || (_resourceLand.ActiveEncounterIndex >= 0 &&
                (layout.SkillRect(0).Contains(point) || layout.DodgeRect.Contains(point))));

        private void DrawWildwoodCombat(ArenaHudLayout layout)
        {
            int active = _resourceLand.ActiveEncounterIndex;
            if (active < 0)
            {
                if (_wildwoodNotice != null && Time.unscaledTime < _wildwoodNoticeUntil) GUI.Box(layout.QuestTrackerRect, _wildwoodNotice);
                else
                {
                    int nearest = _resourceLand.NearestEncounter();
                    if (nearest >= 0)
                    {
                        var guard = _resourceLand.EncounterAt(nearest);
                        GUI.Box(layout.QuestTrackerRect, "Fährte · " + guard.Name + "\n" + ResourceBearing(guard.HomeX, guard.HomeZ));
                    }
                }
                return;
            }
            var w = _resourceLand.EncounterAt(active);
            string action = _resourceLand.EncounterWindup > 0 ? " · Schlag kommt" : "";
            GUI.Box(layout.QuestTrackerRect, w.Name + " · " + _resourceLand.EncounterHealth(active) + "/" + w.MaxHealth + action +
                "\nLeben " + _resourceLand.ExpeditionHealth + "/" + _game.MaxPlayerHealth + " · Ausdauer " + _resourceLand.ExpeditionStamina);
            if (Application.isMobilePlatform)
            {
                GUI.Box(layout.SkillRect(0), "Schlagen", GUI.skin.button);
                GUI.Box(layout.DodgeRect, "Rolle", GUI.skin.button);
            }
            else
            {
                if (GUI.Button(layout.SkillRect(0), "Schlagen\n[Leertaste]")) QueueWildwoodStrike();
                if (GUI.Button(layout.DodgeRect, "Rolle\n[Shift]")) QueueWildwoodDodge();
            }
        }

        private void ReleaseWildwoodViews()
        {
            SceneManager.sceneUnloaded -= WildwoodSceneUnloaded;
            if (_wildwoodRingMaterial != null) Destroy(_wildwoodRingMaterial);
            if (_wildwoodWickMaterial != null) Destroy(_wildwoodWickMaterial);
            if (_wildwoodBracketMaterial != null) Destroy(_wildwoodBracketMaterial);
            _wildwoodWickMaterial = _wildwoodBracketMaterial = null; _wildwoodMansionLamp = null;
            _wildwoodActorRoot = null; _wildwoodBoards = Array.Empty<BoxCollider>();
            _wildwoodViews = null; _wildwoodWarning = null; _wildwoodRingMaterial = null;
            _wildwoodStrike = _wildwoodDodge = false; _wildwoodNotice = null;
        }
    }
}
