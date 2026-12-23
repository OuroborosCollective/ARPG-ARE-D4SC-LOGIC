using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;

namespace AreArpg.Core
{
    public sealed class CryptDungeonFloor
    {
        public readonly CryptDungeonLayout Layout;
        public readonly MonsterState[] Monsters;
        public readonly List<LootState> Loot = new List<LootState>();
        public int OpenChests { get; internal set; }
        /// <summary>Room network (revision 2): the key from the key room has been taken; it opens the gate to the north hall.</summary>
        public bool KeyTaken { get; internal set; }
        /// <summary>Room network (revision 2): the shrine of this floor has healed once.</summary>
        public bool ShrineUsed { get; internal set; }
        /// <summary>Bonus floor (#188): the ember warden's pedestal has been read.</summary>
        public bool PedestalSeen { get; internal set; }
        internal CryptDungeonFloor(int depth, ulong seed, int revision = 1)
        { Layout=CryptDungeonLayout.Create(seed,depth,revision); Monsters = Enumerable.Range(0,Layout.MonsterCount).Select(Layout.Monster).ToArray(); RefreshGate(); }
        public bool Cleared { get { return Monsters.All(m => m.IsDead); } }
        /// <summary>The gate to the north hall opens with the key, or once the floor is cleared.</summary>
        internal void RefreshGate() { Layout.GateOpen = !Layout.HasGate || KeyTaken || Cleared; }
    }

    /// <summary>Three persistent floors. Items retain the shipped catalog receipt; chests drop ordinary upgrade fragments.</summary>
    public sealed class CryptDungeonState
    {
        public bool Active { get; internal set; }
        public int Depth { get; internal set; } = 1;
        public int UnlockedDepth { get; internal set; } = 1;
        public ulong Tick { get; internal set; }
        public ulong Seed { get; private set; }
        public BigInteger Run { get; private set; } = BigInteger.One;
        public bool NeedsNewRun { get; internal set; }
        /// <summary>1: the fixed rooms of the first crypt (saves before issue #223). 2: the room network (saves before the
        /// burial vault). 3: with the burial vault. 4: with an additional named creature on each main floor.</summary>
        public int LayoutRevision { get; private set; } = 1;
        /// <summary>
        /// Bonus floor (#188, owner decisions of 5 December 2026): a room-network run has a fourth floor with the ember
        /// warden with BonusChancePercent, and nothing else decides it: there is no guarantee after a number of runs.
        /// Decided when the run is laid, bound to its seed and saved; never rolled again on load.
        /// </summary>
        public bool BonusFloor { get; private set; }
        public const int BonusChancePercent = 12;
        /// <summary>Shape of the ember warden, the only crypt creature that saves a pulse.</summary>
        internal const int EmberWardenKind = 3;
        public int FloorCount { get { return BonusFloor ? 4 : 3; } }
        private CryptDungeonFloor[] _floors;
        public CryptDungeonState(ulong seed=0, int layoutRevision=1, bool bonusFloor=false) { Seed=seed; LayoutRevision=layoutRevision; BonusFloor=bonusFloor; BuildFloors(); }
        private void BuildFloors() { _floors=Enumerable.Range(1,FloorCount).Select(d=>new CryptDungeonFloor(d,Seed,LayoutRevision)).ToArray(); }
        internal void Begin(ulong seed) { Active=true; Seed=seed; LayoutRevision=CryptDungeonLayout.CurrentRevision; DecideBonus(); BuildFloors(); }
        internal void NextRun()
        {
            Seed=new DeterministicRng(Seed).Next64(); Run++; Depth=UnlockedDepth=1; Tick=0; NeedsNewRun=false; LayoutRevision=CryptDungeonLayout.CurrentRevision; DecideBonus(); BuildFloors();
        }
        private void DecideBonus()
        {
            var roll=new DeterministicRng(Seed ^ 0xB0D0F1009E3779B9UL);
            BonusFloor=roll.Next64()%100UL<(ulong)BonusChancePercent;
        }
        public CryptDungeonFloor Floor(int depth) { return _floors[depth-1]; }
        public CryptDungeonFloor Current { get { return Floor(Depth); } }

        internal string Token()
        {
            var floors = new List<string>();
            foreach (var floor in _floors)
            {
                // The ember warden of the bonus floor (#188) also keeps his pulse: its cooldown and its running warning.
                string monsters = string.Join("/", floor.Monsters.Select(m => m.Kind==EmberWardenKind
                    ? Numbers(m.Xmm,m.Zmm,m.Health,m.SavedCooldown,m.LootGranted?1:0,m.IsDead?0:m.BossPulseCooldownTicks,m.IsDead||!m.PulseWindup?0:m.BossWindupTicks)
                    : Numbers(m.Xmm,m.Zmm,m.Health,m.SavedCooldown,m.LootGranted?1:0)));
                string loot = string.Join("/", floor.Loot.Select(l => Numbers(l.Id,l.Xmm,l.Zmm,l.WeaponBonus) + "," + (l.Item == null ? "-" : l.Item.Token())));
                string flags = Network ? "~"+(floor.KeyTaken?"1":"0")+(floor.ShrineUsed?"1":"0")+(floor.PedestalSeen?"1":"0") : "";
                floors.Add(floor.OpenChests.ToString(CultureInfo.InvariantCulture)+"~"+monsters+"~"+loot+flags);
            }
            string version = LayoutRevision switch
            {
                CryptDungeonLayout.FixedRevision => "2;",
                CryptDungeonLayout.RoomNetworkRevision => "4;",
                CryptDungeonLayout.BurialVaultRevision => "5;",
                CryptDungeonLayout.ReaverRevision => "6;",
                _ => throw new InvalidOperationException("Unknown crypt roster")
            };
            return version+Depth+";"+UnlockedDepth+";"+Tick.ToString(CultureInfo.InvariantCulture)+";"+Seed.ToString(CultureInfo.InvariantCulture)+";"+Run.ToString(CultureInfo.InvariantCulture)+";"+(NeedsNewRun?"1":"0")+";"+string.Join("^",floors)+
                (Network ? ";"+(BonusFloor?"1":"0")+";0" : ""); // the last field held a guarantee count for a few hours; always 0 now
        }
        private bool Network { get { return LayoutRevision>=CryptDungeonLayout.RoomNetworkRevision; } }
        private static string Numbers(params long[] values)
        { return string.Join(",", values.Select(n => n.ToString(CultureInfo.InvariantCulture))); }
        private static bool Number(string text, long min, long max, out long value)
        { return long.TryParse(text,NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out value) && value>=min && value<=max && value.ToString(CultureInfo.InvariantCulture)==text; }
        private static bool Unsigned(string text, out ulong value)
        { return ulong.TryParse(text,NumberStyles.None,CultureInfo.InvariantCulture,out value) && value.ToString(CultureInfo.InvariantCulture)==text; }

        internal static bool TryRead(string token, int act, out CryptDungeonState result)
        {
            result=null; var p=token.Split(';');
            // 2: fixed first crypt. 3: room network (#223). 4: room network with the bonus-floor decision (#188).
            // 5: as 4, with the burial vault of layout revision 3 (owner decision of 7 December 2026).
            // 6: keep the complete old groups and append exactly one named creature to floors I-III.
            int revision = p[0] switch
            {
                "2" => CryptDungeonLayout.FixedRevision,
                "3" => CryptDungeonLayout.RoomNetworkRevision,
                "4" => CryptDungeonLayout.RoomNetworkRevision,
                "5" => CryptDungeonLayout.BurialVaultRevision,
                "6" => CryptDungeonLayout.ReaverRevision,
                _ => 0
            };
            if (revision == 0) return false;
            bool v4=p[0]=="4" || p[0]=="5" || p[0]=="6", hasBonus=v4 && p.Length==10 && p[8]=="1";
            int deepest=hasBonus?4:3;
            if(p.Length!=(v4?10:8) || !Number(p[1],1,deepest,out var depth) || !Number(p[2],depth,deepest,out var unlocked) ||
                !Unsigned(p[3],out var tick) || !Unsigned(p[4],out var seed) ||
                !BigInteger.TryParse(p[5],NumberStyles.None,CultureInfo.InvariantCulture,out var run) || run<1 || run.ToString(CultureInfo.InvariantCulture)!=p[5] ||
                (p[6]!="0" && p[6]!="1") || ((act==6 || act==7) && p[6]!="0") || (act==7 && depth!=3) || (act==6 && depth==3)) return false;
            // Version 4 carries the bonus decision. Its last field once held a guarantee count (0..8); it is read
            // tolerantly and ignored, since the owner decided against a guarantee.
            if(v4 && ((p[8]!="0" && p[8]!="1") || !Number(p[9],0,8,out _))) return false;
            var r=new CryptDungeonState(seed,revision,hasBonus) { Active=true,Depth=(int)depth,UnlockedDepth=(int)unlocked,Tick=tick,Run=run,NeedsNewRun=p[6]=="1" };
            var floors=p[7].Split('^'); if(floors.Length!=r.FloorCount) return false;
            int flagLength=v4?3:2;
            for(int d=1;d<=r.FloorCount;d++)
            {
                var f=floors[d-1].Split('~'); var floor=r.Floor(d);
                if(f.Length!=(revision>=2?4:3) || !Number(f[0],0,(1<<CryptDungeonLayout.ChestSlots)-1,out var chests) || (chests & ~floor.Layout.ChestMask)!=0) return false;
                floor.OpenChests=(int)chests;
                if(revision>=2)
                {
                    // Key and shrine of the room network; read first, so the gate is open for creatures saved inside it.
                    if(f[3].Length!=flagLength || f[3].Any(c=>c!='0' && c!='1') ||
                        (!floor.Layout.HasShrine && f[3][1]=='1') || (v4 && !floor.Layout.HasPedestal && f[3][2]=='1') ||
                        (d>unlocked && f[3]!=new string('0',flagLength))) return false;
                    floor.KeyTaken=f[3][0]=='1'; floor.ShrineUsed=f[3][1]=='1'; floor.PedestalSeen=v4 && f[3][2]=='1';
                    floor.Layout.GateOpen=true;
                }
                var ms=f[1].Split('/'); if(ms.Length!=floor.Monsters.Length) return false;
                for(int i=0;i<floor.Monsters.Length;i++)
                {
                    var m=floor.Monsters[i]; var v=ms[i].Split(',');
                    bool warden=m.Kind==EmberWardenKind; long pulseCooldown=0,pulseWarning=0;
                    // A pulse sets its cooldown and its warning together and both run down in step, so a warning that does
                    // not match its cooldown is forged; a dead warden and a locked floor hold neither.
                    if(warden && (v.Length!=7 || !Number(v[5],0,ArenaSimulation.EmberPulseCooldownTicks,out pulseCooldown) || !Number(v[6],0,ArenaSimulation.EmberPulseWarningTicks,out pulseWarning) ||
                        (pulseWarning>0 && pulseCooldown!=pulseWarning+ArenaSimulation.EmberPulseCooldownTicks-ArenaSimulation.EmberPulseWarningTicks) ||
                        (d>unlocked && (pulseCooldown|pulseWarning)!=0))) return false;
                    if(v.Length!=(warden?7:5) || !Number(v[0],-25000,25000,out var x) || !Number(v[1],-25000,25000,out var z) ||
                        !floor.Layout.CanStand(x,z) || !Number(v[2],0,m.MaxHealth,out var hp) ||
                        !Number(v[3],0,MonsterState.SavedCompanionTarget+MonsterState.LongestSavedCooldownOfAnyRole,out var cd) || !Number(v[4],0,1,out var granted) || (hp==0)!=(granted==1)) return false;
                    if(d>unlocked && (x!=m.Xmm || z!=m.Zmm || hp!=m.MaxHealth || cd!=0)) return false;
                    m.Xmm=m.PreviousXmm=x; m.Zmm=m.PreviousZmm=z; m.Health=(int)hp; if(!m.TryReadSavedCooldown((long)cd)) return false; m.LootGranted=granted==1;
                    if(warden)
                    {
                        if(hp==0 && (pulseCooldown|pulseWarning)!=0) return false;
                        m.BossPulseCooldownTicks=(int)pulseCooldown;
                        if(pulseWarning>0) { m.BossWindupTicks=(int)pulseWarning; m.PulseWindup=true; }
                    }
                }
                floor.RefreshGate();
                if(revision>=2 && !floor.Layout.GateOpen && floor.Monsters.Any(m=>!floor.Layout.CanStand(m.Xmm,m.Zmm))) return false;
                if(d>unlocked && (chests!=0 || f[2].Length!=0)) return false;
                // A passed floor was cleared once. A rest at the bell lantern returns its ordinary creatures (kind 0 and 1);
                // what does not return stays down.
                if(d<unlocked && floor.Monsters.Any(m=>m.Kind>=2 && !m.IsDead)) return false;
                var ids=new HashSet<int>();
                foreach(string drop in f[2].Length==0 ? new string[0] : f[2].Split('/'))
                {
                    var v=drop.Split(',');
                    if(v.Length<5 || !Number(v[0],1,1000,out var id) || !ids.Add((int)id) ||
                        !Number(v[1],-25000,25000,out var x) || !Number(v[2],-25000,25000,out var z) || !floor.Layout.CanStand(x,z) ||
                        !Number(v[3],1,34,out var bonus)) return false;
                    var m=floor.Monsters.FirstOrDefault(e=>e.Id==id); LootItem item=null;
                    if(m!=null || (d==3 && id==42))
                    {
                        string receipt=string.Join(",",v.Skip(4));
                        int kind=m==null?2:m.Kind;
                        if((m!=null && !m.IsDead) || bonus!=(kind==0?8:kind==1?17:34) || !LootItem.TryRead(receipt,out item)) return false;
                        var context=receipt.Split(',');
                        if(context[1]!=seed.ToString("X16",CultureInfo.InvariantCulture) || context[2]!=(item.CatalogRevision == 1 ? "1" : d.ToString(CultureInfo.InvariantCulture)) || context[4]!=id.ToString(CultureInfo.InvariantCulture) || context[5]!=kind.ToString(CultureInfo.InvariantCulture)) return false;
                    }
                    else
                    {
                        // Room chests 900 + 2 x floor + index hold 12; the burial vault chest (revision 3) its own small amount.
                        bool vault=floor.Layout.HasChest(CryptDungeonLayout.VaultChestIndex) && id==floor.Layout.VaultChestLootId;
                        int chest=vault?CryptDungeonLayout.VaultChestIndex:(int)id-(900+d*2);
                        if(chest<0 || chest>(vault?CryptDungeonLayout.VaultChestIndex:1) || (chests & (1<<chest))==0 || bonus!=(vault?floor.Layout.VaultChestBonus:12) || v.Length!=5 || v[4]!="-") return false;
                        floor.Layout.Chest(chest,out var cx,out var cz); if(x!=cx || z!=cz) return false;
                    }
                    floor.Loot.Add(new LootState {Id=(int)id,Xmm=x,Zmm=z,WeaponBonus=(int)bonus,Item=item});
                }
            }
            result=r; return true;
        }
    }

    public sealed partial class CharacterProgression
    {
        public CryptDungeonState Dungeon { get; private set; } = new CryptDungeonState();
    }
}
