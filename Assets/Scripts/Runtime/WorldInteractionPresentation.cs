using System;
using System.Collections.Generic;
using AreArpg.Core;
using UnityEngine;
using Input = AreArpg.UnityClient.PlayerDevice;

namespace AreArpg.UnityClient
{
    public sealed partial class ArenaRuntime
    {
        private enum WorldTargetKind { Story, Choice, Npc, Vase, CourtTrace, Relic, Loot, Supplies, KilnGate, Hunter, Orsel, Board, Site, HouseDoor, MillShortcut, Serach, ChildChapel, SerachSite, Memorial, WaystoneTraveller, FjordHuntress, History, RavenLead }
        private sealed class WorldTarget
        {
            public WorldTargetKind Kind;
            public SerachLead? Lead;
            public string[] Pages;
            public int Page;
            public int Id;
            public string Verb;
            public Vector3 Anchor;
            public Vector2 Point;
            public Rect Hit;
            // HUD context action, not a projected world marker.
            public bool ContextOnly;
            public List<HungerAction> Actions;
            public LootState Loot;
            public SupplyDrop Supply;
            public SerachLine SerachLine;
            public SerachQuestLine SerachQuestLine;
            public SerachLoreLine SerachLoreLine;
            public int MemorialPage;
            public bool SerachMemorial;
            public SerachTradePage TradePage;
        }

        private readonly List<WorldTarget> _worldTargets = new List<WorldTarget>();
        private readonly GUIContent _pickupCaption = new GUIContent();
        private readonly HashSet<(WorldTargetKind, int)> _seenInteractions = new HashSet<(WorldTargetKind, int)>();
        private WorldTarget _worldConversation;
        private Action _pendingWorldInteraction;
        private Texture2D _worldRing;
        private Vector3 _interactionGlance;
        private float _interactionGlanceSeconds;
        private const float AshRoadBandageHeight = 1.1f;

        private static string WorldNpcName(int id) =>
            id == 0 ? "Ilyan" : id == SocialLedger.MaraNpcId ? "Mara" : id == 2 ? "Dorn" : UiText.T("Jäger");

        private void ResetWorldInteractions()
        {
            _worldConversation = null;
            _pendingWorldInteraction = null;
            _worldTargets.Clear();
            _seenInteractions.Clear();
            _interactionGlanceSeconds = 0;
        }

        private void AddWorldTarget(WorldTargetKind kind, int id, long x, long z, string verb, float height = .65f,
            LootState loot = null, SupplyDrop supply = null)
        {
            float wx = x * .001f, wz = z * .001f;
            _worldTargets.Add(new WorldTarget
            {
                Kind = kind, Id = id, Verb = verb, Loot = loot, Supply = supply,
                Anchor = new Vector3(wx, GroundHeight(wx, wz) + height, wz)
            });
        }

        private static bool IsWorldChoice(HungerAction action) =>
            action == HungerAction.OpenDungeonSeal || action == HungerAction.BreakDungeonSeal ||
            action == HungerAction.SpareCubs || action == HungerAction.SkinCubs ||
            action == HungerAction.SecureFreight || action == HungerAction.ReleaseFreight;

        private static string WorldStoryVerb(HungerAction action)
        {
            switch (action)
            {
                case HungerAction.InspectTrail: return UiText.T("Verband\nuntersuchen");
                case HungerAction.OpenWestChest: case HungerAction.OpenEastChest: case HungerAction.OpenVaultChest:
                case HungerAction.ForestChest0: case HungerAction.ForestChest1:
                case HungerAction.ForestChest2: case HungerAction.ForestChest3:
                case HungerAction.OpenInnerDoor: return UiText.T("Öffnen");
                case HungerAction.BeginDungeonRun: return UiText.T("Absteigen");
                case HungerAction.TakeFreightOriginal: return UiText.T("Mitnehmen");
                case HungerAction.InspectFreightNotice: case HungerAction.ReadFreightManifest: case HungerAction.InspectEmberPedestal: return UiText.T("Lesen");
                default: return UiText.T("Untersuchen");
            }
        }

        // Camera focus and gameplay targets use local coordinates. Live actors
        // and the lens may already belong to the projected outdoor frame.
        private Vector3 SpeakerAnchor(Transform actor, float height)
        {
            Vector3 foot = actor.position;
            if (_cameraRig != null) foot = _cameraRig.NativePoint(foot);
            return foot + Vector3.up * height;
        }

        private void RefreshWorldTargets(ArenaHudLayout layout)
        {
            _worldTargets.Clear();
            if (!ImguiLayerVisible || _camera == null) return;
            AddWaystoneTravellerTargets();
            if (CanSpeakToFjordHuntress())
                AddWorldTarget(WorldTargetKind.FjordHuntress, 0, FjordHuntressXmm, FjordHuntressZmm, UiText.T("Sprechen"), 1.35f);
            foreach (var npc in _game.Npcs)
                if (_game.CanTalkToWorldNpc(npc.Id) && _npcVisuals.TryGetValue(npc.Id, out var actor) && actor != null)
                {
                    AddWorldTarget(WorldTargetKind.Npc, npc.Id, npc.Xmm, npc.Zmm, UiText.T("Sprechen"));
                    _worldTargets[_worldTargets.Count - 1].Anchor = SpeakerAnchor(actor, 1.35f);
                }
            for (int i = 0; i <= (int)HungerAction.BreakKilnVase + 1; i++)
            {
                // The chest of the burial vault and of the cave side chamber comes after the story range.
                var action = i <= (int)HungerAction.BreakKilnVase ? (HungerAction)i : HungerAction.OpenVaultChest;
                if (!_game.TryGetWorldStorySite(action, out long x, out long z, out int speaker)) continue;
                if (speaker >= 0)
                {
                    var npcTarget = _worldTargets.Find(t => t.Kind == WorldTargetKind.Npc && t.Id == speaker);
                    if (npcTarget == null) continue;
                    if (npcTarget.Actions == null) npcTarget.Actions = new List<HungerAction>();
                    npcTarget.Actions.Add(action);
                }
                else if (IsWorldChoice(action))
                {
                    int group = action <= HungerAction.BreakDungeonSeal ? 0 : action <= HungerAction.SkinCubs ? 1 : 2;
                    var target = _worldTargets.Find(t => t.Kind == WorldTargetKind.Choice && t.Id == group);
                    if (target == null)
                    {
                        AddWorldTarget(WorldTargetKind.Choice, group, x, z, UiText.T("Entscheiden"));
                        target = _worldTargets[_worldTargets.Count - 1];
                        target.Actions = new List<HungerAction>();
                    }
                    target.Actions.Add(action);
                }
                else AddWorldTarget(WorldTargetKind.Story, i, x, z, WorldStoryVerb(action),
                    action == HungerAction.InspectTrail ? AshRoadBandageHeight : .65f);
            }
            if (_game.InCourt)
                foreach (var trace in CourtLore.Traces)
                    if (_game.CanReadWorldTrace(trace))
                        AddWorldTarget(WorldTargetKind.CourtTrace, trace.Id, trace.Xmm, trace.Zmm, UiText.T("Untersuchen"));
            if (_game.CanSpeakToSerach && _serachFigure != null)
            {
                AddWorldTarget(WorldTargetKind.Serach, 0, CourtLore.SerachXmm, CourtLore.SerachZmm, UiText.T("Sprechen"));
                _worldTargets[_worldTargets.Count - 1].Anchor = SpeakerAnchor(_serachFigure, 1.55f);
            }
            if (_game.CanOpenChildChapel && _childChapelDoor != null)
                AddWorldTarget(WorldTargetKind.ChildChapel, 0, ChildChapel.DoorXmm, ChildChapel.DoorZmm, UiText.T("Siegel lösen"), 1.2f);
            if (_game.InCourt) { AddSerachSiteTargets(); AddMemorialTarget(); }
            if (_game.InKilnYard)
            {
                if (_game.NearKilnGate)
                    AddWorldTarget(WorldTargetKind.KilnGate, 0, KilnYard.GateXmm, KilnYard.GateZmm,
                        KilnYard.OnLatchSide(_game.PlayerXmm, _game.PlayerZmm) ? UiText.T("Öffnen") : UiText.T("Untersuchen"), 1.35f);
                foreach (var vase in KilnYard.Vases)
                    if (_game.CanBreakWorldVase(vase.Id))
                        AddWorldTarget(WorldTargetKind.Vase, vase.Id, vase.Xmm, vase.Zmm, UiText.T("Zerschlagen"));
            }
            if (_game.OrselInReach && _orselFigure != null && _game.TryGetOrselTeachingSpot(out long ox, out long oz))
            {
                AddWorldTarget(WorldTargetKind.Orsel, 0, ox, oz, UiText.T("Sprechen"));
                _worldTargets[_worldTargets.Count - 1].Anchor = SpeakerAnchor(_orselFigure, 1.35f);
            }
            if (_game.VillageBoardInReach && _game.InsidePlace == VillagePlace.None)
                AddWorldTarget(WorldTargetKind.Board, 0, VillageEconomyLayout.PlaceXmm(VillageSpot.Board),
                    VillageEconomyLayout.PlaceZmm(VillageSpot.Board), UiText.T("Lesen"), 1.3f);
            var site = _game.SiteInReach;
            if (site != VillagePlace.None)
                AddWorldTarget(WorldTargetKind.Site, (int)site, VillageBuildRules.AskerXmm(site), VillageBuildRules.AskerZmm(site), UiText.T("Sprechen"), 1.3f);
            var door = _game.DoorInReach;
            if (door != VillagePlace.None && !_game.DoorsBarred)
                AddWorldTarget(WorldTargetKind.HouseDoor, (int)door, VillagePlaceLayout.DoorXmm(door), VillagePlaceLayout.DoorZmm(door), UiText.T("Betreten"), 1.3f);
            if (_game.AtRoomDoor)
                AddWorldTarget(WorldTargetKind.HouseDoor, 0, VillagePlaceLayout.RoomDoorXmm(_game.InsidePlace),
                    VillagePlaceLayout.RoomDoorZmm(_game.InsidePlace), UiText.T("Verlassen"), 1.3f);
            if (_game.CanTakeMillShortcut)
                AddWorldTarget(WorldTargetKind.MillShortcut, 0, ArenaSimulation.MillShortcutXmm,
                    ArenaSimulation.MillShortcutZmm, UiText.T("Abkürzung\nins Dorf"), 1.3f);

            var road = _game.Progression.Road;
            if (_game.Progression.EntryAct == 3 && !_game.Progression.Companion.HasJoined)
            {
                long dx = _game.PlayerXmm - HunterEncounter.HunterX, dz = _game.PlayerZmm - HunterEncounter.HunterZ;
                if (dx * dx + dz * dz <= 2400L * 2400 && (road.Rescued && !road.FavorClaimed || road.HunterHealth == 0 && road.Purse > 0))
                    AddWorldTarget(WorldTargetKind.Hunter, 3, HunterEncounter.HunterX, HunterEncounter.HunterZ,
                        road.HunterHealth > 0 ? UiText.T("Sprechen") : UiText.T("Untersuchen"), road.HunterHealth > 0 ? 1.35f : .45f);
            }
            foreach (var relic in RegionalRelics.All)
                if (_game.TryGetWorldRelic(relic, out long rx, out long rz))
                    AddWorldTarget(WorldTargetKind.Relic, (int)relic, rx, rz, UiText.T("Mitnehmen"));
            foreach (var loot in _game.GroundLoot)
                if (_game.CanTakeWorldLoot(loot))
                    AddWorldTarget(WorldTargetKind.Loot, loot.Id, loot.Xmm, loot.Zmm, UiText.T("Sammeln"), .45f, loot: loot);
            foreach (var bag in _game.Progression.Supplies.Ground)
                if (_game.CanTakeWorldSupply(bag))
                    AddWorldTarget(WorldTargetKind.Supplies, bag.Id, bag.Xmm, bag.Zmm, UiText.T("Sammeln"), .45f, supply: bag);

            AddHistoryTargets();
            AddRavenTargets();
            // Clustered targets keep independent touch areas. The ring stays at the physical anchor.
            for (int i = 0; i < _worldTargets.Count; i++)
            {
                var target = _worldTargets[i];
                Vector3 display = _cameraRig != null ? _cameraRig.DisplayPoint(target.Anchor) : target.Anchor;
                Vector3 screen = _camera.WorldToScreenPoint(display);
                // On narrow displays the name anchor can be clipped while the speaker is still visible.
                // Keep the touch ring on the actor, never project a hidden or behind-camera speaker.
                if (IsSpeakerLabel(target.Kind) &&
                    (screen.z <= 0 || !layout.IsWithinSafeArea(screen)))
                    screen = _camera.WorldToScreenPoint(display - Vector3.up * .8f);
                if (screen.z <= 0 || !layout.IsWithinSafeArea(screen))
                {
                    if (!PortalTraceContext(target, screen, layout)) continue;
                    target.ContextOnly = true;
                    // Search a free HUD label slot; no fake world-space ring or leader.
                    target.Hit = PlaceWorldLabel(layout, new Vector2(layout.Width * .5f, layout.Height * .65f), i);
                    continue;
                }
                target.Point = layout.ToGuiTouch(screen);
                target.Hit = PlaceWorldLabel(layout, target.Point, i);
            }
        }

        private bool PortalTraceContext(WorldTarget target, Vector3 screen, ArenaHudLayout layout)
        {
            // Only the readable crypt-portal clue at the player's feet can use this.
            // Behind the lens, sideways, or above the picture is not the first-court case.
            Rect safe = layout.SafeArea;
            if (target.Kind != WorldTargetKind.CourtTrace || target.Id != 0 ||
                screen.z <= 0f || screen.x < safe.xMin || screen.x >= safe.xMax || screen.y >= safe.yMin)
                return false;
            var trace = CourtLore.Traces[0];
            if (!_game.CanReadWorldTrace(trace)) return false;
            // Do not turn nearby, inaccessible terrain into HUD interaction. This is
            // the court's actual 250 mm collision grid, independent of decorative meshes.
            long x = _game.PlayerXmm, z = _game.PlayerZmm, dx = trace.Xmm - x, dz = trace.Zmm - z;
            long count = 1 + Math.Max(Math.Abs(dx), Math.Abs(dz)) / (CourtLayout.CellMm / 2);
            for (long step = 0; step <= count; step++)
                if (!CourtLayout.CanStand(x + dx * step / count, z + dz * step / count)) return false;
            return true;
        }

        private static bool IsSpeakerLabel(WorldTargetKind kind) =>
            kind == WorldTargetKind.Serach || kind == WorldTargetKind.Npc || kind == WorldTargetKind.WaystoneTraveller ||
            kind == WorldTargetKind.FjordHuntress || kind == WorldTargetKind.RavenLead;

        private Rect PlaceWorldLabel(ArenaHudLayout layout, Vector2 point, int index)
        {
            bool nearNpc = _game.NearestNpc() != null;
            bool camp = _game.CampPanelVisible;
            bool mastery = _game.Progression.UnspentMasteryPoints > 0;
            bool takeRation = _game.Progression.EntryAct == 2 && camp;
            bool donate = _game.CanDonateCampRation;
            bool Blocks(Vector2 p) => layout.BlocksCameraGesture(p, false, nearNpc, camp, mastery, takeRation, donate);
            var target = _worldTargets[index];
            bool speaker = IsSpeakerLabel(target.Kind);
            bool pickup = target.Kind == WorldTargetKind.Relic ||
                (target.Kind == WorldTargetKind.Story && target.Id == (int)HungerAction.TakeFreightOriginal);
            bool portal = target.Kind == WorldTargetKind.CourtTrace && target.Id == 0;
            float width = 110f, height = 48f;
            if (pickup || portal)
            {
                // On the first Update the IMGUI skin may still be awaiting OnGUI.
                if (_ashenSkin == null) width = 132f;
                else
                {
                    _pickupCaption.text = target.Verb;
                    GUIStyle box = _ashenSkin.box;
                    width = Mathf.Clamp(Mathf.Ceil(box.CalcSize(_pickupCaption).x) + 2f, width, layout.Width - 8f);
                    height = Mathf.Max(height, Mathf.Ceil(box.CalcHeight(_pickupCaption, width)));
                }
            }
            var rows = speaker ? SpeakerLabelRows : WorldLabelRows;
            var columns = speaker ? SpeakerLabelColumns : WorldLabelColumns;
            foreach (int dy in rows)
                foreach (int dx in columns)
                {
                    float x = Mathf.Clamp(point.x - width * .5f + dx * ((width + 4f) / 114f), 4f, layout.Width - width - 4f);
                    float y = Mathf.Clamp(point.y + dy, 4f, layout.Height - height - 4f);
                    var label = new Rect(x, y, width, height);
                    if (_courtTrackerExtension.height > 0f && label.Overlaps(_courtTrackerExtension)) continue;
                    if ((speaker || pickup || portal) && layout.OverlapsCombatControl(label)) continue;
                    if ((pickup || portal) && (label.Overlaps(layout.QuestTrackerRect) || label.Overlaps(layout.MoveRect) ||
                        label.Overlaps(layout.PickupRect))) continue;
                    if (Blocks(label.center) || Blocks(label.min) || Blocks(label.max) ||
                        Blocks(new Vector2(label.xMin, label.yMax)) || Blocks(new Vector2(label.xMax, label.yMin))) continue;
                    bool occupied = false;
                    for (int i = 0; i < index; i++)
                        if (_worldTargets[i].Hit.Overlaps(label)) { occupied = true; break; }
                    if (!occupied) return label;
                }
            return default;
        }

        private static readonly int[] WorldLabelRows = { -74, 26, -124, 76, -174, 126 };
        // At the edge of a phone screen the HUD can occupy every nearby row.
        private static readonly int[] SpeakerLabelRows = { -74, 26, -124, 76, -174, 126, -224, 176, -274, 226, -324, 276 };
        // A speaker near the left edge may need to clear the entire 326-unit camp panel.
        private static readonly int[] SpeakerLabelColumns = { 0, -114, 114, -228, 228, -342, 342, -456, 456 };
        private static readonly int[] WorldLabelColumns = { 0, -114, 114, -228, 228 };

        private bool TryTapWorldTarget(Vector2 screen, Vector2 point)
        {
            if (_worldConversation != null) return true;
            if (_camera == null) return false;
            foreach (var target in _worldTargets)
                if (target.Hit.width > 0 && target.Hit.Contains(point))
                    return ActivateWorldTarget(target);
            WorldTarget ring = null;
            float ringDistance = 26f * 26f;
            foreach (var target in _worldTargets)
            {
                if (target.Hit.width <= 0 || target.ContextOnly) continue;
                float distance = (point - target.Point).sqrMagnitude;
                if (distance >= ringDistance) continue;
                ring = target; ringDistance = distance;
            }
            if (ring != null) return ActivateWorldTarget(ring);
            Ray ray = _camera.ScreenPointToRay(screen);
            WorldTarget direct = null;
            float closest = float.MaxValue;
            foreach (var target in _worldTargets)
            {
                if (target.Hit.width <= 0 || target.Kind != WorldTargetKind.Vase) continue;
                var vase = _kilnVases[target.Id];
                if (vase == null || !vase.gameObject.activeInHierarchy) continue;
                foreach (var renderer in vase.GetComponentsInChildren<Renderer>())
                    if (renderer.enabled && renderer.bounds.IntersectRay(ray, out float depth) && depth < closest)
                    { direct = target; closest = depth; }
            }
            return direct != null && ActivateWorldTarget(direct);
        }

        private bool ActivateWorldTarget(WorldTarget target)
        {
            if (_pendingWorldInteraction != null) return true;
            if (target.Kind == WorldTargetKind.Serach && !_game.CanSpeakToSerach) return false;
            if (target.Kind == WorldTargetKind.WaystoneTraveller && !CanSpeakToWaystoneTraveller(target.Id)) return false;
            if (target.Kind == WorldTargetKind.FjordHuntress && !CanSpeakToFjordHuntress()) return false;
            if (target.Kind == WorldTargetKind.Memorial && !OpenMemorial(target)) return false;
            if (target.Kind == WorldTargetKind.History || target.Kind == WorldTargetKind.Npc || target.Kind == WorldTargetKind.Choice || IsSerachEmberChoice(target) ||
                target.Kind == WorldTargetKind.Hunter || target.Kind == WorldTargetKind.Orsel || target.Kind == WorldTargetKind.Serach ||
                target.Kind == WorldTargetKind.Memorial || target.Kind == WorldTargetKind.WaystoneTraveller ||
                target.Kind == WorldTargetKind.FjordHuntress)
            {
                target.SerachLine = SerachLine.Greeting;
                target.SerachMemorial = false;
                target.TradePage = SerachTradePage.None;
                // Quest progress before the greeting: Serach opens with his report or the return (template chapter 16).
                if (target.Kind == WorldTargetKind.Serach && AuthoredHunger?.SerachValid == true)
                    target.SerachQuestLine = _game.SerachQuestOpening;
                BeginHistory(target);
                _worldConversation = target;
                _interactionGlanceSeconds = 0;
                ReleasePresentationTouches();
                _game.SetMoveInput(0, 0);
                _moveWorldX = _moveWorldZ = 0;
                return true;
            }
            _pendingWorldInteraction = () => ExecuteWorldTarget(target);
            return true;
        }

        private void ExecuteWorldTarget(WorldTarget target)
        {
            switch (target.Kind)
            {
                case WorldTargetKind.Story: ExecuteWorldStory((HungerAction)target.Id); break;
                case WorldTargetKind.RavenLead: ExecuteRavenLead((RavenLead)target.Id); break;
                case WorldTargetKind.CourtTrace: ApplyWorldResult(_game.ReadWorldTrace(target.Id)); break;
                case WorldTargetKind.KilnGate: ApplyWorldResult(_game.ActOnHunger(HungerAction.OpenKilnGate)); break;
                case WorldTargetKind.ChildChapel:
                    if (_game.TryOpenChildChapel()) { SaveCharacter(); UpdateChildChapelDoor(); SetMessage(() => UiText.T("Das Siegel der Kinderkapelle löst sich.")); }
                    break;
                case WorldTargetKind.SerachSite: ExecuteSerachNorthGrave(); break;
                case WorldTargetKind.Vase: ApplyWorldResult(_game.BreakWorldVase(target.Id)); break;
                case WorldTargetKind.Relic: ApplyWorldResult(TakeRegionalRelic((RegionalRelic)target.Id)); break;
                case WorldTargetKind.Board: if (_game.VillageBoardInReach) SetVillageBoardOpen(true); break;
                case WorldTargetKind.Site: if (_game.SiteInReach == (VillagePlace)target.Id) _sitePanelOpen = true; break;
                case WorldTargetKind.HouseDoor:
                    var from = _game.InsidePlace;
                    if (target.Id == 0 ? _game.TryLeavePlace() :
                        _game.DoorInReach == (VillagePlace)target.Id && _game.TryEnterPlace())
                    { ResetWorldInteractions(); ShowVillagePlace(from); }
                    break;
                case WorldTargetKind.Loot: ProcessPickup(() => _game.TryTakeWorldLoot(target.Loot)); break;
                case WorldTargetKind.Supplies: ProcessPickup(() => _game.TryTakeWorldSupply(target.Supply)); break;
                case WorldTargetKind.MillShortcut:
                    var next = _game.TryTraverseMillShortcut();
                    if (next == null) SetMessage(() => UiText.T("Die Abkürzung ist gerade nicht verfügbar."));
                    else CommitPassage(next, () => UiText.T("Über den Mühlenpfad zurück nach Aschengrenze."));
                    break;
            }
        }

        private void ExecuteWorldStory(HungerAction action)
        {
            if (!_game.TryGetWorldStorySite(action, out _, out _, out _))
            { SetMessage(() => UiText.T("Dieses Ziel ist nicht mehr verfügbar.")); return; }
            string binding = AuthoredHungerBinding.ActionId(action);
            var result = binding == null ? _game.ActOnHunger(action) : AuthoredHungerBinding.Execute(_game, binding);
            ApplyWorldResult(result, () => PresentedStoryResult(action, result));
        }

        private void ApplyWorldResult(SocialResult result, System.Func<string> display = null)
        {
            SetMessage(() =>
            {
                string text = display == null ? UiText.Dialogue(result.Text) : display();
                return string.IsNullOrEmpty(text) ? UiText.T("Dieses Ziel ist nicht mehr verfügbar.") : text;
            });
            _atmosphere.AcceptedSpeech(result);
            if (result.Accepted) SaveCharacter();
        }

        private readonly List<(string Label, Action Execute)> _worldAnswers = new List<(string, Action)>();
        private readonly HashSet<Action> _serachQuestMutations = new HashSet<Action>();

        private string SerachQuestText(string key) => AuthoredHunger?.SerachTextFor(key);

        private string WorldDialogueDisplayLine(WorldTarget target)
        {
            if (target.Kind == WorldTargetKind.Memorial) return MemorialPageText(target.MemorialPage, true);
            if (target.Kind == WorldTargetKind.Serach)
            {
                if (target.SerachMemorial) return MemorialSerachText(true);
                if (target.TradePage != SerachTradePage.None) return SerachTradeText(target, true);
            }
            if (target.Kind == WorldTargetKind.Npc && target.Id == SocialLedger.MaraNpcId)
            {
                var social = _game.Progression.Social;
                int missing = SocialLedger.CampCapacity - social.CampProvisions;
                if (!social.CampRefilled && missing > 1)
                    return string.Format(UiText.T("Uns fehlen noch {0} Rationen."), missing);
            }
            return UiText.Dialogue(WorldDialogueLine(target));
        }

        private string WorldDialogueLine(WorldTarget target)
        {
            if (target.Lead.HasValue) return target.Pages == null ? LeadPrompt(target.Lead.Value) : target.Pages[target.Page];
            if (target.Kind == WorldTargetKind.Memorial) return MemorialPageText(target.MemorialPage);
            if (target.Kind == WorldTargetKind.WaystoneTraveller) return UiText.T(WaystoneTravellers[target.Id].Line);
            if (target.Kind == WorldTargetKind.FjordHuntress) return UiText.T(FjordHuntressLine);
            if (target.Kind == WorldTargetKind.Serach)
            {
                if (target.SerachMemorial) return MemorialSerachText();
                if (target.TradePage != SerachTradePage.None) return SerachTradeText(target);
                if (target.SerachLoreLine == SerachLoreLine.Past)
                {
                    if (_game.Progression.HeroMemory == HeroMemoryState.Awakening)
                        return "Du sagst: »Ich weiß wieder, wer ich bin.«\nSerach: Ob du ein Glutträger bist, entscheidet sich an dem, was du jetzt tust.";
                    if (_game.Progression.HasSerachLead(SerachLead.Voice))
                        return "Du sagst: »Ich kenne ihre Stimme.«\nSerach: Halte dich an das, was du selbst gehört hast.";
                    if (_game.Progression.HasSerachLead(SerachLead.Schlot))
                        return "Du sagst: »Ich kenne diesen See.«\nSerach: Folge der Erinnerung, aber zwinge sie nicht.";
                }
                if (target.SerachLoreLine != SerachLoreLine.None) return SerachLoreLineText(target.SerachLoreLine);
                switch (target.SerachQuestLine)
                {
                    case SerachQuestLine.Intro: return SerachQuestText("offer.intro");
                    case SerachQuestLine.Request: return SerachQuestText("offer.request");
                    case SerachQuestLine.Explanation: return SerachQuestText("offer.explanation");
                    case SerachQuestLine.Declined: return SerachQuestText("offer.declined");
                    case SerachQuestLine.Accepted: return SerachQuestText("offer.accepted");
                }
                string emberPage = SerachEmberPage(target.SerachQuestLine);
                if (emberPage != null) return emberPage;
                // After the return Serach opens with his already published reply, not the first-meeting greeting.
                if (target.SerachQuestLine == SerachQuestLine.None && target.SerachLoreLine == SerachLoreLine.None &&
                    _game.Progression.SerachQuestStatus == "completed")
                {
                    var hero = _game.Progression;
                    if (hero.HasSerachLead(SerachLead.Spare))
                        return hero.IsSerachFriend ? "Bleib ein wenig, Freund. Heute habe ich zum ersten Mal wieder die Kälte gespürt." :
                            "Heute Morgen sah ich meinen Atem. Ich darf weiterleben.";
                    if (hero.HasSerachLead(SerachLead.Stay))
                        return hero.IsSerachFriend ? "Willkommen zurück, Freund. Ich halte noch immer Wache." :
                            "Ich bleibe am Pilgerweg. Die Wache ist meine.";
                    string completedLine = SerachQuestText(SerachLore.CompletedLineKey(_game.Progression.SerachEnding));
                    if (!string.IsNullOrEmpty(completedLine)) return completedLine;
                }
                switch (target.SerachLine)
                {
                    case SerachLine.Flame: return "Die, die du mitgebracht hast.";
                    case SerachLine.NotYet: return "Noch nicht.";
                    case SerachLine.Silence: return "Du riechst nach kaltem Stein und ungelebtem Morgen. Das ist selten.";
                    case SerachLine.SilenceOthers: return "Die meisten, die hierherkommen, bringen Blut, Gold oder einen Namen mit.";
                    case SerachLine.SilenceEmpty: return "Du bringst Leere.";
                    case SerachLine.Distrust: return "Heute? Serach.";
                    case SerachLine.DistrustYesterday: return "Gestern war ich ein Sohn, ein Glockengießer, ein Mann mit warmen Händen.";
                    case SerachLine.DistrustTomorrow: return "Morgen bin ich vielleicht nur noch der Docht in dieser Laterne.";
                    case SerachLine.Death: return "Das ist eine Frage für jene, die noch an klare Grenzen glauben.";
                    case SerachLine.Crypt: return "Ein Grab, das sich an seinen Besitzer nicht mehr erinnert.";
                    case SerachLine.CryptName: return "Und etwas, das gerade versucht, sich selbst wieder einen Namen zu geben.";
                    default: return CourtLore.SerachGreeting;
                }
            }
            if (target.Kind == WorldTargetKind.Orsel) return _game.OrselCourseText;
            if (target.Kind == WorldTargetKind.SerachSite) return SerachEmberPrompt;
            if (target.Kind == WorldTargetKind.Hunter)
                return _game.Progression.Road.HunterHealth > 0 ? "Du hast mir das Leben gerettet. Ich stehe in deiner Schuld." :
                    "Beim toten Jäger liegt ein Münzbeutel.";
            if (target.Kind == WorldTargetKind.Choice)
                return target.Id == 0 ? "Das Siegel hält einen alten Mechanismus. Wie willst du den Zugang öffnen?" :
                    target.Id == 1 ? "Drei Junge drängen sich im Nest zusammen. Was willst du tun?" :
                    "Der Frachtbeleg ist geprüft. Wie soll es mit der Sendung weitergehen?";
            if (target.Id == SocialLedger.MaraNpcId)
            {
                var social = _game.Progression.Social;
                if (social.CampRefilled) return "Dank deiner Rationen konnten wir das Lager wieder auffüllen.";
                int missing = SocialLedger.CampCapacity - social.CampProvisions;
                if (missing == 1) return "Uns fehlt noch eine Ration.";
                return missing > 1 ? "Uns fehlen noch " + missing + " Rationen." :
                    "Die Vorräte sind im Lager. Was führt dich zu mir?";
            }
            if (target.Actions != null && target.Actions.Contains(HungerAction.HearIlyan))
                return "Du wolltest mich sprechen? Hier können wir leise reden.";
            return target.Actions != null ? "Du bist zurück. Was hast du herausgefunden?" : "Was führt dich zu mir?";
        }

        private void RefreshWorldAnswers()
        {
            _worldAnswers.Clear();
            _serachQuestMutations.Clear();
            var target = _worldConversation;
            if (target.Lead.HasValue)
            {
                HistoryAnswers(target);
                _worldAnswers.Add((UiText.T("Verlassen"), null));
                return;
            }
            if (target.Kind == WorldTargetKind.Memorial) AddMemorialAnswers(target);
            if (target.Kind == WorldTargetKind.Serach && !target.SerachMemorial)
            {
                if (target.TradePage != SerachTradePage.None)
                    AddSerachTradeAnswers(target);
                else if (target.SerachLoreLine != SerachLoreLine.None)
                    AddSerachLoreAnswers(target);
                else if (target.SerachQuestLine >= SerachQuestLine.EmberBell)
                    AddSerachEmberAnswers(target);
                else if (target.SerachQuestLine == SerachQuestLine.Intro)
                    AddSerachQuestAnswer(target, "answer.missing", SerachQuestAnswer.AskMissing);
                else if (target.SerachQuestLine == SerachQuestLine.Request || target.SerachQuestLine == SerachQuestLine.Explanation)
                {
                    if (target.SerachQuestLine == SerachQuestLine.Request)
                        AddSerachQuestAnswer(target, "answer.why", SerachQuestAnswer.AskWhy);
                    AddSerachQuestAnswer(target, "answer.decline", SerachQuestAnswer.Decline);
                    AddSerachQuestAnswer(target, "answer.accept", SerachQuestAnswer.Accept);
                }
                else if (target.SerachQuestLine == SerachQuestLine.None && target.SerachLine == SerachLine.Greeting)
                {
                    AddSerachAnswer(target, "Welche Flamme?", SerachAnswer.Ask);
                    AddSerachAnswer(target, "Schweigen", SerachAnswer.Silence);
                    AddSerachAnswer(target, "Wer bist du?", SerachAnswer.Distrust);
                    AddSerachAnswer(target, "Was ist dort drinnen?", SerachAnswer.AskCrypt);
                    if (_game.Progression.SerachFirstMeeting && AuthoredHunger?.SerachValid == true)
                    {
                        if (_game.Progression.SerachQuestStatus == "available")
                            AddSerachQuestAnswer(target, "answer.lantern", SerachQuestAnswer.AskLantern);
                        else if (_game.Progression.SerachQuestStatus == "declined")
                            AddSerachQuestAnswer(target, "answer.accept", SerachQuestAnswer.Accept);
                        else AddSerachReportStarts(target);
                    }
                    AddSerachLoreHub(target);
                    AddSerachTradeHub(target);
                    AddSerachMemorialAnswer(target);
                }
                else if (target.SerachQuestLine == SerachQuestLine.None && target.SerachLine == SerachLine.Flame)
                    AddSerachAnswer(target, "Ich trage kein Feuer.", SerachAnswer.Deny);
                else if (target.SerachQuestLine == SerachQuestLine.None && target.SerachLine == SerachLine.DistrustTomorrow)
                    AddSerachAnswer(target, "Bist du tot?", SerachAnswer.AskDeath);
                else if (target.SerachQuestLine == SerachQuestLine.None && (target.SerachLine == SerachLine.Silence || target.SerachLine == SerachLine.SilenceOthers ||
                    target.SerachLine == SerachLine.Distrust || target.SerachLine == SerachLine.DistrustYesterday ||
                    target.SerachLine == SerachLine.Crypt))
                    AddSerachAnswer(target, "Weiter", SerachAnswer.Continue);
            }
            if (target.Actions != null)
                foreach (var action in target.Actions)
                    if (_game.TryGetWorldStorySite(action, out _, out _, out int owner) &&
                        (target.Kind != WorldTargetKind.Npc || owner == target.Id))
                        _worldAnswers.Add((HungerActionLabel(action), () => ExecuteWorldStory(action)));
            if (target.Kind == WorldTargetKind.Npc)
            {
                int id = target.Id;
                if (id == SocialLedger.MaraNpcId && _game.CanDonateCampRation)
                    _worldAnswers.Add(("Eine Ration übergeben", () =>
                    { if (_game.CanTalkToWorldNpc(id)) ApplyWorldResult(_game.DonateCampRation()); }));
                _worldAnswers.Add(("Grüßen", () =>
                {
                    if (!_game.CanTalkToWorldNpc(id)) return;
                    var result = _game.InteractNpc(id, NpcAction.Greet);
                    ApplyWorldResult(result, () => PresentedNpcResult(result));
                }));
            }
            if (target.Kind == WorldTargetKind.Orsel)
                for (int choice = 1; choice <= OrselLessonChoice; choice++)
                {
                    string label = OrselChoiceLabel(choice);
                    if (label == null) continue;
                    int selected = choice;
                    _worldAnswers.Add((label, () => ApplyWorldResult(selected == OrselLessonChoice ?
                        _game.LearnWundschluss() : _game.HelpOrsel((HealingCoursePath)selected))));
                }
            if (IsSerachEmberChoice(target)) AddSerachEmberChoices(target);
            if (target.Kind == WorldTargetKind.Hunter)
            {
                bool corpse = _game.Progression.Road.HunterHealth == 0;
                _worldAnswers.Add((corpse ? "Den Münzbeutel nehmen" : "Für den Münzbeutel danken",
                    () => ApplyWorldResult(_game.InteractHunter(corpse))));
            }
            _worldAnswers.Add((UiText.T("Verlassen"), null));
        }

        private void AddSerachAnswer(WorldTarget target, string label, SerachAnswer answer)
        {
            _worldAnswers.Add((label, () =>
            {
                if (_game.TryAnswerSerach(target.SerachLine, answer, out var reply))
                {
                    if (_game.RecordSerachMeeting()) SaveCharacter();
                    target.SerachLine = reply;
                }
                else _worldConversation = null;
            }));
        }

        private void AddSerachQuestAnswer(WorldTarget target, string key, SerachQuestAnswer answer, string label = null)
        {
            label = label ?? SerachQuestText(key);
            if (string.IsNullOrEmpty(label)) return;
            Action execute = () =>
            {
                bool hadBefore = _game.Progression.TryGetSection(CharacterProgression.SerachQuestSection, out string before);
                if (_game.TryAnswerSerachQuest(target.SerachQuestLine, answer, out var reply))
                {
                    target.SerachQuestLine = reply;
                    bool hasAfter = _game.Progression.TryGetSection(CharacterProgression.SerachQuestSection, out string after);
                    if (hadBefore != hasAfter || before != after) SaveCharacter();
                }
                else _worldConversation = null;
            };
            _serachQuestMutations.Add(execute);
            _worldAnswers.Add((label, execute));
        }

        private static Rect WorldConversationPanel(ArenaHudLayout layout, int count, string line = null)
        {
            float width = Mathf.Min(700f, layout.Width - 32f);
            float extra = WorldDialogueExtra(layout, width, count, line);
            return new Rect((layout.Width - width) * .5f, layout.Height - 110f - count * 48f - extra, width, 94f + count * 48f + extra);
        }

        /// <summary>
        /// Height a longer line needs beyond the two lines the panel always has (Serach's pages run to nine lines). Counted
        /// from the text and the label width, so the touch poll and the drawing agree without a GUI call; the panel stays on screen.
        /// </summary>
        private static float WorldDialogueExtra(ArenaHudLayout layout, float width, int count, string line)
        {
            if (string.IsNullOrEmpty(line)) return 0f;
            int perLine = Mathf.Max(12, Mathf.FloorToInt((width - 32f) / 7.6f)), lines = 0, run = 0;
            for (int i = 0; i <= line.Length; i++)
            {
                if (i < line.Length && line[i] != '\n') { run++; continue; }
                lines += Mathf.Max(1, (run + perLine - 1) / perLine);
                run = 0;
            }
            return Mathf.Clamp(lines * 19f - 53f, 0f, Mathf.Max(0f, layout.Height - 118f - count * 48f));
        }

        // Answers keep their place at the bottom of the panel; a longer line grows the panel upwards.
        private static Rect WorldAnswerRect(Rect panel, int index, int count) =>
            new Rect(panel.x + 16f, panel.yMax - 6f - (count - index) * 48f, panel.width - 32f, 44f);

        private void SelectWorldAnswer(int index)
        {
            if (_pendingWorldInteraction != null) return;
            // Turning a page of the memorial is reading only: no tick, no save, the panel stays open.
            if (_worldConversation.Kind == WorldTargetKind.Memorial && _worldAnswers[index].Execute != null)
            {
                _worldAnswers[index].Execute();
                _worldAnswers.Clear();
                return;
            }
            if ((_worldConversation.Lead.HasValue || _worldConversation.Kind == WorldTargetKind.Serach) && _worldAnswers[index].Execute != null)
            {
                // Only the first response records an event. Later pages are presentation-only and
                // must not advance the paused world while the player reads.
                if ((_worldConversation.Lead.HasValue || _game.Progression.SerachFirstMeeting) && !_serachQuestMutations.Contains(_worldAnswers[index].Execute))
                {
                    _worldAnswers[index].Execute();
                    _worldAnswers.Clear();
                    return;
                }
                // The first response is consumed on the same fixed tick as other world interactions.
                _pendingWorldInteraction = _worldAnswers[index].Execute;
                _worldAnswers.Clear();
                return;
            }
            _pendingWorldInteraction = _worldAnswers[index].Execute;
            _worldConversation = null;
            _worldAnswers.Clear();
        }

        private bool PollWorldConversation(ArenaHudLayout layout)
        {
            if (_worldConversation == null) return false;
            if ((_worldConversation.Lead.HasValue || _worldConversation.Kind == WorldTargetKind.Serach) && _pendingWorldInteraction != null) return true;
            if (Input.GetKeyDown(KeyCode.Escape) ||
                _worldConversation.Kind == WorldTargetKind.Npc && !_game.CanTalkToWorldNpc(_worldConversation.Id) ||
                _worldConversation.Kind == WorldTargetKind.Orsel && !_game.OrselInReach ||
                _worldConversation.Kind == WorldTargetKind.Serach && !_game.CanSpeakToSerach ||
                _worldConversation.Kind == WorldTargetKind.Memorial && !_game.CanReadMemorial ||
                _worldConversation.Kind == WorldTargetKind.WaystoneTraveller && !CanSpeakToWaystoneTraveller(_worldConversation.Id) ||
                _worldConversation.Kind == WorldTargetKind.FjordHuntress && !CanSpeakToFjordHuntress() ||
                IsSerachEmberChoice(_worldConversation) && !_game.CanTakeSerachEmber((SerachSite)_worldConversation.Id))
            { _worldConversation = null; return true; }
            RefreshWorldAnswers();
            Rect panel = WorldConversationPanel(layout, _worldAnswers.Count, WorldDialogueDisplayLine(_worldConversation));
            for (int i = 0; i < Input.touchCount; i++)
            {
                Touch touch = Input.GetTouch(i);
                if (touch.phase != TouchPhase.Began || !layout.IsWithinSafeArea(touch.position)) continue;
                Vector2 point = layout.ToGuiTouch(touch.position);
                for (int j = 0; j < _worldAnswers.Count; j++)
                    if (WorldAnswerRect(panel, j, _worldAnswers.Count).Contains(point)) { SelectWorldAnswer(j); return true; }
            }
            _game.SetMoveInput(0, 0);
            ReleasePresentationTouches();
            return true;
        }

        private bool DrawWorldConversation(ArenaHudLayout layout)
        {
            if (_worldConversation == null) return false;
            RefreshWorldAnswers();
            string line = WorldDialogueDisplayLine(_worldConversation);
            Rect panel = WorldConversationPanel(layout, _worldAnswers.Count, line);
            bool npc = _worldConversation.Kind == WorldTargetKind.Npc || _worldConversation.Kind == WorldTargetKind.Hunter;
            GUI.Box(panel, _worldConversation.Kind == WorldTargetKind.History ? UiText.T("Chronik der Ascheländer") : npc ? WorldNpcName(_worldConversation.Id) :
                _worldConversation.Kind == WorldTargetKind.WaystoneTraveller ? UiText.T(WaystoneTravellers[_worldConversation.Id].Label) :
                _worldConversation.Kind == WorldTargetKind.FjordHuntress ? UiText.T("Fährtensucherin") :
                _worldConversation.Kind == WorldTargetKind.Orsel ? "Orsel" :
                _worldConversation.Kind == WorldTargetKind.Serach ? CourtLore.SerachName :
                _worldConversation.Kind == WorldTargetKind.Memorial ? UiText.T(MemorialTitle) :
                IsSerachEmberChoice(_worldConversation) ? UiText.T(SerachEmberTitle) : UiText.T("Entscheidung"));
            GUI.Label(new Rect(panel.x + 16, panel.y + 31, panel.width - 32, panel.height - 41 - _worldAnswers.Count * 48), line,
                _worldConversation.Kind == WorldTargetKind.Memorial ? MemorialStyle() : _smallStyle);
            for (int i = 0; i < _worldAnswers.Count; i++)
            {
                Rect rect = WorldAnswerRect(panel, i, _worldAnswers.Count);
                if (Application.isMobilePlatform) GUI.Box(rect, UiText.Dialogue(_worldAnswers[i].Label));
                else if (GUI.Button(rect, UiText.Dialogue(_worldAnswers[i].Label))) { SelectWorldAnswer(i); break; }
            }
            return true;
        }

        private void DrawWorldTargets()
        {
            if (Event.current.type != EventType.Repaint) return;
            if (_worldRing == null)
            {
                _worldRing = new Texture2D(64, 64, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
                var pixels = new Color32[64 * 64];
                for (int y = 0; y < 64; y++)
                    for (int x = 0; x < 64; x++)
                    {
                        float radius = new Vector2(x - 31.5f, y - 31.5f).magnitude;
                        if (radius >= 28f && radius <= 31f) pixels[y * 64 + x] = new Color32(255, 224, 147, 255);
                        else if (radius < 28f) pixels[y * 64 + x] = new Color32(21, 15, 11, 190);
                    }
                _worldRing.SetPixels32(pixels);
                _worldRing.Apply(false, true);
            }
            foreach (var target in _worldTargets)
            {
                if (target.Hit.width <= 0) continue;
                if (!target.ContextOnly)
                {
                    DrawWorldMarkerStem(target);
                    GUI.DrawTexture(new Rect(target.Point.x - 22f, target.Point.y - 22f, 44f, 44f), _worldRing);
                }
                GUI.Box(target.Hit, target.Verb);
            }
        }

        private static void DrawWorldMarkerStem(WorldTarget target)
        {
            Vector2 end = new Vector2(Mathf.Clamp(target.Point.x, target.Hit.xMin, target.Hit.xMax),
                Mathf.Clamp(target.Point.y, target.Hit.yMin, target.Hit.yMax));
            Vector2 delta = end - target.Point;
            if (delta.sqrMagnitude <= 22f * 22f) return;
            Matrix4x4 matrix = GUI.matrix;
            Color color = GUI.color;
            GUI.color = new Color(1f, .78f, .48f, .8f);
            GUIUtility.RotateAroundPivot(Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg, target.Point);
            GUI.DrawTexture(new Rect(target.Point.x, target.Point.y - 1f, delta.magnitude, 2f), Texture2D.whiteTexture);
            GUI.matrix = matrix;
            GUI.color = color;
        }

        private void UpdateWorldCamera()
        {
            if (_cameraRig == null) return;
            if (_worldConversation != null)
            {
                Vector3 focus = _worldConversation.Anchor;
                if (_worldConversation.Kind == WorldTargetKind.Npc &&
                    _npcVisuals.TryGetValue(_worldConversation.Id, out var speaker) && speaker != null)
                    focus = SpeakerAnchor(speaker, 1.35f);
                _cameraRig.SetInteractionFocus(focus, true);
                return;
            }
            WorldTarget fresh = null;
            foreach (var target in _worldTargets)
                if (_seenInteractions.Add((target.Kind, target.Id))) fresh = target;
            if (_worldTargets.Count == 1 && fresh != null)
            { _interactionGlance = fresh.Anchor; _interactionGlanceSeconds = .7f; }
            if (_worldTargets.Count != 1 || MenuOpen || _hungerJournalOpen || _sceneActive || _game.GameOver)
                _interactionGlanceSeconds = 0;
            _interactionGlanceSeconds = Mathf.Max(0, _interactionGlanceSeconds - Time.unscaledDeltaTime);
            _cameraRig.SetInteractionFocus(_interactionGlanceSeconds > 0 ? _interactionGlance : (Vector3?)null, false);
        }
    }
}
