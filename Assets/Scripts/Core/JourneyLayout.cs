using System;
using System.Collections.Generic;
using System.Linq;
using AshenCrypt.WorldForge.Core;

namespace AreArpg.Core
{
    /// <summary>Explicit immutable authoring catalog. Saved hashes never select a replacement map.</summary>
    public sealed class JourneyMapCatalog
    {
        private readonly ForgedWorldMap[] _maps;
        public bool CentralHub { get; private set; }
        public JourneyMapCatalog WithCentralHub() =>
            new JourneyMapCatalog(Borderland, _maps) { City = City, Castle = Castle, CentralHub = true };

        public ForgedWorldMap Primary { get; }
        public BorderlandMaps Borderland { get; }
        public JourneyMapCatalog(params ForgedWorldMap[] maps) : this(null, maps) { }
        public JourneyMapCatalog(BorderlandMaps borderland, ForgedWorldMap[] maps)
        {
            if(maps==null||maps.Length==0)throw new ArgumentException("Journey needs authored maps");
            Borderland = borderland;
            _maps=(ForgedWorldMap[])maps.Clone();Primary=_maps[0];
            var hashes=new HashSet<ulong>();
            foreach(var map in _maps)
            {
                if(map==null||map.NodesX!=129||map.NodesZ!=129||(map.SpacingMm!=1000 && map.SpacingMm!=2000)||map.OriginXmm!=-64L*map.SpacingMm||map.OriginZmm!=map.OriginXmm||!hashes.Add(map.ContentHash))
                    throw new ArgumentException("Unsupported or duplicate journey map");
                foreach(string id in new[]{"arrival","onward","cave","treasure","rest"})
                {
                    var poi=map.FindPoi(id);
                    if(poi==null||!map.CanStand(poi.Xmm,poi.Zmm,ArenaSimulation.PlayerRadiusMm))throw new ArgumentException("Missing or blocked journey anchor: "+id);
                }
            }
        }
        public ForgedWorldMap Resolve(ulong hash)=>Array.Find(_maps,m=>m.ContentHash==hash);
        /// <summary>The baked city at the end of the long road, or null: without it the road's end stays closed.</summary>
        public ForgedWorldMap City { get; private set; }
        /// <summary>This catalog with Immergrün's map. The loader hands over the published bake only (<see cref="ImmergruenLayout.IsPublished"/>).</summary>
        public JourneyMapCatalog WithCity(ForgedWorldMap city)
        {
            ImmergruenLayout.For(city);
            return new JourneyMapCatalog(Borderland, _maps) { City = city, CentralHub = CentralHub };
        }
        /// <summary>The baked castle interior of Immergrün, or null: without it the castle gate in the city stays scenery.</summary>
        public ForgedWorldMap Castle { get; private set; }
        /// <summary>This catalog with the castle's map. The castle stands in the city, so the city map comes first.</summary>
        public JourneyMapCatalog WithCastle(ForgedWorldMap castle)
        {
            if (City == null) throw new ArgumentException("The castle map needs the city map");
            ImmergruenLayout.For(castle);
            return new JourneyMapCatalog(Borderland, _maps) { City = City, Castle = castle, CentralHub = CentralHub };
        }
    }

    /// <summary>Integer floor cells shared by collision, navigation tests and passive presentation.</summary>
    public abstract class JourneyGeometry
    {
        protected readonly bool[,] Cells;
        public int Size { get; }
        public int CellMm { get; }
        public long OriginMm { get; }
        internal long PositionLimitMm => Math.Max(70000L, -OriginMm);
        private bool WithinLimit(long value) => value >= -PositionLimitMm && value <= PositionLimitMm;
        public long ReturnX { get; protected set; }
        public long ReturnZ { get; protected set; }
        public long ForwardX { get; protected set; }
        public long ForwardZ { get; protected set; }
        public long SpawnX=>ReturnX;
        public long SpawnZ=>ReturnZ;
        protected readonly List<(long x,long z)> Chests=new List<(long,long)>();
        protected readonly List<MonsterState> Spawns=new List<MonsterState>();
        public int ChestCount=>Chests.Count;
        public int MonsterCount=>Spawns.Count;
        protected JourneyGeometry(int size,int cellMm,long origin){Size=size;CellMm=cellMm;OriginMm=origin;Cells=new bool[size,size];}
        public bool IsFloor(int x,int z)=>x>=0&&z>=0&&x<Size&&z<Size&&Cells[x,z];
        public long Centre(int cell)=>OriginMm+(long)cell*CellMm;
        /// <summary>Forge points in a chest: 12 per floor (the route counts as floor 1) unless a layout says otherwise.</summary>
        public virtual int ChestBonus(int index,int depth)=>12*Math.Max(1,depth);
        /// <summary>Radius of the standing circle. A layout whose cells already include the walls' reach may check a smaller one.</summary>
        protected virtual long StandRadiusMm=>ArenaSimulation.PlayerRadiusMm;
        public virtual bool CanStand(long x,long z)
        {
            if (!WithinLimit(x) || !WithinLimit(z)) return false;
            long r=StandRadiusMm;
            if(x-r<OriginMm-CellMm/2||z-r<OriginMm-CellMm/2||x+r>=OriginMm+(Size-1L)*CellMm+CellMm/2||z+r>=OriginMm+(Size-1L)*CellMm+CellMm/2)return false;
            int ax=(int)((x-r-OriginMm+CellMm/2)/CellMm),bx=(int)((x+r-OriginMm+CellMm/2)/CellMm);
            int az=(int)((z-r-OriginMm+CellMm/2)/CellMm),bz=(int)((z+r-OriginMm+CellMm/2)/CellMm);
            for(int ix=ax;ix<=bx;ix++)for(int iz=az;iz<=bz;iz++)if(!IsFloor(ix,iz))
            {
                long dx=Math.Max(0,Math.Abs(x-Centre(ix))-CellMm/2),dz=Math.Max(0,Math.Abs(z-Centre(iz))-CellMm/2);
                if(dx*dx+dz*dz<r*r)return false;
            }
            return true;
        }
        public virtual bool HasSight(long ax,long az,long bx,long bz)
        {
            if (!WithinLimit(ax) || !WithinLimit(az) || !WithinLimit(bx) || !WithinLimit(bz)) return false;
            long steps=Math.Max(Math.Abs(ax-bx),Math.Abs(az-bz))/250+1;
            for(long i=0;i<=steps;i++)if(!CanStand(ax+(bx-ax)*i/steps,az+(bz-az)*i/steps))return false;
            return true;
        }
        public virtual long HeightMm(long x,long z)=>0;
        public void Chest(int index,out long x,out long z){x=Chests[index].x;z=Chests[index].z;}
        public MonsterState Monster(int index)
        {
            var m=Spawns[index];return new MonsterState{Id=m.Id,Kind=m.Kind,Xmm=m.Xmm,Zmm=m.Zmm,PreviousXmm=m.Xmm,PreviousZmm=m.Zmm,MaxHealth=m.MaxHealth,Health=m.MaxHealth};
        }
        protected void AddMonster(int id,int kind,long x,long z,int health)=>Spawns.Add(new MonsterState{Id=id,Kind=kind,Xmm=x,Zmm=z,MaxHealth=health});
        public ulong LayoutHash
        {
            get{var s=new System.Text.StringBuilder();for(int z=0;z<Size;z++)for(int x=0;x<Size;x++)s.Append(Cells[x,z]?'1':'0');return LootCatalog.HashText(s.ToString());}
        }
    }

    /// <summary>
    /// Runtime routes are regenerated over an actual exported World Forge surface, separately from authoring.
    /// Revision 1: the route of every run laid before the walking shoulder (saves keep it byte for byte).
    /// Revision 2 (owner decision of 7 December 2026): newly laid route runs open a second walking shoulder east of the
    /// path where the ground is clear; anchors, chest and encounters are those of revision 1 for the same seed.
    /// Revision 3 (owner decision of 10 December 2026): thirteen enemies instead of four, and for every five hero levels
    /// (the level when the run is laid, its <see cref="EncounterTier"/>) one more normal and one more elite (Kind 1). The four
    /// of revision 2 and its walkway stay; the others walk in small groups of two or three, an elite leading while elites remain.
    /// </summary>
    public sealed class JourneyRouteLayout:JourneyGeometry
    {
        public const int FirstRevision = 1, ShoulderRevision = 2, EncounterRevision = 3;
        /// <summary>The highest tier (hero level 50 and above): 33 enemies, which every tested route still holds.</summary>
        public const int MaxEncounterTier = 10;
        public static int EncounterTierForLevel(System.Numerics.BigInteger level) =>
            level < 0 ? 0 : (int)System.Numerics.BigInteger.Min(level / 5, MaxEncounterTier);
        public int EncounterTier { get; }
        /// <summary>The revision a newly laid route run carries.</summary>
        public const int CurrentRevision = EncounterRevision;
        public static bool IsKnownRevision(int revision) => revision == FirstRevision || revision == ShoulderRevision || revision == EncounterRevision;
        public ForgedWorldMap Map { get; }
        public long CaveX { get; }
        public long CaveZ { get; }
        public int Revision { get; }
        public bool HasShoulder => Revision >= ShoulderRevision;
        public JourneyRouteLayout(ForgedWorldMap map,ulong seed,int revision=FirstRevision,int encounterTier=0):base(65, 2 * (map ?? throw new ArgumentNullException(nameof(map))).SpacingMm, map.OriginXmm)
        {
            if(!IsKnownRevision(revision))throw new ArgumentOutOfRangeException(nameof(revision));
            if(encounterTier<0||encounterTier>MaxEncounterTier||(revision<EncounterRevision&&encounterTier!=0))throw new ArgumentOutOfRangeException(nameof(encounterTier));
            Map=map??throw new ArgumentNullException(nameof(map));Revision=revision;EncounterTier=encounterTier;
            var entry=map.FindPoi("arrival");var exit=map.FindPoi("onward");var cave=map.FindPoi("cave");var treasure=map.FindPoi("treasure");var rest=map.FindPoi("rest");
            ReturnX=entry.Xmm;ReturnZ=entry.Zmm;ForwardX=exit.Xmm;ForwardZ=exit.Zmm;CaveX=cave.Xmm;CaveZ=cave.Zmm;
            var valid=new bool[Size,Size];
            for(int x=1;x<Size-1;x++)for(int z=1;z<Size-1;z++)valid[x,z]=map.CanStand(Centre(x),Centre(z),700);
            var rng=new DeterministicRng(seed^map.ContentHash^0x524F55544531UL);
            // Two distinct bends plus optional branches. Randomized BFS is bounded by the 65x65 graph.
            long unit = map.SpacingMm;
            long southX = (rng.Next64()%2==0 ? -20 : 20) * unit;
            long northX = (rng.Next64()%2==0 ? -16 : 16) * unit;
            long bendZ = 32 * unit;
            Join(ReturnX,ReturnZ,southX,-bendZ,valid,rng);Join(southX,-bendZ,rest.Xmm,rest.Zmm,valid,rng);
            Join(rest.Xmm,rest.Zmm,northX,bendZ,valid,rng);Join(northX,bendZ,ForwardX,ForwardZ,valid,rng);
            Join(rest.Xmm,rest.Zmm,CaveX,CaveZ,valid,rng);Join(rest.Xmm,rest.Zmm,treasure.Xmm,treasure.Zmm,valid,rng);
            Chests.Add((treasure.Xmm,treasure.Zmm));
            var encounter=new DeterministicRng(seed^0x454E434F554E5445UL);
            AddMonster(1101,0,southX,-bendZ,420);
            AddMonster(1102,1,northX,bendZ,680);
            // Extra enemies occupy reachable route centres, never the safe arrival or rest clearing.
            var candidates=new List<(long x,long z)>();
            for(int z=1;z<Size-1;z++)for(int x=1;x<Size-1;x++)
                if(Cells[x,z]&&Math.Abs(Centre(z))>=20*unit&&Math.Abs(Centre(z))<=40*unit&&CanStand(Centre(x),Centre(z))&&
                    Spawns.All(m=>FixedMath.Square(m.Xmm-Centre(x))+FixedMath.Square(m.Zmm-Centre(z))>=FixedMath.Square(3000)))candidates.Add((Centre(x),Centre(z)));
            for(int i=0;i<2;i++)
            {
                int at=(int)(encounter.Next64()%(ulong)candidates.Count);var c=candidates[at];candidates.RemoveAt(at);
                AddMonster(1103+i,i,c.x,c.z,450+i*200);
                candidates.RemoveAll(p=>FixedMath.Square(p.x-c.x)+FixedMath.Square(p.z-c.z)<FixedMath.Square(3000));
            }
            if(Revision>=EncounterRevision)AddGroups(encounter,6+encounterTier,3+encounterTier,rest.Xmm,rest.Zmm,treasure.Xmm,treasure.Zmm);
            // Revision 2: a second walking shoulder opens along sparsely wooded stretches of the existing authored route.
            // It only adds floor after every random draw and encounter, so revision 1 stays exactly as it was.
            if(HasShoulder)
            {
                var path=(bool[,])Cells.Clone();
                for(int z=2;z<Size-2;z++)for(int x=2;x<Size-2;x++)
                {
                    if(!path[x,z]||path[x+1,z]||!valid[x+1,z])continue;
                    bool clear=true;
                    for(int offset=250;offset<CellMm;offset+=250)
                        if(!Map.CanStand(Centre(x)+offset,Centre(z),700)){clear=false;break;}
                    if(clear)Cells[x+1,z]=true;
                }
            }
            if(Spawns.Any(m=>!CanStand(m.Xmm,m.Zmm)))throw new InvalidOperationException("Authored encounter anchor blocked");
        }
        private static readonly (long x,long z)[] GroupOffsets={(2200,0),(0,2200),(-2200,0),(0,-2200),(1600,1600),(-1600,1600),(1600,-1600),(-1600,-1600)};
        /// <summary>Revision 3: groups of two or three around free centres anywhere on the route (at least 16 m from the arrival,
        /// 15 m from the rest clearing, 10 m from the onward anchor, cave and chest; every member 12 m from arrival and rest),
        /// 7 m apart; never a lone enemy.</summary>
        private void AddGroups(DeterministicRng encounter,int normals,int elites,long restX,long restZ,long chestX,long chestZ)
        {
            bool Away(long x,long z,long px,long pz,long mm)=>FixedMath.Square(x-px)+FixedMath.Square(z-pz)>=FixedMath.Square(mm);
            var candidates=new List<(long x,long z)>();
            for(int cz=1;cz<Size-1;cz++)for(int cx=1;cx<Size-1;cx++)
            {
                long x=Centre(cx),z=Centre(cz);
                if(Cells[cx,cz]&&CanStand(x,z)&&Away(x,z,ReturnX,ReturnZ,16000)&&Away(x,z,restX,restZ,15000)&&Away(x,z,ForwardX,ForwardZ,10000)&&
                    Away(x,z,CaveX,CaveZ,10000)&&Away(x,z,chestX,chestZ,10000)&&Spawns.All(m=>Away(x,z,m.Xmm,m.Zmm,7000)))candidates.Add((x,z));
            }
            int id=1105;
            while(normals+elites>0&&candidates.Count>0)
            {
                int remaining=normals+elites,at=(int)(encounter.Next64()%(ulong)candidates.Count);var c=candidates[at];
                int size=remaining<=3?remaining:2+(int)(encounter.Next64()%2);if(remaining-size==1)size=2;
                var group=new List<(long x,long z)>{c};
                int first=(int)(encounter.Next64()%(ulong)GroupOffsets.Length);
                for(int k=0;k<GroupOffsets.Length&&group.Count<size;k++)
                {
                    var o=GroupOffsets[(first+k)%GroupOffsets.Length];long x=c.x+o.x,z=c.z+o.z;
                    if(CanStand(x,z)&&Away(x,z,restX,restZ,12000)&&Away(x,z,ReturnX,ReturnZ,12000)&&group.All(g=>FixedMath.Square(g.x-x)+FixedMath.Square(g.z-z)>=FixedMath.Square(1500))&&
                        Spawns.All(m=>FixedMath.Square(m.Xmm-x)+FixedMath.Square(m.Zmm-z)>=FixedMath.Square(1500)))group.Add((x,z));
                }
                candidates.RemoveAt(at);
                if(group.Count<size)continue;   // too narrow for the whole group: try another centre
                for(int g=0;g<group.Count;g++)
                {
                    bool elite=elites>0&&(g==0||normals==0);
                    if(elite){AddMonster(id++,1,group[g].x,group[g].z,650);elites--;}
                    else{AddMonster(id++,0,group[g].x,group[g].z,450);normals--;}
                }
                candidates.RemoveAll(p=>FixedMath.Square(p.x-c.x)+FixedMath.Square(p.z-c.z)<FixedMath.Square(7000));
            }
        }
        private void Join(long ax,long az,long bx,long bz,bool[,] valid,DeterministicRng rng)
        {
            int sx=(int)((ax-OriginMm)/CellMm),sz=(int)((az-OriginMm)/CellMm),tx=(int)((bx-OriginMm)/CellMm),tz=(int)((bz-OriginMm)/CellMm);
            if(!valid[sx,sz]||!valid[tx,tz])throw new InvalidOperationException("Authored journey anchor lacks clearance");
            var previous=new int[Size*Size];Array.Fill(previous,-1);int start=sz*Size+sx,end=tz*Size+tx;
            var queue=new Queue<int>();queue.Enqueue(start);previous[start]=start;
            int[] dx={1,0,-1,0},dz={0,1,0,-1};
            while(queue.Count>0&&previous[end]<0)
            {
                int n=queue.Dequeue(),x=n%Size,z=n/Size,turn=(int)(rng.Next64()%4);
                for(int i=0;i<4;i++)
                {
                    int k=(turn+i)%4,nx=x+dx[k],nz=z+dz[k];
                    if(nx<1||nz<1||nx>=Size-1||nz>=Size-1||!valid[nx,nz]||previous[nz*Size+nx]>=0)continue;
                    bool clear=true;for(int t=1;t<CellMm/250;t++)if(!Map.CanStand(Centre(x)+(long)dx[k]*250*t,Centre(z)+(long)dz[k]*250*t,700)){clear=false;break;}
                    if(!clear)continue;previous[nz*Size+nx]=n;queue.Enqueue(nz*Size+nx);
                }
            }
            if(previous[end]<0)throw new InvalidOperationException("Authored journey anchors are disconnected");
            for(int n=end;;n=previous[n])
            {
                int x=n%Size,z=n/Size;Cells[x,z]=true;
                for(int k=0;k<4;k++){int nx=x+dx[k],nz=z+dz[k];if(nx>=1&&nz>=1&&nx<Size-1&&nz<Size-1&&valid[nx,nz]&&Map.HasSight(Centre(x),Centre(z),Centre(nx),Centre(nz)))Cells[nx,nz]=true;}
                if(n==start)break;
            }
        }
        public override bool CanStand(long x,long z)=>base.CanStand(x,z)&&Map.CanStand(x,z,ArenaSimulation.PlayerRadiusMm);
        public override bool HasSight(long ax,long az,long bx,long bz)=>base.HasSight(ax,az,bx,bz)&&Map.HasSight(ax,az,bx,bz);
        public override long HeightMm(long x,long z)=>Map.HeightMm(x,z);
    }

    /// <summary>
    /// Independent optional cave generator; the legacy three-floor story crypt is unchanged.
    /// Revision 1: caves of every run laid before the side chamber. Revision 2 (owner decision of 7 December 2026):
    /// caves of newly laid runs add a side chamber south of the west room (even floors) or east room (odd floors).
    /// </summary>
    public sealed class JourneyCaveLayout:JourneyGeometry
    {
        public const int FirstRevision = 1, SideChamberRevision = 2;
        /// <summary>The revision a newly laid cave run carries.</summary>
        public const int CurrentRevision = SideChamberRevision;
        public static bool IsKnownRevision(int revision) => revision == FirstRevision || revision == SideChamberRevision;
        public int Depth { get; }
        public int FloorCount { get; }
        public int RewardCount=>Depth+1;
        public int EnemyHealth=>380+Depth*140;
        public int Revision { get; }
        public bool HasSideChamber => Revision >= SideChamberRevision;
        /// <summary>Centre cell of the side chamber (revision 2); its 3 x 3 cells are floor.</summary>
        public int SideChamberCellX => Depth%2==0?2:10;
        public const int SideChamberCellZ = 3;
        /// <summary>
        /// Revision 2: the side chamber holds a third chest (owner decision of 7 December 2026: a small amount). The other
        /// cave chests hold 12 per floor and every other chest of the game 12; this one holds 4, 5 or 6, drawn from the cave
        /// run seed and the floor on a stream of its own, so floor depth does not raise it.
        /// </summary>
        public const int SideChamberChestIndex = 2, SideChamberChestMinimumBonus = 4, SideChamberChestBonusSpan = 3;
        public int SideChamberChestBonus { get; }
        public override int ChestBonus(int index,int depth)=>HasSideChamber&&index==SideChamberChestIndex?SideChamberChestBonus:base.ChestBonus(index,depth);
        public JourneyCaveLayout(ulong seed,int depth,int floorCount,int revision=FirstRevision):base(13,4000,-24000)
        {
            if(floorCount<3||floorCount>6||depth<1||depth>floorCount)throw new ArgumentOutOfRangeException(nameof(floorCount));
            if(!IsKnownRevision(revision))throw new ArgumentOutOfRangeException(nameof(revision));
            Revision=revision;
            Depth=depth;FloorCount=floorCount;ReturnX=ForwardX=0;ReturnZ=-24000;ForwardZ=24000;
            var rng=new DeterministicRng(seed^((ulong)depth*0x9E3779B97F4A7C15UL)^0x4341564531UL);
            var rooms=new List<(int x,int z)>{(6,1),(3+(int)(rng.Next64()%7),4),(2,6+(int)(rng.Next64()%2)),(10,6+(int)(rng.Next64()%2)),(6,10)};
            foreach(var r in rooms)for(int x=r.x-1;x<=r.x+1;x++)for(int z=r.z-1;z<=r.z+1;z++)Cells[x,z]=true;
            for(int i=1;i<rooms.Count;i++)Join(rooms[i-1],rooms[i],rng);
            Join(rooms[1],rooms[4],rng);Cells[6,0]=Cells[6,12]=true;
            for(int i=1;i<rooms.Count;i++)AddMonster(1200+depth*10+i,i==rooms.Count-1?1:0,Centre(rooms[i].x),Centre(rooms[i].z),EnemyHealth+(i==rooms.Count-1?180:0));
            for(int i=0;i<depth-1;i++){var r=rooms[1+i%3];AddMonster(1205+depth*10+i,0,Centre(r.x)+(i<3?-1000:1000),Centre(r.z)+1000,EnemyHealth);}
            if(HasSideChamber)
            {
                // A corridor from the west or east room leads south into a 3 x 3 side chamber; no creature, one small chest of forge fragments in its middle.
                int side=SideChamberCellX;
                for(int z=SideChamberCellZ;z<=7;z++)Cells[side,z]=true;
                for(int x=side-1;x<=side+1;x++)for(int z=SideChamberCellZ-1;z<=SideChamberCellZ+1;z++)Cells[x,z]=true;
            }
            Chests.Add((Centre(rooms[2].x)+1000,Centre(rooms[2].z)));Chests.Add((Centre(rooms[3].x)+1000,Centre(rooms[3].z)));
            if(HasSideChamber)
            {
                Chests.Add((Centre(SideChamberCellX),Centre(SideChamberCellZ)));
                SideChamberChestBonus=SideChamberChestMinimumBonus+(int)(new DeterministicRng(seed^((ulong)depth*0xD1B54A32D192ED03UL)^0x5349444543UL).Next64()%SideChamberChestBonusSpan);
            }
        }
        private void Join((int x,int z)a,(int x,int z)b,DeterministicRng rng)
        {
            bool xFirst=rng.Next64()%2==0;
            while(a.x!=b.x||a.z!=b.z){Cells[a.x,a.z]=true;if((xFirst&&a.x!=b.x)||a.z==b.z)a.x+=Math.Sign(b.x-a.x);else a.z+=Math.Sign(b.z-a.z);}
            Cells[b.x,b.z]=true;
        }
    }
}
