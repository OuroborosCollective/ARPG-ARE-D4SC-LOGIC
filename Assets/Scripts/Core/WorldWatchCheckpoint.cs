using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Text;

namespace AreArpg.Core
{
    internal sealed class WatchCheckpoint
    {
        internal readonly int Id, Health, Cooldown, Windup;
        internal readonly long X, Z;
        internal readonly bool Ground;
        internal readonly LootItem Item;
        internal readonly SupplyBag Bag;
        internal WatchCheckpoint(MonsterState actor,LootState drop,SupplyBag bag)
            : this(actor.Id,actor.Xmm,actor.Zmm,actor.Health,actor.AttackCooldownTicks,actor.BossWindupTicks,drop!=null,drop?.Item,bag) {}
        private WatchCheckpoint(int id,long x,long z,int hp,int cooldown,int windup,bool ground,LootItem item,SupplyBag bag)
        { Id=id; X=x; Z=z; Health=hp; Cooldown=cooldown; Windup=windup; Ground=ground; Item=item; Bag=bag; }
        internal string Token() => FormattableString.Invariant($"{Id}:{X}:{Z}:{Health}:{Cooldown}:{Windup}:{(Item!=null?Item.Token():Ground?"f":"-")}:{(Bag==null?"-":Bag.Token())}");
        internal static bool TryRead(string raw,BigInteger kills,HashSet<BigInteger> receipts,HashSet<BigInteger> bagOrdinals,out WatchCheckpoint state)
        {
            state=null;
            var f=raw.Split(':'); var ci=CultureInfo.InvariantCulture;
            if(f.Length!=8 || !int.TryParse(f[0],NumberStyles.None,ci,out var id) || !long.TryParse(f[1],NumberStyles.AllowLeadingSign,ci,out var x) ||
               !long.TryParse(f[2],NumberStyles.AllowLeadingSign,ci,out var z) || !int.TryParse(f[3],NumberStyles.None,ci,out var hp) ||
               !int.TryParse(f[4],NumberStyles.None,ci,out var cooldown) || !int.TryParse(f[5],NumberStyles.None,ci,out var windup))return false;
            var post=WorldWatchPost.Find(id);
            if(post==null || !post.Contains(x,z,WorldWatchPost.TerritoryMm) || !post.OnWalkableGround(x,z) || hp>post.Health || hp==0 && kills<1) return false;
            int announced=MonsterRoles.TelegraphTicks(post.Role);
            int longestWindup=announced>0?announced:CombatV2Rules.EnemyWindupTicks(post.Role,post.Kind);
            int longestCooldown=Math.Max(MonsterRoles.AttackCooldownTicks(post.Role),longestWindup+1+CombatV2Rules.EnemyRecoveryTicks(post.Role,post.Kind));
            if(cooldown>longestCooldown || windup>longestWindup || windup>cooldown) return false;
            if(hp==post.Health && x==post.X && z==post.Z && cooldown==0 && windup==0) return false;
            bool ground=f[6]!="-";
            LootItem item=null;
            if(ground && (hp!=0 || f[6]!="f" && (!LootItem.TryRead(f[6],out item) || item.SourceEnemyId!=id || item.EnemyKind!=post.Kind || item.KillOrdinal>kills || !receipts.Add(item.KillOrdinal))))return false;
            SupplyBag bag=null;
            if(f[7]!="-" && (hp!=0 || !SupplyBag.TryRead(f[7],out bag) || !bag.WasDroppedBy(id,post.Kind) || bag.KillOrdinal>kills ||
               !bagOrdinals.Add(bag.KillOrdinal) || item!=null && item.KillOrdinal!=bag.KillOrdinal))return false;
            state=new WatchCheckpoint(id,x,z,hp,cooldown,windup,ground,item,bag);
            return state.Token()==raw;
        }
    }

    public sealed partial class CharacterProgression
    {
        private const string WatchSection="world.watch.v1";
        internal readonly SortedDictionary<int,WatchCheckpoint> WatchStates=new SortedDictionary<int,WatchCheckpoint>();
        internal Action WatchCapture;
        private void SyncWatchSection()
        {
            WatchCapture?.Invoke();
            if(WatchStates.Count==0){_sections.Remove(WatchSection);return;}
            var text=new StringBuilder();
            foreach(var pair in WatchStates){if(text.Length!=0)text.Append(';');text.Append(pair.Value.Token());}
            SetSection(WatchSection,text.ToString());
        }
        private bool RestoreWatchSection()
        {
            if(!_sections.TryGetValue(WatchSection,out var text))return true;
            if(CombatVersion<2 || text.Length==0 || text.Length>16384)return false;
            var receipts=new HashSet<BigInteger>();
            foreach(var item in Items)receipts.Add(item.KillOrdinal);
            var bagOrdinals=new HashSet<BigInteger>();
            foreach(var bag in Supplies.Ground)bagOrdinals.Add(bag.Bag.KillOrdinal);
            int previous=0,dead=0;
            foreach(string record in text.Split(';'))
            {
                if(!WatchCheckpoint.TryRead(record,LootOrdinal,receipts,bagOrdinals,out var state) || state.Id<=previous)return false;
                if(state.Health==0)dead++;
                WatchStates.Add(state.Id,state); previous=state.Id;
            }
            return dead<=LootOrdinal;
        }
    }
}
