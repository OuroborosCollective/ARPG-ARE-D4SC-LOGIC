using System;

namespace AreArpg.Core
{
    public sealed partial class ArenaSimulation
    {
        private int WatchSite => InDungeon || InJourney || InForest || Progression.EntryAct==2 ? 0 :
            InKilnYard ? WorldWatchPost.Kilns : InCourt ? WorldWatchPost.Forecourt :
            Progression.EntryAct==1 ? WorldWatchPost.Ossuary :
            Progression.EntryAct==0 && CryptDepth==2 ? WorldWatchPost.EmberSmithy : Progression.EntryAct;

        private void BindWatchPosts()
        {
            Progression.WatchCapture?.Invoke();
            Progression.WatchCapture=null;
            if(!CombatV2 || WatchSite==0) return;
            foreach(var post in WorldWatchPost.All)
            {
                if(post.Site!=WatchSite)continue;
                var actor=NewMonster(post.Id,post.Kind,post.X,post.Z,post.Health);
                actor.Family=post.Family; actor.Role=post.Role;
                if(Progression.WatchStates.TryGetValue(post.Id,out var checkpoint))
                {
                    actor.Health=checkpoint.Health; actor.LootGranted=actor.IsDead;
                    actor.Xmm=actor.PreviousXmm=checkpoint.X; actor.Zmm=actor.PreviousZmm=checkpoint.Z;
                    actor.AttackCooldownTicks=checkpoint.Cooldown; actor.BossWindupTicks=checkpoint.Windup;
                    if(checkpoint.Bag!=null)AddWatchSupply(post.Id,checkpoint.Bag,actor.Xmm,actor.Zmm);
                    if(checkpoint.Ground)GroundLoot.Add(new LootState {Id=post.Id,Xmm=actor.Xmm,Zmm=actor.Zmm,Item=checkpoint.Item,WeaponBonus=post.Kind==1?17:8});
                }
                Monsters.Add(actor);
            }
            Progression.WatchCapture=CaptureWatchPosts;
        }

        private void CaptureWatchPosts()
        {
            foreach(var actor in Monsters)
            {
                var post=WorldWatchPost.Find(actor.Id);
                if(post==null) continue;
                var drop=actor.IsDead ? GroundLoot.Find(loot=>loot.Id==post.Id) : null;
                if(actor.Health==post.Health && actor.Xmm==post.X && actor.Zmm==post.Z && actor.AttackCooldownTicks==0 && actor.BossWindupTicks==0)
                    Progression.WatchStates.Remove(actor.Id);
                else Progression.WatchStates[actor.Id]=new WatchCheckpoint(actor,drop,actor.IsDead?_watchBags.Find(bag=>bag.Id==post.Id)?.Bag:null);
            }
        }

        // The arrival point on either side of an open stair is safe for taking bearings and retreating.
        public bool AtCaveRefuge(long x,long z)
        {
            if(!CombatV2 || (!InDungeon && !InJourneyCave))return false;
            long lowX=InJourneyCave?JourneyGeometry.ReturnX:0,lowZ=InJourneyCave?JourneyGeometry.ReturnZ:-24000;
            if(DistanceSquared(x,z,lowX,lowZ)<=FixedMath.Square(5200)) return true;
            // A sealed descent or a final boss chamber is never a protected shooting position.
            if(InJourneyCave ? !JourneyForwardOpen : !DungeonForwardOpen) return false;
            long highX=InJourneyCave?JourneyGeometry.ForwardX:0,highZ=InJourneyCave?JourneyGeometry.ForwardZ:24000;
            return DistanceSquared(x,z,highX,highZ)<=FixedMath.Square(5200);
        }

        private bool WatchCanEngage(MonsterState enemy)
        {
            if(AtCaveRefuge(PlayerXmm,PlayerZmm))return false;
            var post=WorldWatchPost.Find(enemy.Id);
            if(post==null)return true;
            bool alerted=enemy.Xmm!=post.X || enemy.Zmm!=post.Z || enemy.BossWindupTicks>0 || enemy.AttackCooldownTicks>0;
            return post.Contains(PlayerXmm,PlayerZmm,alerted?WorldWatchPost.TerritoryMm:WorldWatchPost.NoticeMm);
        }

        private bool WatchMovementAllowed(MonsterState enemy,long x,long z)
        {
            var post=WorldWatchPost.Find(enemy.Id);
            return (post==null || post.Contains(x,z,WorldWatchPost.TerritoryMm)) && !AtCaveRefuge(x,z) && CanStand(x,z);
        }

        // For group side rooms and the fortress, the very same walls that stop movement stop the shot.
        private bool WatchSight(MonsterState enemy,long x,long z)
        {
            if(!CombatSight(x,z,enemy.Xmm,enemy.Zmm))return false;
            var post=WorldWatchPost.Find(enemy.Id);
            if(post==null)return true;
            if(!post.Contains(x,z,WorldWatchPost.TerritoryMm))return false;
            if(post.Fjord!=FjordPlace.None)return true; // Act 10 already queries its collision geometry in CombatSight.
            long dx=enemy.Xmm-x,dz=enemy.Zmm-z;
            long steps=(Math.Max(Math.Abs(dx),Math.Abs(dz))+124)/125;
            for(long i=1;i<steps;i++)if(!CanStand(x+dx*i/steps,z+dz*i/steps))return false;
            return true;
        }

        private void WithdrawWatch(MonsterState enemy)
        {
            enemy.BossWindupTicks=0;
            if(enemy.AttackCooldownTicks>0)enemy.AttackCooldownTicks--;
            var post=WorldWatchPost.Find(enemy.Id);
            if(post==null || (enemy.Xmm==post.X && enemy.Zmm==post.Z))return;
            long dx=post.X-enemy.Xmm,dz=post.Z-enemy.Zmm;
            long distance=Math.Max(1,FixedMath.IntegerSqrt(dx*dx+dz*dz));
            long step=Math.Min(distance,MonsterRoles.SpeedMmPerTick(enemy.Role,enemy.Family));
            long nx=enemy.Xmm+dx*step/distance,nz=enemy.Zmm+dz*step/distance;
            if(WatchMovementAllowed(enemy,nx,nz)){enemy.Xmm=nx;enemy.Zmm=nz;}
            else if(WatchMovementAllowed(enemy,nx,enemy.Zmm))enemy.Xmm=nx;
            else if(WatchMovementAllowed(enemy,enemy.Xmm,nz))enemy.Zmm=nz;
        }

        // Generated farm groups share two attack openings. Committed windups keep priority, ties use the immutable ID.
        private int _caveFirst=-1,_caveSecond=-1;
        private void SelectCaveAttackers()
        {
            if(!CombatV2 || (!InDungeon && !InJourneyCave))return;
            _caveFirst=_caveSecond=-1;
            if(AtCaveRefuge(PlayerXmm,PlayerZmm))return;
            long first=long.MaxValue,second=long.MaxValue;
            foreach(var actor in Monsters)
            {
                if(actor.IsDead)continue;
                long distance=DistanceSquared(actor.Xmm,actor.Zmm,PlayerXmm,PlayerZmm);
                if(distance>FixedMath.Square(14000) || !CombatSight(PlayerXmm,PlayerZmm,actor.Xmm,actor.Zmm))continue;
                long priority=distance+(actor.BossWindupTicks>0?0:FixedMath.Square(15000));
                if(priority<first || priority==first && actor.Id<_caveFirst)
                {second=first;_caveSecond=_caveFirst;first=priority;_caveFirst=actor.Id;}
                else if(priority<second || priority==second && actor.Id<_caveSecond)
                {second=priority;_caveSecond=actor.Id;}
            }
        }
        private bool HasCaveOpening(MonsterState actor) => !CombatV2 || (!InDungeon && !InJourneyCave) || actor.Id==_caveFirst || actor.Id==_caveSecond;
    }
}
