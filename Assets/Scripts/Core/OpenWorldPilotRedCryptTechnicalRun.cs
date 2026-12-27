using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;

namespace AreArpg.Core
{
    /// <summary>Separate experimental ground-floor combat geometry, based on the verified technical
    /// interior. It has no story entry, Queen quest, new boss identities, or tower traversal lock.
    /// The new run's stable technical slots use the shipped kind-2 boss archetype and health.</summary>
    public sealed class OpenWorldPilotRedCryptGeometry : JourneyGeometry
    {
        public const int NorthSideId=9101,SouthSideId=9102,ThirdId=9103;
        public const long DoorXmm=29600;
        private const long Radius=8150,CenterX=19800,SideZ=4250;
        private const long WallHalf=325;
        public OpenWorldPilotRedCryptGeometry():base(129,500,-16000)
        {
            ReturnX=1000;ReturnZ=0;ForwardX=35800;ForwardZ=0;
            for(int x=0;x<Size;x++)for(int z=0;z<Size;z++)Cells[x,z]=Floor(Centre(x),Centre(z));
            // Shipped starter heavy boss archetype (kind 2, 2400 HP) as temporary technical encounter seats.
            // These are not new lore, identities or final encounter balance.
            AddMonster(NorthSideId,2,19800,8300,2400);
            AddMonster(SouthSideId,2,19800,-8300,2400);
            AddMonster(ThirdId,2,33200,0,2400);
        }
        static bool Rect(long x,long z,long a,long b,long c,long d)=>x>=a&&x<=b&&z>=c&&z<=d;
        static bool Disk(long x,long z,long cx,long cz,long r)
        {long dx=x-cx,dz=z-cz;return dx*dx+dz*dz<=r*r;}
        static bool Floor(long x,long z)
        {
            if(x<80||x>42700||Math.Abs(z)>12400)return false;
            if(Rect(x,z,80,7100,-5250,5250)||Rect(x,z,7100,29600,-4250,4250)||Rect(x,z,29600,38100,-5100,5100)||Disk(x,z,38400,0,4300))return true;
            return (z>=SideZ&&Disk(x,z,CenterX,SideZ,Radius))||(z<=-SideZ&&Disk(x,z,CenterX,-SideZ,Radius));
        }
        static bool CircleInFloor(long x,long z)
        {
            // Fixed integer octant samples including the source wall margins.
            const long r=ArenaSimulation.PlayerRadiusMm+250,d=495;
            return Floor(x,z)&&Floor(x+r,z)&&Floor(x-r,z)&&Floor(x,z+r)&&Floor(x,z-r)&&
                Floor(x+d,z+d)&&Floor(x+d,z-d)&&Floor(x-d,z+d)&&Floor(x-d,z-d);
        }
        static bool StaticWall(long x,long z)
        {
            long margin=WallHalf+ArenaSimulation.PlayerRadiusMm,az=Math.Abs(z);
            // Chord walls have two actual four-metre doors centred over x=19.8m.
            if(Math.Abs(az-SideZ)<margin&&((x>=7100-margin&&x<=17650+margin)||(x>=21950-margin&&x<=DoorXmm+margin)))return true;
            // Each permanent masonry jamb flanks the two wooden leaves, no side bypass.
            if(Math.Abs(x-DoorXmm)<400+ArenaSimulation.PlayerRadiusMm&&az>=4050-ArenaSimulation.PlayerRadiusMm)return true;
            return false;
        }
        public bool CanStandWithGate(long x,long z,bool open)
        {
            // Bound before multiplication or Abs: reject untrusted save coordinates safely.
            if(x<0||x>43000||z< -13000||z>13000||!CircleInFloor(x,z)||StaticWall(x,z))return false;
            if(!open&&Math.Abs(x-DoorXmm)<240+ArenaSimulation.PlayerRadiusMm)return false;
            // The two actual doors swing toward the third chamber along the outer edges.
            if(open&&x>=DoorXmm-450&&x<=33800+450&&Math.Abs(Math.Abs(z)-4150)<240+ArenaSimulation.PlayerRadiusMm)return false;
            return true;
        }
        // Save reader permits geometric destinations; canonical player and boss positions are separately checked against gate state.
        public override bool CanStand(long x,long z)=>x>=0&&x<=43000&&z>=-13000&&z<=13000&&CircleInFloor(x,z)&&!StaticWall(x,z);
        public bool MonsterCanStand(int id,long x,long z,bool open)
        {
            if(!CanStandWithGate(x,z,open))return false;
            if(id==NorthSideId)return z>=SideZ+450&&Disk(x,z,CenterX,SideZ,Radius-700);
            if(id==SouthSideId)return z<=-SideZ-450&&Disk(x,z,CenterX,-SideZ,Radius-700);
            return id==ThirdId&&x>=DoorXmm+850&&x<=36200&&Math.Abs(z)<=4350;
        }
        public bool HasSightWithGate(long ax,long az,long bx,long bz,bool open)
        {
            if(!CanStandWithGate(ax,az,open)||!CanStandWithGate(bx,bz,open))return false;
            long steps=Math.Max(Math.Abs(ax-bx),Math.Abs(az-bz))/200+1;
            for(long i=0;i<=steps;i++)if(!CanStandWithGate(ax+(bx-ax)*i/steps,az+(bz-az)*i/steps,open))return false;
            return true;
        }
    }

    /// <summary>Canonical technical encounter run owner, separate from the starter crypt or Journey.
    /// Gate state is derived, never serialized as a second independent switch.</summary>
    public sealed class OpenWorldPilotRedCryptTechnicalRun
    {
        public const string Id="openworld-redcrypt-technical.v1";
        public const string GeometrySha="4281d9dc1f8ddc427141f39e808afee14caa20bb6ca83754d228f9aada229119";
        public ulong Seed{get;}
        internal BigInteger StartLootOrdinal{get;}
        internal BigInteger StartPlayerKills{get;}
        internal JourneyFloor Floor{get;}
        public bool SideBossPairDefeated=>Floor.Monsters[0].Id==OpenWorldPilotRedCryptGeometry.NorthSideId&&Floor.Monsters[1].Id==OpenWorldPilotRedCryptGeometry.SouthSideId&&Floor.Monsters[0].IsDead&&Floor.Monsters[1].IsDead;
        public bool ThirdBossAlive=>!Floor.Monsters[2].IsDead;
        internal OpenWorldPilotRedCryptTechnicalRun(ulong seed,BigInteger startLoot,BigInteger startKills)
        {Seed=seed;StartLootOrdinal=startLoot;StartPlayerKills=startKills;Floor=new JourneyFloor(new OpenWorldPilotRedCryptGeometry());}
        internal string Token()=>Id+"|"+GeometrySha+"|"+Seed.ToString("X16",CultureInfo.InvariantCulture)+"|"+StartLootOrdinal.ToString(CultureInfo.InvariantCulture)+"|"+StartPlayerKills.ToString(CultureInfo.InvariantCulture)+"|"+Floor.Token();
        internal static bool TryRead(string raw,CharacterProgression p,out OpenWorldPilotRedCryptTechnicalRun run)
        {
            run=null;if(string.IsNullOrEmpty(raw)||raw.Length>100000)return false;
            var parts=raw.Split('|');if(parts.Length!=6||parts[0]!=Id||parts[1]!=GeometrySha||
                !ulong.TryParse(parts[2],NumberStyles.HexNumber,CultureInfo.InvariantCulture,out ulong seed)||parts[2]!=seed.ToString("X16",CultureInfo.InvariantCulture)||
                !BigInteger.TryParse(parts[3],NumberStyles.None,CultureInfo.InvariantCulture,out var startLoot)||startLoot<0||startLoot>p.LootOrdinal||
                !BigInteger.TryParse(parts[4],NumberStyles.None,CultureInfo.InvariantCulture,out var startKills)||startKills<0||startKills>startLoot||startKills>p.LifetimeKills)return false;
            var v=new OpenWorldPilotRedCryptTechnicalRun(seed,startLoot,startKills);
            var ordinals=new HashSet<BigInteger>(p.Items.Select(i=>i.KillOrdinal));
            foreach(var loot in p.Woodland.Loot.Concat(Enumerable.Range(1,p.Dungeon.FloorCount).SelectMany(d=>p.Dungeon.Floor(d).Loot)))if(loot.Item!=null)ordinals.Add(loot.Item.KillOrdinal);
            if(!v.Floor.Read(parts[5],CombatRules.HealthCeiling(p),seed,1,p,ordinals,true)||!v.Floor.Visited)return false;
            var geometry=(OpenWorldPilotRedCryptGeometry)v.Floor.Geometry;
            bool open=v.SideBossPairDefeated;
            if(!geometry.CanStandWithGate(v.Floor.X,v.Floor.Z,open)||!geometry.CanStandWithGate(v.Floor.PreviousX,v.Floor.PreviousZ,open)||
                (!open&&(v.Floor.X>=DoorXGuard()||v.Floor.PreviousX>=DoorXGuard())))return false;
            foreach(var m in v.Floor.Monsters)
                if(!geometry.MonsterCanStand(m.Id,m.Xmm,m.Zmm,open)||!geometry.MonsterCanStand(m.Id,m.PreviousXmm,m.PreviousZmm,open))return false;
            if(!open&&!v.ThirdBossAlive)return false;
            int defeated=v.Floor.Monsters.Count(m=>m.IsDead);
            // The real combat owner grants one loot ordinal and one player-credit kill per technical encounter defeat.
            // No disconnected companion participates in this standalone proof; no forged dead-only save bypass.
            if(defeated!=v.Floor.Kills||p.LootOrdinal-v.StartLootOrdinal!=defeated||p.LifetimeKills-v.StartPlayerKills!=defeated||v.Token()!=raw)return false;
            run=v;return true;
        }
        static long DoorXGuard()=>OpenWorldPilotRedCryptGeometry.DoorXmm;
    }

    public sealed partial class CharacterProgression
    {
        public OpenWorldPilotRedCryptTechnicalRun PilotRedCryptTechnicalRun{get;private set;}
        internal bool CanStartPilotRedCryptTechnical=>PilotRedCryptTechnicalRun==null&&EntryAct==2&&!InCourt&&!Journey.Active&&
            !ResourceLandRoute.HasValue&&!PilotCliffVisit.HasValue&&!PilotUpperCliffVisit.HasValue&&!PilotNorthTransit.HasValue&&!PilotNorthVisit.HasValue&&
            !OpenWorldPilotTransit.HasValue&&!PilotRoadTransit.HasValue&&!PilotCityTransit.HasValue&&Supplies.Ground.Count==0;
        internal void SetPilotRedCryptTechnicalRun(OpenWorldPilotRedCryptTechnicalRun run)
        {PilotRedCryptTechnicalRun=run;if(run!=null)SetSection(OpenWorldPilotRedCryptTechnicalRun.Id,run.Token());}
        private bool RestorePilotRedCryptTechnicalRun()
        {
            PilotRedCryptTechnicalRun=null;if(!_sections.TryGetValue(OpenWorldPilotRedCryptTechnicalRun.Id,out var raw))return true;
            if(!CanStartPilotRedCryptTechnical||!OpenWorldPilotRedCryptTechnicalRun.TryRead(raw,this,out var v))return false;
            PilotRedCryptTechnicalRun=v;return true;
        }
    }
    public sealed partial class ArenaSimulation
    {
        public bool InPilotRedCryptTechnical=>Progression.PilotRedCryptTechnicalRun!=null;
        public bool PilotRedCryptGateEligible=>InPilotRedCryptTechnical&&Progression.PilotRedCryptTechnicalRun.SideBossPairDefeated;
        private OpenWorldPilotRedCryptGeometry RedCryptGeometry=>(OpenWorldPilotRedCryptGeometry)Progression.PilotRedCryptTechnicalRun.Floor.Geometry;
        // Internal technical factory ONLY. No current source story/real city passage calls it.
        internal static ArenaSimulation StartPilotRedCryptTechnical(ulong seed,CharacterProgression p)
        {
            if(p==null||!p.CanStartPilotRedCryptTechnical)return null;
            p.SetPilotRedCryptTechnicalRun(new OpenWorldPilotRedCryptTechnicalRun(seed,p.LootOrdinal,p.LifetimeKills));
            return new ArenaSimulation(seed,p,BigInteger.One,LootCatalog.Version1);
        }
        private void InitializePilotRedCryptTechnical()
        {
            var run=Progression.PilotRedCryptTechnicalRun;var f=run.Floor;
            if(run.Seed!=_runSeed||_lootCatalog!=LootCatalog.Version1)throw new InvalidOperationException("technical red crypt seed/catalog");
            GroundLoot.AddRange(f.Loot);Monsters.AddRange(f.Monsters);
            if(!f.Visited){PlayerXmm=PrevPlayerXmm=f.Geometry.ReturnX;PlayerZmm=PrevPlayerZmm=f.Geometry.ReturnZ;SavePilotRedCryptTechnicalPlayer();return;}
            CurrentTick=f.Tick;PlayerXmm=f.X;PlayerZmm=f.Z;PrevPlayerXmm=f.PreviousX;PrevPlayerZmm=f.PreviousZ;
            PlayerHealth=Math.Min(MaxPlayerHealth,f.Health);Resource=f.Resource;Kills=f.Kills;_directionXbp=f.DirectionX;_directionZbp=f.DirectionZ;
            _rng.Restore(f.Rng0,f.Rng1);for(int i=0;i<4;i++)Cooldowns[i]=f.Cooldowns[i];
        }
        private void SavePilotRedCryptTechnicalPlayer()
        {
            if(!InPilotRedCryptTechnical)return;
            var run=Progression.PilotRedCryptTechnicalRun;var f=run.Floor;f.Visited=true;f.X=PlayerXmm;f.Z=PlayerZmm;f.PreviousX=PrevPlayerXmm;f.PreviousZ=PrevPlayerZmm;
            f.Health=PlayerHealth;f.Resource=Resource;f.Kills=Kills;f.Tick=CurrentTick;f.Rng0=_rng.S0;f.Rng1=_rng.S1;f.DirectionX=_directionXbp;f.DirectionZ=_directionZbp;
            for(int i=0;i<4;i++)f.Cooldowns[i]=Cooldowns[i];f.Loot.Clear();f.Loot.AddRange(GroundLoot);Progression.SetPilotRedCryptTechnicalRun(run);
        }
        private bool CanStandForEnemy(MonsterState enemy,long x,long z)=>InPilotRedCryptTechnical?RedCryptGeometry.MonsterCanStand(enemy.Id,x,z,PilotRedCryptGateEligible):CanStand(x,z);
    }
}
