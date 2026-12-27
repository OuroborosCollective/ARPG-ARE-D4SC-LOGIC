using System;
using System.Globalization;

namespace AreArpg.Core
{
    public enum HungerChoice { Undecided = 0, Reveal = 1, Protect = 2, Replace = 3 }
    public enum HungerAction { HearIlyan = 0, InspectTrail = 1, InspectShelter = 2, Reveal = 3, Protect = 4, Replace = 5, InspectBeds = 6, StoreBandage = 7, StoreTracks = 8, InspectSeal = 9, OpenSeal = 10, BreakSeal = 11, InspectCryptTrace = 12, ReportCrypt = 13, OpenInnerDoor = 14, ToggleSneak = 15, InspectRoyalBrand = 16, ReportRoyalBrand = 17, OpenDungeonSeal = 18, BreakDungeonSeal = 19, OpenWestChest = 20, OpenEastChest = 21, BeginDungeonRun = 22, AcceptTransportLead = 23, ForestChest0 = 24, ForestChest1 = 25, ForestChest2 = 26, ForestChest3 = 27, InspectCubs = 28, SpareCubs = 29, SkinCubs = 30, ReportCubs = 31, OrganizeCubProtection = 32, CraftPeltArmor = 33, InspectFreightNotice = 34, InspectFreightCage = 35, ReadFreightManifest = 36, SecureFreight = 37, ReleaseFreight = 38, TakeFreightOriginal = 39, InspectFreightArrival = 40, ReportFreightEvidence = 41, ClaimRegionalRelic = 42, ReadCourtTrace = 43, OpenKilnGate = 44, BreakKilnVase = 45, InspectEmberPedestal = 46, OpenVaultChest = 47, LeaveImmergruen = 48, DefyImmergruenCurfew = 49, BuyImmergruenLicence = 50 }

    public sealed partial class CharacterProgression
    {
        /// <summary>Monotonic, authored clues: unknown, Ilyan, road, shelter, missing patients.</summary>
        public int HungerStage { get; private set; }
        public HungerChoice SupplyChoice { get; private set; }
        public bool EntryFromNorth { get; private set; }

        /// <summary>Advance exactly one discovered clue; no reward or second inventory is created.</summary>
        internal void DiscoverHungerClue() { HungerStage++; }

        /// <summary>Record the first resolved supply decision after its real local transaction.</summary>
        internal void ChooseHungerSupply(HungerChoice choice) { SupplyChoice = choice; }

        /// <summary>Change only the cloned entry checkpoint for a validated adjacent passage.</summary>
        internal void TravelHunger(int act, bool fromNorth) { if(act!=10)SetPilotNorthVisit(null); if(act!=2)SetPilotParkedJourney(false); ClearStreetStep(); RegionalPose = "-"; EntryAct = act; Wayside.Reset(); EntryFromNorth = fromNorth; Road.ResumePlayer = false; Investigation.RestartPlayer(); Woodland.RestartPlayer(); if (act >= 5 && act <= 7) Investigation.Active = true; if (act == 2) ArriveInVillage(); }

        // Story gates are also used when the region network is projected after a return to the village.
        internal bool CanAdvanceHungerFrom(int act)
        {
            switch (act)
            {
                case 2: return HungerStage >= 1;
                case 3: return HungerStage >= 2;
                case 4: return HungerStage == 4;
                case 5: return Investigation.Approach != SealApproach.Undecided;
                case 6: return Rattler.Active;
                default: return false;
            }
        }

        /// <summary>AC9 leaves every unused AC8/legacy profile byte-stable until the first story action.</summary>
        private string HungerToken()
        {
            return "1," + EntryAct.ToString(CultureInfo.InvariantCulture) + "," + (EntryFromNorth ? "1" : "0") +
                "," + HungerStage.ToString(CultureInfo.InvariantCulture) + "," + ((int)SupplyChoice).ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>Reject impossible paths and noncanonical numbers even under a valid checksum.</summary>
        private static bool ReadHungerToken(string text, out int act, out bool north, out int stage, out HungerChoice choice, bool extended = false, bool rattler = false, bool woodland = false)
        {
            act = 0; north = false; stage = 0; choice = HungerChoice.Undecided;
            string[] f = text.Split(',');
            if (f.Length != 5 || f[0] != "1" || f[2].Length != 1 || f[3].Length != 1 || f[4].Length != 1) return false;
            bool rift = woodland && f[1] == NordwechselAct.ToString(CultureInfo.InvariantCulture);
            if (rift) act = NordwechselAct;
            else if (woodland && f[1] == "10") act = 10;
            else if (f[1].Length == 1 && f[1][0] >= '2' && f[1][0] <= '9') act = f[1][0] - '0';
            else return false;
            stage = f[3][0] - '0'; int decision = f[4][0] - '0';
            if ((!rift && act > (woodland ? 10 : rattler ? 7 : extended ? 6 : 4)) || (rift && f[2] != "0") || (f[2] != "0" && f[2] != "1") || stage < 1 || stage > 4 ||
                decision < 0 || decision > 3 || (act == 4 && (stage < 2 || (f[2] == "1" && (!extended || stage != 4)))) ||
                (act >= 5 && stage != 4) || (act == 6 && !rattler && f[2] == "1") ||
                (stage < 3 && decision != 0) || (stage == 4 && decision == 0)) return false;
            north = f[2] == "1"; choice = (HungerChoice)decision;
            return true;
        }
    }

    public sealed partial class ArenaSimulation
    {
        public const long ReturnPassageZmm = -24000L;
        /// <summary>The ash road's paving reaches this far to each side of its centre line.</summary>
        public const long AshRoadPavingHalfWidthMm = 2500L;
        /// <summary>
        /// The way marker that carries the bandage stands beside the paving, not on the road (issue #305): the centre of
        /// its post and half the post's width.
        /// </summary>
        public const long AshRoadTrailMarkerXmm = 2600L;
        public const long AshRoadTrailMarkerHalfWidthMm = 90L;
        /// <summary>Where the hero examines the bandage: the cloth hangs from the marker towards the road.</summary>
        public const long AshRoadBandageXmm = 2350L;
        public const long AshRoadBandageZmm = -2000L;
        /// <summary>The marker stands off the road, so the hero reads it from the road: further than he reaches to a person.</summary>
        public const long AshRoadTrailReachMm = 3000L;
        public const long MillShortcutXmm = -14500L;
        public const long MillShortcutZmm = 14400L;
        public bool AtReturnPassage { get { return !InJourney && !InWoodlandRegion && !InNordwechselRift && Progression.EntryAct >= 3 &&
            DistanceSquared(PlayerXmm, PlayerZmm, 0, ReturnPassageZmm) <= FixedMath.Square(PassageRadiusMm); } }
        public bool AtAnyPassage { get { return AtNordwechsel || AtJourneyPassage || AtWoodlandPassage || AtWorldPassage || AtReturnPassage || AtVillageCourtGate; } }
        public bool CanTakeMillShortcut => !InJourney && Progression.EntryAct == 4 && Progression.HungerStage == 4 &&
            !GameOver && !LootOnGround &&
            DistanceSquared(PlayerXmm, PlayerZmm, MillShortcutXmm, MillShortcutZmm) <= FixedMath.Square(PassageRadiusMm);

        /// <summary>The optional footpath returns to the existing village checkpoint after the beds have been inspected.</summary>
        public ArenaSimulation TryTraverseMillShortcut()
        {
            if (!CanTakeMillShortcut || !TryCopyProgressionForTravel(out var next))
                return null;
            next.TravelHunger(2, fromNorth: true);
            return PreparePassageArrival(new ArenaSimulation(_runSeed, next, CryptDepth, _lootCatalog, _journeyMaps));
        }

        /// <summary>Authored shelter encounter: one patient is missing on the return visit, on every supply branch.</summary>
        public int HungerShelterPatients { get { return Progression.EntryAct != 4 ? 0 :
            Progression.SupplyChoice == HungerChoice.Undecided ? 3 : 2; } }
        public bool HungerForwardOpen { get { return InNordwechselRift ? CryptCleared && !LootOnGround : InJourney ? JourneyForwardOpen : InWoodlandRegion ? false : InDungeon ? DungeonForwardOpen : Progression.CanAdvanceHungerFrom(Progression.EntryAct); } }

        /// <summary>Return edges remain open; forward edges require the clue in the actual region.</summary>
        private ArenaSimulation TraverseHunger(bool backwards)
        {
            if (InDungeon) return TraverseDungeon(backwards);
            if (GameOver || LootOnGround || (backwards ? Progression.EntryAct < 3 : !HungerForwardOpen)) return null;
            if (!TryCopyProgressionForTravel(out var next)) return null;
            if (Progression.EntryAct == 5 && !backwards && next.Dungeon.Active && next.Dungeon.NeedsNewRun)
            {
                next.Dungeon.NextRun(); next.Rattler.RestartDungeonRun();
            }
            next.TravelHunger(Progression.EntryAct + (backwards ? -1 : 1), backwards);
            return new ArenaSimulation(_runSeed, next, CryptDepth, _lootCatalog, _journeyMaps);
        }

        public const long MillShelterPostHalfWidthMm = 120;

        /// <summary>One authored layout supplies both collision and the four visible shelter supports.</summary>
        public static void MillShelterPost(int index, out long x, out long z)
        {
            if (index < 0 || index >= 4) throw new ArgumentOutOfRangeException(nameof(index));
            x = index % 2 == 0 ? -10500 : -2500;
            z = index < 2 ? 2900 : 7200;
        }

        /// <summary>Mill and shelter footprints are integer Core geometry, including player clearance.</summary>
        public static bool CanStandInHungerRegion(int act, long x, long z)
        {
            if (act != 4) return true;
            if (Math.Abs(x - 10500L) <= 3500L + PlayerRadiusMm &&
                Math.Abs(z - 5000L) <= 5500L + PlayerRadiusMm) return false;
            for (int i = 0; i < 4; i++)
            {
                MillShelterPost(i, out long px, out long pz);
                if (Math.Abs(x - px) <= MillShelterPostHalfWidthMm + PlayerRadiusMm &&
                    Math.Abs(z - pz) <= MillShelterPostHalfWidthMm + PlayerRadiusMm) return false;
            }
            return true;
        }

        /// <summary>Require actual conscious, nonhostile local contact; offscreen NPCs learn nothing.</summary>
        private NpcAgent HungerContact(int id)
        {
            var npc = Npcs.Find(n => n.Id == id);
            return npc != null && npc.Memory.Health > 0 && npc.InteractionCooldownTicks == 0 &&
                npc.Mood != NpcDisposition.Hostile &&
                DistanceSquared(PlayerXmm, PlayerZmm, npc.Xmm, npc.Zmm) <= FixedMath.Square(NpcInteractionRadiusMm) &&
                EntryWorldLayout.HasSight(PlayerXmm, PlayerZmm, npc.Xmm, npc.Zmm) ? npc : null;
        }

        /// <summary>Apply one versioned story action at its real location; repeated requests cannot duplicate effects.</summary>
        public SocialResult ActOnHunger(HungerAction action)
        {
            if (action == HungerAction.ClaimRegionalRelic) return ClaimRegionalRelic();
            if (action == HungerAction.ReadCourtTrace) return ReadCourtTrace(); // reading changes no rule and is not a story deed
            if (action == HungerAction.OpenKilnGate) return OpenKilnGate(); // the Brennerhof keeps its own state, no story deed
            if (action == HungerAction.BreakKilnVase) return BreakKilnVase();
            // Torschluss in Immergrün: gate choices, not story deeds.
            if (action == HungerAction.LeaveImmergruen || action == HungerAction.DefyImmergruenCurfew || action == HungerAction.BuyImmergruenLicence) return ActOnImmergruenGate(action);
            var result=ActOnHungerCore(action);
            if(result.Accepted)RememberStoryAction(action);
            return result;
        }
        private SocialResult ActOnHungerCore(HungerAction action)
        {
            if (InCourt || InKilnYard) return new SocialResult();
            if (InJourney) return action==HungerAction.OpenWestChest?OpenJourneyChest(0):action==HungerAction.OpenEastChest?OpenJourneyChest(1):
                action==HungerAction.OpenVaultChest?OpenJourneyChest(JourneyCaveLayout.SideChamberChestIndex):new SocialResult();
            if (action == HungerAction.InspectEmberPedestal) return ActOnDungeon(action); // bonus floor (#188), before the freight range
            if (action == HungerAction.OpenVaultChest) return ActOnDungeon(action); // chest of the burial vault, before the freight range
            if (action >= HungerAction.InspectFreightNotice) return ActOnFreight(action);
            if (action >= HungerAction.AcceptTransportLead) return ActOnWoodland(action);
            if (action >= HungerAction.OpenDungeonSeal && action <= HungerAction.BeginDungeonRun) return ActOnDungeon(action);
            if (action >= HungerAction.OpenInnerDoor && action <= HungerAction.ReportRoyalBrand) return ActOnRattler(action);
            if (action >= HungerAction.StoreBandage) return ActOnInvestigation(action);
            var result = new SocialResult { Text = "Hier gibt es dafuer noch keinen neuen Hinweis." };
            if (GameOver || Progression.EntryAct < 2 || Progression.EntryAct > 4) return result;
            int stage = Progression.HungerStage;
            NpcAgent contact = null;
            if (action == HungerAction.HearIlyan && Progression.EntryAct == 2 && stage == 0)
            {
                if (ArrivalScenePending) { result.Text = ListenFirst; return result; }
                contact = HungerContact(0);
                if (contact == null) { result.Text = "Sprich direkt mit Ilyan, wenn er ansprechbar ist."; return result; }
                Progression.DiscoverHungerClue();
                result.Text = "Ilyan: Ich bringe Verwundeten heimlich Essen. Folge der Aschestrasse zur alten Muehle.";
            }
            else if (action == HungerAction.InspectTrail && TryGetWorldStorySite(action, out _, out _, out _))
            {
                Progression.DiscoverHungerClue();
                result.Text = "Ein Verband haengt am Wegzeichen. Fussspuren fuehren nach Norden zur Muehle.";
            }
            else if (action == HungerAction.InspectShelter && Progression.EntryAct == 4 && stage == 2 &&
                DistanceSquared(PlayerXmm, PlayerZmm, -4000, -2000) <= FixedMath.Square(NpcInteractionRadiusMm))
            {
                Progression.DiscoverHungerClue();
                result.Text = "Verbandszeug und Essensreste belegen Ilyans Hilfe. Kehre zurueck: offenlegen, schuetzen oder Vorrat ersetzen.";
            }
            else if (action >= HungerAction.Reveal && action <= HungerAction.Replace && Progression.EntryAct == 2 &&
                stage == 3 && Progression.SupplyChoice == HungerChoice.Undecided)
            {
                contact = HungerContact(action == HungerAction.Protect ? 0 : SocialLedger.MaraNpcId);
                if (contact == null) { result.Text = "Diese Entscheidung braucht ein direktes Gespraech mit Ilyan bzw. Mara."; return result; }
                if (action == HungerAction.Replace)
                {
                    int missing = SocialLedger.CampCapacity - Progression.Social.CampProvisions;
                    if (Progression.Social.Provisions < missing)
                    { result.Text = "Zum Auffuellen fehlen dir Rationen. Kosten: " + missing + ". Nichts wurde verbraucht."; return result; }
                    for (int i = 0; i < missing; i++) Progression.Social.DonateCampRation(SocialLedger.MaraNpcId);
                    RecordCampRefill();
                    Progression.ChooseHungerSupply(HungerChoice.Replace);
                    result.Text = "Das Lager ist versorgt. Mara kennt Ilyans Geheimnis nicht. Kehre zum Verletztenlager zurueck.";
                }
                else if (action == HungerAction.Protect)
                {
                    contact.Memory.Record(NpcAction.Help, 0);
                    Progression.ChooseHungerSupply(HungerChoice.Protect);
                    result.Text = "Ilyan dankt dir fuer dein Schweigen. Der Fehlbestand bleibt. Kehre zum Verletztenlager zurueck.";
                }
                else
                {
                    contact.Memory.Record(NpcAction.Greet, 0);
                    Progression.ChooseHungerSupply(HungerChoice.Reveal);
                    result.Text = "Du berichtest Mara von Ilyans Hilfe. Sie weiss es jetzt; Dorn wurde nicht informiert. Kehre zur Muehle zurueck.";
                }
            }
            else if (action == HungerAction.InspectBeds && Progression.EntryAct == 4 && stage == 3 &&
                Progression.SupplyChoice != HungerChoice.Undecided &&
                DistanceSquared(PlayerXmm, PlayerZmm, -4000, 5000) <= FixedMath.Square(NpcInteractionRadiusMm))
            {
                Progression.DiscoverHungerClue();
                // The mill quest is now complete; Orsel trusts the player, teaches her craft and the village grows.
                Progression.Village.UnlockOrselTeaches(Progression);
                CompleteMainQuest();
                // Orsel's healing course opens already after the camp; this only promises what the game holds.
                result.Text = "Eine Lagerstatt ist leer. Die anderen berichten von weiteren Vermissten. Verband und Schleifspuren weisen zum alten Speicher. " +
                    "Orsel nickt dir zu: Ab jetzt nimmt sie auch Verletzte aus dem Dorf auf." +
                    (Progression.Healing.Learned ? "" : " Ihre Heilkunst zeigt sie dir, wenn du ihr hilfst.");
            }
            else return result;
            if (contact != null)
            {
                contact.InteractionCooldownTicks = 10;
                result.SpeakerId = contact.Id;
                result.Speech = action == HungerAction.HearIlyan ? SpeechLine.IlyanSecret :
                    action == HungerAction.Protect ? SpeechLine.IlyanProtected :
                    action == HungerAction.Replace ? SpeechLine.SuppliesReplaced : SpeechLine.MaraInformed;
            }
            result.Accepted = true;
            return result;
        }

        // Index into the published Nordwechsel quest. Combat, drops and passage state stay in the Core.
        public int NordwechselObjectiveStage => !InNordwechselRift ? -1 : !CryptCleared ? 0 : LootOnGround ? 1 : 2;

        /// <summary>Readable objective derived only from persisted discoveries and the selected branch.</summary>
        public string HungerObjective
        {
            get
            {
                if (RiftFloor > 0) return RiftObjective();
                if (InNordwechselRift)
                    return NordwechselObjectiveStage == 0 ? "Besiege den Ember Warden und seine Wächter in der Glutklamm." :
                        NordwechselObjectiveStage == 1 ? "Sammle die Beute in der Glutklamm ein." : "Der nördliche Ausgang führt in die nächste Tiefe.";
                if (InDungeon) return DungeonObjective;
                if (InJourney) return JourneyObjective;
                if (Progression.Woodland.Active && Progression.EntryAct != 5 && Progression.EntryAct != 6 && Progression.EntryAct != 7) return WoodlandObjective;
                if (Progression.EntryAct == 5 && Progression.Dungeon.NeedsNewRun) return "Beim naechsten Abstieg beginnt ein neuer Dungeon-Run mit neuen Wegen, Gegnern und Beute. Deine Storyfortschritte bleiben erhalten.";
                switch (Progression.HungerStage)
                {
                    case 0: return "Ilyan verbirgt etwas. Sprich mit ihm in der Aschengrenze.";
                    case 1: return "Folge dem Nordweg. Untersuche das Wegzeichen auf der Aschestrasse.";
                    case 2: return "Die Spur fuehrt zur alten Muehle. Untersuche das Verbandszeug westlich des Weges.";
                    case 3: return Progression.SupplyChoice == HungerChoice.Undecided ?
                        "Kehre ins Dorf zurueck: Mara informieren, Ilyan schuetzen oder Maras Fehlbestand aus eigenem Proviant ersetzen." :
                        "Kehre zur Muehle zurueck. Untersuche die verlassenen Lagerstaetten nordwestlich des Weges.";
                    default: return InvestigationObjective;
                }
            }
        }
    }
}
