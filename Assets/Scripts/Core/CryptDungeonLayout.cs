using System;
using System.Collections.Generic;

namespace AreArpg.Core
{
    /// <summary>Seeded rooms and orthogonal corridors, revision 1. Core and rendering share integer geometry.</summary>
    public sealed partial class CryptDungeonLayout
    {
        public const int CellMm=4000, MinCell=-6, MaxCell=6;
        private readonly bool[,] _cells=new bool[13,13];
        private readonly List<(int x,int z)> _rooms=new List<(int,int)>();
        private readonly MonsterState[] _spawns;
        private readonly (long x,long z)[] _chests=new (long,long)[ChestSlots];
        public int Depth { get; }
        /// <summary>Chest places: 0 and 1 in rooms; 2 the chest of the burial vault (layout revision 3 onwards).</summary>
        public const int ChestSlots = 3, VaultChestIndex = 2;
        public int ChestMask { get; private set; }
        public int MonsterCount { get { return _spawns.Length; } }
        public int RoomCount { get { return _rooms.Count; } }
        public void Room(int index,out long x,out long z) { x=_rooms[index].x*CellMm; z=_rooms[index].z*CellMm; }
        public CryptDungeonLayout(ulong seed,int depth)
        {
            if(depth<1 || depth>3) throw new ArgumentOutOfRangeException(nameof(depth));
            Depth=depth;
            var rng=new DeterministicRng(seed ^ ((ulong)depth*0x9E3779B97F4A7C15UL));
            AddRoom(0,-5,1,1); AddRoom(Roll(rng,3)-1,-1,1,1);
            AddRoom(-4,Roll(rng,3)-2,1,1); AddRoom(4,Roll(rng,3),1,1);
            AddRoom(0,4,2+Roll(rng,2),1);
            if(Roll(rng,2)==1) AddRoom(-4,4,1,1);
            if(Roll(rng,2)==1) AddRoom(4,-4,1,1);
            Join(0,1,rng); Join(1,2,rng); Join(1,3,rng); Join(1,4,rng);
            Join(2,4,rng);
            for(int i=5;i<_rooms.Count;i++) { Join(i,1,rng); Join(i,4,rng); }
            _cells[6,12]=true;
            _spawns=new MonsterState[_rooms.Count-1];
            for(int i=0;i<_spawns.Length;i++)
            {
                var room=_rooms[i+1]; int kind=Roll(rng,3)==0?1:0;
                long x=room.x*CellMm+(Roll(rng,3)-1)*1000, z=room.z*CellMm+(Roll(rng,3)-1)*1000;
                int hp=kind==0?320+depth*40:480+depth*50;
                _spawns[i]=new MonsterState {Id=100+depth*10+i,Kind=kind,Xmm=x,Zmm=z,PreviousXmm=x,PreviousZmm=z,Health=hp,MaxHealth=hp};
            }
            int mask=0;
            for(int i=0;i<2;i++)
            {
                var room=_rooms[i+2]; _chests[i]=(room.x*CellMm+1000,room.z*CellMm+1000);
                if(Roll(rng,4)!=0) mask|=1<<i;
            }
            ChestMask=mask;
        }
        private static int Roll(DeterministicRng rng,int count) { return (int)(rng.Next64()%(ulong)count); }
        private void AddRoom(int x,int z,int hx,int hz)
        {
            _rooms.Add((x,z));
            for(int a=x-hx;a<=x+hx;a++) for(int b=z-hz;b<=z+hz;b++) _cells[a+6,b+6]=true;
        }
        private void Join(int a,int b,DeterministicRng rng)
        {
            var from=_rooms[a]; var to=_rooms[b]; bool horizontalFirst=Roll(rng,2)==0;
            int x=from.x,z=from.z;
            while(x!=to.x || z!=to.z)
            {
                _cells[x+6,z+6]=true;
                if((horizontalFirst && x!=to.x) || z==to.z) x+=Math.Sign(to.x-x); else z+=Math.Sign(to.z-z);
            }
            _cells[x+6,z+6]=true;
        }
        public bool IsFloor(int x,int z) { return x>=-6 && x<=6 && z>=-6 && z<=6 && _cells[x+6,z+6]; }
        private bool Inside(long x,long z)
        { return x>=-26000 && x<26000 && z>=-26000 && z<26000 && IsFloor((int)((x+26000)/CellMm)-6,(int)((z+26000)/CellMm)-6); }
        public bool CanStand(long x,long z)
        {
            if(x < -25000 || x > 25000 || z < -25000 || z > 25000) return false;
            long r=ArenaSimulation.PlayerRadiusMm;
            if(HasGate && !GateOpen && (OnGate(x-r,z-r) || OnGate(x+r,z-r) || OnGate(x-r,z+r) || OnGate(x+r,z+r))) return false;
            return Inside(x-r,z-r) && Inside(x+r,z-r) && Inside(x-r,z+r) && Inside(x+r,z+r);
        }
        public bool HasSight(long ax,long az,long bx,long bz)
        {
            if(!Inside(ax,az) || !Inside(bx,bz)) return false;
            long steps=Math.Max(Math.Abs(bx-ax),Math.Abs(bz-az))/250+1;
            // Reserve the same wall clearance as movement, including diagonal joins at a solid corner.
            for(long i=0;i<=steps;i++) if(!CanStand(ax+(bx-ax)*i/steps,az+(bz-az)*i/steps)) return false;
            return true;
        }
        /// <summary>
        /// Centre of the next floor cell on a shortest path from one position toward another, if the target cell is at
        /// most maxCells steps away. False in the same cell, beyond the limit or without a path. Neighbours are tried in
        /// a fixed order (+x, -x, +z, -z), so equal paths always resolve the same way. Used by the role tactics (#221).
        /// </summary>
        public bool PathStep(long fromX,long fromZ,long toX,long toZ,int maxCells,out long stepX,out long stepZ)
        {
            stepX=fromX; stepZ=fromZ;
            if(maxCells<1 || !Inside(fromX,fromZ) || !Inside(toX,toZ)) return false;
            int fx=CellOf(fromX),fz=CellOf(fromZ),tx=CellOf(toX),tz=CellOf(toZ);
            if(fx==tx && fz==tz) return false;
            var dist=new int[13,13];
            for(int a=0;a<13;a++) for(int b=0;b<13;b++) dist[a,b]=-1;
            var queue=new Queue<(int x,int z)>();
            dist[tx+6,tz+6]=0; queue.Enqueue((tx,tz));
            while(queue.Count>0)
            {
                var c=queue.Dequeue(); int d=dist[c.x+6,c.z+6];
                if(d>=maxCells) continue;
                for(int k=0;k<4;k++)
                {
                    int nx=c.x+StepX[k],nz=c.z+StepZ[k];
                    if(!IsFloor(nx,nz) || dist[nx+6,nz+6]>=0) continue;
                    dist[nx+6,nz+6]=d+1; queue.Enqueue((nx,nz));
                }
            }
            int here=dist[fx+6,fz+6];
            if(here<1) return false;
            for(int k=0;k<4;k++)
            {
                int nx=fx+StepX[k],nz=fz+StepZ[k];
                if(!IsFloor(nx,nz) || dist[nx+6,nz+6]!=here-1) continue;
                stepX=nx*(long)CellMm; stepZ=nz*(long)CellMm; return true;
            }
            return false;
        }
        /// <summary>True if both positions lie on the floor in one and the same cell.</summary>
        public bool SameCell(long ax,long az,long bx,long bz) { return Inside(ax,az) && Inside(bx,bz) && CellOf(ax)==CellOf(bx) && CellOf(az)==CellOf(bz); }
        private static readonly int[] StepX={1,-1,0,0}, StepZ={0,0,1,-1};
        private static bool OnGate(long x,long z) { return x>=-26000 && x<26000 && z>=-26000 && z<26000 && CellOf(x)==GateCellX && CellOf(z)==GateCellZ; }
        private static int CellOf(long v) { return (int)((v+26000)/CellMm)-6; }
        public bool HasChest(int index) { return index>=0 && index<ChestSlots && (ChestMask&(1<<index))!=0; }
        public void Chest(int index,out long x,out long z) { x=_chests[index].x; z=_chests[index].z; }
        public MonsterState Monster(int index)
        {
            var m=_spawns[index];
            return new MonsterState {Id=m.Id,DefinitionId=m.DefinitionId,Kind=m.Kind,Family=m.Family,Role=m.Role,Xmm=m.Xmm,Zmm=m.Zmm,PreviousXmm=m.Xmm,PreviousZmm=m.Zmm,Health=m.Health,MaxHealth=m.MaxHealth};
        }
    }
}
