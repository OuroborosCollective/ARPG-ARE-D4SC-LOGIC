using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using AreArpg.Core;

internal static class WildwoodFightTests
{
    // Owner-provisioned and gitignored: public CI has no Wildwood layout, the owner's checkout has it.
    private const string WildwoodLayoutPath = "Assets/Resources/ARE/ResourceLand/Wildwood.bytes";

    // Revision 8 (the slow tempo) writes v2; v1 holds a fight saved under the hero windups of revisions 1 to 7.
    private const string FightSection = "wildwood-watch.v2";
    private const string LegacyFightSection = "wildwood-watch.v1";

    private static ulong HashText(string payload)
    {
        ulong hash = 14695981039346656037UL;
        unchecked { foreach (byte value in Encoding.UTF8.GetBytes(payload)) { hash ^= value; hash *= 1099511628211UL; } }
        return hash;
    }

    private static string Encode(string text) => Convert.ToBase64String(Encoding.UTF8.GetBytes(text));

    /// <summary>Replace (value) or drop (null) one section of an AC22 container and rebuild its checksum, so a negative
    /// case checks only the fight's own rule.</summary>
    private static string WithSection(string container, string name, string value)
    {
        string[] f = container.Split('|');
        bool wrapped = f[0] == "AC22";
        var entries = (wrapped ? f.Skip(4).Take(f.Length - 5) : Enumerable.Empty<string>())
            .Where(e => !e.StartsWith(name + "=", StringComparison.Ordinal)).ToList();
        if (value != null) entries.Add(name + "=" + Encode(value));
        entries.Sort(StringComparer.Ordinal);
        string body = "AC22|1|" + (wrapped ? f[2] : Encode(container)) + "|" + entries.Count.ToString(CultureInfo.InvariantCulture) + "|" +
            string.Join("|", entries);
        return body + "|" + HashText(body).ToString("X16", CultureInfo.InvariantCulture);
    }

    private static string Join(int[] values) => string.Join(",", values.Select(v => v.ToString(CultureInfo.InvariantCulture)));

    /// <summary>Layout-free: the outing's fight section, its exact round trip and every load rule (runs in public CI).</summary>
    private static void SectionContract(Action<bool, string> require)
    {
        var progress = CharacterProgression.CreateEntryProfile();
        require(progress.EnterVillage(), "wildwood-watch-section-village-entry");
        string village = progress.SaveString();
        require(CharacterProgression.TryLoad(village, out var plain) && plain.SaveString() == village &&
            !plain.TryGetSection(FightSection, out _), "wildwood-watch-section-absent-without-outing");
        var home = ResourceLandExpedition.Watch[0];
        progress.ResourceLandRoute = new ResourceLandRouteState(false, home.HomeX + 1000, home.HomeZ, 0x2687, 69, 20000, 0);
        string parked = progress.SaveString();
        require(CharacterProgression.TryLoad(parked, out var routeOnly) && routeOnly.SaveString() == parked &&
            !routeOnly.TryGetSection(FightSection, out _) && routeOnly.WildwoodFight == null,
            "wildwood-watch-section-route-without-fight-byte-identical");

        // The unversioned watch section must not lose more life when the old hero had more.
        var veteran = CharacterProgression.CreateEntryProfile();
        require(veteran.UseCombatV2() && veteran.EnterVillage(), "wildwood-watch-legacy-wound-setup");
        veteran.EarnExperience(CharacterProgression.RequiredExperienceForLevel(110));
        for (int rank = 0; rank < 99; ++rank)
            if (!veteran.TrySpendMastery(MasteryPath.Vitality)) throw new InvalidOperationException("Wildwood veteran vitality");
        veteran.ResourceLandRoute = progress.ResourceLandRoute;
        int cap = CombatRules.MaximumHealth(veteran);
        int oldCap = CombatRules.PreviousHealth(veteran, veteran.NachtvesperPiecesWorn);
        require(cap == 2166 && oldCap == 3180, "wildwood-watch-legacy-wound-caps");
        foreach (int stored in new[] { cap - 1, cap, cap + 1, oldCap })
        {
            veteran.WildwoodFight = new WildwoodFightState(stored, 0x57494C44UL);
            int expected = Math.Min(cap, stored);
            require(CharacterProgression.TryLoad(veteran.SaveString(), out var resumed) &&
                resumed.WildwoodFight?.HeroHealth == expected, "wildwood-watch-legacy-wound-preserves-" + stored);
            string normalized = resumed.SaveString();
            require(CharacterProgression.TryLoad(normalized, out var reloaded) &&
                reloaded.WildwoodFight?.HeroHealth == expected && reloaded.SaveString() == normalized,
                "wildwood-watch-legacy-wound-idempotent-" + stored);
        }

        // Between two guards: no one engaged, one guard dead, one wounded. This is what a farm outing saves most often.
        int max = CombatRules.MaximumHealth(progress);
        var calm = new WildwoodFightState(max - 300, 0x57494C44UL);
        calm.Health[0] = 211; calm.Health[3] = 0;
        progress.WildwoodFight = calm;
        string between = progress.SaveString();
        require(progress.TryGetSection(FightSection, out var calmToken) && calmToken == calm.Token() &&
            CharacterProgression.TryLoad(between, out var calmLoad) && calmLoad.SaveString() == between &&
            calmLoad.WildwoodFight != null && calmLoad.WildwoodFight.Token() == calmToken && calmLoad.WildwoodFight.Active == -1,
            "wildwood-watch-section-idle-wounds-roundtrip");

        // Mid-fight: guard 0 announces its blow at the hero, who is two ticks into a committed roll.
        var fight = new WildwoodFightState(max - 137, 0x5EED5EED12345678UL)
        {
            Active = 0, X = home.HomeX + 500, Z = home.HomeZ, Windup = 3, AimX = home.HomeX + 1000, AimZ = home.HomeZ,
            Action = 2, ActionAge = 2, Stamina = 50, RegenDelay = 3, RollX = 6000, RollZ = 8000
        };
        fight.Health[0] = 211; fight.Health[3] = 0;
        progress.WildwoodFight = fight;
        string during = progress.SaveString();
        string token = fight.Token();
        string[] parts = token.Split('|');
        int[] v = parts[0].Split(',').Take(12).Select(t => int.Parse(t, CultureInfo.InvariantCulture)).ToArray();
        int[] hp = parts[1].Split(',').Select(t => int.Parse(t, CultureInfo.InvariantCulture)).ToArray();
        string rng = parts[2] + "|" + parts[3];
        require(v.Length == 12 && hp.Length == 6 && token.Length <= 240 && parts[0].EndsWith(",6000,8000", StringComparison.Ordinal),
            "wildwood-watch-section-token-shape-pins-six-guards");
        require(CharacterProgression.TryLoad(during, out var loaded) && loaded.SaveString() == during &&
            loaded.TryGetSection(FightSection, out var loadedToken) && loadedToken == token &&
            loaded.WildwoodFight.Token() == token, "wildwood-watch-section-mid-fight-roundtrip");
        require(CharacterProgression.TryLoad(WithSection(during, FightSection, token), out var resealed) &&
            resealed.SaveString() == during, "wildwood-watch-section-reseal-helper-is-neutral");

        // The longest recovery any guard of the watch holds (revision 8: the kind-2 guards' 18 ticks).
        int longestRecovery = ResourceLandExpedition.Watch.Max(g => CombatV2Rules.EnemyRecoveryTicks(MonsterRole.None, g.Kind));
        string Fields(Func<int[], int[]> edit, string roll = ",6000,8000", int[] health = null, string state = null) =>
            Join(edit((int[])v.Clone())) + roll + "|" + Join(health ?? hp) + "|" + (state ?? rng);
        int[] Set(int[] a, int i, int value) { a[i] = value; return a; }
        var rejected = new (string Label, string Token)[]
        {
            ("empty", ""),
            ("garbage", "wildwood"),
            ("three-parts", Join(v) + ",6000,8000|" + Join(hp) + "|" + parts[2]),
            ("over-240-chars", token + new string('0', 241 - token.Length)),
            ("five-guards", Fields(a => a, health: hp.Take(5).ToArray())),
            ("seven-guards", Fields(a => a, health: hp.Concat(new[] { 100 }).ToArray())),
            ("guard-over-maximum", Fields(a => a, health: hp.Select((h, i) => i == 1 ? ResourceLandExpedition.Watch[1].MaxHealth + 1 : h).ToArray())),
            ("guard-negative", Join(v) + ",6000,8000|-1," + string.Join(",", hp.Skip(1)) + "|" + rng),
            ("unknown-guard", Fields(a => Set(a, 1, 6))),
            ("active-below-minus-one", Fields(a => Set(a, 1, -2))),
            ("hero-dead", Fields(a => Set(a, 0, 0))),
            ("hero-over-maximum", Fields(a => Set(a, 0, max + 1))),
            ("windup-over-role-table", Fields(a => Set(a, 4, CombatV2Rules.EnemyWindupTicks(MonsterRole.None, 0) + 1))),
            ("cooldown-over-bound", Fields(a => Set(Set(Set(Set(a, 4, 0), 5, longestRecovery + 1), 6, 0), 7, 0))),
            ("cooldown-during-windup", Fields(a => Set(a, 5, 1))),
            ("unknown-action", Fields(a => Set(a, 8, 3), roll: "")),
            ("action-without-age", Fields(a => Set(Set(a, 8, 1), 9, 0), roll: "")),
            ("age-without-action", Fields(a => Set(a, 8, 0), roll: "")),
            ("roll-past-its-total", Fields(a => Set(a, 9, CombatV2Rules.Dodge.Total))),
            ("stamina-over-maximum", Fields(a => Set(a, 10, CombatV2Rules.StaminaMax + 1))),
            ("stamina-negative", Fields(a => Set(a, 10, -1))),
            ("regen-delay-over-bound", Fields(a => Set(a, 11, CombatV2Rules.StaminaRegenDelayTicks + 1))),
            ("roll-not-unit", Fields(a => a, roll: ",6000,7000")),
            ("roll-on-a-strike", Fields(a => Set(a, 8, 1), roll: ",6000,8000")),
            ("unknown-thirteenth-field", Fields(a => a, roll: ",6000")),
            ("guard-off-its-leash", Fields(a => Set(Set(Set(a, 2, home.HomeX + 8301), 6, home.HomeX + 8301 + 500), 7, home.HomeZ))),
            ("mansion-guard-on-forest-route", Fields(a => Set(Set(Set(Set(Set(a, 1, 5), 2, 467829), 3, 576717), 6, 467829), 7, 576717))),
            ("engaged-guard-already-dead", Fields(a => a, health: hp.Select((h, i) => i == 0 ? 0 : h).ToArray())),
            ("aim-out-of-reach", Fields(a => Set(a, 6, home.HomeX + 500 + (int)CombatV2Rules.EnemyImpactReachMm + 1))),
            ("aim-without-windup", Fields(a => Set(a, 4, 0))),
            ("idle-with-guard-position", Join(new[] { max - 300, -1, home.HomeX, home.HomeZ, 0, 0, 0, 0, 0, 0, 100, 0 }) + "|" + Join(hp) + "|" + rng),
            ("non-canonical-number", Join(v).Replace("," + v[4] + ",", ",0" + v[4] + ",") + ",6000,8000|" + Join(hp) + "|" + rng),
            ("lowercase-rng", Fields(a => a, state: rng.ToLowerInvariant())),
            ("zero-rng", Fields(a => a, state: "0000000000000000|0000000000000000")),
        };
        var route = progress.ResourceLandRoute.Value;
        require(WildwoodFightState.TryRead(token, route, progress, out _), "wildwood-watch-section-reader-accepts-written-token");
        foreach (var (label, bad) in rejected)
            require(bad != token && !WildwoodFightState.TryRead(bad, route, progress, out _) &&
                !CharacterProgression.TryLoad(WithSection(during, FightSection, bad), out _),
                "wildwood-watch-section-rejects-" + label);

        // Revision 8: a kind-2 guard (Wurzelwächter, Moorhenker) winds up eleven ticks and recovers eighteen. A fight
        // saved at those bounds loads; the reader's fixed limits of 9 and 11 would refuse every such save.
        var root = ResourceLandExpedition.Watch[2];
        require(root.Kind == 2 && !root.Mansion && CombatV2Rules.EnemyWindupTicks(MonsterRole.None, root.Kind) == 11 &&
            CombatV2Rules.EnemyRecoveryTicks(MonsterRole.None, root.Kind) == 18, "wildwood-watch-section-tempo-kind-two-guard-is-11-and-18");
        foreach (var (windup, cooldown) in new[] { (11, 0), (0, 18) })
        {
            var heavy = new WildwoodFightState(max - 137, 0x5EED5EED12345678UL)
            {
                Active = 2, X = root.HomeX, Z = root.HomeZ, Windup = windup, Cooldown = cooldown,
                AimX = windup > 0 ? root.HomeX + 500 : 0, AimZ = windup > 0 ? root.HomeZ : 0
            };
            progress.WildwoodFight = heavy;
            string swinging = progress.SaveString();
            require(WildwoodFightState.TryRead(heavy.Token(), route, progress, out var read) && read.Windup == windup && read.Cooldown == cooldown &&
                CharacterProgression.TryLoad(swinging, out var heavyLoad) && heavyLoad.SaveString() == swinging,
                "wildwood-watch-section-tempo-kind-two-guard-loads-windup-" + windup + "-cooldown-" + cooldown);
        }

        // Revision 8 moved the weight into the windups (unarmed: impact on the fourth tick instead of the third). A fight
        // saved by revision 7 (section v1) one tick after the strike landed must not land it a second time: it is read as
        // written, then the strike moves past the new impact tick, and the next save writes section v2 (review 2026-12-16).
        var unarmed = ResourceLandExpedition.HeroStrike(progress);
        require(progress.Equipment.Weapon == null && unarmed.Startup == 3 && unarmed.Total == 8,
            "wildwood-watch-section-legacy-setup-unarmed-strike-3-1-4");
        WildwoodFightState Strike(int age) => new WildwoodFightState(max - 137, 0x5EED5EED12345678UL)
        {
            Active = 0, X = home.HomeX + 500, Z = home.HomeZ, Cooldown = 10, Action = 1, ActionAge = age,
            Stamina = CombatV2Rules.StaminaMax - unarmed.Stamina, RegenDelay = 3
        };
        string LegacySave(int age)
        {
            progress.WildwoodFight = Strike(age);
            return WithSection(WithSection(progress.SaveString(), FightSection, null), LegacyFightSection, Strike(age).Token());
        }
        string landed = LegacySave(3);
        require(CharacterProgression.TryLoad(landed, out var afterImpact) && afterImpact.WildwoodFight != null &&
            afterImpact.WildwoodFight.Action == 1 && afterImpact.WildwoodFight.ActionAge == 4,
            "wildwood-watch-section-legacy-strike-after-its-impact-moves-past-the-new-impact");
        string migrated = afterImpact?.SaveString();
        require(migrated != null && migrated != landed && afterImpact.TryGetSection(FightSection, out var movedToken) &&
            movedToken == afterImpact.WildwoodFight.Token() && !afterImpact.TryGetSection(LegacyFightSection, out _) &&
            CharacterProgression.TryLoad(migrated, out var migratedLoad) && migratedLoad.SaveString() == migrated &&
            migratedLoad.WildwoodFight.ActionAge == 4, "wildwood-watch-section-legacy-fight-is-written-as-v2-by-the-next-save");
        require(CharacterProgression.TryLoad(LegacySave(2), out var beforeImpact) && beforeImpact.WildwoodFight.ActionAge == 2,
            "wildwood-watch-section-legacy-strike-before-its-impact-keeps-its-age");
        progress.WildwoodFight = Strike(3);
        string windingUp = progress.SaveString();
        require(progress.TryGetSection(FightSection, out _) && !progress.TryGetSection(LegacyFightSection, out _) &&
            CharacterProgression.TryLoad(windingUp, out var current) && current.SaveString() == windingUp &&
            current.WildwoodFight.ActionAge == 3, "wildwood-watch-section-revision-8-strike-before-its-impact-keeps-its-age");
        // Revision 7's unarmed strike ran six ticks: an older age was never written to v1, although revision 8 runs eight.
        require(!CharacterProgression.TryLoad(LegacySave(6), out _) && CharacterProgression.TryLoad(WithSection(windingUp, FightSection, Strike(6).Token()), out _),
            "wildwood-watch-section-legacy-rejects-a-strike-past-its-revision-7-total");
        require(!CharacterProgression.TryLoad(WithSection(windingUp, LegacyFightSection, Strike(3).Token()), out _),
            "wildwood-watch-section-rejects-both-revisions-at-once");
        require(!CharacterProgression.TryLoad(WithSection(village, LegacyFightSection, Strike(3).Token()), out _),
            "wildwood-watch-section-legacy-rejected-on-a-village-save");
        progress.WildwoodFight = fight;

        // The fight only exists inside an outing: a section without its route is refused, and the writer never emits one.
        require(!CharacterProgression.TryLoad(WithSection(during, "resource-land.v1", null), out _),
            "wildwood-watch-section-rejected-without-route");
        require(!CharacterProgression.TryLoad(WithSection(village, FightSection, token), out _),
            "wildwood-watch-section-rejected-on-a-village-save");
        progress.ResourceLandRoute = null;
        string orphan = progress.SaveString();
        require(!progress.TryGetSection(FightSection, out _) && orphan == village &&
            CharacterProgression.TryLoad(orphan, out var orphanLoad) && orphanLoad.SaveString() == village,
            "wildwood-watch-section-writer-drops-fight-without-route");
        progress.ResourceLandRoute = new ResourceLandRouteState(false, home.HomeX + 1000, home.HomeZ, 0x2687, 69, 20000, 0);
        progress.WildwoodFight = null;
        require(progress.SaveString() == parked && !progress.TryGetSection(FightSection, out _),
            "wildwood-watch-section-cleared-fight-restores-route-bytes");
    }

    /// <summary>Layout-free: owner decision 2026-12-09 (Meshy figures). Every Wildwood guard shows its own figure: the hooded Ashen
    /// Sentinel is the Grabenplünderer, the Abyssal Warden the Moorhenker and the Rustbound Sentinel the Hüter der Seitenkammer.
    /// Art keys are presentation only; names, posts and stats stay as they were.</summary>
    private static void WatchArtRoster(Action<bool, string> require)
    {
        var watch = ResourceLandExpedition.Watch;
        var art = new System.Collections.Generic.HashSet<string>();
        foreach (var guard in watch) art.Add(guard.Art);
        require(watch.Length == 6 && art.Count == 6, "wildwood-watch-six-distinct-figures");
        require(watch[1].Name == "Grabenplünderer" && watch[1].Art == "MeshyAshenSentinel" &&
            watch[4].Name == "Moorhenker" && watch[4].Art == "MeshyAbyssalWarden" &&
            watch[5].Name == "Hüter der Seitenkammer" && watch[5].Art == "MeshyRustboundSentinel", "wildwood-watch-meshy-figures-where-the-owner-placed-them");
        require(watch[0].Art == "EntryEnemy0" && watch[2].Art == "EntryEnemy2" && watch[3].Art == "EntryEnemy1", "wildwood-watch-other-figures-unchanged");
    }

    public static void Run(Action<bool, string> require)
    {
        SectionContract(require);
        WatchArtRoster(require);
        if (!File.Exists(WildwoodLayoutPath)) { Console.WriteLine("WILDWOOD_FIGHT layout absent (owner-provisioned, gitignored); authored guard fights skipped"); return; }
        Console.WriteLine("WILDWOOD_FIGHT authored Wildwood.bytes; forest and mansion guard fights run");
        byte[] heights = File.ReadAllBytes(WildwoodLayoutPath);
        var progress = CharacterProgression.CreateEntryProfile();
        require(progress.EnterVillage(), "wildwood-night-real-village");
        progress.Social.EnableForge();
        var village = new ArenaSimulation(9863, progress);
        require(village.CompleteArrivalScene(), "wildwood-night-arrival");
        village.SetMoveInput(10000, 0);
        for (int i = 0; i < 52 && village.PlayerXmm < 19500; i++) village.Step();
        village.SetMoveInput(0, 10000);
        for (int i = 0; i < 52 && village.PlayerZmm < -350; i++) village.Step();
        village.SetMoveInput(0, 0);
        var tick = village.CurrentTick;
        var land = new ResourceLandExpedition(heights);
        require(land.TryBind(village), "wildwood-night-actual-gate");
        string quiet = progress.SaveString();
        require(land.StepEncounters(true, true) == WildwoodCombatEvent.None && progress.SaveString() == quiet &&
            !progress.TryGetSection(FightSection, out _) && !progress.TryGetSection(LegacyFightSection, out _), "wildwood-night-shelter-legacy-save");
        for (int i = 0; i < 27; i++) land.Step(0, 10000, 10000);
        for (int i = 0; i < 35; i++) land.Step(10000, 0, 10000);
        require(land.Xmm == land.EncounterAt(0).HomeX && land.Zmm == land.EncounterAt(0).HomeZ &&
            land.ActiveEncounterIndex == 0 && !land.TryReturn(), "wildwood-night-authored-branch-aggro-no-home-warp");
        for (int i = 0; i < 40 && land.EncounterWindup != 2; i++) land.StepEncounters(false, false);
        int healthy = land.ExpeditionHealth;
        long rollStartX = land.Xmm, rollStartZ = land.Zmm;
        require(land.EncounterWindup == 2 && (land.StepEncounters(false, true) & WildwoodCombatEvent.Dodge) != 0,
            "wildwood-night-dodge-before-impact");
        var rollSave = progress.SaveString();
        require(CharacterProgression.TryLoad(rollSave, out var rollCopy) && rollCopy.SaveString() == rollSave, "wildwood-night-committed-roll-checkpoint");
        var rollingVillage = new ArenaSimulation(9863, rollCopy);
        var rollingCopy = new ResourceLandExpedition(heights);
        require(rollingCopy.TryBind(rollingVillage), "wildwood-night-committed-roll-rebind");
        for (int i = 0; i < CombatV2Rules.Dodge.Total; i++)
        {
            var actual = land.StepEncounters(false, false);
            require(rollingCopy.StepEncounters(false, false) == actual && rollingCopy.Xmm == land.Xmm && rollingCopy.Zmm == land.Zmm,
                "wildwood-night-committed-roll-replay-matches-position");
        }
        long rolledX = land.Xmm - rollStartX, rolledZ = land.Zmm - rollStartZ;
        require(rolledX * rolledX + rolledZ * rolledZ >= 700L * 700, "wildwood-night-roll-traverses-authored-ground");
        // Review of #433 (Codex): the Wildwood roll moves only in its three evasive ticks; revision 8 slowed the village
        // dodge but was not meant to shorten this one below its 1.05 m.
        require(rolledX * rolledX + rolledZ * rolledZ >= 1000L * 1000, "wildwood-night-roll-keeps-its-length-of-1-05-m");
        require(land.ExpeditionHealth == healthy, "wildwood-night-real-dodge-evades-windup");
        for (int i = 0; i < 40 && land.ExpeditionHealth == healthy; i++) land.StepEncounters(false, false);
        require(land.ExpeditionHealth < healthy && village.PlayerHealth == village.MaxPlayerHealth && village.CurrentTick == tick,
            "wildwood-night-actual-counterattack-village-parked");
        // Review of #433 (Codex): no stamina comes back while a strike runs (revision 8, as in the village).
        var state = progress.WildwoodFight;
        for (int i = 0; i < 20 && state.Action != 0; i++) land.StepEncounters(false, false);
        require(state.Action == 0 && land.ActiveEncounterIndex == 0, "wildwood-night-idle-before-the-stamina-check");
        land.StepEncounters(true, false);
        int paid = state.Stamina, strikeTicks = 1;
        require(state.Action == 1, "wildwood-night-the-stamina-check-strike-starts");
        while (state.Action == 1 && strikeTicks < 40) { land.StepEncounters(false, false); strikeTicks++; }
        require(state.Action == 0 && state.Stamina == paid, "wildwood-night-no-stamina-comes-back-while-a-strike-runs");
        var startXP = progress.TotalExperience; var coins = progress.Social.Coins; var food = progress.Social.Provisions;
        var kills = progress.LifetimeKills;
        int hp = land.EncounterHealth(0);
        for (int i = 0; i < 16 && land.EncounterHealth(0) == hp; i++) land.StepEncounters(true, false);
        require(land.EncounterHealth(0) > 0 && land.EncounterHealth(0) < hp, "wildwood-night-real-weapon-hits");
        string during = progress.SaveString();
        require(CharacterProgression.TryLoad(during, out var copy) && copy.SaveString() == during,
            "wildwood-night-wound-telegraph-rng-restore");
        var twinVillage = new ArenaSimulation(9863, copy);
        var twin = new ResourceLandExpedition(heights);
        require(twin.TryBind(twinVillage) && twin.EncounterHealth(0) == land.EncounterHealth(0), "wildwood-night-rebind-partial-hp");
        for (int i = 0; i < 60 && land.ActiveEncounterIndex >= 0; i++)
        {
            var real = land.StepEncounters(true, false);
            require(twin.StepEncounters(true, false) == real && land.ExpeditionHealth == twin.ExpeditionHealth &&
                land.EncounterHealth(0) == twin.EncounterHealth(0), "wildwood-night-reload-same-next-hit");
        }
        var first = land.EncounterAt(0);
        require(land.EncounterHealth(0) == 0 && land.ActiveEncounterIndex == -1 && progress.LifetimeKills == kills + 1 &&
            progress.TotalExperience == startXP + first.Experience && progress.Social.Coins == coins + first.Coins &&
            progress.Social.Provisions == food + first.Rations && progress.SaveString() == copy.SaveString(),
            "wildwood-night-one-death-one-ledger-credit-replay");
        string after = progress.SaveString();
        for (int i = 0; i < 20; i++) land.StepEncounters(true, true);
        require(progress.SaveString() == after && CharacterProgression.TryLoad(after, out var looted) &&
            looted.SaveString() == after, "wildwood-night-cleared-save-no-repeat-drops");
        for (int i = 0; i < 35; i++) land.Step(-10000, 0, 10000);
        for (int i = 0; i < 27; i++) land.Step(0, -10000, 10000);
        int remaining = land.ExpeditionHealth;
        require(land.TryReturn() && !land.TryReturn() && village.PlayerHealth == remaining && village.CurrentTick == tick &&
            village.ActiveResourceLand == null && !string.IsNullOrEmpty(progress.SaveString()) &&
            !progress.TryGetSection("wildwood-watch.v1", out _), "wildwood-night-physical-return-clears-only-outing");
        var repeat = new ResourceLandExpedition(heights);
        require(repeat.TryBind(village) && repeat.EncounterHealth(0) == first.MaxHealth && repeat.ExpeditionHealth == remaining &&
            progress.Social.Coins == coins + first.Coins, "wildwood-night-farm-renews-only-after-real-return");
        for (int i = 0; i < 27; i++) repeat.Step(0, 10000, 10000);
        for (int i = 0; i < 35; i++) repeat.Step(10000, 0, 10000);
        for (int i = 0; i < 25 && repeat.EncounterHealth(0) == first.MaxHealth; i++) repeat.StepEncounters(true, false);
        int wounded = repeat.EncounterHealth(0);
        for (int i = 0; i < 18; i++) repeat.Step(-10000, 0, 10000);
        require(repeat.ActiveEncounterIndex == -1 && repeat.EncounterHealth(0) == wounded && !repeat.TryReturn(),
            "wildwood-night-break-leash-retains-wound-and-no-free-return");
        // Owner 2026-12-12 (Play 1.0.4): a resumed expedition whose Wildwood cannot be shown locked the whole game behind the
        // storage fault. Away from the gate, AbandonToVillage still brings the hero home with his health; route and fight go,
        // everything earned stays, and the way out is open again. A saved route that cannot be bound at all is forgotten.
        require(CharacterProgression.TryLoad(progress.SaveString(), out var lockedCopy), "wildwood-abandon-copy-loads");
        var lockedVillage = new ArenaSimulation(9863, lockedCopy);
        var locked = new ResourceLandExpedition(heights);
        require(locked.TryBind(lockedVillage) && !locked.AtReturn && lockedCopy.ResourceLandRoute.HasValue,
            "wildwood-abandon-resumed-away-from-gate");
        int lockedHealth = locked.ExpeditionHealth; var lockedCoins = lockedCopy.Social.Coins; var lockedXp = lockedCopy.TotalExperience;
        require(locked.AbandonToVillage() && !locked.AbandonToVillage() && !locked.TryReturn() &&
            lockedCopy.ResourceLandRoute == null && lockedCopy.WildwoodFight == null && lockedVillage.ActiveResourceLand == null &&
            lockedVillage.PlayerHealth == System.Math.Max(1, lockedHealth) && lockedCopy.Social.Coins == lockedCoins &&
            lockedCopy.TotalExperience == lockedXp, "wildwood-abandon-brings-hero-home-keeps-earnings");
        require(new ResourceLandExpedition(heights).TryBind(lockedVillage), "wildwood-abandon-way-out-open-again");
        require(CharacterProgression.TryLoad(progress.SaveString(), out var strandedCopy) && strandedCopy.ResourceLandRoute.HasValue,
            "wildwood-forget-copy-loads");
        var strandedVillage = new ArenaSimulation(9863, strandedCopy);
        var strandedFight = strandedCopy.WildwoodFight;
        require(strandedFight != null, "wildwood-forget-copy-has-saved-fight");
        // The parked village health differs from the hero's health in the saved fight.
        strandedVillage.ReturnFromWildwood(strandedFight.HeroHealth == strandedVillage.MaxPlayerHealth ? 1 : strandedVillage.MaxPlayerHealth);
        require(strandedFight.HeroHealth != strandedVillage.PlayerHealth, "wildwood-forget-fight-health-differs");
        int strandedHealth = System.Math.Max(1, System.Math.Min(strandedVillage.MaxPlayerHealth, strandedFight.HeroHealth));
        require(ResourceLandExpedition.ForgetRoute(strandedVillage) && !ResourceLandExpedition.ForgetRoute(strandedVillage) &&
            strandedCopy.ResourceLandRoute == null && strandedCopy.WildwoodFight == null, "wildwood-forget-unbindable-route");
        require(strandedVillage.PlayerHealth == strandedHealth, "wildwood-forget-keeps-fight-health");
        // Without a saved fight, forgetting the route leaves the village health as it is.
        require(CharacterProgression.TryLoad(progress.SaveString(), out var calmCopy), "wildwood-forget-calm-copy-loads");
        calmCopy.WildwoodFight = null;
        var calmVillage = new ArenaSimulation(9863, calmCopy);
        int calmHealth = calmVillage.PlayerHealth;
        require(ResourceLandExpedition.ForgetRoute(calmVillage) && calmVillage.PlayerHealth == calmHealth, "wildwood-forget-no-fight-health-unchanged");
        for (int i = 0; i < 18; i++) repeat.Step(10000, 0, 10000);
        for (int i = 0; i < 500 && !repeat.AtReturn; i++) repeat.StepEncounters(false, false);
        require(repeat.AtReturn && repeat.ActiveEncounterIndex == -1 && repeat.ExpeditionHealth == village.MaxPlayerHealth / 2 &&
            repeat.EncounterHealth(0) == wounded && progress.Social.Coins == coins + first.Coins,
            "wildwood-night-defeat-returns-to-safe-trail-no-refarm");
        string beforeDetach = progress.SaveString();
        require(repeat.SuspendForSceneReload(village) && !repeat.SuspendForSceneReload(village) && village.ActiveResourceLand == null &&
            progress.SaveString() == beforeDetach, "wildwood-night-streaming-detach-keeps-progress-and-rewards");
        repeat = new ResourceLandExpedition(heights);
        require(repeat.TryBind(village) && repeat.ExpeditionHealth == village.MaxPlayerHealth / 2 && repeat.EncounterHealth(0) == wounded,
            "wildwood-night-rebind-keeps-wounded-guard");
        require(repeat.TryReturn(), "wildwood-night-recovered-hero-may-go-home");
        // The real quest route to the mansion tests the full forest in Unity. Here enter its sourced side-room checkpoint and prove the combat branch.
        // Owner balance 2026-12-05 ("Reine Wucht"): the hero comes back from the defeat above at half health; striking alone,
        // the Hueter's first blow ends the fight. A fresh hero who rolls on the warning ring wins it.
        var striker = EnterSideRoom(require, heights, progress, village);
        require(striker.ActiveEncounterIndex == 5 && striker.InMansion && !striker.TrySetMansion(false) && !striker.TryReturn(),
            "wildwood-night-side-room-inhabitant-is-in-its-physical-room");
        int woundedHero = striker.ExpeditionHealth;
        for (int i = 0; i < 400 && striker.ActiveEncounterIndex == 5 && striker.EncounterHealth(5) > 0; i++) striker.StepEncounters(true, false);
        require(woundedHero < striker.EncounterAt(5).Damage && striker.EncounterHealth(5) > 0 && striker.ActiveEncounterIndex == -1 &&
            striker.ExpeditionHealth == village.MaxPlayerHealth / 2, "wildwood-night-hueter-fells-a-wounded-hero-who-only-strikes");
        var (rollProgress, rollVillage) = FreshVillage(require, heights);
        var rollCoins = rollProgress.Social.Coins;
        var roller = EnterSideRoom(require, heights, rollProgress, rollVillage);
        int rolls = 0;
        for (int i = 0; i < 600 && roller.ActiveEncounterIndex == 5 && roller.EncounterHealth(5) > 0; i++)
            if ((RingStep(roller, rollProgress, 5) & WildwoodCombatEvent.Dodge) != 0) rolls++;
        require(roller.EncounterHealth(5) == 0 && rolls > 0 && roller.ExpeditionHealth > 0 &&
            rollProgress.Social.Coins == rollCoins + roller.EncounterAt(5).Coins, "wildwood-night-mansion-guard-actual-reward");

        // Review 2026-12-16: the Hueter fight a revision-7 build saved one tick after the hero's unarmed strike landed
        // (impact on the third tick, saved at age 3). Revision 8 lands an unarmed strike on its fourth tick; the loaded
        // fight must not land the old strike a second time.
        var (legacyProgress, legacyVillage) = FreshVillage(require, heights);
        var legacyRoom = EnterSideRoom(require, heights, legacyProgress, legacyVillage);
        int firstImpactAge = -1;
        for (int i = 0; i < 200 && firstImpactAge < 0 && legacyRoom.ActiveEncounterIndex == 5; i++)
        {
            var before = legacyProgress.WildwoodFight;
            if ((legacyRoom.StepEncounters(before == null || before.Action == 0, false) & WildwoodCombatEvent.HurtGuard) != 0)
                firstImpactAge = legacyProgress.WildwoodFight.ActionAge;
        }
        var held = legacyProgress.WildwoodFight;
        for (int i = 0; i < 20 && held != null && held.Action != 0; i++) legacyRoom.StepEncounters(false, false);
        require(legacyProgress.Equipment.Weapon == null && firstImpactAge == ResourceLandExpedition.HeroStrike(legacyProgress).Startup + 1 &&
            held != null && held.Active == 5 && held.Action == 0 && held.Health[5] > 0, "wildwood-night-legacy-strike-setup-hueter-in-reach");
        held.Action = 1; held.ActionAge = 3; held.Windup = 0; held.AimX = held.AimZ = 0; held.Cooldown = 10; held.RegenDelay = 0;
        int hueterHealth = held.Health[5];
        string revisionSeven = WithSection(WithSection(legacyProgress.SaveString(), FightSection, null), LegacyFightSection, held.Token());
        require(CharacterProgression.TryLoad(revisionSeven, out var legacyCopy), "wildwood-night-legacy-strike-save-loads");
        var legacyResumed = new ResourceLandExpedition(heights);
        require(legacyCopy != null && legacyResumed.TryBind(new ArenaSimulation(9863, legacyCopy)) &&
            (legacyResumed.StepEncounters(false, false) & WildwoodCombatEvent.HurtGuard) == 0 && legacyCopy.WildwoodFight.Health[5] == hueterHealth,
            "wildwood-night-legacy-strike-after-its-impact-does-not-land-again");
    }

    private static (CharacterProgression, ArenaSimulation) FreshVillage(Action<bool, string> require, byte[] heights)
    {
        var progress = CharacterProgression.CreateEntryProfile();
        require(progress.EnterVillage(), "wildwood-night-fresh-village");
        progress.Social.EnableForge();
        var village = new ArenaSimulation(9863, progress);
        require(village.CompleteArrivalScene(), "wildwood-night-fresh-arrival");
        village.SetMoveInput(10000, 0);
        for (int i = 0; i < 52 && village.PlayerXmm < 19500; i++) village.Step();
        village.SetMoveInput(0, 10000);
        for (int i = 0; i < 52 && village.PlayerZmm < -350; i++) village.Step();
        village.SetMoveInput(0, 0);
        return (progress, village);
    }

    private static ResourceLandExpedition EnterSideRoom(Action<bool, string> require, byte[] heights, CharacterProgression progress, ArenaSimulation village)
    {
        // The corridor before the side chamber's door in the new house (#280); the chamber lies south of it.
        progress.ResourceLandRoute = new ResourceLandRouteState(true, 502979, 571468, village.ResourceLandWorldSeed,
            village.CurrentTick, (int)village.PlayerXmm, (int)village.PlayerZmm);
        var mansion = new ResourceLandExpedition(heights);
        require(mansion.TryBind(village) && mansion.StepEncounters(false, false) == WildwoodCombatEvent.None,
            "wildwood-night-mansion-room-junction-safe");
        for (int i = 0; i < 6; i++) mansion.Step(-2126, -9771, 10000);
        for (int i = 0; i < 3; i++) mansion.Step(9781, -2079, 10000);
        return mansion;
    }

    /// <summary>A player who rolls aside when the warning ring shows 2 and only swings when the swing ends before the roll.</summary>
    private static WildwoodCombatEvent RingStep(ResourceLandExpedition land, CharacterProgression progress, int guard)
    {
        var state = progress.WildwoodFight;
        var timing = ResourceLandExpedition.HeroStrike(progress);
        bool active = state != null && state.Active == guard;
        int windup = active ? state.Windup : 0;
        bool roll = windup == 2;
        bool strike = !roll && (windup == 0 || windup >= timing.Total + 2) &&
            (state == null || state.Stamina - timing.Stamina >= CombatV2Rules.Dodge.Stamina);
        long sideX = 0, sideZ = 0;
        if (roll && active)
        {
            long dx = state.X - land.Xmm, dz = state.Z - land.Zmm, length = FixedMath.IntegerSqrt(dx * dx + dz * dz);
            var home = land.EncounterAt(guard);
            long best = long.MaxValue;
            if (length > 0)
                foreach (int sign in new[] { 1, -1 })
                {
                    long px = -dz * 10000 / length * sign, pz = dx * 10000 / length * sign;
                    bool open = true;
                    for (int k = 1; k <= 3 && open; k++) open = land.CanStand(land.Xmm + px * 350 * k / 10000, land.Zmm + pz * 350 * k / 10000);
                    long ex = land.Xmm + px * 1050 / 10000 - home.HomeX, ez = land.Zmm + pz * 1050 / 10000 - home.HomeZ;
                    long score = ex * ex + ez * ez + (open ? 0 : 1L << 50);
                    if (score < best) { best = score; sideX = px; sideZ = pz; }
                }
        }
        return land.StepEncounters(strike, roll, sideX, sideZ);
    }
}
