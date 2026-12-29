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
        private bool LiveWildwoodScene => _resourceScene.IsValid() && _resourceScene.isLoaded &&
            SceneManager.GetActiveScene() == _resourceScene && _wildwoodActorRoot != null &&
            (!OpenWorldPilotRuntimeEnabled || _outdoorWildwood?.IsPresent == true);

        private bool WaitForWildwoodScene()
        {
            if (_resourceLand == null || _resourceBusy || LiveWildwoodScene) return false;
            // Another scene may temporarily own the camera. Never tick or save against its unloaded objects.
            if (_resourceScene.IsValid() && _resourceScene.isLoaded &&
                (!OpenWorldPilotRuntimeEnabled || (_outdoorWildwood?.IsPresent == true && _wildwoodActorRoot != null)))
                return true;
            if (!_resourceDepartureScene.IsValid() || !_resourceDepartureScene.isLoaded || SceneManager.GetActiveScene() != _resourceDepartureScene) return true;
            // The village owner survived an external unload. Stream the same real checkpoint through the normal entry again.
            if (!_resourceLand.SuspendForSceneReload(_game)) return true;
            if (OpenWorldPilotRuntimeEnabled)
            {
                ReleaseWildwoodViews();
                ReleaseOutdoorWildwood();
                _resourceScene = default;
            }
            SaveCharacter(); _resourceLand = null; _resourceRequested = !_storageFault;
            if (_sun != null) _sun.enabled = _resourceSunWasEnabled;
            if (_hudCanvas != null) _hudCanvas.enabled = _resourceHudWasEnabled;
            if (_camera != null) _camera.farClipPlane = _resourceFarPlane;
            // The single exterior scene still owns the last visible pose.
            // Only the legacy scene path returns to the parked village.
            if (!OpenWorldPilotRuntimeEnabled && _hero != null)
                _hero.SetPositionAndRotation(_resourceDeparturePosition, _resourceDepartureRotation);
            // The unloaded scene's mansion props and exterior geometry are gone; the re-entry binds them afresh.
            ClearMansionBindings();
            _resourceExteriorRenderers.Clear();
            _resourceExteriorTerrains.Clear();
            _resourceTouch.Reset();
            RefreshWorldSky();
            return true;
        }

        private void WildwoodSceneUnloaded(Scene scene)
        {
            if (scene == _resourceScene) ReleaseWildwoodViews();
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
            // The guards' feet use the mansion's floor boards that EnterResourceLand already bound (VisibleMansionFloor).
            foreach (var sceneRoot in OpenWorldPilotRuntimeEnabled ? _outdoorWildwood.Roots : _resourceScene.GetRootGameObjects())
            {
                if (sceneRoot.name != "Bauwerke") continue;
                var mansion = sceneRoot.transform.Find("HauntedMansion_Seitenpfad");
                if (mansion != null) InstallMansionWatchLamp(mansion.Find("Mansion_Hivemind"));
            }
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
                ground.y = VisibleResourceFloor(ground.x, ground.z, ground.y);
                if (view == null) view = BuildGuard(i, ground);
                view.Root.gameObject.SetActive(true); view.From = view.To; view.To = ground + Vector3.up * .94f;
                var step = view.To - view.From; step.y = 0;
                bool moving = step.sqrMagnitude > .00001f;
                int windup = _resourceLand.EncounterWindupAt(i);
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
            RefreshMansionCurseViews();
        }
        private void InstallMansionWatchLamp(Transform house)
        {
            if (house == null) return;
            // The new house's frame (#280; ground floor at y -8.4): a bracket on the side chamber's north wall, east of its door,
            // puts the lantern above head height, clear of the doorway and of the Hüter's post at local (49.0, 15.5).
            _wildwoodMansionLamp = new GameObject("Mansion · Wandleuchte der Wache");
            Transform hook = _wildwoodMansionLamp.transform;
            hook.SetParent(house, false);
            hook.localPosition = new Vector3(50f, -6.03f, 21.25f);
            hook.localRotation = Quaternion.Euler(0f, 90f, 0f);
            if (!PassiveArtVisuals.TryBind(hook, "OldMillLantern")) PassiveArtVisuals.TryBind(hook, "DungeonLantern");

            var bracket = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bracket.name = "Eisenarm an der Nordwand"; bracket.transform.SetParent(hook, false);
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
            int active = _resourceLand.EncounterAttackerIndex;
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
            int oldAttacker=_resourceLand.EncounterAttackerIndex,oldWindup=_resourceLand.EncounterWindup;
            var events = _resourceLand.StepEncounters(_wildwoodStrike, _wildwoodDodge, steerX, steerZ);
            _wildwoodStrike = _wildwoodDodge = false;
            if (target < 0) target = _resourceLand.ActiveEncounterIndex;
            if ((events & WildwoodCombatEvent.Swing) != 0 && _hero != null && target >= 0)
            {
                var dir = new Vector3(_resourceLand.EncounterX(target) - _resourceLand.Xmm, 0, _resourceLand.EncounterZ(target) - _resourceLand.Zmm);
                if (dir.sqrMagnitude > 0f) _hero.rotation = Quaternion.LookRotation(dir);
                SetHeroActionSpeed("EntryMelee", ResourceLandExpedition.HeroStrike(_game.Progression).Total);
                _heroActions.Enqueue("Melee"); PumpHeroActions();
            }
            if ((events & WildwoodCombatEvent.Dodge) != 0) PlayHeroClip(DodgeTrigger, "EntryDodge", CombatV2Rules.Dodge.Total);
            if ((events & WildwoodCombatEvent.HurtHero) != 0)
            {
                if (_cameraRig != null) _cameraRig.Shake(.07f, .16f);
                foreach (var rig in _heroMeleeAnimations) if (HeroHas(rig, HitTrigger)) rig.SetTrigger(HitTrigger);
            }
            if(_resourceLand.PilotLastHitEncounter>=0)target=_resourceLand.PilotLastHitEncounter;
            if ((events & WildwoodCombatEvent.HurtGuard) != 0 && target >= 0 &&
                _wildwoodViews != null && target < _wildwoodViews.Length && _wildwoodViews[target] != null)
            {
                var guard = _resourceLand.EncounterAt(target);
                var actor = _wildwoodViews[target].Root;
                bool critical = _resourceLand.EncounterCritical;
                ShowContact(actor, new MonsterState { Kind = guard.Kind }, critical);
                if (actor != null)
                {
                    bool strong = critical && (_atmosphere == null || !_atmosphere.ReducedEffects);
                    Picture.PauseTarget(actor, strong ? .105f : HitStopSeconds);
                }
            }
            int attacker=_resourceLand.EncounterAttackerIndex;
            bool newWindup=attacker>=0&&_resourceLand.EncounterWindup>0&&(oldAttacker!=attacker||oldWindup==0);
            if(OpenWorldPilotRuntimeEnabled&&_atmosphere!=null&&_hero!=null)
            {
                Vector3 At(int index)=>index<0?_hero.position:ResourceLandOffset+new Vector3(_resourceLand.EncounterX(index)*.001f,_resourceLand.EncounterHeight(index)*.001f+.75f,_resourceLand.EncounterZ(index)*.001f);
                int kind=target<0?0:_resourceLand.EncounterAt(target).Kind;
                _atmosphere.WildwoodCombat(events,_game.Progression.Equipment.Weapon?.Definition,_hero.position,At(target),kind,At(attacker),newWindup);
            }
            if ((events & WildwoodCombatEvent.Reward) != 0 && target >= 0)
            {
                var guard = _resourceLand.EncounterAt(target);
                _wildwoodNotice = string.Format(UiText.T("{0} besiegt\n+{1} EP · +{2} Münzen · +{3} Proviant"), UiText.T(guard.Name), guard.Experience, guard.Coins, guard.Rations);
                _wildwoodNoticeUntil = Time.unscaledTime + 4f;
            }
            if ((events & WildwoodCombatEvent.Routed) != 0)
            {
                _resourcePreviousXmm = _resourceLand.Xmm; _resourcePreviousZmm = _resourceLand.Zmm; _resourcePreviousYmm = _resourceLand.Ymm;
                _wildwoodNotice = UiText.T("Am Dorfweg wieder zu dir gekommen"); _wildwoodNoticeUntil = Time.unscaledTime + 4f;
                if (_cameraRig != null) { ShowResourceLandHero(); _cameraRig.SnapToTarget(); }
            }
            RefreshWildwoodViews();
            return (events & (WildwoodCombatEvent.Reward | WildwoodCombatEvent.Routed | WildwoodCombatEvent.Retreated |
                WildwoodCombatEvent.HurtHero | WildwoodCombatEvent.HurtGuard | WildwoodCombatEvent.Spotted)) != 0;
        }

        private bool WildwoodControlAt(ArenaHudLayout layout, Vector2 point) => _resourceLand != null &&
            (layout.QuestTrackerRect.Contains(point) || ((ResourceHudVisible||_resourceLand.ActiveEncounterIndex >= 0) &&
                (layout.SkillRect(0).Contains(point) || layout.DodgeRect.Contains(point))));

        private string ResourceCombatText()
        {
            if(PilotCliffActive)return UiText.English?"Cliff approach":"Klippenaufstieg";
            int active=_resourceLand.ActiveEncounterIndex;
            if(active<0)
            {
                if(_wildwoodNotice!=null&&Time.unscaledTime<_wildwoodNoticeUntil)return _wildwoodNotice;
                int nearest=_resourceLand.NearestEncounter();
                if(nearest<0)return "";
                var guard=_resourceLand.EncounterAt(nearest);
                return UiText.T("Fährte · ")+UiText.T(guard.Name)+"\n"+ResourceBearing(_resourceLand.EncounterX(nearest),_resourceLand.EncounterZ(nearest));
            }
            var w=_resourceLand.EncounterAt(active);
            string action=_resourceLand.EncounterWindup>0?UiText.T(" · Schlag kommt"):"";
            return UiText.T(w.Name)+" · "+_resourceLand.EncounterHealth(active)+"/"+w.MaxHealth+action;
        }

        private void DrawWildwoodCombat(ArenaHudLayout layout)
        {
            int active=_resourceLand.ActiveEncounterIndex;
            string detail=ResourceCombatText();
            if(active>=0)detail+=UiText.T("\nLeben ")+_resourceLand.ExpeditionHealth+"/"+_game.MaxPlayerHealth+
                UiText.T(" · Ausdauer ")+_resourceLand.ExpeditionStamina;
            if(!string.IsNullOrEmpty(detail))GUI.Box(layout.QuestTrackerRect,detail);
            if(active<0)return;
            if (Application.isMobilePlatform)
            {
                GUI.Box(layout.SkillRect(0), UiText.T("Schlagen"), GUI.skin.button);
                GUI.Box(layout.DodgeRect, UiText.T("Rolle"), GUI.skin.button);
            }
            else
            {
                if (GUI.Button(layout.SkillRect(0), UiText.T("Schlagen\n[Leertaste]"))) QueueWildwoodStrike();
                if (GUI.Button(layout.DodgeRect, UiText.T("Rolle\n[Shift]"))) QueueWildwoodDodge();
            }
        }

        private void ReleaseWildwoodViews()
        {
            ReleaseResourceHud();
            SceneManager.sceneUnloaded -= WildwoodSceneUnloaded;
            if (_wildwoodRingMaterial != null) Destroy(_wildwoodRingMaterial);
            if (_wildwoodWickMaterial != null) Destroy(_wildwoodWickMaterial);
            if (_wildwoodBracketMaterial != null) Destroy(_wildwoodBracketMaterial);
            if (OpenWorldPilotRuntimeEnabled && _wildwoodMansionLamp != null) Destroy(_wildwoodMansionLamp);
            _wildwoodWickMaterial = _wildwoodBracketMaterial = null; _wildwoodMansionLamp = null;
            if (OpenWorldPilotRuntimeEnabled && _wildwoodActorRoot != null)
                Destroy(_wildwoodActorRoot.gameObject);
            _wildwoodActorRoot = null;
            ClearMansionCurseViews();
            ClearGatherViews();
            _wildwoodViews = null; _wildwoodWarning = null; _wildwoodRingMaterial = null;
            _wildwoodStrike = _wildwoodDodge = false; _wildwoodNotice = null;
        }
    }
}
