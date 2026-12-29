using System.Collections.Generic;
using AreArpg.Core;
using UnityEngine;
using Input = AreArpg.UnityClient.PlayerDevice;

namespace AreArpg.UnityClient
{
    public sealed partial class ArenaRuntime
    {
        private Transform _roadBear, _roadHunter, _roadTraveler, _roadWarning, _roadArrow, _hunterPurse;
        private Animator _roadBearAnimator, _roadHunterAnimator;
        private AnimatorOverrideController _roadHunterBowController;
        /// <summary>The arrow cooldown the rules showed last frame: it jumps up with every arrow the hunter looses.</summary>
        private int _roadHunterArrowCooldown;
        private int _pendingHunterAction = -1;
        private int _roadVisualAct = -1;
        private string _roadAnimation = "";
        private bool _roadCallShown;

        private static Rect HunterActionRect(ArenaHudLayout layout) { return layout.ContextActionRect; }

        private bool CanShowHunterAction()
        {
            var h = _game.Progression.Road;
            long dx = _game.PlayerXmm - HunterEncounter.HunterX;
            long dz = _game.PlayerZmm - HunterEncounter.HunterZ;
            return !_game.Progression.Companion.HasJoined && _game.Progression.EntryAct == 3 && !_game.GameOver &&
                dx * dx + dz * dz <= FixedMath.Square(2400) &&
                (h.HunterHealth == 0 || h.Rescued) && (h.Purse > 0 || h.Rescued && _game.Progression.Social.Forge!=null);
        }

        private bool PollRoadInput(ArenaHudLayout layout)
        {
            if (!CanShowHunterAction() || _hungerJournalOpen) return false;
            bool pressed = Input.GetKeyDown(KeyCode.H);
            for (int i = 0; i < Input.touchCount; i++)
            {
                var t = Input.GetTouch(i);
                if (t.phase == TouchPhase.Began && layout.IsWithinSafeArea(t.position) && HunterActionRect(layout).Contains(layout.ToGuiTouch(t.position))) pressed = true;
            }
            if (!pressed) return false;
            if(_game.Progression.Road.FavorClaimed) {OpenMenu(MenuCompanion);return true;}
            _pendingHunterAction = _game.Progression.Road.HunterHealth == 0 ? 1 : 0;
            _game.SetMoveInput(0, 0); ReleasePresentationTouches(); return true;
        }

        private GUIStyle _roadWarningStyle;

        private void DrawRoadHud(ArenaHudLayout layout)
        {
            if (_hungerJournalOpen || _game.Progression.EntryAct != 3) return;
            var h = _game.Progression.Road;
            if (h.Started && !h.Bear.IsDead && h.HunterHealth > 0)
            {
                // Three lines at the minimum logical width. Leave the skin for other panels intact.
                if (_roadWarningStyle == null)
                    _roadWarningStyle = new GUIStyle(GUI.skin.box)
                    {
                        fontSize = 14,
                        padding = new RectOffset(10, 10, 4, 4),
                        wordWrap = true
                    };
                GUI.Box(new Rect(layout.SubtitleBandRect.x, layout.SubtitleBandRect.y, layout.SubtitleBandRect.width, 62f),
                    UiText.T("JAEGER IN GEFAHR  ") + h.HunterHealth + UiText.T("/700  |  BAER  ") + h.Bear.Health + "/" + h.Bear.MaxHealth +
                    UiText.T("\nAngreifen lenkt ihn ab. Dem roten Prankenhieb ausweichen!"), _roadWarningStyle);
            }
            if (!CanShowHunterAction()) return;
            string label = h.HunterHealth == 0 ? UiText.T("H: LEICHNAM BERAUBEN (12 Muenzen)") : h.FavorClaimed?UiText.T("H: JÄGER ALS BEGLEITER"):UiText.T("H: MIT DEM JAEGER SPRECHEN");
            if (Application.isMobilePlatform) GUI.Box(HunterActionRect(layout), label.Substring(3));
            else if (GUI.Button(HunterActionRect(layout), label))
            {if(h.FavorClaimed)OpenMenu(MenuCompanion);else _pendingHunterAction = h.HunterHealth == 0 ? 1 : 0;}
        }

        /// <summary>
        /// The host is created at the height it keeps while following the Core position (y = 1), and only then
        /// bound, so the grounded witness art stays on the ground instead of rising with the host.
        /// </summary>
        private static Transform CreateRoadWitness(Vector3 at)
        {
            var host = Shape(PrimitiveType.Capsule, "ARE_Road_Witness", at, new Vector3(.8f, 1, .8f), new Color(.5f, .4f, .25f));
            PassiveArtVisuals.TryBindGrounded(host, "EntryNpc0", 0);
            return host;
        }

        private void ReleaseOwnedChapterSceneryOnShutdown()
        {
            // ChapterShape creates root objects in the scene. The dying runtime owns the
            // precise entries in this list; do not enumerate another runtime's scene.
            foreach (Transform part in _chapterScenery)
                if (part != null)
                {
                    part.gameObject.SetActive(false);
                    Destroy(part.gameObject);
                }
            _chapterScenery.Clear();
        }
        private void OnDestroy() { ReleaseOwnedChapterSceneryOnShutdown(); CloseExteriorTrace(7); Application.lowMemory -= OnLowMemory; DisposeResourceLand(); if (_worldRing != null) Destroy(_worldRing); UnhookBuildLive(); DisposeWorldSky(); ClearRoadVisuals(); ClearCompanionVisuals(); ClearRattlerVisuals(); ClearPortraitVisuals(); ClearBossWarning(); }

        private void ClearRoadVisuals()
        {
            foreach (var t in new[] { _roadBear, _roadHunter, _roadTraveler, _roadWarning, _roadArrow, _hunterPurse })
                if (t != null) Destroy(t.gameObject);
            _roadBear = _roadHunter = _roadTraveler = _roadWarning = _roadArrow = _hunterPurse = null;
            _roadBearAnimator = _roadHunterAnimator = null; _roadAnimation = "";
            if (_roadHunterBowController != null) Destroy(_roadHunterBowController);
            _roadHunterBowController = null;
        }

        /// <summary>
        /// The fighting stance of a bowman: the melee controller with its strike replaced by the bow shot. The hunter uses it
        /// on the road while the bear is at him and later as a companion. Each figure owns its own instance, because each
        /// destroys it when its visuals are cleared; a shared one left the road hunter without any controller.
        /// </summary>
        private static AnimatorOverrideController NewBowFightController()
        {
            var melee = Resources.Load<RuntimeAnimatorController>("ARE/Visuals/EntryMelee");
            if (melee == null) return null;
            var bowFight = new AnimatorOverrideController(melee);
            var clips = new List<KeyValuePair<AnimationClip, AnimationClip>>(); bowFight.GetOverrides(clips);
            var shot = Resources.Load<AnimationClip>("ARE/Visuals/WeaponBowShot");
            if (shot != null)
            {
                for (int i = 0; i < clips.Count; i++)
                    if (clips[i].Key.name.Contains("Strike")) clips[i] = new KeyValuePair<AnimationClip, AnimationClip>(clips[i].Key, shot);
                bowFight.ApplyOverrides(clips);
            }
            return bowFight;
        }

        /// <summary>
        /// The hunted hunter is a bowman in a fight, not a bystander (issue #304): he gets the bow fight controller and the bow
        /// the rules give him. Without the private figure (a capsule) or its humanoid rig nothing is bound.
        /// </summary>
        private void ArmRoadHunter()
        {
            _roadHunterAnimator = _roadHunter.GetComponentInChildren<Animator>();
            if (_roadHunterAnimator == null || !_roadHunterAnimator.isHuman) { _roadHunterAnimator = null; return; }
            _roadHunterAnimator.applyRootMotion = false;
            _roadHunterAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            if (_roadHunterBowController == null) _roadHunterBowController = NewBowFightController();
            if (_roadHunterBowController != null) _roadHunterAnimator.runtimeAnimatorController = _roadHunterBowController;
            BindRoadBow(_roadHunterAnimator);
        }

        private void BindRoadBow(Animator rig)
        {
            WeaponDefinition bow = _game.CompanionWeaponDefinition;
            Transform hand = rig.GetBoneTransform(HumanBodyBones.LeftHand);
            if (bow.Family == WeaponFamily.Bow && hand != null)
                HumanoidBowGrip.Bind(rig, EquipmentVisual(bow.VisualKey, hand, "RoadHunterBow"));
        }

        private static Transform CreateRoadHunter() =>
            Shape(PrimitiveType.Capsule, "ARE_Road_Hunter",
                new Vector3(HunterEncounter.HunterX * .001f, 1, HunterEncounter.HunterZ * .001f),
                new Vector3(.8f, 1, .8f), new Color(.27f, .45f, .25f));

        private Transform _approachHunter, _approachWitness;
        private Animator _approachHunterRig;

        // The village can see down the road. These models belong to its passive scenery
        // and have no speech targets, encounter controller or claim on the active actors.
        private void PlaceRoadPeople(Vector3 centre)
        {
            var root = Approach("People on the ash road", Vector3.zero);
            var worker = CreateRegionalWorker(true, approach: true);
            if (worker != null) worker.SetParent(root, true);
            var h = _game.Progression.Road;
            if (!_game.Progression.Companion.HasJoined)
            {
                _approachHunter = CreateRoadHunter();
                BindHunterModel(_approachHunter);
                _approachHunterRig = _approachHunter.GetComponentInChildren<Animator>();
                if (_approachHunterRig != null && _approachHunterRig.isHuman)
                {
                    _approachHunterRig.applyRootMotion = false;
                    _approachHunterRig.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
                    BindRoadBow(_approachHunterRig);
                }
                _approachHunter.SetParent(root, true);
            }
            if (h.TravelerRegion == 3)
            {
                _approachWitness = CreateRoadWitness(new Vector3(h.TravelerX * .001f, 1f, h.TravelerZ * .001f));
                _approachWitness.SetParent(root, true);
            }
            foreach (var collider in root.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            root.position = centre;
            RefreshRoadPeople(h);
        }

        // After the encounter starts, the witness can run back to the village.
        // Follow the saved road state even while the player stands on this side.
        private void RefreshRoadPeople(HunterEncounter h)
        {
            if (_approachWitness != null)
            {
                bool onRoad = h.TravelerRegion == 3;
                if (_approachWitness.gameObject.activeSelf != onRoad) _approachWitness.gameObject.SetActive(onRoad);
                if (onRoad && h.Started)
                    _approachWitness.localPosition = new Vector3(h.TravelerX * .001f, 1f, h.TravelerZ * .001f);
            }
            if (_approachHunter == null) return;
            bool present = !_game.Progression.Companion.HasJoined;
            if (_approachHunter.gameObject.activeSelf != present) _approachHunter.gameObject.SetActive(present);
            if (!present || !h.Started) return;
            bool alive = h.HunterHealth > 0;
            if (_approachHunterRig != null && _approachHunterRig.enabled != alive) _approachHunterRig.enabled = alive;
            _approachHunter.localPosition = new Vector3(HunterEncounter.HunterX * .001f,
                alive ? 1f : .3f, HunterEncounter.HunterZ * .001f);
            var threat = new Vector3((h.Bear.Xmm - HunterEncounter.HunterX) * .001f, 0,
                (h.Bear.Zmm - HunterEncounter.HunterZ) * .001f);
            _approachHunter.localRotation = !alive ? Quaternion.Euler(90, 0, 0) :
                !h.Bear.IsDead && threat.sqrMagnitude > .01f ? Quaternion.LookRotation(threat) : Quaternion.identity;
        }

        private void UpdateRoadPresentation()
        {
            int act = _game.Progression.EntryAct;
            if (_roadVisualAct != act) { ClearRoadVisuals(); _roadVisualAct = act; }
            var h = _game.Progression.Road;
            if (act == 3)
            {
                if (_roadBear == null)
                {
                    _roadBear = Shape(PrimitiveType.Cube, "ARE_Road_Bear", Vector3.zero, Vector3.one, new Color(.32f, .19f, .09f));
                    PassiveArtVisuals.TryBindGrounded(_roadBear, "RoadBear", 0);
                    _roadBearAnimator = _roadBear.GetComponentInChildren<Animator>();
                    // This single encounter must project the current pose before its first camera render.
                    if (_roadBearAnimator != null) _roadBearAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    _roadHunter = CreateRoadHunter();
                    BindHuntsman(_roadHunter);
                    ArmRoadHunter();
                    _roadHunterArrowCooldown = h.ArrowCooldown;
                    _roadWarning = Shape(PrimitiveType.Cylinder, "ARE_Bear_Swipe_Warning", Vector3.zero, new Vector3(4.8f, .012f, 4.8f), new Color(.9f, .12f, .06f));
                    _roadArrow = Shape(PrimitiveType.Cube, "ARE_Hunter_Arrow", Vector3.zero, new Vector3(.04f, .04f, 1), new Color(.8f, .68f, .4f));
                }
                var bear = h.Bear;
                _roadBear.gameObject.SetActive(h.Started);
                _roadBear.position = new Vector3(bear.Xmm / 1000f, 0, bear.Zmm / 1000f);
                Vector3 target = h.AggroTicks > 0 ? new Vector3(_game.PlayerXmm / 1000f, 0, _game.PlayerZmm / 1000f) : new Vector3(2, 0, 9);
                Vector3 facing = target - _roadBear.position;
                if (!bear.IsDead && facing.sqrMagnitude > .01f) _roadBear.rotation = Quaternion.LookRotation(facing);
                if (!bear.IsDead) ApplyHitReaction(bear.Id, _roadBear);
                string animation = bear.IsDead ? "Death" : bear.BossWindupTicks > 0 ? "Attack" :
                    bear.Xmm != bear.PreviousXmm || bear.Zmm != bear.PreviousZmm ? "Run" : "Idle";
                if (_roadBearAnimator != null && _roadBearAnimator.isActiveAndEnabled && animation != _roadAnimation)
                { _roadBearAnimator.CrossFade(animation, .1f); _roadAnimation = animation; }
                bool hasPurse = h.Started && h.Purse > 0 && (h.HunterHealth == 0 || h.Rescued) &&
                    !_game.Progression.Companion.HasJoined;
                if (hasPurse && _hunterPurse == null)
                {
                    float x = HunterEncounter.HunterX * .001f + .47f, z = HunterEncounter.HunterZ * .001f + .23f;
                    _hunterPurse = new GameObject("ARE_HunterPurse").transform;
                    AddRegionalPiece(_hunterPurse, "SupplySack", x, z, 18, .72f);
                    AddRegionalPiece(_hunterPurse, "CoinStack", x + .27f, z - .12f, 47, .94f);
                }
                if (_hunterPurse != null && _hunterPurse.gameObject.activeSelf != hasPurse)
                    _hunterPurse.gameObject.SetActive(hasPurse);
                _roadHunter.position = new Vector3(2, h.HunterHealth > 0 ? 1 : .3f, 9);
                _roadHunter.gameObject.SetActive(!_game.Progression.Companion.HasJoined);
                // Alive he turns to what threatens him: the bear while it lives, the road he watches otherwise.
                Vector3 threat = _roadBear.position - _roadHunter.position; threat.y = 0f;
                _roadHunter.rotation = h.HunterHealth <= 0 ? Quaternion.Euler(90, 0, 0) :
                    h.Started && !bear.IsDead && threat.sqrMagnitude > .01f ? Quaternion.LookRotation(threat) : Quaternion.identity;
                if (_roadHunterAnimator != null)
                {
                    _roadHunterAnimator.enabled = h.HunterHealth > 0;
                    // Every arrow of the rules is a shot the player sees. The cooldown jumps up when one is loosed, so no
                    // shot is missed when a frame spans several ticks (the flash lasts three).
                    if (h.HunterHealth > 0 && h.ArrowCooldown > _roadHunterArrowCooldown)
                    { _roadHunterAnimator.SetFloat("MoveMagnitude", 0f); _roadHunterAnimator.SetTrigger("Melee"); }
                }
                _roadHunterArrowCooldown = h.ArrowCooldown;
                _roadWarning.gameObject.SetActive(bear.BossWindupTicks > 0);
                _roadWarning.position = new Vector3(h.StrikeX / 1000f, .04f, h.StrikeZ / 1000f);
                _roadArrow.gameObject.SetActive(h.ArrowFlash > 0);
                if (h.ArrowFlash > 0)
                {
                    Vector3 from = new Vector3(2, 1.4f, 9), to = _roadBear.position + Vector3.up;
                    _roadArrow.position = Vector3.Lerp(from, to, 1 - h.ArrowFlash / 4f);
                    if ((to - from).sqrMagnitude > .01f) _roadArrow.rotation = Quaternion.LookRotation(to - from);
                }
                if (h.Started && !_roadCallShown) { _roadCallShown = true; SetMessage(() => UiText.T("Jaeger: Hilfe! Halt ihn von mir fern, dann kann ich schiessen!")); }
            }
            if (act == 2 && (_approachHunter != null || _approachWitness != null)) RefreshRoadPeople(h);
            bool showTraveler = act == h.TravelerRegion && (act == 3 || h.Started);
            if (showTraveler && _roadTraveler == null)
            {
                _roadTraveler = CreateRoadWitness(new Vector3(h.TravelerX / 1000f, 1f, h.TravelerZ / 1000f));
            }
            if (_roadTraveler != null)
            { _roadTraveler.gameObject.SetActive(showTraveler); _roadTraveler.position = new Vector3(h.TravelerX / 1000f, 1, h.TravelerZ / 1000f); }
        }
    }
}
