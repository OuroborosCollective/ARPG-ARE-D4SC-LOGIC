using System;
using System.IO;
using AreArpg.Core;
using AreArpg.TestFixtures;

internal static class MansionCurseTests
{
    internal static void Run(Action<bool, string> require, bool needLayout = false)
    {
        const string section = "mansion-curse.v1";
        var profile = CharacterProgression.CreateEntryProfile();
        require(profile.EnterVillage(), "mansion-curse-entry-profile");
        profile.Social.EnableForge();
        profile.MarkMansionCandlePlaced();
        profile.MarkMansionBowlTaken();
        profile.MarkMansionGuestBookMatched();
        string old = profile.SaveString();
        require(CharacterProgression.TryLoad(old, out var saved) && saved.SaveString() == old &&
            saved.HouseCurse.Guests == 0 && saved.Crafting.MaterialCount(MaterialKind.Runenerz) == 0,
            "mansion-curse-legacy-matched-book-does-not-give-reward");
        foreach (var bad in new[] { "2,0,0,0", "6,0,0,0", "3,8,0,0", "3,2,1,0", "3,1,0,4", "03,0,0,0", "3,-1,0,0", "5,1,1,0,1", "3,1,1,3,1", "3,1,1,0,0" })
        {
            saved.SetSection(section, bad);
            require(!CharacterProgression.TryLoad(saved.SaveString(), out _), "mansion-curse-accepts-no-invalid-ledger:" + bad);
        }
        foreach (var state in new[] { "3,0,0,0", "3,1,1,0", "4,1,1,1", "3,1,1,1,1", "5,31,31,3" })
        {
            saved.SetSection(section, state);
            string text = saved.SaveString();
            require(CharacterProgression.TryLoad(text, out var read) && read.SaveString() == text &&
                read.HouseCurse.Token == state && read.Crafting.MaterialCount(MaterialKind.Runenerz) == 0,
                "mansion-curse-reloads-ledger-without-paying:" + state);
        }
        for (int id = 0; id < 5; id++)
        {
            var p = ResourceLandExpedition.MansionItemPosition(id);
            require(ResourceLandExpedition.ValidPosition(p.X, p.Z, true) && ResourceLandExpedition.UnderMansionRoofAt(p.X, p.Z),
                "mansion-curse-real-station-" + id);
        }
        const string map = "Assets/Resources/ARE/ResourceLand/Wildwood.bytes";
        if (!File.Exists(map))
        {
            if (needLayout) require(false, "mansion-curse-authored-layout-missing");
            Console.WriteLine("MANSION_CURSE layout absent; authored walk not run");
            return;
        }

        var village = new ArenaSimulation(9863, profile);
        require(village.CompleteArrivalScene(), "mansion-curse-arrived");
        village.SetMoveInput(10000, 0);
        for (int i = 0; i < 52 && village.PlayerXmm < 19500; i++) village.Step();
        village.SetMoveInput(0, 10000);
        for (int i = 0; i < 52 && village.PlayerZmm < -350; i++) village.Step();
        village.SetMoveInput(0, 0);
        profile.ResourceLandRoute = new ResourceLandRouteState(false, (int)MansionRouteFixture.KeeperXmm, (int)MansionRouteFixture.KeeperZmm,
            village.ResourceLandWorldSeed, village.CurrentTick, (int)village.PlayerXmm, (int)village.PlayerZmm);
        var land = new ResourceLandExpedition(File.ReadAllBytes(map));
        require(land.TryBind(village) && land.TrySetMansion(true) && land.MansionGuestCount == 3 &&
            !land.TrySetMansion(true), "mansion-curse-only-a-true-entry-registers-guests");
        Walk(MansionRouteFixture.Hall, MansionRouteFixture.HallXmm, MansionRouteFixture.HallZmm, "hall");
        require(!land.TryReturnMansionItem(0) && !land.TryTakeMansionItem(1) &&
            land.TryTakeMansionItem(0) && !land.TryTakeMansionItem(0), "mansion-curse-one-local-pickup-no-remote-action");
        Walk(MansionRouteFixture.Salon, MansionRouteFixture.SalonXmm, MansionRouteFixture.SalonZmm, "salon");
        Walk(MansionRouteFixture.Book, MansionRouteFixture.BookXmm, MansionRouteFixture.BookZmm, "book");
        require(land.TryReturnMansionItem(0) && land.MansionGuestFreed(0) && land.MansionFreedGuestCount == 1 &&
            !land.TryReturnMansionItem(0) && !land.TryReadMansionBone(), "mansion-curse-local-return-frees-only-one");
        Walk(MansionRouteFixture.Gallery, MansionRouteFixture.GalleryXmm, MansionRouteFixture.GalleryZmm, "gallery");
        land.StepEncounters(false, false);
        require(land.ActiveEncounterIndex == ResourceLandExpedition.NightScribeIndex,
            "mansion-curse-spawns-separate-boss-at-real-post");
        // Pre-wound a test encounter; the actual fatal strike, drop, pick-up and reading are all gameplay commands.
        profile.WildwoodFight.Health[ResourceLandExpedition.NightScribeIndex] = 1;
        string bossBefore = profile.SaveString();
        require(CharacterProgression.TryLoad(bossBefore, out var wounded) && wounded.SaveString() == bossBefore &&
            wounded.WildwoodFight.Active == ResourceLandExpedition.NightScribeIndex, "mansion-curse-active-boss-save");
        bool won = false;
        for (int i = 0; i < 18 && !won; i++)
            won = (land.StepEncounters(true, false) & WildwoodCombatEvent.Reward) != 0;
        require(won && land.MansionBoneOnGround && !land.MansionCurseLifted && land.MansionFreedGuestCount == 1 &&
            land.TryTakeMansionBone() && !land.TryTakeMansionBone() && !land.TryReadMansionBone(),
            "mansion-curse-death-drops-one-bone-without-freeing-guests-or-ending-curse");
        Walk(MansionRouteFixture.Reversed(MansionRouteFixture.Gallery), MansionRouteFixture.BookXmm, MansionRouteFixture.BookZmm, "back-book");
        require(land.TryReadMansionBone() && land.MansionCurseLifted && land.MansionFreedGuestCount == 1 &&
            !land.TryReadMansionBone() && !land.MansionRewardEarned, "mansion-curse-reading-frees-scribe-only");
        Walk(MansionRouteFixture.Reversed(MansionRouteFixture.Book), MansionRouteFixture.SalonXmm, MansionRouteFixture.SalonZmm, "back-salon");
        require(land.TryTakeMansionItem(1), "mansion-curse-second-piece-after-reading");
        Walk(MansionRouteFixture.Book, MansionRouteFixture.BookXmm, MansionRouteFixture.BookZmm, "second-book");
        require(land.TryReturnMansionItem(1) && land.MansionFreedGuestCount == 2, "mansion-curse-second-guest-only");
        Walk(MansionRouteFixture.Gallery, MansionRouteFixture.GalleryXmm, MansionRouteFixture.GalleryZmm, "second-gallery");
        require(land.TryTakeMansionItem(2), "mansion-curse-third-piece");
        Walk(MansionRouteFixture.Reversed(MansionRouteFixture.Gallery), MansionRouteFixture.BookXmm, MansionRouteFixture.BookZmm, "third-book");
        require(land.TryReturnMansionItem(2) && land.MansionRewardEarned && !land.TryReturnMansionItem(2) &&
            profile.Crafting.MaterialCount(MaterialKind.Runenerz) == 1, "mansion-curse-last-return-pays-once");
        string complete = profile.SaveString();
        require(CharacterProgression.TryLoad(complete, out var finished) && finished.SaveString() == complete &&
            finished.HouseCurse.Complete && finished.Crafting.MaterialCount(MaterialKind.Runenerz) == 1, "mansion-curse-reward-save-roundtrip");
        Walk(MansionRouteFixture.Reversed(MansionRouteFixture.Book), MansionRouteFixture.SalonXmm, MansionRouteFixture.SalonZmm, "leave-salon");
        Walk(MansionRouteFixture.Reversed(MansionRouteFixture.Salon), MansionRouteFixture.HallXmm, MansionRouteFixture.HallZmm, "leave-hall");
        Walk(MansionRouteFixture.Reversed(MansionRouteFixture.Hall), MansionRouteFixture.KeeperXmm, MansionRouteFixture.KeeperZmm, "leave-porch");
        require(land.TrySetMansion(false) && land.TrySetMansion(true) && land.MansionGuestCount == 3 &&
            land.MansionFreedGuestCount == 3, "mansion-curse-post-curse-visits-keep-guests-free");

        // A pre-release checkpoint in each mode verifies the two captured additions and the hard cap.
        profile.SetSection(section, "3,1,1,1");
        profile.WildwoodFight = null;
        require(land.TrySetMansion(false) && land.TrySetMansion(true) && land.MansionGuestCount == 3,
            "mansion-curse-porch-toggle-is-not-a-return");
        for (int expected = 4; expected <= 6; expected++)
        {
            require(land.TrySetMansion(false), "mansion-curse-exit-at-keeper-" + expected);
            Walk(MansionRouteFixture.Reversed(MansionRouteFixture.Keeper), MansionRouteFixture.PorchXmm, MansionRouteFixture.PorchZmm, "out-porch-" + expected);
            Walk(MansionRouteFixture.Reversed(MansionRouteFixture.Forecourt), MansionRouteFixture.OldApproachXmm, MansionRouteFixture.OldApproachZmm, "out-grounds-" + expected);
            string away = profile.SaveString();
            require(CharacterProgression.TryLoad(away, out var fromDisk) && fromDisk.SaveString() == away &&
                fromDisk.HouseCurse.Away == (expected <= 5), "mansion-curse-can-resume-the-away-state-" + expected);
            Walk(MansionRouteFixture.Forecourt, MansionRouteFixture.PorchXmm, MansionRouteFixture.PorchZmm, "back-porch-" + expected);
            Walk(MansionRouteFixture.Keeper, MansionRouteFixture.KeeperXmm, MansionRouteFixture.KeeperZmm, "back-keeper-" + expected);
            require(land.TrySetMansion(true) && land.MansionGuestCount == Math.Min(expected, 5) &&
                !profile.HouseCurse.Away && land.MansionFreedGuestCount == 1, "mansion-curse-pre-release-return-capture-capped-" + expected);
        }

        void Walk(int[][] legs, long x, long z, string name)
        {
            foreach (var l in legs)
                for (int i = 0; i < l[2]; i++) land.Step(l[0], l[1], 10000);
            require(land.Xmm == x && land.Zmm == z, "mansion-curse-walk-" + name);
        }
    }
}
