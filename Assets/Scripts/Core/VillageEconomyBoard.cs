using System;
using System.Collections.Generic;
using System.Globalization;

namespace AreArpg.Core
{
    /// <summary>
    /// The board counts locally owned stores. A messenger must actually return before any observation of the
    /// forest is shown. A dated report is never refreshed by opening the board or by a change in a distant source.
    /// </summary>
    public static class VillageBoard
    {
        /// <summary>Only locally knowable wood: this is not an inventory of the forest or of absent workers.</summary>
        public readonly struct WoodSupply
        {
            public bool Active { get; }
            public int FreeWood { get; }
            public long LocalReservedWood { get; }
            public long VisibleInboundWood { get; }
            /// <summary>One or more residents are away from the visible village. Their cargo is not reported.</summary>
            public bool HasUnobservedResidents { get; }

            internal WoodSupply(bool active, int freeWood, long localReservedWood, long visibleInboundWood, bool hasUnobservedResidents)
            {
                Active = active;
                FreeWood = freeWood;
                LocalReservedWood = localReservedWood;
                VisibleInboundWood = visibleInboundWood;
                HasUnobservedResidents = hasUnobservedResidents;
            }
        }

        /// <summary>
        /// Read the existing village wood store, local work commitments and only the incoming load already visible
        /// at the gate. Reserved and carried wood are not free stock. A resident beyond the visible village is
        /// unknown, never a forecast of delivery or of the forest's stock. No new observations or state are written.
        /// </summary>
        public static WoodSupply LocalWoodSupply(CharacterProgression p)
        {
            if (p == null) throw new ArgumentNullException(nameof(p));
            VillageEconomyState e = p.Economy;
            if (!e.Started) return default;
            long reserved = 0, inbound = 0;
            bool unobserved = false;
            var residents = e.Residents;
            for (int i = 0; i < residents.Count; i++)
            {
                VillageResidentState resident = residents[i];
                if (!resident.Walking && resident.Site == VillageSite.Village)
                {
                    reserved += resident.Held(VillageGood.Wood);
                    continue;
                }
                if (!VillageEconomyLayout.Seen(resident, out _))
                {
                    unobserved = true;
                    continue;
                }
                if (resident.Walking && resident.Destination == VillageSite.Village)
                    inbound += resident.Carried(VillageGood.Wood);
            }
            return new WoodSupply(true, e.Commons(VillageGood.Wood), reserved, inbound, unobserved);
        }

        /// <summary>Goods the player can carry to the village, in the order the board offers them.</summary>
        private static readonly VillageGood[] Gifts =
            { VillageGood.Wood, VillageGood.ThornBerry, VillageGood.Metal, VillageGood.Herb, VillageGood.WoodFrame, VillageGood.Bow };

        public static IReadOnlyList<VillageGood> GiftGoods { get { return Gifts; } }

        private static string N(int value) { return value.ToString(CultureInfo.InvariantCulture); }

        // A pure presentation formatter. The default Core callers retain exactly the previous German text.
        // No language state, extra observations or gameplay changes are introduced.
        private static string L(Func<string, string> translate, string text) => translate == null ? text : translate(text);
        private static string F(Func<string, string> translate, string template, params object[] args)
            => string.Format(CultureInfo.InvariantCulture, L(translate, template), args);

        /// <summary>The stores of the village: workshop, kitchen and the land around.</summary>
        public static List<string> StockLines(CharacterProgression p)
            => StockLines(p, null);

        public static List<string> StockLines(CharacterProgression p, Func<string, string> translate)
        {
            if (p == null) throw new ArgumentNullException(nameof(p));
            var lines = new List<string>();
            VillageEconomyState e = p.Economy;
            string camp = F(translate, "Maras Vorrat {0}/{1}", p.Social.CampProvisions, SocialLedger.CampCapacity);
            if (!e.Started) { lines.Add(camp); return lines; }
            lines.Add(L(translate, "Werkstatt: ") + Count(e, VillageGood.Wood, translate) + " · " + Count(e, VillageGood.WoodFrame, translate) + " · " + Count(e, VillageGood.Bow, translate) + " · " +
                Count(e, VillageGood.Axe, translate) + (e.Commons(VillageGood.BrokenAxe) > 0 ? " · " + Count(e, VillageGood.BrokenAxe, translate) : "") + " · " +
                Count(e, VillageGood.Metal, translate) + " · " + Count(e, VillageGood.ThornBerry, translate));
            lines.Add(L(translate, "Küche: ") + Count(e, VillageGood.Game, translate) + " · " + Count(e, VillageGood.Water, translate) + " · " + Count(e, VillageGood.Ration, translate) + " · " +
                Count(e, VillageGood.Hide, translate) + " · " + camp);
            lines.Add(ForestReport(e, translate));
            string field = e.Source(VillageSource.RipePlot) > 0 ? L(translate, "erntereif") : e.Source(VillageSource.CropTicks) > 0 ? L(translate, "wächst") : L(translate, "frei");
            lines.Add(F(translate, "Hausgarten ({0}): ", field) + Count(e, VillageGood.SeedGrain, translate) + " · " + Count(e, VillageGood.Grain, translate) + " · " +
                Count(e, VillageGood.Straw, translate) + " · " + Count(e, VillageGood.Compost, translate));
            lines.Add(L(translate, "Back- und Pflegestube: ") + Count(e, VillageGood.Flour, translate) + " · " + Count(e, VillageGood.Herb, translate) + " · " +
                Count(e, VillageGood.Leather, translate) + " · " + Count(e, VillageGood.Bandage, translate));
            lines.Add(L(translate, "Bau und Werkzeugpflege: ") + Count(e, VillageGood.Ore, translate) + " · " + Count(e, VillageGood.Stone, translate) + " · " + Count(e, VillageGood.Fitting, translate));
            if (p.Houses.Built(VillagePlace.SickRoom)) lines.Add(L(translate, "Krankenstube: Orsel pflegt die Verletzten im Dorf."));
            else if (p.Village.OrselTeachesUnlocked)
                lines.Add(e.ReportedMillHerbs < 0 ? L(translate, "Alte Mühle: Noch kein Bericht von Orsels Vorrat eingetroffen.") :
                    F(translate, "Alte Mühle · {0}: {1}/{2} Heilkräuter bei Orsel.", ReturningWitness(e.MillReporterOrdinal, e.MillReportTick, translate), e.ReportedMillHerbs, VillageEconomyRules.MillHerbCap));
            return lines;
        }

        private static string Count(VillageEconomyState e, VillageGood good, Func<string, string> translate)
        { return F(translate, "{0} {1}", L(translate, VillageEconomyRules.GoodName(good)), e.Commons(good)); }

        private static string ForestReport(VillageEconomyState e, Func<string, string> translate)
        {
            if (e.ForestReporterOrdinal == 0) return L(translate, "Umland: Noch kein Bericht vom Waldsaum eingetroffen.");
            return L(translate, "Waldsaum · ") + ReturningWitness(e.ForestReporterOrdinal, e.ForestReportTick, translate) + ": " +
                Reported(e, VillageSource.MatureTrees, "Nutzholz", translate) + " · " + Reported(e, VillageSource.Wildlife, "Wild", translate) + " · " +
                Reported(e, VillageSource.Berries, "Dornbeeren", translate) + " · " + Reported(e, VillageSource.Herbs, "Heilkräuter", translate) + " · " +
                Reported(e, VillageSource.SeedCrop, "Baumsaat", translate) + " · " + Reported(e, VillageSource.OreVein, "Erz", translate) + " · " +
                Reported(e, VillageSource.Rubble, "Stein", translate);
        }

        private static string ReturningWitness(int ordinal, ulong tick, Func<string, string> translate)
        {
            string day = (1UL + tick / WorldSkyClock.TicksPerDay).ToString(CultureInfo.InvariantCulture);
            return F(translate, "Rückkehrbericht von Bewohner {0}, beobachtet an Tag {1}", ordinal - VillageServicesState.BasePopulation + 1, day);
        }

        private static string Reported(VillageEconomyState e, VillageSource source, string name, Func<string, string> translate)
        {
            int level = e.ReportedSupply(source);
            return L(translate, name) + (level < 0 ? L(translate, " unbekannt") : level == 0 ? L(translate, " nicht verfügbar") : level == 1 ? L(translate, " knapp") : L(translate, " reichlich"));
        }

        /// <summary>Requests a player can read at the village. Remote stock levels and the health of absent people stay private.</summary>
        public static List<string> LocalNeeds(CharacterProgression p)
            => LocalNeeds(p, null);

        public static List<string> LocalNeeds(CharacterProgression p, Func<string, string> translate)
        {
            VillageEconomyState e = p.Economy;
            var needs = new List<string>();
            // The lots come first: somebody stands there and waits for the player.
            for (int i = 1; i <= VillagePlaceLayout.PlaceCount; i++)
            {
                var place = (VillagePlace)i;
                if (p.Houses.Built(place) || !VillageBuildRules.Offered(p, place)) continue;
                needs.Add(p.Houses.Stage(place) == BuildStage.Raising ?
                    F(translate, "{0} baut: {1}. Komm später wieder ins Dorf.", L(translate, VillageBuildRules.Asker(place)), L(translate, VillagePlaceLayout.Name(place))) :
                    F(translate, "{0} bittet am Bauplatz ({1}) um {2}.", L(translate, VillageBuildRules.Asker(place)), L(translate, VillagePlaceLayout.Name(place)), VillageBuildRules.MissingWords(p.Houses, place, translate)));
            }
            if (!e.Started)
            {
                needs.Add(L(translate, "Es fehlen freie Arbeitskräfte. Mit den Hauptaufträgen ziehen Bewohner ins Dorf."));
                return needs;
            }
            if (p.Social.CampProvisions < VillageEconomyRules.FoodTarget)
            {
                needs.Add(L(translate, "Mara braucht Nachschub. Jagd und Backstube liefern Rationen."));
                if (e.ReportedSupply(VillageSource.Wildlife) == 0)
                    needs.Add(L(translate, "Der letzte Rückkehrbericht meldet kein jagdbares Wild."));
                if (e.Commons(VillageGood.Bow) == 0 && e.Commons(VillageGood.Game) == 0)
                    needs.Add(L(translate, "An der Werkbank liegt kein freier Bogen. Die Dorftafel nimmt Bögen, Holzrahmen und Dornbeeren an."));
            }
            if (e.Commons(VillageGood.BrokenAxe) > 0 && e.Commons(VillageGood.Metal) == 0)
                needs.Add(L(translate, "In der Werkstatt wartet eine defekte Axt auf Metall. Ascheisen kannst du hier abgeben."));
            else if (e.Commons(VillageGood.Axe) == 0) needs.Add(L(translate, "Am Holzplatz liegt keine freie Axt."));
            if (e.ReportedSupply(VillageSource.MatureTrees) == 0)
                needs.Add(L(translate, "Im letzten Rückkehrbericht blieben nur Samenbäume. Die Forstpflege braucht Nachwuchs."));
            if (e.Commons(VillageGood.Water) == 0) needs.Add(L(translate, "Der Wasservorrat ist leer. Wasser wird am Dorfbrunnen geholt."));
            if (e.Source(VillageSource.RipePlot) > 0) needs.Add(L(translate, "Das Korn am Hausgarten ist reif für die Ernte."));
            if (e.Source(VillageSource.Soil) == 0) needs.Add(L(translate, "Der Hausgarten braucht Kompost aus Stroh und Wasser."));
            if (e.Source(VillageSource.Shelter) < VillageEconomyRules.ShelterCapacity)
                needs.Add(L(translate, "Für das Dach werden Holz, Stein und Beschlag gebraucht."));
            if (e.Source(VillageSource.Hearth) == 0) needs.Add(L(translate, "Die Feuerstelle braucht Brennholz."));
            if (p.Social.CampProvisions == SocialLedger.CampCapacity && e.Commons(VillageGood.Ration) > 0)
                needs.Add(L(translate, "Maras Lager ist voll. Fertige Rationen warten in der Küche."));
            bool localInjury = false, needsWaterAtHome = false;
            foreach (VillageResidentState r in e.Residents)
                if (r.Site == VillageSite.Village && !r.Walking && !r.CanWork)
                {
                    localInjury = true;
                    needsWaterAtHome |= r.Thirst >= VillageEconomyState.DrinkThreshold;
                }
            bool sickRoom = p.Houses.Built(VillagePlace.SickRoom);
            if (localInjury) needs.Add(sickRoom ? L(translate, "Im Dorf ist jemand verletzt. Orsel pflegt in der Krankenstube.") : p.Village.OrselTeachesUnlocked ?
                L(translate, "Im Dorf ist jemand verletzt. Orsel hilft an der alten Mühle.") :
                L(translate, "Im Dorf ist jemand verletzt und braucht Ruhe und Versorgung zu Hause."));
            if (needsWaterAtHome) needs.Add(L(translate, "Eine verletzte Person am Haus braucht eine Kanne Wasser aus dem Dorfvorrat."));
            if (sickRoom && e.Commons(VillageGood.Herb) == 0) needs.Add(L(translate, "Orsel fehlen Heilkräuter in der Krankenstube."));
            else if (!sickRoom && p.Village.OrselTeachesUnlocked && e.ReportedMillHerbs == 0)
                needs.Add(F(translate, "{0}: Orsel fehlen Heilkräuter an der alten Mühle.", ReturningWitness(e.MillReporterOrdinal, e.MillReportTick, translate)));
            return needs;
        }

        public static string ResidentNotice(VillageResidentState r)
            => ResidentNotice(r, null);

        public static string ResidentNotice(VillageResidentState r, Func<string, string> translate)
        {
            if (r.Site == VillageSite.Village && !r.Walking) return ResidentLine(r, translate);
            if (r.Walking && r.Activity == VillageActivity.Resting && VillageEconomyLayout.Seen(r, out _))
                return F(translate, "Bewohner {0} wartet am Tor auf einen sicheren Weg.", r.Ordinal - VillageServicesState.BasePopulation + 1);
            return F(translate, "Bewohner {0} ist unterwegs.", r.Ordinal - VillageServicesState.BasePopulation + 1);
        }

        /// <summary>One line about a resident: what the person does, where, and whether hunger or an injury is in the way.</summary>
        public static string ResidentLine(VillageResidentState r)
            => ResidentLine(r, null);

        public static string ResidentLine(VillageResidentState r, Func<string, string> translate)
        {
            if (r == null) throw new ArgumentNullException(nameof(r));
            string what;
            if (r.Walking)
                what = r.Destination == VillageSite.Village ? L(translate, "ist auf dem Rückweg ins Dorf") :
                    r.Destination == VillageSite.Forest ? L(translate, "ist auf dem Weg in den Wald") : L(translate, "ist auf dem Weg zur Mühle");
            else
                switch (r.Activity)
                {
                    case VillageActivity.Sleeping: what = L(translate, "schläft"); break;
                    case VillageActivity.Eating: what = L(translate, "isst an Maras Lager"); break;
                    case VillageActivity.Drinking: what = L(translate, "trinkt am Dorfbrunnen"); break;
                    case VillageActivity.Resting: what = L(translate, "ruht sich aus"); break;
                    case VillageActivity.Recovering: what = r.Site == VillageSite.Mill ? L(translate, "wird an der Mühle gepflegt") : L(translate, "erholt sich"); break;
                    case VillageActivity.Working:
                        what = L(translate, VillageEconomyRules.WorkName(r.Work)) + (r.Site == VillageSite.Forest ? L(translate, " (im Wald)") : r.Site == VillageSite.Mill ? L(translate, " (an der Mühle)") : "");
                        break;
                    default: what = r.Site == VillageSite.Village ? L(translate, "hat gerade keine Arbeit") : L(translate, "wartet draußen"); break;
                }
            string state = !r.CanWork ? L(translate, ", verletzt") : r.Hunger >= VillageEconomyRules.EatHunger ? L(translate, ", hungrig") : "";
            if (r.Thirst >= VillageEconomyState.DrinkThreshold) state += L(translate, ", durstig");
            return F(translate, "Bewohner {0} {1}{2}.", r.Ordinal - VillageServicesState.BasePopulation + 1, what, state);
        }
    }
}
