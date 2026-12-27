using AreArpg.Core;
using H = AreArpg.Core.HungerAction;

namespace AreArpg.UnityClient
{
    // One read-only projection for HUD, journal and map. No saved UI state and no interaction authority.
    internal readonly struct QuestGuide
    {
        internal readonly string Text;
        internal readonly int Count;
        internal readonly long X, Z, SecondX, SecondZ;
        internal QuestGuide(string text, int count=0, long x=0, long z=0, long secondX=0, long secondZ=0)
        {
            Text=text; Count=count; X=x; Z=z; SecondX=secondX; SecondZ=secondZ;
        }

        internal static QuestGuide Current(ArenaSimulation game, bool english)
        {
            var p=game.Progression;
            string L(string de,string en) => english ? en : de;
            QuestGuide Point(string de,string en,long x,long z) => new QuestGuide(L(de,en),1,x,z);
            QuestGuide Site(H action,string de,string en)
            {
                return game.TryGetStoryDestination(action,out long x,out long z,out _)
                    ? Point(de,en,x,z) : new QuestGuide(L(de,en));
            }
            QuestGuide Exit(bool north,string de,string en)
            {
                if (game.LootOnGround) return new QuestGuide(L("Sammle die Beute vor dem Aufbruch ein.","Collect the loot before leaving."));
                return Point(de,en,0,north ? ArenaSimulation.PassageZmm : ArenaSimulation.ReturnPassageZmm);
            }
            QuestGuide Idle() => new QuestGuide(L("Keine aktive Aufgabe.","No active quest."));
            if (game.GameOver) return Idle();
            if (game.InKilnYard || game.InRavenRefuge || game.InNordwechselRift || game.InJourney) return default;
            if (game.InCourt)
            {
                // Use the published strings when available. These are the asset-independent fallbacks.
                switch (p.SerachQuestObjective)
                {
                    case 0: return Point("Lies den Namen am zerbrochenen Nordgrab.","Read the name on the broken northern grave.",SerachQuestSites.NorthGraveXmm,SerachQuestSites.NorthGraveZmm);
                    case 1: return Point("Hole den ersten Erinnerungsfunken aus der Glockenwacht.","Collect the first memory ember from the bell guard.",SerachQuestSites.BellGuardXmm,SerachQuestSites.BellGuardZmm);
                    case 2:
                        if (!p.ChildChapelOpen) return Point("Öffne die versiegelte Tür der Kinderkapelle.","Open the sealed door of the children's chapel.",ChildChapel.DoorXmm,ChildChapel.DoorZmm);
                        return Point("Birg den Funken in der Kapelle.","Collect the ember inside the chapel.",SerachQuestSites.ChildChapelXmm,SerachQuestSites.ChildChapelZmm);
                    case 3: return Point("Birg den Funken am offenen Grab.","Collect the ember at the open grave.",SerachQuestSites.OpenGraveXmm,SerachQuestSites.OpenGraveZmm);
                    case 4: return Point("Kehre zu Serach an der Laterne zurück.","Return to Serach by the lantern.",CourtLore.SerachXmm,CourtLore.SerachZmm);
                    default: return default;
                }
            }
            int act=p.EntryAct;
            if (act<2) return default;
            if (p.HungerStage==0) return Idle();
            if (game.InsidePlace!=VillagePlace.None)
                return Point("Verlasse das Gebäude zum Dorf.","Leave the building for the village.",VillagePlaceLayout.RoomDoorXmm(game.InsidePlace),VillagePlaceLayout.RoomDoorZmm(game.InsidePlace));
            var c=p.Investigation;
            var w=p.Woodland;
            var f=p.Freight;
            var r=p.Rattler;
            bool reportBrand=r.BrandExamined && !r.Reported;
            QuestGuide ToIlyan() => Exit(false,"Kehre zu Ilyan ins Dorf zurück.","Return to Ilyan in the village.");
            if (game.InDungeon)
            {
                var dungeon=p.Dungeon;
                var floor=dungeon.Current;
                var layout=floor.Layout;
                if (!floor.Cleared && layout.HasKey && !floor.KeyTaken)
                    return Point("Hole den Schlüssel für den Nordsaal.","Collect the key to the north hall.",layout.KeyXmm,layout.KeyZmm);
                if (dungeon.Depth==3 && r.Creature.IsDead && !r.BrandExamined)
                    return Site(H.InspectRoyalBrand,"Prüfe das Brandmal.","Inspect the brand.");
                if (!floor.Cleared) return default;
                if (dungeon.Depth==4 && layout.HasPedestal && !floor.PedestalSeen)
                    return Site(H.InspectEmberPedestal,"Untersuche den Sockel im Nordsaal.","Inspect the pedestal in the north hall.");
                if (game.LootOnGround) return new QuestGuide(L("Sammle die Beute ein.","Collect the loot."));
                if (dungeon.Depth==2 && !r.Active)
                    return !c.TraceFound
                        ? Site(H.InspectCryptTrace,"Prüfe den frischen Verband an der inneren Tür.","Inspect the fresh bandage at the inner door.")
                        : Site(H.OpenInnerDoor,"Öffne den Riegel der inneren Tür.","Open the bolt on the inner door.");
                if (dungeon.Depth<=2 && reportBrand) return ToIlyan();
                if (dungeon.Depth<=2 && game.DungeonForwardOpen)
                    return Exit(true,"Steige im Norden zur nächsten Ebene ab.","Take the northern stairs down.");
                if (dungeon.Depth==4 || dungeon.Depth==3 && !dungeon.BonusFloor && r.BrandExamined)
                    return Exit(false,"Nimm den Rückweg im Süden.","Take the southern way back.");
                return default;
            }
            bool investigating = p.SlateTrail >= SlateStage.Accepted && p.SlateTrail < SlateStage.Reception;
            if (act==2)
            {
                // The local hand-in follows the actual conversation. When both can be
                // reached, use the same precedence as StoryActions (FreightActions first).
                bool freightDue = f.EvidenceReady && !f.Reported;
                bool atMara = w.Active && freightDue &&
                    (game.TryGetWorldStorySite(H.ReportCubs,out _,out _,out _) ||
                     game.TryGetWorldStorySite(H.OrganizeCubProtection,out _,out _,out _) ||
                     game.TryGetWorldStorySite(H.CraftPeltArmor,out _,out _,out _));
                if (freightDue && (!atMara || game.TryGetWorldStorySite(H.ReportFreightEvidence,out _,out _,out _)))
                    return Site(H.ReportFreightEvidence,"Berichte Ilyan von der Transportspur.","Report the transport evidence to Ilyan.");
                if (w.Active && w.Choice==CubChoice.Spared && !w.ProtectionOrganized)
                    return w.CubsReported ? Site(H.OrganizeCubProtection,"Vereinbare mit Mara den Schutz der Jungen.","Arrange protection for the cubs with Mara.")
                        : Site(H.ReportCubs,"Berichte Mara von den verschonten Jungen.","Tell Mara about the spared cubs.");
                if (w.Active && w.Pelts==3)
                    return Site(H.CraftPeltArmor,"Bringe Mara die drei Felle für die Rüstung.","Bring Mara the three pelts for the armour.");
                if (reportBrand)
                    return Site(H.ReportRoyalBrand,"Berichte Ilyan vom Brandmal.","Tell Ilyan about the brand.");
                if (c.Active && c.TraceFound && !c.Reported)
                    return Site(H.ReportCrypt,"Berichte Ilyan von der Spur in der Krypta.","Tell Ilyan about the trace in the crypt.");
                if (investigating && game.ActiveResourceLand == null && !p.OpenWorldPilotTransit.HasValue)
                    return Point("Betritt das Ressourcenland am Ostweg.", "Enter the resource lands along the eastern path.",
                        ResourceLandExpedition.EntranceXmm, ResourceLandExpedition.EntranceZmm);
                if ((r.Reported && !w.Active) || f.Reported) return Idle();
            }
            if (act==10 && game.InAschenzoll)
            {
                if (investigating && p.PilotNorthVisit.HasValue && !p.PilotHiddenFjordVisit.HasValue)
                {
                    var route = p.PilotNorthVisit.Value;
                    if (route.Returning) return new QuestGuide(L("Kehre ins Ressourcenland zurück.", "Return to the resource lands."));
                    return Point("Kehre ins Ressourcenland zurück.", "Return to the resource lands.",
                        OpenWorldPilotSpokeGeometry.LocalArrivalX(route.Spoke), OpenWorldPilotSpokeGeometry.LocalArrivalZ(route.Spoke));
                }
                if (investigating && !p.PilotNorthVisit.HasValue)
                    return Point("Kehre durch den Wald ins Dorf zurück.", "Return to the village through the forest.",0,-18000);
                if (f.Reported && !((w.Choice==CubChoice.Spared && !w.ProtectionOrganized) || w.Pelts==3)) return Idle();
                if (f.EvidenceReady)
                {
                    string who=f.Reported ? "Mara" : "Ilyan";
                    var visit=p.PilotNorthVisit;
                    if (visit.HasValue)
                    {
                        if (visit.Value.Returning) return new QuestGuide(L("Kehre zu "+who+" zurück.","Return to "+who+"."));
                        var spoke=visit.Value.Spoke;
                        return Point("Nimm den Rückweg zu "+who+".","Take the return route to "+who+".",OpenWorldPilotSpokeGeometry.LocalArrivalX(spoke),OpenWorldPilotSpokeGeometry.LocalArrivalZ(spoke));
                    }
                    return Point("Kehre durch den Wald zu "+who+" zurück.","Return through the forest to "+who+".",0,-18000);
                }
                if ((f.Clues&1)==0) return Site(H.InspectFreightNotice,"Lies den Aushang im Süden.","Read the notice in the south.");
                if ((f.Clues&2)==0) return Site(H.InspectFreightCage,"Untersuche den Käfig vom östlichen Fußweg aus.","Inspect the cage from the eastern footpath.");
                if ((f.Clues&4)==0) return Site(H.ReadFreightManifest,"Lies den Frachtbeleg am Pult.","Read the freight manifest at the desk.");
                if (f.Choice==FreightChoice.Undecided)
                    return Site(H.SecureFreight,"Am Pult die Fracht festsetzen oder freigeben.","Secure or release the shipment at the desk.");
                if (f.Choice==FreightChoice.Secured)
                    return Site(H.TakeFreightOriginal,"Nimm den Originalbeleg vom Pult.","Take the original manifest from the desk.");
                if (f.MotionTicks<FreightState.JourneyTicks)
                    return Point("Folge dem Käfig auf dem Fußweg.","Follow the moving cage along the footpath.",FreightState.CargoX,f.CargoZ);
                return Site(H.InspectFreightArrival,"Prüfe die Sendung an der oberen Rampe.","Inspect the shipment at the upper ramp.");
            }
            if (w.Active && (act<=4 || act==8 || act==9))
            {
                bool home=investigating || f.EvidenceReady && !f.Reported || w.Choice==CubChoice.Spared && !w.ProtectionOrganized || w.Pelts==3;
                if (act==9)
                {
                    if (!w.CubsInspected) return Site(H.InspectCubs,"Untersuche das Nest.","Inspect the nest.");
                    if (w.Choice==CubChoice.Undecided) return Site(H.SpareCubs,"Entscheide über die Jungen.","Decide the fate of the cubs.");
                    return Point("Kehre in den Wald zurück.","Return to the forest.",0,-18000);
                }
                if (f.Reported && !home) return Idle();
                if (act==8) return home ? Point("Kehre zur Mühle zurück.","Return to the mill.",0,-48000)
                    : Point("Folge dem Waldweg nach Aschenzoll.","Follow the forest road to Aschenzoll.",0,48000);
                if (home) return Exit(false,"Kehre ins Dorf zurück.","Return to the village.");
                if (act==4) return Point("Nimm den westlichen Waldweg.","Take the western forest road.",ArenaSimulation.MillForestXmm,ArenaSimulation.MillForestZmm);
                return Exit(true,"Folge dem Nordweg zur Mühle.","Follow the northern road to the mill.");
            }
            if (p.HungerStage==1)
                return act==3 ? Site(H.InspectTrail,"Untersuche den Verband am Wegzeichen.","Inspect the bandage on the waymark.")
                    : Exit(true,"Nimm den Nordweg zur Aschestraße.","Take the north road to Ash Road.");
            if (p.HungerStage==2)
                return act==4 ? Site(H.InspectShelter,"Prüfe das Verbandszeug westlich des Wegs.","Inspect the medical supplies west of the path.")
                    : Exit(true,"Folge dem Nordweg zur alten Mühle.","Follow the road north to the old mill.");
            if (p.HungerStage==3 && p.SupplyChoice==HungerChoice.Undecided)
            {
                if (act!=2) return Exit(false,"Kehre ins Dorf zurück.","Return to the village.");
                var a=Site(H.Protect,"Sprich mit Ilyan.","Speak to Ilyan.");
                var b=Site(H.Reveal,"Sprich mit Mara.","Speak to Mara.");
                if (a.Count==0 && b.Count==0) return new QuestGuide(L("Warte auf ein Gespräch über die Vorräte.","Wait to discuss the supplies."));
                if (a.Count==0) return b;
                if (b.Count==0) return a;
                return new QuestGuide(L("Besprich die fehlenden Vorräte mit Ilyan oder Mara.","Discuss the missing supplies with Ilyan or Mara."),2,a.X,a.Z,b.X,b.Z);
            }
            if (p.HungerStage==3)
                return act==4 ? Site(H.InspectBeds,"Untersuche die verlassenen Betten.","Examine the abandoned beds.")
                    : Exit(true,"Kehre zur Mühle zurück.","Return to the mill.");
            if (act==5 && c.Active)
            {
                if (reportBrand) return ToIlyan();
                if (c.Approach!=SealApproach.Undecided)
                    return Exit(true,"Steige im Norden in die Krypta hinab.","Enter the crypt to the north.");
                if ((c.Clues&1)==0) return Site(H.StoreBandage,"Prüfe den Verband im Westen.","Inspect the bandage to the west.");
                if ((c.Clues&2)==0) return Site(H.StoreTracks,"Untersuche die Schleifspur im Südosten.","Examine the drag marks to the southeast.");
                if ((c.Clues&4)==0) return Site(H.InspectSeal,"Untersuche das Siegel im Norden.","Examine the seal to the north.");
                return Site(H.OpenDungeonSeal,"Das Siegel vorsichtig öffnen oder gewaltsam brechen.","Open the seal carefully or break it by force.");
            }
            if (act==6 && !c.TraceFound)
                return Site(H.InspectCryptTrace,"Prüfe den frischen Verband an der inneren Tür.","Inspect the fresh bandage by the inner door.");
            if (act==6 && !r.Active)
                return Site(H.OpenInnerDoor,"Prüfe den Riegel der inneren Tür.","Examine the bolt on the inner door.");
            if (act==7 && r.Creature.IsDead && !r.BrandExamined)
                return Site(H.InspectRoyalBrand,"Prüfe das Brandmal.","Inspect the brand.");
            if (act>=3 && act<=7 && (reportBrand || c.TraceFound && !c.Reported && !r.Active))
                return ToIlyan();
            if (act<=4 && !r.Reported) return Exit(true,"Folge dem Nordweg zum Speicher.","Follow the northern path to the storehouse.");
            if (r.Reported && !w.Active) return Idle();
            return default;
        }
    }
}
