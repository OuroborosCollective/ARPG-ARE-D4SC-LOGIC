using System;
using System.Linq;
using AreArpg.Core;

internal static class WatchEncounterTests
{
    public static void Run(Action<bool,string> check)
    {
        Budgets(check);
        StoryAndFarm(check);
        FortressHits(check);
        var profile = CharacterProgression.CreateEntryProfile();
        profile.UseCombatV2();
        var world = new ArenaSimulation(71UL, profile, 1, LootCatalog.Version1);
        var mirrorProfile = CharacterProgression.CreateEntryProfile();
        mirrorProfile.UseCombatV2();
        var mirror = new ArenaSimulation(71UL, mirrorProfile, 1, LootCatalog.Version1);
        var sentry = world.Monsters.Find(m => m.Id == 14000);
        check(sentry != null && sentry.Role == MonsterRole.Melee && world.CanStand(sentry.Xmm,sentry.Zmm), "watch-burial-sentry-is-a-real-walkable-actor");
        if (sentry == null) return;
        check(world.Monsters.Count(m => WorldWatchPost.Find(m.Id) != null) == 2, "watch-two-separate-ossuary-floors");
        check(!profile.TryGetSection("world.watch.v1",out _), "watch-unvisited-sentry-has-no-checkpoint-cost");
        world.SetMoveInput(0,-10000); mirror.SetMoveInput(0,-10000);
        int ticks=0;
        while(world.PlayerZmm > -53500 && ticks++ < 250) { world.Step(); mirror.Step(); }
        world.SetMoveInput(0,0); mirror.SetMoveInput(0,0);
        for (int i=0;i<80 && sentry.BossWindupTicks==0;i++) { world.Step(); mirror.Step(); }
        check(sentry.BossWindupTicks > 0 && world.ComputeWorldHash()==mirror.ComputeWorldHash(),"watch-real-approach-announces-before-impact-and-replays");
        int health=world.PlayerHealth;
        for (int i=0;i<10 && world.PlayerHealth==health;i++) world.Step();
        check(world.PlayerHealth<health && world.PlayerHealth>0,"watch-telegraphed-strike-applies-survivable-damage");
        int initial=sentry.Health;
        world.ActivateSkill(0);
        for(int i=0;i<6;i++)world.Step();
        check(sentry.Health>0 && sentry.Health<initial,"watch-primary-strike-wounds-actual-post");
        string wounded=profile.SaveString();
        check(CharacterProgression.TryLoad(wounded,out var woundedProfile),"watch-wounded-save-loads");
        check(!CharacterProgression.TryLoad(WithWatchRecord(wounded,"14016:-51000:76000:420:0:0:-:-"),out _),"watch-checksummed-guard-inside-bailey-tower-is-rejected");
        if (woundedProfile==null) return;
        var resumed=new ArenaSimulation(71UL,woundedProfile,1,LootCatalog.Version1);
        var survivor=resumed.Monsters.Single(m=>m.Id==sentry.Id);
        check(survivor.Health==sentry.Health && survivor.Xmm==sentry.Xmm && survivor.Zmm==sentry.Zmm && survivor.AttackCooldownTicks==sentry.AttackCooldownTicks && survivor.BossWindupTicks==sentry.BossWindupTicks,"watch-wound-position-and-announcement-restore");
        for(int i=0;i<150 && !sentry.IsDead && !world.GameOver;i++) { world.ActivateSkill(0); world.Step(); }
        check(sentry.IsDead && world.Kills==1 && profile.LifetimeKills==1,"watch-paid-once-by-shipped-kill-path");
        var drop=world.GroundLoot.Find(d=>d.Id==sentry.Id);
        check(drop!=null && drop.Item!=null,"watch-actual-catalog-generates-ground-receipt");
        if(drop==null || drop.Item==null) return;
        check(CharacterProgression.TryLoad(profile.SaveString(),out var fallenProfile),"watch-fallen-save-loads");
        if(fallenProfile==null) return;
        var fallen=new ArenaSimulation(71UL,fallenProfile,1,LootCatalog.Version1);
        check(fallen.Monsters.Single(m=>m.Id==sentry.Id).IsDead && fallen.GroundLoot.Single(d=>d.Id==sentry.Id).Item.InstanceId==drop.Item.InstanceId,"watch-restart-keeps-fallen-guard-and-uncollected-receipt");
        HunterEncounterTests.Move(world,drop.Xmm,drop.Zmm);
        check(world.TryCollectLoot() && profile.Items.Any(i=>i.InstanceId==drop.Item.InstanceId),"watch-paid-receipt-collected-via-shipped-pickup");
        check(CharacterProgression.TryLoad(profile.SaveString(),out var collectedProfile),"watch-collected-save-loads");
        if(collectedProfile==null) return;
        var collected=new ArenaSimulation(71UL,collectedProfile,1,LootCatalog.Version1);
        check(collected.Monsters.Single(m=>m.Id==sentry.Id).IsDead && collected.GroundLoot.All(d=>d.Id!=sentry.Id) && collectedProfile.Items.Count(i=>i.InstanceId==drop.Item.InstanceId)==1,"watch-restart-cannot-duplicate-kill-or-receipt");
        var villageProfile=CharacterProgression.CreateEntryProfile(); villageProfile.EnterVillage(); villageProfile.UseCombatV2();
        var village=new ArenaSimulation(71UL,villageProfile);
        check(village.IsVillage && village.Monsters.Count==0,"watch-aschengrenze-and-its-interiors-have-no-hostile-posts");
        foreach(var post in WorldWatchPost.All)
        {
            bool stand=post.Site==WorldWatchPost.Forecourt?CourtLayout.CanStand(post.X,post.Z):post.Site==WorldWatchPost.Kilns?KilnLayout.CanStand(post.X,post.Z):post.Site>=3&&post.Site<=10&&post.Fjord==FjordPlace.None?RegionalCourt.For(post.Site).Allows(post.X,post.Z):post.Fjord!=FjordPlace.None?FjordRoute.At(post.X,post.Z)==post.Fjord:true;
            check(stand,"watch-authored-open-ground-"+post.Id);
        }
    }
    private static string WithWatchRecord(string saved,string invalid)
    {
        var fields=saved.Split('|');
        int field=Array.FindIndex(fields,f=>f.StartsWith("world.watch.v1=",StringComparison.Ordinal));
        if(field<0)throw new InvalidOperationException("Missing real watch section");
        fields[field]="world.watch.v1="+Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(invalid));
        string body=string.Join("|",fields,0,fields.Length-1);
        return body+"|"+LootCatalog.HashText(body).ToString("X16",System.Globalization.CultureInfo.InvariantCulture);
    }

    private static void FortressHits(Action<bool,string> check)
    {
        var p=AschenzollTests.Station().Progression;
        p.UseCombatV2();
        var game=new ArenaSimulation(71,p,1,LootCatalog.Version1);
        check(game.MaxPlayerHealth==1200 && p.WornProtectionBp==0 && p.Equipment.Shield==null && !p.Woodland.ArmorCrafted,"watch-fortress-reference-fighter-bare-1200-hp");
        HunterEncounterTests.Move(game,-10000,-4000);
        HunterEncounterTests.Move(game,-42000,-4000);
        HunterEncounterTests.Move(game,-42000,35000);
        MeasureHit(check,game,14014,130,5);
        HunterEncounterTests.Move(game,-42000,67000);
        HunterEncounterTests.Move(game,-42000,100000);
        HunterEncounterTests.Move(game,-42000,112000);
        HunterEncounterTests.Move(game,-40000,118000);
        MeasureHit(check,game,14018,195,6);
    }

    private static void MeasureHit(Action<bool,string> check,ArenaSimulation game,int id,int expected,int heroBlows)
    {
        var guard=game.Monsters.Single(m=>m.Id==id);
        int observed=0;
        for(int i=0;i<80 && !game.GameOver;i++)
        {
            int windup=guard.BossWindupTicks,health=game.PlayerHealth,incoming=game.IncomingAttacks;
            game.Step();
            if(windup==1 && guard.BossWindupTicks==0 && game.IncomingAttacks>incoming)
            {observed=health-game.PlayerHealth;break;}
        }
        check(observed==expected && !game.GameOver,"watch-fortress-telegraphed-contact-"+id+"-actual-"+observed+"-hp");
        if(observed>0)Console.WriteLine("WATCH_BALANCE guard="+id+" incoming="+observed+" unblocked-to-defeat="+((game.MaxPlayerHealth+observed-1)/observed)+" base-strikes-to-win="+heroBlows);
    }

    private static void Budgets(Action<bool,string> check)
    {
        var stats=new CombatStats(CharacterProgression.CreateEntryProfile(),0);
        var rolls=new DeterministicRng(71);
        foreach(var post in WorldWatchPost.All)
        {
            bool crit;
            long damage;
            do { damage=CombatRules.DamageWithArmor(stats,SkillCatalog.Get(0).PowerBp,MonsterRoles.ArmorBp(post.Role),rolls,out crit); } while(crit);
            int expected=post.Role==MonsterRole.Shield?84:post.Role==MonsterRole.Ranged?117:post.Role==MonsterRole.Elite?96:122;
            long blows=(post.Health+damage-1)/damage;
            int received=(stats.MaximumHealth+post.StrikeDamage-1)/post.StrikeDamage;
            int[] fortressLimit={10,12,8,10,7};
            bool incoming=post.Fjord==FjordPlace.None?post.StrikeDamage==MonsterRoles.AttackDamage(post.Role):received==fortressLimit[post.Id-14014];
            check(damage==expected && blows>=3 && blows<=6 && incoming,"watch-integer-budget-"+post.Id+"-"+blows+"-base-blows");
        }
        var swing=CombatV2Rules.Primary(null);
        check(swing.Startup+swing.Active+swing.Recovery==6 && ArenaSimulation.TickMs==100 && stats.MaximumHealth==1200,"watch-reference-primary-six-ticks-at-ten-hz");
    }

    private static void StoryAndFarm(Action<bool,string> check)
    {
        var p=CharacterProgression.CreateEntryProfile(); p.UseCombatV2();
        var crypt=new ArenaSimulation(71,p,1,LootCatalog.Version1);
        // This fixture advances the original three mission guardians. Both optional side actors retain their actual health and positions.
        var guardians=crypt.Monsters.FindAll(m=>m.Id>=1 && m.Id<=3);
        foreach(var g in guardians){g.Xmm=1000;g.Zmm=0;g.Health=1;}
        crypt.ActivateSkill(3);for(int i=0;i<20 && !crypt.CryptCleared;i++)crypt.Step();
        while(crypt.LootOnGround && crypt.TryCollectLoot()){}
        HunterEncounterTests.Move(crypt,0,24000);
        var court=crypt.TryTraversePassage();
        check(guardians.Count==3 && crypt.CryptCleared && crypt.Monsters.FindAll(m=>WorldWatchPost.Find(m.Id)!=null).TrueForAll(m=>!m.IsDead) && court!=null && court.InCourt && court.Monsters.Count(m=>WorldWatchPost.Find(m.Id)!=null)==2,"watch-live-ossuary-posts-do-not-seal-story-checkpoint");

        var prior=CryptDungeonTests.Enter(); prior.Progression.UseCombatV2();
        var cave=new ArenaSimulation(123,prior.Progression,1,LootCatalog.Version1);
        var layout=cave.Progression.Dungeon.Current.Layout;
        int hp=cave.PlayerHealth, hits=cave.IncomingAttacks;
        for(int i=0;i<70;i++)cave.Step();
        check(cave.AtCaveRefuge(cave.PlayerXmm,cave.PlayerZmm) && cave.PlayerHealth==hp && cave.IncomingAttacks==hits && cave.Monsters.All(m=>m.BossWindupTicks==0),"watch-mill-cave-entrance-is-safe-over-seventy-real-ticks");
        // The first generated fighting room is connected to the entry by one of two seeded right-angle corridors.
        layout.Room(1,out long firstX,out long firstZ);
        long startX=cave.PlayerXmm,startZ=cave.PlayerZmm;
        if(layout.HasSight(startX,startZ,firstX,startZ) && layout.HasSight(firstX,startZ,firstX,firstZ))HunterEncounterTests.Move(cave,firstX,startZ);
        else HunterEncounterTests.Move(cave,startX,firstZ);
        HunterEncounterTests.Move(cave,firstX,firstZ);
        int peak=0; bool impact=false;
        for(int i=0;i<42;i++)
        {
            cave.Step();peak=Math.Max(peak,cave.Monsters.Count(m=>m.BossWindupTicks>0));
            impact|=cave.IncomingAttacks>hits;
        }
        check(peak>0 && peak<=2 && impact && !cave.GameOver,"watch-occupied-farm-room-really-strikes-with-at-most-two-committed-attacks");
        if(cave.GameOver)return;
        // The game's own restart resets the arrival and retains the current floor. Its drop rolls and run seed stay owned by the dungeon.
        cave.Progression.Investigation.RestartPlayer();
        var rest=new ArenaSimulation(123,cave.Progression,1,LootCatalog.Version1);
        var oldSeed=rest.Progression.Dungeon.Seed;var oldRun=rest.Progression.Dungeon.Run;
        HunterEncounterTests.Move(rest,0,-24000);var store=rest.TryTraversePassage();
        check(store!=null && store.Progression.EntryAct==5 && store.Progression.Dungeon.NeedsNewRun,"watch-can-retreat-from-uncleared-farm-floor");
        if(store==null)return;
        HunterEncounterTests.Move(store,0,24000);var fresh=store.TryTraversePassage();
        check(fresh!=null && fresh.InDungeon && fresh.Progression.Dungeon.Run==oldRun+1 && fresh.Progression.Dungeon.Seed==new DeterministicRng(oldSeed).Next64() && fresh.Monsters.All(m=>m.Health==m.MaxHealth),"watch-farm-reentry-increments-run-regenerates-from-original-seed-stream");
    }

}
