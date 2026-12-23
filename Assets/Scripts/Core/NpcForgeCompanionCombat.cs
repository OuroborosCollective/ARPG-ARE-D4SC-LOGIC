using System;
using System.Globalization;
using AshenCrypt.MemoryForge;

namespace AreArpg.Core
{
    public sealed partial class ArenaSimulation
    {
        private void PerceiveRattlerCompanion(bool playerPerceived,long playerDistance)
        {
            var c=Progression.Companion;if(!CompanionPresent||c.Health<=0)return;
            var r=Progression.Rattler;var m=r.Creature;
            long distance=DistanceSquared(m.Xmm,m.Zmm,c.Xmm,c.Zmm);
            bool noise=(!r.Sneaking&&(c.Xmm!=c.PreviousXmm||c.Zmm!=c.PreviousZmm))||c.AttackFlash==3;
            bool perceived=distance<=FixedMath.Square(RattlerEncounter.SmellRadius)||noise&&distance<=FixedMath.Square(RattlerEncounter.HearingRadius);
            if(perceived&&(!playerPerceived||distance<playerDistance)){r.TargetX=c.Xmm;r.TargetZ=c.Zmm;r.MemoryTicks=60;}
        }
        /// <summary>Existing ordinary-monster combat can target the nearer living party actor.</summary>
        private bool StepMonsterAgainstCompanion(MonsterState enemy)
        {
            if(!CompanionIsNearerTarget(enemy,out long distance2))return false;
            var c=Progression.Companion;
            if(!ForgeCreatureMayAttack(enemy))return true;
            // Combat v2: a creature attacks the companion from its role's range, as it does the player; a ranged one
            // announces from afar instead of walking up to melee distance first.
            if(distance2>FixedMath.Square(CombatV2?MonsterRoles.AttackRangeMm(enemy.Role):1650))
            {
                // Combat v2: the same table speed as toward the player (issue #127 section 4).
                long distance=Math.Max(1,FixedMath.IntegerSqrt(distance2)),speed=CombatV2?CombatV2Rules.EnemyChaseSpeedMmPerTick(enemy.Role,enemy.Family,enemy.Kind):enemy.Kind>=2?190:MonsterSpeedMmPerTick;
                long nx=enemy.Xmm+(c.Xmm-enemy.Xmm)*speed/distance,nz=enemy.Zmm+(c.Zmm-enemy.Zmm)*speed/distance;
                if(CanStand(nx,nz)){enemy.Xmm=nx;enemy.Zmm=nz;}else if(CanStand(nx,enemy.Zmm))enemy.Xmm=nx;else if(CanStand(enemy.Xmm,nz))enemy.Zmm=nz;
            }
            else if(enemy.AttackCooldownTicks==0&&CombatV2)
            {
                // Combat v2: the blow at the companion is announced like one at the player; Step resolves it.
                int windup=CombatV2Rules.EnemyWindupTicks(enemy.Role,enemy.Kind);
                enemy.BossWindupTicks=windup;enemy.WindupAtCompanion=true;
                enemy.AttackCooldownTicks=windup+1+CombatV2Rules.EnemyRecoveryTicks(enemy.Role,enemy.Kind);
            }
            else if(enemy.AttackCooldownTicks==0)
            {
                enemy.AttackCooldownTicks=enemy.Kind>=2?12:17;
                enemy.LastImmediateStrikeTarget = (c.Xmm, c.Zmm);
                DamageCompanion(enemy,enemy.Kind>=2?105:enemy.Kind==1?60:40);
            }
            return true;
        }
        /// <summary>An ordinary creature goes for the companion when he is alive, in sight, within 14 m and nearer than the player.</summary>
        private bool CompanionIsNearerTarget(MonsterState enemy,out long distance2)
        {
            distance2=0;var c=Progression.Companion;
            if(!CompanionPresent||c.Health<=0||c.Status==CompanionStatus.Dead||
                (enemy.Kind>=3 && enemy.Rift!=RiftFoe.Warlord) || SleepingWarlord(enemy))return false;
            distance2=DistanceSquared(enemy.Xmm,enemy.Zmm,c.Xmm,c.Zmm);
            return distance2<DistanceSquared(enemy.Xmm,enemy.Zmm,PlayerXmm,PlayerZmm)&&distance2<=FixedMath.Square(14000)&&CombatSight(enemy.Xmm,enemy.Zmm,c.Xmm,c.Zmm);
        }
        /// <summary>
        /// Combat v2: the saved worlds keep a creature's attack cooldown but not its windup counter. A blow that was
        /// still announced when the world was saved is read back from the cooldown, so it lands on the tick it was
        /// due instead of leaving the creature standing idle. Its target was saved with the cooldown and stays
        /// what it was. A legacy world announces nothing and drops a target mark a save may claim.
        /// </summary>
        private void RestoreAnnouncedBlows()
        {
            foreach(MonsterState enemy in Monsters)
            {
                // A creature killed during its blow at the companion keeps the mark (the dead are not stepped); its blow
                // never comes, so the next save holds the plain cooldown (a revision-7 mark included, review 2026-12-16).
                if(enemy.IsDead){enemy.WindupAtCompanion=false;continue;}
                // The bear and the Rattler save their own windup.
                if(enemy.Kind==4||enemy.Kind==5||enemy.BossWindupTicks>0)continue;
                int left=CombatV2?CombatV2Rules.EnemyWindupTicksLeft(enemy.Role,enemy.Kind,enemy.AttackCooldownTicks):0;
                enemy.BossWindupTicks=left;
                if(left==0)enemy.WindupAtCompanion=false;
            }
        }
        /// <summary>Combat v2: an announced blow aimed at the companion lands only if he is still in reach and in sight.</summary>
        private void StrikeCompanionInReach(MonsterState enemy,long reachMm)
        {
            var c=Progression.Companion;
            if(!CompanionPresent||c.Health<=0||c.Status==CompanionStatus.Dead)return;
            if(DistanceSquared(enemy.Xmm,enemy.Zmm,c.Xmm,c.Zmm)>FixedMath.Square(reachMm)||!CombatSight(enemy.Xmm,enemy.Zmm,c.Xmm,c.Zmm))return;
            DamageCompanion(enemy,enemy.Kind>=2?105:enemy.Kind==1?60:40,committed:true);
        }
        private void DamageCompanion(MonsterState source,int amount,bool committed=false)
        {
            var c=Progression.Companion;if(!CompanionPresent||c.Health<=0||amount<=0)return;
            // A withdrawn companion is off the field and takes no further damage.
            if(Progression.CompanionRecovery.Wounded)return;
            int applied=Math.Max(1,(int)((long)amount*(10000-Math.Min(3500,CompanionBonus(WeaponAffix.Ward)+(CompanionShield?.Definition.BasePower??0)))/10000));
            int priorHealth=c.Health;
            c.Health=Math.Max(0,c.Health-applied);
            LearnCreatureHit(source,priorHealth-c.Health,committed,"hunter");
            if(c.Health>0)
            {
                // A non-lethal defeat withdraws the companion for one to two game days instead of killing them.
                if(c.Health<=CompanionRecoveryState.WoundThresholdHealth)Progression.CompanionRecovery.Wound(c,source.Kind>=2?2:1);
                return;
            }
            c.Status=CompanionStatus.Dead;c.TargetId=-1;c.AttackFlash=0;
            // After the last allowed revival a companion death becomes permanent (only the holy cloth revives then).
            Progression.CompanionRecovery.MarkDeath();
            var forge=Progression.Social.Forge;
            string actor=ForgeCreatureId(source);
            var e=forge.Archive.Append(MemoryKind.Death,actor,"hunter",forge.ProcessedTicks,10000,true,"companion.death",new RelationshipChange(fear:5000));
            foreach(var npc in Npcs)
                if(npc.Memory.Health>0&&DistanceSquared(npc.Xmm,npc.Zmm,c.Xmm,c.Zmm)<=FixedMath.Square(8000)&&CombatSight(npc.Xmm,npc.Zmm,c.Xmm,c.Zmm))
                    forge.Archive.Learn(NpcForgeState.Identity(npc.Id),e.Id,KnowledgeOrigin.Witnessed,NpcForgeState.Identity(npc.Id),forge.ProcessedTicks);
        }

        /// <summary>Rescue a withdrawn companion in person; once per wound, remembered by MemoryForge.</summary>
        public SocialResult RescueCompanion()
        {
            var r=new SocialResult{SpeakerId=3};
            var c=Progression.Companion;
            if(GameOver||!Progression.CompanionRecovery.Wounded||!c.HasJoined||c.Status==CompanionStatus.Dead)return r;
            if(Progression.CompanionRecovery.Rescued)return r;
            if(!CompanionPresent||DistanceSquared(PlayerXmm,PlayerZmm,c.Xmm,c.Zmm)>FixedMath.Square(2400)||!CombatSight(PlayerXmm,PlayerZmm,c.Xmm,c.Zmm))return r;
            if(!Progression.CompanionRecovery.MarkRescued())return r;
            int remaining=Progression.CompanionRecovery.RecoveryTicks;
            var forge=Progression.Social.Forge;
            if(forge!=null)
            {
                var e=forge.Archive.Append(MemoryKind.Help,"player","hunter",forge.ProcessedTicks,6000,false,"companion.rescue",new RelationshipChange(trust:1500,gratitude:2500));
                forge.Archive.Learn("hunter",e.Id,KnowledgeOrigin.Self,"hunter",forge.ProcessedTicks);
            }
            int perDay=(int)WorldSkyClock.TicksPerDay;int days=(remaining+perDay-1)/perDay;
            r.Accepted=true;r.Text="Jäger: Du bist zurückgekommen. Kaum jemand tut das. Ich bin in "+days+" Tagen wieder bereit.";
            return r;
        }

        /// <summary>Collect a companion revived by Orsel at the mill sickbed; only in the mill region (act 4).</summary>
        public SocialResult CollectRevivedCompanion()
        {
            var r=new SocialResult{SpeakerId=3};
            var c=Progression.Companion;
            if(GameOver||Progression.EntryAct!=4||!c.HasJoined||c.Status!=CompanionStatus.Waiting||c.Health<=0)return r;
            if(Progression.CompanionRecovery.PermanentlyDead)return r;
            c.Status=CompanionStatus.Following;
            c.Area=CurrentAreaId;c.AreaSeed=CompanionAreaSeed;c.AreaDepth=CompanionAreaDepth;
            BindCompanion(true);
            r.Accepted=true;r.Text="Orsel: Er hat es überstanden. Nimm ihn mit, aber bring ihn mir nicht zu oft.";
            return r;
        }

        /// <summary>Revive a permanently dead companion with the holy revive cloth at the mill (act 4).</summary>
        public SocialResult ReviveWithHolyCloth()
        {
            var r=new SocialResult{SpeakerId=3};
            var c=Progression.Companion;
            if(GameOver||Progression.EntryAct!=4||!c.HasJoined)return r;
            if(!Progression.CompanionRecovery.PermanentlyDead)return r;
            if(!Progression.Crafting.ConsumeReviveCloth())return r;
            if(!Progression.CompanionRecovery.ReviveFromPermanentDeath(c))return r;
            BindCompanion(true);
            r.Accepted=true;r.Text="Das heilige Tuch wirkt. Der Jäger atmet wieder.";
            return r;
        }
    }
}
