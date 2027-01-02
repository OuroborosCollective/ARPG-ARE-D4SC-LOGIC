using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using AreArpg.Core;

// Bounded explicit accepted-target contract. Existing observation CLI remains untouched.
// Only public real ArenaSimulation and deterministic generated crypt geometry.
internal static class DuelTargetLock880Tests
{
    private static MethodInfo Api;
    private static PropertyInfo OwnerId;
    private static FieldInfo ResultId;
    private static int? Committed(ArenaSimulation w) => (int?)OwnerId.GetValue(w);
    private static int? Committed(SkillResult r) => (int?)ResultId.GetValue(r);
    private static SkillResult Act(ArenaSimulation w, int slot, int? id) =>
        (SkillResult)Api.Invoke(w, new object[] { slot, id });

    private static ArenaSimulation World(out MonsterState a, out MonsterState b, long ax = 1500, bool legacy = false)
    {
        var p = new CharacterProgression();
        if (!legacy) p.UseCombatV2();
        p.Equipment.Enable(p);
        var sword = WeaponMasteryTests.Give(p, WeaponFamily.Sword, false);
        var shield = WeaponMasteryTests.Give(p, WeaponFamily.Shield, false);
        var w = new ArenaSimulation(4711, p, 1, LootCatalog.Version1);
        if (!w.TryEquipWeapon(sword.KillOrdinal) || !w.TryEquipWeapon(shield.KillOrdinal))
            throw new InvalidOperationException("Real equipment rejected");
        a = w.Monsters.Single(m => m.Kind == 0);
        b = w.Monsters.Single(m => m.Kind == 1);
        foreach (var m in w.Monsters)
        {
            m.Xmm = m.PreviousXmm = 20000; m.Zmm = m.PreviousZmm = 20000;
            m.AttackCooldownTicks = CombatV2Rules.EnemyRecoveryTicks(m.Role, m.Kind);
        }
        a.Xmm = a.PreviousXmm = w.PlayerXmm + ax; a.Zmm = a.PreviousZmm = w.PlayerZmm;
        b.Xmm = b.PreviousXmm = w.PlayerXmm - 1700; b.Zmm = b.PreviousZmm = w.PlayerZmm;
        return w;
    }

    private static long Dist2(ArenaSimulation w, MonsterState m) =>
        FixedMath.Square(m.Xmm - w.PlayerXmm) + FixedMath.Square(m.Zmm - w.PlayerZmm);

    private static string Trace(ArenaSimulation w) =>
        string.Join(",", w.CurrentTick, w.ComputeWorldHash(), w.PlayerXmm, w.PlayerZmm, w.FacingXbp, w.FacingZbp,
            w.ActionKind, w.ActionTick, w.ActionSequence, w.Stamina, w.Resource, Committed(w),
            string.Join(";", w.Monsters.Select(m => string.Join("/", m.Id,m.Xmm,m.Zmm,m.Health,m.LootGranted))),
            string.Join(";", w.Impacts.Select(i => string.Join("/",Committed(i),i.TotalDamage,i.Hits,i.Kills,
                string.Join(".", i.HitMonsterIds)))));

    private static void Reject(ArenaSimulation w,int slot,int id,Action<bool,string> require,string label)
    {
        ulong hash = w.ComputeWorldHash(); string saved = w.Progression.SaveString();
        int stamina = w.Stamina, focus = w.Resource; ulong seq = w.ActionSequence;
        require(!Act(w,slot,id).Activated && w.ComputeWorldHash() == hash &&
            saved == w.Progression.SaveString() && w.ActionSequence == seq && w.Stamina == stamina && w.Resource == focus,
            "lock880-reject-without-state-change-" + label);
    }

    private static void RejectBeforeAccept(Action<bool,string> require)
    {
        var w = World(out var a,out var b);
        Reject(w,0,999,require,"absent");
        Reject(w,2,a.Id,require,"guard");
        Reject(w,3,a.Id,require,"area");
        Reject(w,-1,a.Id,require,"unsupported");
        b.Xmm = b.PreviousXmm = w.PlayerXmm - 9000;
        Reject(w,0,b.Id,require,"range");
        b.Health=0;
        Reject(w,0,b.Id,require,"dead");
        b.Id=a.Id; // Ambiguous identity must fail even when one duplicate is dead.
        Reject(w,0,a.Id,require,"duplicate");
        var legacy=World(out a,out _,legacy:true);
        Reject(legacy,0,a.Id,require,"legacy-no-lock");
        require(legacy.ActivateSkill(0).Activated, "lock880-legacy-free-unchanged");
    }

    private static string Crossing(int slot,bool locked, bool explicitFarther,Action<bool,string> require)
    {
        var w=World(out var a,out var b);
        var target = explicitFarther ? b : a;
        int oldA=a.Health,oldB=b.Health,oldFocus=w.Resource,oldStamina=w.Stamina;
        var start=Act(w,slot,locked ? (int?)target.Id : null);
        require(start.Activated && start.HasTarget && start.TargetXmm == (locked ? target.Xmm : a.Xmm) &&
            Committed(start)==(locked ? (int?)target.Id : null) && Committed(w)==Committed(start) &&
            w.ActionSequence==1 && w.Stamina==oldStamina-w.CurrentActionTiming.Stamina &&
            w.Resource==oldFocus-SkillCatalog.Get(slot).FocusCost && a.Health==oldA && b.Health==oldB,
            "lock880-accepted-input-and-costs-" + slot + "-" + locked + "-" + explicitFarther);
        Reject(w,slot,b.Id,require,"active-no-retarget-" + slot + "-" + locked + "-" + explicitFarther);
        w.SetMoveInput(-10000,0);
        var timing=w.CurrentActionTiming;
        int impacts=0; var traces=new List<string>{Trace(w)};
        for(int tick=1;tick<=timing.Total;tick++)
        {
            w.Step();
            if(tick>=timing.Startup+1)w.SetMoveInput(0,0);
            if(w.Impacts.Count!=0)
            {
                impacts+=w.Impacts.Count;
                var hit=w.Impacts.Single();
                int expected=locked?target.Id:b.Id;
                require(tick==timing.Startup+1 && hit.HitMonsterIds.SequenceEqual(new[]{expected}) &&
                    Committed(hit)==(locked?(int?)target.Id:null) && hit.Hits==1 && hit.TotalDamage>0 &&
                    hit.TotalDamage==oldA-a.Health+oldB-b.Health,
                    "lock880-crossing-actual-impact-id-" + slot + "-" + locked + "-" + explicitFarther);
                Console.WriteLine("LOCK_880 cross slot="+slot+" locked="+locked+" farther="+explicitFarther+
                    " accepted="+Committed(start)+" hit="+expected+" damage="+hit.TotalDamage+
                    " facing="+w.FacingXbp+","+w.FacingZbp+" player="+w.PlayerXmm+","+w.PlayerZmm);
            }
            traces.Add(Trace(w));
        }
        require(impacts==1 && Committed(w)==null && w.ActionKind==CombatActionKind.None &&
            (locked && !explicitFarther ? a.Health<oldA && b.Health==oldB : a.Health==oldA && b.Health<oldB),
            "lock880-one-hit-no-substitution-no-repeat-" + slot + "-" + locked + "-" + explicitFarther);
        return string.Join("\n",traces)+"\n"+w.Progression.SaveString();
    }

    private static void Invalidated(string reason,Action<bool,string> require)
    {
        var w=World(out var a,out var b,reason=="range"?3000:1500);
        int bHealth=b.Health; int original=a.Health; int oldFocus=w.Resource;
        var r=Act(w,0,a.Id);
        require(r.Activated && Committed(r)==a.Id && Committed(w)==a.Id,"lock880-commit-before-invalidation-"+reason);
        int spentStamina=w.Stamina;
        var timing=w.CurrentActionTiming;
        if(reason=="range")w.SetMoveInput(-10000,0);
        w.Step(); // One actual windup tick before a deliberate test-only roster lifecycle event.
        MonsterState replacement=null;
        if(reason=="dead")a.Health=0;
        if(reason=="removed")w.Monsters.Remove(a);
        if(reason=="replaced")
        {
            ulong before=w.ComputeWorldHash(); int index=w.Monsters.IndexOf(a);
            replacement=(MonsterState)typeof(object).GetMethod("MemberwiseClone",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(a,null);
            w.Monsters[index]=replacement; // same value fields and ID, different actor incarnation
            require(w.ComputeWorldHash()!=before,"lock880-hash-binds-live-actor-membership-not-reference-hash");
        }
        if(reason=="duplicate")b.Id=a.Id;
        int impacts=0;
        for(int tick=2;tick<=timing.Total;tick++)
        {
            w.Step();
            if(tick>=timing.Startup+1)w.SetMoveInput(0,0);
            if(w.Impacts.Count==0)continue;
            var hit=w.Impacts.Single(); impacts++;
            require(tick==timing.Startup+1 && Committed(hit)==a.Id && hit.Hits==0 &&
                hit.TotalDamage==0 && hit.Kills==0 && hit.HitMonsterIds.Count==0 && !hit.HasTarget,
                "lock880-invalidated-target-clean-miss-"+reason);
            if(reason=="range")require(Dist2(w,a)>FixedMath.Square(w.AttackRange(0)),"lock880-actual-range-exceeded");
        }
        require(impacts==1 && Committed(w)==null && w.Stamina==spentStamina && w.Resource==oldFocus &&
            b.Health==bHealth && (reason=="dead"?a.Health==0:a.Health==original) &&
            (replacement==null||replacement.Health==original) && w.Kills==0 && !w.LootOnGround,
            "lock880-no-substitution-cost-or-reward-duplication-"+reason);
    }

    private static void HeroDeath(Action<bool,string> require)
    {
        foreach (bool locked in new[]{false,true})
        {
            var w=World(out var a,out var b);
            int hpA=a.Health,hpB=b.Health;
            require(Act(w,0,locked ? (int?)a.Id : null).Activated,"lock880-hero-death-actual-start-"+locked);
            w.Step();
            var beforeAction=w.ActionKind;int beforeTick=w.ActionTick,stamina=w.Stamina,focus=w.Resource;
            ulong sequence=w.ActionSequence;
            w.ReceiveBlowFrom(10000,a.Xmm,a.Zmm);
            require(w.GameOver&&w.ActionSequence==sequence&&w.Stamina==stamina&&w.Resource==focus&&
                a.Health==hpA&&b.Health==hpB&&w.Kills==0&&!w.LootOnGround,
                "lock880-hero-death-real-blow-preserves-costs-and-rewards-"+locked);
            if(!locked)
                require(Committed(w)==null&&w.ActionKind==beforeAction&&w.ActionTick==beforeTick,
                    "lock880-legacy-free-death-state-unchanged");
            else
                require(Committed(w)==null&&w.ActionKind==CombatActionKind.None&&w.ActionTick==0,
                    "lock880-lethal-hit-cancels-committed-action-immediately");
            for(int i=0;i<8;i++)w.Step();
            require(w.Impacts.Count==0&&a.Health==hpA&&b.Health==hpB&&w.Kills==0&&!w.LootOnGround,
                "lock880-hero-death-no-phantom-impact-"+locked);
            if(locked)
            {
                w.RestAtCheckpoint();
                require(!w.GameOver&&Committed(w)==null&&w.ActionKind==CombatActionKind.None,
                    "lock880-rest-after-death-does-not-resume-accepted-input");
                for(int i=0;i<8;i++)w.Step();
                require(w.Impacts.Count==0&&a.Health==hpA&&b.Health==hpB&&w.Kills==0&&!w.LootOnGround,
                    "lock880-rest-after-death-no-phantom-impact");
            }
        }
    }

    private static void AliveRest(bool lantern, bool locked, Action<bool,string> check)
    {
        var w=World(out var a,out var b);
        string name=(lantern?"lantern":"checkpoint")+"-"+(locked?"committed":"free");
        if(!w.TryGetCheckpointLanternAnchor(out long lx,out long lz))throw new InvalidOperationException("No real checkpoint anchor");
        SetPlayer(w,lx,lz);
        foreach(var m in w.Monsters)
        {
            m.Xmm=m.PreviousXmm=20000; m.Zmm=m.PreviousZmm=20000;
        }
        a.Xmm=a.PreviousXmm=lx+1500; a.Zmm=a.PreviousZmm=lz;
        if(lantern)
        {
            var light=w.UseCheckpointLantern();
            check(light.Accepted&&light.Lit&&w.CheckpointLanternLit&&w.NearCheckpointLantern,"lock880-alive-rest-real-lantern-light-"+name);
        }
        w.ApplyEnvironmentalDamage(15); // Actual preparation: rest must heal a living, wounded hero.
        int focus=w.Resource, stamina=w.Stamina;
        var start=Act(w,1,locked?(int?)a.Id:null);
        var timing=w.CurrentActionTiming;
        if(!start.Activated||timing.Startup<=1)throw new InvalidOperationException("Rest fixture did not enter heavy windup");
        w.Step();
        check(!w.GameOver&&w.ActionPhase==CombatPhase.Windup&&w.ActionTick==1&&Committed(w)==(locked?(int?)a.Id:null)&&
            w.Resource==focus-SkillCatalog.Get(1).FocusCost&&w.Stamina==stamina-timing.Stamina,
            "lock880-alive-rest-real-heavy-windup-costs-"+name);
        int spent=w.Stamina, tick=w.ActionTick; ulong seq=w.ActionSequence;
        var before=(w.Kills,w.Progression.LifetimeKills,w.Progression.TotalExperience,w.Progression.LootOrdinal,w.GroundLoot.Count);
        if(lantern)
        {
            // Deliberate external actor death lifecycle, as in Invalidated("dead"). Real lantern restores the same instance.
            a.Health=0; a.LootGranted=true;
        }
        int refilled=lantern?w.RestAtLantern():w.RestAtCheckpoint();
        check(refilled>=0&&!w.GameOver&&w.PlayerHealth==w.MaxPlayerHealth&&w.Resource==100&&w.Cooldowns.All(c=>c==0)&&
            w.Stamina==spent&&w.ActionSequence==seq&&before==(w.Kills,w.Progression.LifetimeKills,w.Progression.TotalExperience,w.Progression.LootOrdinal,w.GroundLoot.Count),
            "lock880-alive-rest-real-reset-no-refund-or-reward-"+name);
        if(lantern)
        {
            // Compare against the actual canonical constructor's roster, not a fabricated respawn or copied actor.
            var spawn=new List<MonsterState>(); ArenaSimulation.AddJourneyRoster(spawn,w.CryptDepth,w.Progression);
            var original=spawn.Single(m=>m.Id==a.Id);
            check(ReferenceEquals(w.Monsters.Single(m=>m.Id==a.Id),a)&&a.Health==a.MaxHealth&&a.Health==original.MaxHealth&&
                !a.LootGranted&&a.Xmm==original.Xmm&&a.Zmm==original.Zmm,
                "lock880-alive-lantern-real-same-instance-respawn-"+name);
        }
        bool retained=Committed(w).HasValue; var afterKind=w.ActionKind; int afterTick=w.ActionTick;
        ulong afterRestHash=w.ComputeWorldHash();
        check(locked?(!retained&&afterKind==CombatActionKind.None&&afterTick==0):(!retained&&afterKind==CombatActionKind.HeavyStrike&&afterTick==tick),
            "lock880-alive-rest-cancels-only-explicit-"+name);
        var hp=w.Monsters.Select(m=>m.Health).ToArray(); int impacts=0, committedImpacts=0, damage=0;
        for(int i=0;i<timing.Total+2;i++)
        {
            w.Step();
            impacts+=w.Impacts.Count; committedImpacts+=w.Impacts.Count(r=>Committed(r).HasValue);
            damage+=w.Impacts.Sum(r=>r.TotalDamage);
        }
        if(locked)
            check(impacts==0&&committedImpacts==0&&hp.SequenceEqual(w.Monsters.Select(m=>m.Health))&&
                before==(w.Kills,w.Progression.LifetimeKills,w.Progression.TotalExperience,w.Progression.LootOrdinal,w.GroundLoot.Count)&&Committed(w)==null,
                "lock880-alive-rest-no-old-impact-or-reward-"+name);
        else
            check(impacts==1&&committedImpacts==0&&Committed(w)==null,"lock880-alive-rest-preserves-free-impact-"+name);
        Console.WriteLine("LOCK_880 REST "+name+" retained="+retained+" action="+afterKind+" tick="+afterTick+" impacts="+impacts+
            " committedImpacts="+committedImpacts+" damage="+damage+" restHash="+afterRestHash+" finalHash="+w.ComputeWorldHash());
    }

    private static void LateLethalStep(bool locked,Action<bool,string> check)
    {
        var w=World(out var a,out var b,ax:1000);
        b.Xmm=b.PreviousXmm=w.PlayerXmm-1200;
        string name=locked?"committed":"free";
        // Prepare the hero at one HP through actual protected damage. Trigger the lethal blow via a real enemy's own Step.
        int chip=1;
        while(w.DamageAfterProtection(chip)<w.PlayerHealth-1)chip++;
        w.ApplyEnvironmentalDamage(chip);
        if(w.PlayerHealth!=1)throw new InvalidOperationException("Late lethal fixture did not prepare one HP");
        b.AttackCooldownTicks=0; // The ordinary second foe may now announce its natural blow.
        int stamina=w.Stamina;
        ulong began=w.CurrentTick;
        var start=Act(w,1,locked?(int?)a.Id:null);
        var timing=w.CurrentActionTiming;
        if(!start.Activated||timing.Total<=CombatV2Rules.StaminaRegenDelayTicks+1)throw new InvalidOperationException("Late lethal fixture did not enter long heavy");
        int spent=w.Stamina, incoming=w.IncomingAttacks;
        ulong seq=w.ActionSequence;
        check(spent==stamina-timing.Stamina,"lock880-late-lethal-real-heavy-cost-"+name);
        w.Step();
        int warning=b.BossWindupTicks;
        check(warning==CombatV2Rules.EnemyWindupTicks(b.Role,b.Kind)&&warning>CombatV2Rules.StaminaRegenDelayTicks&&
            !b.WindupAtCompanion&&!w.GameOver,"lock880-late-lethal-real-enemy-warning-"+name);
        while(!w.GameOver&&w.CurrentTick-began<(ulong)timing.Total+2)w.Step();
        ulong lethalTick=w.CurrentTick-began;
        check(w.GameOver&&w.IncomingAttacks==incoming+1&&lethalTick==(ulong)(warning+1)&&lethalTick>(ulong)CombatV2Rules.StaminaRegenDelayTicks&&
            lethalTick<=(ulong)timing.Total&&b.BossWindupTicks==0&&w.ActionSequence==seq,
            "lock880-late-lethal-real-step-kills-during-heavy-"+name);
        check(locked?(Committed(w)==null&&w.ActionKind==CombatActionKind.None&&w.ActionTick==0):
            (Committed(w)==null&&w.ActionKind==CombatActionKind.HeavyStrike&&w.ActionTick==(int)lethalTick),
            "lock880-late-lethal-clears-only-explicit-"+name);
        check(w.Stamina==spent,"lock880-late-lethal-no-stamina-regen-on-attack-tick-"+name);
        int lethalStamina=w.Stamina; ulong lethalHash=w.ComputeWorldHash();
        for(int i=0;i<4;i++)w.Step();
        check(w.Impacts.Count==0&&w.Stamina==lethalStamina&&w.ActionSequence==seq,"lock880-late-lethal-no-phantom-after-defeat-"+name);
        Console.WriteLine("LOCK_880 LATE_LETHAL "+name+" tick="+lethalTick+" warning="+warning+" stamina="+spent+"->"+lethalStamina+
            " action="+w.ActionKind+" lethalHash="+lethalHash+" finalHash="+w.ComputeWorldHash());
    }

    private static void RestAndLethalBoundaries(Action<bool,string> require)
    {
        // Collect independent fixture observations before failing, so both lifecycle paths and the lethal tick retain RED receipts.
        var results=new List<(bool Passed,string Label)>();
        Action<bool,string> collect=(passed,label)=>results.Add((passed,label));
        foreach(bool lantern in new[]{false,true})
        foreach(bool locked in new[]{false,true})AliveRest(lantern,locked,collect);
        foreach(bool locked in new[]{false,true})LateLethalStep(locked,collect);
        foreach(var result in results.Where(r=>!r.Passed))Console.WriteLine("LOCK_880 BOUNDARY_FAIL "+result.Label);
        foreach(var result in results)require(result.Passed,result.Label);
    }

    private static void SaveCold(Action<bool,string> require)
    {
        var w=World(out var a,out var b);
        var free=World(out _,out _);
        w.SaveHealthCheckpoint();free.SaveHealthCheckpoint();
        require(Act(w,0,a.Id).Activated&&free.ActivateSkill(0).Activated,"lock880-cold-start-accepted");
        w.Step();free.Step();
        string pending=w.SaveHealthCheckpoint();
        require(pending==free.SaveHealthCheckpoint() && CharacterProgression.TryLoad(pending,out var p),
            "lock880-pending-lock-not-serialized-relative-to-same-free-command");
        CharacterProgression.TryLoad(pending,out p);
        var cold=new ArenaSimulation(4711,p,1,LootCatalog.Version1);
        require(cold.ResumeHealthCheckpoint() && Committed(cold)==null && cold.ActionKind==CombatActionKind.None,
            "lock880-cold-pending-cancelled-by-existing-policy");
        for(int i=0;i<8;i++)cold.Step();
        require(cold.Kills==0 && !cold.LootOnGround && cold.Monsters.All(m=>m.Health==m.MaxHealth) && cold.Impacts.Count==0,
            "lock880-cold-no-phantom-impact");

        w=World(out a,out b);
        a.Health=1; // before acceptance, real lethal hit and real rewards
        require(Act(w,0,a.Id).Activated,"lock880-cold-lethal-accepted");
        for(int i=0;i<w.CurrentActionTiming.Startup+1;i++)w.Step();
        require(a.IsDead && a.LootGranted && w.Kills==1 && w.LootOnGround &&
            w.Impacts.Single().Kills==1,"lock880-cold-real-committed-kill");
        string committed=w.SaveHealthCheckpoint();
        require(CharacterProgression.TryLoad(committed,out p),"lock880-cold-committed-save-reads");
        cold=new ArenaSimulation(4711,p,1,LootCatalog.Version1);
        require(cold.ResumeHealthCheckpoint() && Committed(cold)==null && cold.ActionKind==CombatActionKind.None &&
            cold.Monsters.Single(m=>m.Id==a.Id).IsDead && cold.Monsters.Single(m=>m.Id==a.Id).LootGranted &&
            cold.Kills==1 && cold.GroundLoot.Count==w.GroundLoot.Count,
            "lock880-cold-keeps-committed-death-and-loot");
        var ordinal=cold.Progression.LootOrdinal;
        for(int i=0;i<12;i++)cold.Step();
        require(cold.Kills==1 && cold.GroundLoot.Count==w.GroundLoot.Count &&
            cold.Progression.LootOrdinal==ordinal && cold.Impacts.Count==0,
            "lock880-cold-no-duplicate-impact-or-loot");
    }

    private static void TravelAndRecovery(Action<bool,string> require)
    {
        var w=World(out var a,out var b,ax:1000);
        // The last real arena foe is still alive before acceptance, other foes were previously cleared.
        foreach(var m in w.Monsters.Where(m=>m!=a)){m.Health=0;m.LootGranted=true;}
        a.Health=1;
        require(Act(w,0,a.Id).Activated,"lock880-travel-lethal-start");
        int impact=w.CurrentActionTiming.Startup+1;
        for(int i=0;i<impact;i++)w.Step();
        require(a.IsDead&&w.CryptCleared&&w.LootOnGround&&Committed(w)==a.Id,
            "lock880-travel-actual-last-foe-and-committed-recovery");
        for(int i=0;i<8&&w.LootOnGround;i++)
            require(w.TryCollectLoot(),"lock880-travel-real-loot-pickup-"+i);
        require(!w.LootOnGround,"lock880-travel-no-pending-drop");
        var next=w.TryAdvanceCrypt();
        require(next!=null&&next.CryptDepth==w.CryptDepth+1&&next.Monsters.Any(m=>m.Id==a.Id&&!m.IsDead)&&
            Committed(next)==null&&next.ActionKind==CombatActionKind.None,
            "lock880-real-region-transition-same-id-reused-no-old-commit");
        next.Step();
        require(next.Impacts.Count==0&&next.Kills==0,"lock880-new-owner-no-phantom-impact");

        w=World(out a,out b);
        var unlocked=World(out _,out _);
        require(Act(w,0,a.Id).Activated&&unlocked.ActivateSkill(0).Activated&&
            w.ComputeWorldHash()!=unlocked.ComputeWorldHash(),"lock880-hash-identifies-opt-in-even-same-accepted-coordinates");
        impact=w.CurrentActionTiming.Startup+1;
        for(int i=0;i<=impact;i++)w.Step();
        require(w.ActionPhase==CombatPhase.Recovery&&Committed(w)==a.Id&&w.StartDodge(10000,0)&&
            w.ActionKind==CombatActionKind.Dodge&&Committed(w)==null,"lock880-recovery-dodge-clears-committed-id");
        w.Step();
        require(w.Impacts.Count==0,"lock880-recovery-dodge-no-extra-impact");
    }

    private static void SetPlayer(ArenaSimulation w,long x,long z)
    {
        foreach(string name in new[]{"PlayerXmm","PrevPlayerXmm"})typeof(ArenaSimulation).GetProperty(name).SetValue(w,x);
        foreach(string name in new[]{"PlayerZmm","PrevPlayerZmm"})typeof(ArenaSimulation).GetProperty(name).SetValue(w,z);
    }

    private static void Los(bool legacyLayout,Action<bool,string> require)
    {
        var w=legacyLayout?CryptDungeonTests.EnterFixed(123):CryptDungeonTests.Enter(seed:123);
        string label=legacyLayout?"legacy":"current";
        w.Progression.UseCombatV2();
        var layout=w.Progression.Dungeon.Current.Layout;
        var a=w.Monsters.First(m=>!m.IsDead);
        // Current actual integer steering speed and actual generated layout, not a mock wall.
        long speed=CombatV2Rules.CombatSpeedMmPerTick*w.Progression.MoveSpeedBp/10000L*CombatV2Rules.SlowSteeringBp/10000L;
        int windup=CombatV2Rules.Primary(w.Progression.Equipment.Weapon?.Definition,w.Progression.GearBonus(WeaponAffix.Haste)).Startup;
        long range=w.AttackRange(0),range2=FixedMath.Square(range);
        long px=0,pz=0,tx=0,tz=0,mx=0,mz=0;bool found=false;
        for(long z=-24000;z<=24000&&!found;z+=250)
        for(long x=-24000;x<=24000&&!found;x+=250)
        {
            if(!layout.CanStand(x,z))continue;
            foreach(var dir in new[]{(1L,0L),(-1L,0L),(0L,1L),(0L,-1L)})
            {
                long ex=x+dir.Item1*speed*windup,ez=z+dir.Item2*speed*windup;
                if(!Enumerable.Range(1,windup).All(k=>layout.CanStand(x+dir.Item1*speed*k,z+dir.Item2*speed*k)))continue;
                for(long dz=-2500;dz<=2500&&!found;dz+=500)
                for(long dx=-2500;dx<=2500&&!found;dx+=500)
                {
                    long qx=x+dx,qz=z+dz;
                    if(dx*dx+dz*dz>range2 || dx*dx+dz*dz<1500L*1500 ||
                        FixedMath.Square(qx-ex)+FixedMath.Square(qz-ez)>range2 ||
                        FixedMath.Square(qx-ex)+FixedMath.Square(qz-ez)<1500L*1500 ||
                        !layout.CanStand(qx,qz)||!layout.HasSight(x,z,qx,qz)||layout.HasSight(ex,ez,qx,qz))continue;
                    if(w.Monsters.Any(m=>m!=a && FixedMath.Square(m.Xmm-ex)+FixedMath.Square(m.Zmm-ez)<2000L*2000))continue;
                    px=x;pz=z;tx=qx;tz=qz;mx=dir.Item1;mz=dir.Item2;found=true;
                }
                if(found)break;
            }
        }
        require(found,"lock880-real-generated-map-sight-transition-found-"+label);
        SetPlayer(w,px,pz);a.Xmm=a.PreviousXmm=tx;a.Zmm=a.PreviousZmm=tz;
        foreach(var m in w.Monsters)m.AttackCooldownTicks=CombatV2Rules.EnemyRecoveryTicks(m.Role,m.Kind);
        int hp=a.Health;
        var selectedUi=new AreArpg.UnityClient.CombatTargetSelection();
        require(w.TryCaptureCombatTarget(a.Id,out var sightCapture)&&selectedUi.Toggle(w,sightCapture,14000),"lock880-touch-real-los-select-"+label);
        require(layout.HasSight(px,pz,tx,tz)&&Act(w,0,a.Id).Activated,"lock880-real-sight-at-acceptance-"+label);
        w.SetMoveInput(mx*10000,mz*10000);
        var timing=w.CurrentActionTiming;
        int impacts=0;
        for(int tick=1;tick<=timing.Total;tick++)
        {
            w.Step();
            if(tick>=timing.Startup+1)w.SetMoveInput(0,0);
            if(w.Impacts.Count==0)continue;
            var hit=w.Impacts.Single();impacts++;
            require(!layout.HasSight(w.PlayerXmm,w.PlayerZmm,a.Xmm,a.Zmm)&&Dist2(w,a)<=range2 &&
                Committed(hit)==a.Id && hit.Hits==0&&hit.TotalDamage==0&&hit.HitMonsterIds.Count==0,
                "lock880-real-wall-between-acceptance-and-impact-no-hit-"+label);
        }
        require(impacts==1&&a.Health==hp&&Committed(w)==null,"lock880-los-miss-no-damage-"+label);
        Reject(w,0,a.Id,require,"actual-wall-at-acceptance-"+label);
        ulong sightHash=w.ComputeWorldHash(); string sightSave=w.Progression.SaveString();
        selectedUi.BeginFrame(); selectedUi.Invalidate(w,14000);
        require(!selectedUi.Current.HasValue&&!selectedUi.TryIntent(w,0,out _)&&w.ComputeWorldHash()==sightHash&&w.Progression.SaveString()==sightSave,
            "lock880-touch-real-wall-clears-lock-no-free-"+label);
        Console.WriteLine("LOCK_880 LOS start="+px+","+pz+" end="+w.PlayerXmm+","+w.PlayerZmm+
            " target="+tx+","+tz+" layout="+w.Progression.Dungeon.LayoutRevision);
    }

    // Real Core and the same typed buffer/drain used by Unity, without a synthetic combat loop.
    private static string BufferedExplicitFollowUp(Action<bool,string> require)
    {
        var w=World(out var a,out var b);
        foreach(var m in w.Monsters) m.AttackCooldownTicks=100000;
        b.Health=b.MaxHealth=100000;
        var chain=new AreArpg.UnityClient.StandingMeleeChain();
        chain.Observe(w,false);
        require(AreArpg.UnityClient.PendingSkillIntent.TryExplicit(w,0,b.Id,out var intent),"lock880-pending-capture-explicit");
        require(intent.Activate(w).Activated&&chain.Accept(w,intent)==0,"lock880-pending-start-explicit");
        for(int i=0;i<30&&w.ActionPhase==CombatPhase.Windup;i++)w.Step();
        require(chain.Buffer(w,intent)&&chain.Buffer(w,intent),"lock880-pending-buffer-explicit-followup");
        require(AreArpg.UnityClient.PendingSkillIntent.TryExplicit(w,0,a.Id,out var other)&&!chain.Buffer(w,other)&&!chain.Buffer(w,0),"lock880-pending-no-retarget-or-free-overwrite");
        for(int i=0;i<40&&(w.ActionKind!=CombatActionKind.None||w.Cooldowns[0]>0);i++)w.Step();
        chain.Observe(w,false);
        require(chain.TakeReady(w)==-1,"lock880-pending-no-slot-only-drain");
        require(chain.TryTakeReady(w,out var ready)&&ready.SameAs(intent),"lock880-pending-followup-ready");
        require(!chain.TryTakeReady(w,out _),"lock880-pending-only-one-drain");
        a.Xmm=a.PreviousXmm=w.PlayerXmm+700;a.Zmm=a.PreviousZmm=w.PlayerZmm;
        b.Xmm=b.PreviousXmm=w.PlayerXmm-1700;b.Zmm=b.PreviousZmm=w.PlayerZmm;
        int hpA=a.Health,hpB=b.Health,stamina=w.Stamina,focus=w.Resource;ulong sequence=w.ActionSequence;
        var second=ready.Activate(w);
        require(second.Activated&&Committed(second)==b.Id&&Committed(w)==b.Id&&w.ActionSequence==sequence+1&&
            w.Stamina==stamina-w.CurrentActionTiming.Stamina&&w.Resource==focus-SkillCatalog.Get(0).FocusCost&&chain.Accept(w,ready)==1,
            "lock880-pending-followup-never-downgrades-to-free");
        var trace=new List<string>{Trace(w)}; int impacts=0;
        var timing=w.CurrentActionTiming;
        for(int i=0;i<timing.Total;i++)
        {
            w.Step(); trace.Add(Trace(w));
            foreach(var hit in w.Impacts){impacts++;require(hit.HitMonsterIds.SequenceEqual(new[]{b.Id})&&Committed(hit)==b.Id&&hit.TotalDamage>0,"lock880-pending-followup-actual-locked-impact");}
        }
        require(impacts==1&&a.Health==hpA&&b.Health<hpB&&w.Kills==0&&!w.LootOnGround&&Committed(w)==null,"lock880-pending-followup-no-repeat-or-reward");
        return string.Join("\n",trace)+"\n"+w.Progression.SaveString();
    }

    private static void PendingInvalidation(Action<bool,string> require)
    {
        foreach(string reason in new[]{"dead","removed","replaced","duplicate","rest","lantern","foreign"})
        {
            var w=World(out var a,out var b);
            if(reason=="lantern")
            {
                if(!w.TryGetCheckpointLanternAnchor(out long lx,out long lz))throw new InvalidOperationException("No real checkpoint anchor");
                SetPlayer(w,lx,lz);
                var light=w.UseCheckpointLantern();
                require(light.Accepted&&light.Lit&&w.NearCheckpointLantern,"lock880-pending-lantern-real-light");
            }
            require(AreArpg.UnityClient.PendingSkillIntent.TryExplicit(w,0,a.Id,out var intent),"lock880-pending-capture-"+reason);
            if(reason=="dead")a.Health=0;
            if(reason=="removed")w.Monsters.Remove(a);
            if(reason=="replaced")w.Monsters[w.Monsters.IndexOf(a)]=(MonsterState)typeof(object).GetMethod("MemberwiseClone",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(a,null);
            if(reason=="duplicate")b.Id=a.Id;
            if(reason=="rest")w.RestAtCheckpoint();
            if(reason=="lantern")
            {
                a.Health=0; a.LootGranted=true;
                require(w.RestAtLantern()>=0&&ReferenceEquals(w.Monsters.Single(m=>m.Id==a.Id),a)&&a.Health==a.MaxHealth&&!a.LootGranted,
                    "lock880-pending-lantern-real-same-instance-revive");
            }
            if(reason=="rest"||reason=="lantern")
                require(AreArpg.UnityClient.PendingSkillIntent.TryExplicit(w,0,a.Id,out var fresh)&&fresh.IsCurrent(w)&&!fresh.SameAs(intent),
                    "lock880-pending-fresh-rest-epoch-"+reason);
            if(reason=="foreign")w=World(out _,out _);
            ulong hash=w.ComputeWorldHash(),seq=w.ActionSequence; string save=w.Progression.SaveString(); int stamina=w.Stamina,focus=w.Resource;
            require(!intent.IsCurrent(w)&&!intent.Activate(w).Activated&&hash==w.ComputeWorldHash()&&save==w.Progression.SaveString()&&
                seq==w.ActionSequence&&stamina==w.Stamina&&focus==w.Resource,"lock880-pending-invalid-no-state-change-"+reason);
        }
    }

    // P2: shared UI selection state and the actual Core accepted action, no simulated impact loop.
    private static void SelectedIncarnationAtAdmission(Action<bool,string> require)
    {
        var w=World(out var a,out var b);
        var ui=new AreArpg.UnityClient.CombatTargetSelection();
        require(w.TryCaptureCombatTarget(a.Id,out var selected),"lock880-touch-capture-visible-actor");
        require(ui.Toggle(w,selected,14000),"lock880-touch-explicit-select");
        ui.BeginFrame();
        var replacement=(MonsterState)typeof(object).GetMethod("MemberwiseClone",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(a,null);
        w.Monsters[w.Monsters.IndexOf(a)]=replacement;
        require(selected.MatchesActor(a)&&!selected.MatchesActor(replacement),"lock880-touch-projected-old-incarnation-not-replacement");
        require(w.TryCaptureCombatTarget(a.Id,out var fresh)&&!fresh.MatchesActor(a)&&fresh.MatchesActor(replacement),"lock880-touch-fresh-token-requires-matching-new-projection");
        // The real Core roster changed, but the foreground display stamp still owns the old actor.
        // Candidate order cannot let the current valid actor behind it borrow the tap.
        var frontRank=new AreArpg.UnityClient.CombatTapRank(100,0,a.Id);
        var rearRank=new AreArpg.UnityClient.CombatTapRank(200,0,b.Id);
        var forward=new AreArpg.UnityClient.CombatTapChoice(); forward.Consider(frontRank,a); forward.Consider(rearRank,b);
        var reverse=new AreArpg.UnityClient.CombatTapChoice(); reverse.Consider(rearRank,b); reverse.Consider(frontRank,a);
        require(!forward.TryCapture(w,14000,out _)&&!reverse.TryCapture(w,14000,out _),"lock880-touch-stale-front-never-falls-through-to-live-rear");
        var clear=new AreArpg.UnityClient.CombatTapChoice(); clear.Consider(rearRank,b);
        require(clear.TryCapture(w,14000,out var clearToken)&&clearToken.TargetId==b.Id,"lock880-touch-clear-live-actor-still-selectable");
        var projectedReplacement=new AreArpg.UnityClient.CombatTapChoice(); projectedReplacement.Consider(frontRank,replacement); projectedReplacement.Consider(rearRank,b);
        require(projectedReplacement.TryCapture(w,14000,out var projectedToken)&&projectedToken.SameAs(fresh),"lock880-touch-new-projection-authorizes-only-new-front-incarnation");
        ui.Invalidate(w,14000);
        require(!ui.TryIntent(w,0,out _),"lock880-touch-selection-does-not-recapture-replacement");
        require(!ui.Current.HasValue,"lock880-touch-stale-reticle-cleared");
        ui.BeginFrame();
        require(ui.TryIntent(w,0,out var free)&&!free.IsExplicit,"lock880-touch-next-visible-unlocked-frame-free");
        require(w.TryCaptureCombatTarget(b.Id,out var targetB)&&ui.Toggle(w,targetB,14000),"lock880-touch-deliberate-select-b");
        require(ui.TryIntent(w,0,out free)&&!free.IsExplicit,"lock880-touch-same-frame-selection-does-not-rewrite-tap");
        ui.BeginFrame();
        require(w.TryCaptureCombatTarget(a.Id,out var targetA)&&ui.Toggle(w,targetA,14000),"lock880-touch-deliberate-switch-a");
        require(ui.TryIntent(w,0,out var locked)&&locked.IsExplicit,"lock880-touch-frame-captures-b");
        require(locked.Activate(w).Activated&&Committed(w)==b.Id,"lock880-touch-same-frame-switch-no-retarget");
        ui.BeginFrame();
        require(ui.Toggle(w,targetA,14000)&&!ui.Current.HasValue,"lock880-touch-same-target-unlocks");
        require(ui.TryIntent(w,3,out var area)&&!area.IsExplicit,"lock880-touch-area-skill-keeps-free-contract");
        ui.Clear(); ui.BeginFrame();
        require(ui.TryIntent(w,0,out free)&&!free.IsExplicit,"lock880-touch-cancel-clears-selection-and-frame");
        require(ui.Toggle(w,targetB,14000),"lock880-touch-display-loss-capture");
        ui.BeginFrame(); ui.LoseDisplay();
        require(!ui.TryIntent(w,0,out _) && !ui.Current.HasValue,"lock880-touch-display-loss-no-hidden-or-free-attack");
        ui.BeginFrame();
        require(ui.TryIntent(w,0,out free)&&!free.IsExplicit,"lock880-touch-next-visible-free-after-display-loss");
        require(ui.Toggle(w,targetB,14000),"lock880-touch-range-loss-capture");
        ui.BeginFrame(); b.Xmm=w.PlayerXmm+14001; b.Zmm=w.PlayerZmm;
        ui.Invalidate(w,14000);
        require(!ui.Current.HasValue&&!ui.TryIntent(w,0,out _),"lock880-touch-outside-existing-selection-radius-no-free");
        var rankA=new AreArpg.UnityClient.CombatTapRank(100,50,2);
        var rankB=new AreArpg.UnityClient.CombatTapRank(100,50,1);
        require(rankB.Before(rankA)&&!rankA.Before(rankB),"lock880-touch-exact-tie-stable-id");
        require(new AreArpg.UnityClient.CombatTapRank(99,999,3).Before(rankB)&&new AreArpg.UnityClient.CombatTapRank(100,49,9).Before(rankB),"lock880-touch-depth-angle-order");
    }

    public static void Run(Action<bool,string> require)
    {
        Api=typeof(ArenaSimulation).GetMethod("ActivateSkill",new[]{typeof(int),typeof(int?)});
        OwnerId=typeof(ArenaSimulation).GetProperty("CommittedTargetId");
        ResultId=typeof(SkillResult).GetField("CommittedTargetId");
        require(Api!=null&&OwnerId!=null&&ResultId!=null,"lock880-explicit-accepted-target-contract");
        RejectBeforeAccept(require);
        require(BufferedExplicitFollowUp(require)==BufferedExplicitFollowUp(require),"lock880-pending-exact-replay");
        PendingInvalidation(require);
        SelectedIncarnationAtAdmission(require);
        foreach(int slot in new[]{0,1})
        foreach(bool locked in new[]{false,true})
        {
            string s=Crossing(slot,locked,false,require), t=Crossing(slot,locked,false,require);
            require(s==t,"lock880-exact-tick-hash-save-replay-"+slot+"-"+locked);
        }
        Crossing(0,true,true,require);
        foreach(string why in new[]{"dead","removed","replaced","duplicate","range"})Invalidated(why,require);
        HeroDeath(require);
        RestAndLethalBoundaries(require);
        SaveCold(require);
        TravelAndRecovery(require);
        Los(true,require);
        Los(false,require);
        var free=World(out var a,out _);var nullable=World(out _,out _);
        free.ActivateSkill(0);Act(nullable,0,null);
        require(free.ComputeWorldHash()==nullable.ComputeWorldHash(),"lock880-null-input-exact-free-hash");
        for(int i=0;i<8;i++){free.Step();nullable.Step();require(free.ComputeWorldHash()==nullable.ComputeWorldHash(),"lock880-null-input-exact-free-tick-"+i);}
    }
}
