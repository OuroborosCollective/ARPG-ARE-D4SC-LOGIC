using System.Collections;
using System.Collections.Generic;

namespace AreArpg.Core
{
    public sealed partial class ArenaSimulation
    {
        // Bags from permanent world posts follow that post across visits. Generated runs retain their own area rules.
        private readonly List<SupplyDrop> _watchBags=new List<SupplyDrop>();
        private WatchSupplyView _watchSupplyView;
        private IReadOnlyList<SupplyDrop> ActiveSupplies => _watchBags.Count==0 ? Progression.Supplies.Ground :
            _watchSupplyView ?? (_watchSupplyView=new WatchSupplyView(Progression.Supplies.Ground,_watchBags));
        private sealed class WatchSupplyView : IReadOnlyList<SupplyDrop>
        {
            private readonly IReadOnlyList<SupplyDrop> normal,posts;
            internal WatchSupplyView(IReadOnlyList<SupplyDrop> ordinary,IReadOnlyList<SupplyDrop> watch){normal=ordinary;posts=watch;}
            public int Count=>normal.Count+posts.Count;
            public SupplyDrop this[int index]=>index<normal.Count?normal[index]:posts[index-normal.Count];
            public IEnumerator<SupplyDrop> GetEnumerator(){for(int i=0;i<Count;i++)yield return this[i];}
            IEnumerator IEnumerable.GetEnumerator()=>GetEnumerator();
        }
        private void AddWatchSupply(int id,SupplyBag bag,long x,long z)
        {
            var drop=new SupplyDrop{Id=id,Bag=bag,Xmm=x,Zmm=z};
            int after=_watchBags.FindIndex(b=>b.Id>id);
            if(after<0)_watchBags.Add(drop);else _watchBags.Insert(after,drop);
        }
        private SupplyBag TakeActiveSupply(int index)
        {
            int regular=Progression.Supplies.Ground.Count;
            if(index<regular)return Progression.Supplies.TakeAt(index);
            var bag=_watchBags[index-regular].Bag;
            _watchBags.RemoveAt(index-regular);return bag;
        }
        public bool PassageLootPending => TravelLootPending && !(CombatV2 && ((InDungeon && AtReturnPassage) || (InJourneyCave && JourneyPassage==-1)));
        private bool TravelLootPending => Progression.Supplies.Ground.Count!=0 || GroundLoot.Exists(d=>WorldWatchPost.Find(d.Id)==null);

        private void MixWatchState(ref ulong h)
        {
            foreach(var pair in Progression.WatchStates)
                if(WorldWatchPost.Find(pair.Key).Site!=WatchSite)Mix(ref h,LootCatalog.HashText(pair.Value.Token()));
            foreach(var bag in _watchBags) { Mix(ref h,(ulong)bag.Id);Mix(ref h,bag.Bag.StableHash); }
        }
    }
}
