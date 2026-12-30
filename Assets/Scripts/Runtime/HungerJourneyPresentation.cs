using AreArpg.Core;
using System;
using System.Collections.Generic;
using UnityEngine;
using Input = AreArpg.UnityClient.PlayerDevice;

namespace AreArpg.UnityClient
{
    public sealed partial class ArenaRuntime
    {
        private bool StoryJournalAvailable => _game.Progression.EntryAct >= 2 || _game.InCourt || _game.InKilnYard;
        private bool _hungerJournalOpen;
        private bool _chroniclePageOpen;
        private int _chroniclePage;
        private CharacterProgression _chronicleCacheOwner;
        private int _chronicleCacheEvents = -1;
        private int _chronicleCacheAcquisitions = -1;
        private string _chronicleCacheToken;
        private IReadOnlyList<ChronicleEntry> _chronicleCache = Array.Empty<ChronicleEntry>();
        private int _pendingHungerAction = -1;
        private Transform _returnPassage;

        /// <summary>The journal reserves the same space for drawing and touch in either locale.</summary>
        public static Rect HungerToggleRect(ArenaHudLayout layout)
        {
            // 15-point bold SPUREN plus the panel's two 14-unit insets needs 97 logical units.
            const float width = 104f;
            Rect q = layout.QuestTrackerRect;
            return new Rect(q.xMax - width - 4f, q.y + 6f, width, q.height - 12f);
        }

        /// <summary>One modal layout is shared by desktop drawing and physical Android touch routing.</summary>
        private static Rect HungerPanel(ArenaHudLayout layout)
        { return new Rect((layout.Width - 560f) * .5f, 50f, 560f, 350f); }

        /// <summary>Bounded, touch-safe view toggle; the original quest panel remains intact.</summary>
        public static Rect ChronicleTabRect(ArenaHudLayout layout)
        { var p = HungerPanel(layout); return new Rect(p.x + p.width - 122f, p.y + 6f, 106f, 36f); }
        public static Rect ChroniclePreviousRect(ArenaHudLayout layout)
        { var p = HungerPanel(layout); return new Rect(p.x + 18f, p.yMax - 48f, 102f, 36f); }
        public static Rect ChronicleNextRect(ArenaHudLayout layout)
        { var p = HungerPanel(layout); return new Rect(p.xMax - 120f, p.yMax - 48f, 102f, 36f); }

        /// <summary>Lay out a bounded context action beneath the full objective and feedback text.</summary>
        private static Rect HungerActionRect(ArenaHudLayout layout, int index)
        { var panel = HungerPanel(layout); return new Rect(panel.x + 15f, panel.y + 220f + index * 44f, 530f, 40f); }

        private void OpenStoryJournal(bool showChronicle = false)
        {
            _hungerJournalOpen = true;
            _chroniclePageOpen = showChronicle;
            _chroniclePage = 0;
        }

        private void ToggleStoryJournal()
        {
            if (_hungerJournalOpen) _hungerJournalOpen = false;
            else OpenStoryJournal();
        }

        /// <summary>Expose actions relevant to the current chapter; the Core independently enforces distance and state.</summary>
        private HungerAction[] HungerActions()
        {
            if (OnPilgrimPath) return Array.Empty<HungerAction>();
            var story = StoryActions();
            if (!_game.CanClaimRegionalRelic) return story;
            var actions = new HungerAction[story.Length + 1];
            System.Array.Copy(story, actions, story.Length);
            actions[story.Length] = HungerAction.ClaimRegionalRelic;
            return actions;
        }

        private HungerAction[] StoryActions()
        {
            var p = _game.Progression;
            if (_game.InNordwechselRift) return Array.Empty<HungerAction>();
            if (_game.InCourt) return _game.NearCourtTrace.HasValue ? new[] { HungerAction.ReadCourtTrace } : new HungerAction[0];
            if (_game.InKilnYard)
                return _game.NearKilnGate ? new[] { HungerAction.OpenKilnGate } :
                    _game.NearKilnVase.HasValue ? new[] { HungerAction.BreakKilnVase } : new HungerAction[0];
            if (_game.InJourney) return JourneyActions();
            if (_game.InDungeon) return DungeonActions();
            var freight=FreightActions(); if(freight!=null)return freight;
            var woodland=WoodlandActions(); if(woodland!=null)return woodland;
            if (p.Investigation.Active) return InvestigationActions();
            if (p.EntryAct == 2 && p.HungerStage == 0) return new[] { HungerAction.HearIlyan };
            if (_game.TryGetWorldStorySite(HungerAction.InspectTrail, out _, out _, out _))
                return new[] { HungerAction.InspectTrail };
            if (p.EntryAct == 4 && p.HungerStage == 2) return new[] { HungerAction.InspectShelter };
            if (p.EntryAct == 2 && p.HungerStage == 3 && p.SupplyChoice == HungerChoice.Undecided)
                return new[] { HungerAction.Reveal, HungerAction.Protect, HungerAction.Replace };
            if (p.EntryAct == 4 && p.HungerStage == 3 && p.SupplyChoice != HungerChoice.Undecided)
                return new[] { HungerAction.InspectBeds };
            return new HungerAction[0];
        }

        /// <summary>Show the consequence and real replacement cost before the player commits the branch.</summary>
        private static string ResidenceLicenceDisplayGold() => ArenaSimulation.ResidenceLicenceGold.ToString("N0",
            System.Globalization.CultureInfo.GetCultureInfo(UiText.English ? "en-US" : "de-DE"));

        private string HungerActionLabel(HungerAction action)
        {
            var authored=AuthoredHunger;
            if(authored!=null && ((int)action>=0 && (int)action<=2 || action==HungerAction.InspectBeds)) return UiText.T(authored.labels[(int)action]);
            switch (action)
            {
                case HungerAction.ClaimRegionalRelic:
                    return _game.TryGetClaimableRegionalRelic(out var relic) ? string.Format(UiText.T("{0} mitnehmen"), UiText.T(RegionalRelics.Name(relic))) : UiText.T("Fundstück mitnehmen");
                case HungerAction.HearIlyan: return UiText.T("BEI ILYAN: Nach seinem Geheimnis fragen");
                case HungerAction.InspectTrail: return UiText.T("AM WEGZEICHEN: Verband und Spuren untersuchen");
                case HungerAction.InspectShelter: return UiText.T("IM LAGER: Verbandszeug und Essensreste untersuchen");
                case HungerAction.Reveal: return UiText.T("BEI MARA: Hilfe offenlegen - Mara erfaehrt das Geheimnis");
                case HungerAction.Protect: return UiText.T("BEI ILYAN: Schweigen zusagen - Fehlbestand bleibt");
                case HungerAction.Replace: return string.Format(UiText.T("BEI MARA: Geheimnis bewahren, Lager auffuellen ({0} Rationen)"), SocialLedger.CampCapacity - _game.Progression.Social.CampProvisions);
                case HungerAction.InspectBeds: return UiText.T("AN DEN BETTEN: Das Verschwinden untersuchen");
                case HungerAction.StoreBandage: return UiText.T("AM WESTLICHEN VERBAND: Stoff und Knoten untersuchen");
                case HungerAction.StoreTracks: return UiText.T("AN DER SCHLEIFSPUR: Fugen und Staub untersuchen");
                case HungerAction.InspectSeal: return UiText.T("AM SIEGEL: Mechanismus und Gefahr untersuchen");
                case HungerAction.ReadCourtTrace: return UiText.T("SPUR: ") + UiText.T(_game.NearCourtTrace.HasValue ? _game.NearCourtTrace.Value.Title : "Untersuchen");
                case HungerAction.OpenKilnGate: return KilnYard.OnLatchSide(_game.PlayerXmm, _game.PlayerZmm) ? UiText.T("AM GITTER: Riegel zurückziehen") : UiText.T("AM GITTER: Untersuchen");
                case HungerAction.BreakKilnVase: return UiText.T("VASE: Zerschlagen");
                case HungerAction.OpenDungeonSeal: return UiText.T("SIEGEL ENTLASTEN: Drei Kryptaebenen erkunden");
                case HungerAction.BeginDungeonRun: return UiText.T("AM OFFENEN SIEGEL: Neuen Dungeon-Run beginnen");
                case HungerAction.BreakDungeonSeal: return UiText.T("SIEGEL BRECHEN: Krypta betreten - Steinschlaggefahr!");
                case HungerAction.OpenWestChest: case HungerAction.OpenEastChest: case HungerAction.OpenVaultChest: return UiText.T("AN DER TRUHE: Oeffnen und Beute freilegen");
                case HungerAction.InspectEmberPedestal: return UiText.T("AM SOCKEL: Inschrift lesen");
                case HungerAction.LeaveImmergruen: return UiText.T("TORSCHLUSS: Mit den Ausgesperrten die Stadt verlassen");
                case HungerAction.DefyImmergruenCurfew: return UiText.T("TORSCHLUSS: Bleiben – die Wachen stellen sich dir");
                case HungerAction.BuyImmergruenLicence: return string.Format(UiText.T("TORSCHLUSS: Bleiberecht kaufen ({0} Gold)"), ResidenceLicenceDisplayGold());
                case HungerAction.OpenSeal: return UiText.T("SIEGEL ENTLASTEN: Zugang kontrolliert oeffnen");
                case HungerAction.BreakSeal: return UiText.T("SIEGEL BRECHEN: Gefahr durch lose Deckensteine!");
                case HungerAction.InspectCryptTrace: return UiText.T("AN DER INNEREN TUER: Frische Spuren untersuchen");
                case HungerAction.OpenInnerDoor: return UiText.T("AM VERBAND: Inneren Riegel loesen und weitergehen");
                case HungerAction.InspectRoyalBrand: return UiText.T("AM HALS: Koenigliches Brandmal untersuchen");
                case HungerAction.ReportRoyalBrand: return UiText.T("BEI ILYAN: Das Brandmal von Immergruen melden");
                case HungerAction.ReportCrypt: return UiText.T("BEI ILYAN: Persoenlich von der Krypta berichten");
                case HungerAction.AcceptTransportLead: return UiText.T("BEI ILYAN: Transportspur nach Aschenzoll aufnehmen");
                case HungerAction.ForestChest0: case HungerAction.ForestChest1: case HungerAction.ForestChest2: case HungerAction.ForestChest3: return UiText.T("AN DER WALDTRUHE: Öffnen und Beute freilegen");
                case HungerAction.InspectCubs: return UiText.T("AM NEST: Bärenjunge und Spuren untersuchen");
                case HungerAction.SpareCubs: return UiText.T("VERSCHONEN: Junge am Leben lassen, Mara um Schutz bitten");
                case HungerAction.SkinCubs: return UiText.T("TÖTEN UND HÄUTEN: 3 Felle; keine geretteten Jungen");
                case HungerAction.ReportCubs: return UiText.T("BEI MARA: Standort der lebenden Jungen melden");
                case HungerAction.OrganizeCubProtection: return UiText.T("BEI MARA: Futter und Schutz für die Jungen vereinbaren");
                case HungerAction.CraftPeltArmor: return UiText.T("BEI MARA: 3 Felle verarbeiten – Rüstung, 10 % Schutz");
                case HungerAction.InspectFreightNotice: return UiText.T("AM AUSHANG: Handels- und Aufenthaltsregeln lesen");
                case HungerAction.InspectFreightCage: return UiText.T("AM KÄFIG: Leere Rückfracht und Sendungsnummer prüfen");
                case HungerAction.ReadFreightManifest: return UiText.T("AM PULT: Den Frachtbeleg lesen");
                case HungerAction.SecureFreight: return UiText.T("FESTSETZEN: Original bleibt hier; Weiterfahrt entfällt");
                case HungerAction.ReleaseFreight: return UiText.T("FREIGEBEN: Original fährt mit; oben Spur prüfen");
                case HungerAction.TakeFreightOriginal: return UiText.T("AM PULT: Originalbeleg tatsächlich mitnehmen");
                case HungerAction.InspectFreightArrival: return UiText.T("OBERE RAMPE: Sendung und Abladezeichen prüfen");
                case HungerAction.ReportFreightEvidence: return UiText.T("BEI ILYAN: Persönlich die Transportspur berichten");
                default: return UiText.T("Unbekannte Handlung");
            }
        }

        /// <summary>Capture the whole open modal so story taps cannot also trigger attacks, movement or camera pinches.</summary>
        private bool PollHungerInput(ArenaHudLayout layout)
        {
            if (!StoryJournalAvailable) return false;
            bool consumed = false;
            if (Input.GetKeyDown(KeyCode.J) || (_hungerJournalOpen && Input.GetKeyDown(KeyCode.Escape)))
            { ToggleStoryJournal(); consumed = true; }
            var actions = HungerActions();
            for (int i = 0; i < Input.touchCount; i++)
            {
                Touch touch = Input.GetTouch(i);
                if (touch.phase != TouchPhase.Began || !layout.IsWithinSafeArea(touch.position)) continue;
                Vector2 point = layout.ToGuiTouch(touch.position);
                if (HungerToggleRect(layout).Contains(point))
                { ToggleStoryJournal(); consumed = true; }
                else if (_hungerJournalOpen)
                {
                    if (ChronicleTabRect(layout).Contains(point)) _chroniclePageOpen = !_chroniclePageOpen;
                    else if (_chroniclePageOpen)
                    {
                        if (ChroniclePreviousRect(layout).Contains(point)) _chroniclePage++;
                        if (ChronicleNextRect(layout).Contains(point)) _chroniclePage = Math.Max(0, _chroniclePage - 1);
                    }
                    else
                        for (int action = 0; action < actions.Length; action++)
                            if (HungerActionRect(layout, action).Contains(point)) _pendingHungerAction = (int)actions[action];
                    consumed = true;
                }
            }
            if (!consumed && !_hungerJournalOpen) return false;
            _game.SetMoveInput(0, 0);
            ReleasePresentationTouches();
            return true;
        }

        /// <summary>Render the current Core objective and decision result; no UI-owned quest state is saved.</summary>
        private bool DrawHungerJournal(ArenaHudLayout layout)
        {
            if (!StoryJournalAvailable) return false;
            string toggle = _hungerJournalOpen ? UiText.T("SCHLIESSEN") : (Application.isMobilePlatform ? UiText.T("SPUREN") : UiText.T("SPUREN (J)"));
            if (Application.isMobilePlatform) GUI.Box(HungerToggleRect(layout), toggle);
            else if (GUI.Button(HungerToggleRect(layout), toggle)) ToggleStoryJournal();
            if (!_hungerJournalOpen) return false;
            Rect panel = HungerPanel(layout);
            if (_chroniclePageOpen)
            {
                DrawChroniclePage(layout, panel);
                return true;
            }
            string title = _game.InNordwechselRift ? UiText.T("GLUTKLAMM · TIEFE ") + _game.CryptDepth :
                _game.InJourney ? UiText.T(_game.ChapterName) : _game.InDungeon ? UiText.T("KRYPTA - RUN ") + _game.Progression.Dungeon.Run + UiText.T(" / EBENE ") + _game.Progression.Dungeon.Depth :
                _game.InAschenzoll && !_game.Progression.Freight.Reported ? UiText.T("ASCHENZOLL — DIE TRANSPORTSPUR") :
                !_game.InCourt && !_game.InKilnYard && !_game.InRavenRefuge && AuthoredHungerBinding.Status(_game.Progression) == "active"
                    ? (AuthoredHunger!=null?UiText.T(AuthoredHunger.title):UiText.T("HUNGER HINTER DEN MAUERN"))
                    : UiText.T("Aktuelle Aufgabe");
            GUI.Box(panel, title);
            if (Application.isMobilePlatform) GUI.Box(ChronicleTabRect(layout), UiText.T("CHRONIK"));
            else if (GUI.Button(ChronicleTabRect(layout), UiText.T("CHRONIK"))) _chroniclePageOpen = true;
            GUI.Label(new Rect(panel.x + 15, panel.y + 30, 530, 70), PresentedTrackerObjective(), _smallStyle);
            GUI.Label(new Rect(panel.x + 15, panel.y + 105, 530, 30), UiText.T("Proviant: ") + _game.Progression.Social.Provisions +
                UiText.T("  |  Entscheidung: ") + UiText.T(HungerChoiceLabel(_game.Progression.SupplyChoice)), _smallStyle);
            GUI.Label(new Rect(panel.x + 15, panel.y + 140, 530, 75), MessageForDisplay, _smallStyle);
            var actions = HungerActions();
            for (int i = 0; i < actions.Length; i++)
            {
                if (Application.isMobilePlatform) GUI.Box(HungerActionRect(layout, i), HungerActionLabel(actions[i]));
                else if (GUI.Button(HungerActionRect(layout, i), HungerActionLabel(actions[i]))) _pendingHungerAction = (int)actions[i];
            }
            return true;
        }

        private IReadOnlyList<ChronicleEntry> CachedPlayerChronicle()
        {
            var owner = _game.Progression;
            var archive = owner.Social.Forge?.Archive;
            int events = archive?.Events.Count ?? 0, acquisitions = archive?.Acquisitions.Count ?? 0;
            owner.TryGetSection("chronicle.v1", out string refs);
            if (_chronicleCacheOwner != owner || _chronicleCacheEvents != events ||
                _chronicleCacheAcquisitions != acquisitions ||
                !string.Equals(_chronicleCacheToken, refs, StringComparison.Ordinal))
            {
                _chronicleCache = LivingChronicle.VisibleToPlayer(owner);
                _chronicleCacheOwner = owner;
                _chronicleCacheEvents = events;
                _chronicleCacheAcquisitions = acquisitions;
                _chronicleCacheToken = refs;
            }
            return _chronicleCache;
        }

        private string ChronicleStatement(ChronicleEntry entry)
        {
            // The authored Fadenwerk text is a separately checksummed, terminal
            // dialogue; a missing or invalid published key must fail closed.
            var text = AuthoredHunger?.ChronicleTextFor(entry.TextKey);
            if (string.IsNullOrEmpty(text)) return UiText.T("Chroniktext nicht freigegeben.");
            text = UiText.T(text);
            if (entry.Origin == ChronicleOrigin.Performed) return UiText.T("Selbst erlebt: ") + text;
            string origin = entry.KnowledgeOrigin == AshenCrypt.MemoryForge.KnowledgeOrigin.Reported ?
                UiText.T("Nur berichtet von ") : UiText.T("Von einem Augenzeugen gehoert: ");
            return origin + entry.SourceNpcId + ": " + text;
        }

        private void DrawChroniclePage(ArenaHudLayout layout, Rect panel)
        {
            GUI.Box(panel, UiText.T("ASCHENCHRONIK - NUR BELEGTE ERLEBNISSE"));
            if (Application.isMobilePlatform) GUI.Box(ChronicleTabRect(layout), UiText.T("SPUREN"));
            else if (GUI.Button(ChronicleTabRect(layout), UiText.T("SPUREN"))) _chroniclePageOpen = false;
            var entries = CachedPlayerChronicle();
            int pages = Math.Max(1, (entries.Count + 3) / 4);
            _chroniclePage = Math.Min(_chroniclePage, pages - 1);
            if (entries.Count == 0)
                GUI.Label(new Rect(panel.x + 16f, panel.y + 65f, 524f, 75f),
                    UiText.T("Noch keine selbst erlebte Tat und keine persoenlich gehoerte Aussage."), _smallStyle);
            for (int i = 0; i < 4; i++)
            {
                int index = entries.Count - 1 - _chroniclePage * 4 - i;
                if (index < 0) break;
                var entry = entries[index];
                GUI.Label(new Rect(panel.x + 16f, panel.y + 53f + i * 61f, 526f, 60f),
                    UiText.T("Tick ") + entry.Tick + " / #" + entry.EventId + ": " +
                    ChronicleStatement(entry), _smallStyle);
            }
            if (Application.isMobilePlatform)
            {
                GUI.Box(ChroniclePreviousRect(layout), UiText.T("AELTER"));
                GUI.Box(ChronicleNextRect(layout), UiText.T("NEUER"));
            }
            else
            {
                if (GUI.Button(ChroniclePreviousRect(layout), UiText.T("AELTER")))
                    _chroniclePage = Math.Min(pages - 1, _chroniclePage + 1);
                if (GUI.Button(ChronicleNextRect(layout), UiText.T("NEUER")))
                    _chroniclePage = Math.Max(0, _chroniclePage - 1);
            }
            GUI.Label(new Rect(panel.center.x - 65f, panel.yMax - 45f, 130f, 38f),
                UiText.T("Seite ") + (_chroniclePage + 1) + "/" + pages, _smallStyle);
        }

        /// <summary>Translate only the persisted branch, without inventing offscreen social knowledge.</summary>
        private static string HungerChoiceLabel(HungerChoice choice)
        { return choice == HungerChoice.Reveal ? "Offengelegt" : choice == HungerChoice.Protect ? "Ilyan geschuetzt" :
            choice == HungerChoice.Replace ? "Ersatzversorgung" : "Noch offen"; }

        /// <summary>Fit reviewed passive art into the existing projection volume without moving its Core-owned host.</summary>
        private static void FitHungerArt(Transform host, string key)
        {
            if (key == "MillHouse" || key == "MillWheel")
            {
                var wheel = key == "MillWheel" ? Resources.Load<GameObject>("ARE/Visuals/OldMillWaterwheel") : null;
                if (!PassiveArtVisuals.TryBindGroundedPrefab(host, wheel, 0f) &&
                    !PassiveArtVisuals.TryBindGroundedPrefab(host, BorderlandArt.LoadVisual(key), 0f)) return;
            }
            else if (!PassiveArtVisuals.TryBindGrounded(host, key, 0f)) return;
            Transform art = host.GetChild(host.childCount - 1);
            Renderer[] renderers = art.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0)
            {
                Destroy(art.gameObject);
                host.GetComponent<Renderer>().enabled = true;
                return;
            }
            Bounds bounds = renderers[0].bounds;
            foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            Vector3 targetSize = host.lossyScale;
            if (bounds.size.x <= 0f || bounds.size.y <= 0f || bounds.size.z <= 0f)
            {
                Destroy(art.gameObject);
                host.GetComponent<Renderer>().enabled = true;
                return;
            }
            art.localScale = Vector3.Scale(art.localScale, new Vector3(targetSize.x / bounds.size.x,
                targetSize.y / bounds.size.y, targetSize.z / bounds.size.z));
            bounds = renderers[0].bounds;
            foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            art.position += host.position - bounds.center;
        }

        private void ProjectRoadStone(Transform piece, Material slate)
        {
            if (slate == null) return;
            foreach (var renderer in piece.GetComponentsInChildren<MeshRenderer>())
            {
                if (!renderer.enabled) continue;
                var slots = renderer.sharedMaterials;
                for (int i = 0; i < slots.Length; i++) slots[i] = slate;
                renderer.sharedMaterials = slots;
            }
        }

        private void PlaceStreetGround(bool mill, Vector3 centre)
        {
            if (UsesStreetGrid)
            {
                PlaceStreetBed(mill);
                return;
            }
            ChapterShape(PrimitiveType.Cube, mill ? "OldMill_Ground" : "AshRoad_Ground", centre + new Vector3(0, -.4f, 0),
                new Vector3(57, .6f, 57), new Color(.42f, .42f, .43f)); // ash snow, also without the private ground art
        }

        private void PlaceStreetVerge(bool mill, Vector3 centre)
        {
            var roadside = RefugeScenery.Create(mill, OpenWorldPilotRuntimeEnabled && _entryProfile ? RoadOffset : 0f);
            roadside.position = centre;
            _chapterScenery.Add(roadside);
            _refugeFlora = roadside.GetComponent<RefugeScenery>();
        }

        private void PlaceStreetMarker(Vector3 centre)
        {
            // Issue #305: the way marker stands beside the paving, not on the road. The bandage is knotted round its post
            // and hangs from there towards the road, to the place where the Core lets the hero examine it.
            float markerX = ArenaSimulation.AshRoadTrailMarkerXmm * .001f, post = ArenaSimulation.AshRoadTrailMarkerHalfWidthMm * .002f;
            float bandageX = ArenaSimulation.AshRoadBandageXmm * .001f;
            float bandageZ = ArenaSimulation.AshRoadBandageZmm * .001f;
            float cloth = (markerX - post * .5f - bandageX) * 2f; // from the post's road side to as far beyond the Core's place
            var linen = new Color(.8f, .75f, .64f);
            ChapterShape(PrimitiveType.Cube, "AshRoad_Trail_Marker", centre + new Vector3(markerX, .8f, bandageZ),
                new Vector3(post, 1.6f, post), new Color(.4f, .3f, .2f));
            ChapterShape(PrimitiveType.Cube, "AshRoad_Bandage_Knot", centre + new Vector3(markerX, AshRoadBandageHeight, bandageZ),
                new Vector3(post + .06f, .1f, post + .06f), linen);
            ChapterShape(PrimitiveType.Cube, "AshRoad_Bandage", centre + new Vector3(bandageX, AshRoadBandageHeight, bandageZ),
                new Vector3(cloth, .2f, .03f), linen);
        }

        // Keep both passage signals at the Core coordinates. Leave the centre
        // of the joined road visible between two pairs of directional inlays.
        private void FitStreetPassages()
        {
            var vertices = new Vector3[24];
            var indices = new int[48];
            int i = 0, t = 0;
            for (int side = -1; side <= 1; side += 2)
                for (int row = -1; row <= 1; row += 2)
                {
                    float x = side * 1.02f, z = row * .33f;
                    vertices[i]     = new Vector3(x - .34f, 0, z - .12f);
                    vertices[i + 1] = new Vector3(x,        0, z + .14f);
                    vertices[i + 2] = new Vector3(x + .34f, 0, z - .12f);
                    for (int j = 0; j < 3; j++)
                        vertices[i + j + 3] = vertices[i + j] - Vector3.forward * .17f;
                    for (int k = i; k < i + 2; k++)
                    {
                        indices[t++] = k;     indices[t++] = k + 1; indices[t++] = k + 3;
                        indices[t++] = k + 1; indices[t++] = k + 4; indices[t++] = k + 3;
                    }
                    i += 6;
                }
            var inlay = new Mesh { name = "Road direction inlays", vertices = vertices, triangles = indices };
            inlay.RecalculateNormals();
            // The return signal stays active when the forward gate is locked.
            _returnPassage.gameObject.AddComponent<WoodlandMeshOwner>().Mesh = inlay;
            _returnPassage.GetComponent<MeshFilter>().sharedMesh = inlay;
            _worldPassage.GetComponent<MeshFilter>().sharedMesh = inlay;
            _returnPassage.localScale = _worldPassage.localScale = Vector3.one;
            _returnPassage.localRotation = Quaternion.Euler(0, 180f, 0);
        }

        /// <summary>Project two real returnable regions using existing passive materials and one Core mill footprint.</summary>
        private void BuildHungerScenery()
        {
            bool mill = _game.Progression.EntryAct == 4;
            RenderSettings.ambientLight = new Color(.38f, .39f, .4f);
            RenderSettings.fogColor = new Color(.24f, .26f, .27f);
            RenderSettings.fogDensity = .009f;
            PlaceStreetGround(mill, Vector3.zero);
            var slate = Resources.Load<Material>("ARE/Borderland/RoughSlate");
            if (OpenWorldPilotRuntimeEnabled && _entryProfile && mill)
                BuildRoadTiles(RoadOffset - 34f, RoadOffset + 26f, -RoadOffset, 0f, slate);
            else if (OpenWorldPilotRuntimeEnabled && _entryProfile && _game.Progression.EntryAct == 3)
                BuildRoadTiles(PlaceVillageBorder(), 34f, 0f, 0f, slate);
            else
                BuildRoadTiles(-26f, 26f, 0f, 0f, slate);
            for (int side = -1; side <= 1; side += 2)
                for (int z = -24; z <= 24; z += 8)
                    ProjectRoadStone(ChapterShape(PrimitiveType.Cube, "AshRoad_Boundary", new Vector3(side * 28.5f, 1.2f, z),
                        new Vector3(1, 2.4f, 8), new Color(.26f, .28f, .27f), "AshStoneWall"), slate);
            _worldPassage = ChapterShape(PrimitiveType.Cylinder, "ARE_World_Passage",
                new Vector3(ArenaSimulation.PassageXmm * .001f, .03f, ArenaSimulation.PassageZmm * .001f),
                new Vector3(3.6f, .02f, 3.6f), mill ? new Color(.25f, .68f, .72f) : new Color(.82f, .56f, .28f));
            _returnPassage = ChapterShape(PrimitiveType.Cylinder, "ARE_Return_Passage", new Vector3(0, .03f, -24),
                new Vector3(3.6f, .02f, 3.6f), new Color(.58f, .62f, .69f));
            if (OpenWorldPilotRuntimeEnabled && _entryProfile && (mill || _game.Progression.EntryAct == 3))
                FitStreetPassages();
            PlaceStreetVerge(mill, Vector3.zero);
            if (!mill)
            {
                PlaceStreetMarker(Vector3.zero);
                return;
            }
            ChapterShape(PrimitiveType.Cube, "OldMill_House", new Vector3(10.5f, 3f, 5),
                new Vector3(7, 6, 11), new Color(.42f, .37f, .29f), "MillHouse");
            // Wheel lies inside the same solid footprint, so art never invents a collision boundary.
            var wheel = ChapterShape(PrimitiveType.Cube, "OldMill_Wheel", RefugeScenery.WheelHub,
                new Vector3(1.02f, 3.80f, 3.80f), new Color(.22f, .17f, .13f), "MillWheel");
            _refugeFlora.DressMill(wheel);
            ChapterShape(PrimitiveType.Cube, "OldMill_Medical_Supplies", new Vector3(-4, .3f, -2),
                new Vector3(1.2f, .6f, .8f), new Color(.54f, .43f, .3f), "AshCrate");
            for (int i = 0; i < 3; i++)
            {
                ChapterShape(PrimitiveType.Cube, "OldMill_Bed_" + i, new Vector3(-4 - i * 2.5f, .15f, 5),
                    new Vector3(1.5f, .3f, 2.4f), new Color(.55f, .52f, .44f));
                if (i >= 3 - _game.HungerShelterPatients)
                {
                    Transform patient = ChapterShape(PrimitiveType.Capsule, "OldMill_Patient_" + i,
                        new Vector3(-4 - i * 2.5f, .32f, 5), Vector3.one, new Color(.46f, .4f, .35f));
                    if (!PassiveArtVisuals.TryBindGrounded(patient, "MillPatient" + i, .32f))
                    {
                        patient.position += Vector3.up * .26f;
                        patient.localScale = new Vector3(.55f, .85f, .55f);
                        patient.rotation = Quaternion.Euler(90, 0, 0);
                    }
                }
            }
            ChapterShape(PrimitiveType.Cube, "OldMill_Torn_Bandage", new Vector3(-4, .32f, 5),
                new Vector3(.7f, .02f, .2f), new Color(.82f, .78f, .65f));
            float shortcutX = ArenaSimulation.MillShortcutXmm * .001f;
            float shortcutZ = ArenaSimulation.MillShortcutZmm * .001f;
            ChapterShape(PrimitiveType.Cube, "OldMill_Shortcut_Waymark", new Vector3(shortcutX, .8f, shortcutZ),
                new Vector3(.18f, 1.6f, .18f), new Color(.33f, .24f, .16f));
            ChapterShape(PrimitiveType.Cube, "OldMill_Shortcut_Plaque", new Vector3(shortcutX, 1.3f, shortcutZ),
                new Vector3(.9f, .34f, .16f), new Color(.64f, .49f, .29f));
            for (int i = 1; i <= 3; i++)
                ProjectRoadStone(ChapterShape(PrimitiveType.Cube, "OldMill_Shortcut_Paving", new Vector3(shortcutX + i * 1.6f, -.055f, shortcutZ),
                    new Vector3(1.45f, .1f, 1.4f), new Color(.4f, .38f, .34f)), slate);
        }
    }
}
