using System;
using AshenCrypt.MemoryForge;

namespace AreArpg.Core
{
    // Stable ritual and physical traversal receipts in the existing player memory archive.
    public enum RavenLead { Guide, Life, Death, Dream, Open, Enter, Leave }

    public static class RavenRefuge
    {
        public const long GuideX=-2200, GuideZ=56000, LifeX=-4200, LifeZ=56000,
            DeathX=-8000, DeathZ=58000, DreamX=-3000, DreamZ=57000,
            DoorX=-8000, DoorZ=57500, ReturnX=-7800, ReturnZ=56500;
        public const long Reach=1000, DoorReach=750;
        // An actual room beneath the tower in the same authored horizontal coordinate system.
        public const long MinX=-10500, MaxX=-2500, MinZ=55500, MaxZ=65000, FloorY=-3200;
        public const long SpawnX=-8000, SpawnZ=59000, ExitX=-8000, ExitZ=56500;
        public static bool CanStand(long x,long z) =>
            x>=MinX+ArenaSimulation.PlayerRadiusMm && x<=MaxX-ArenaSimulation.PlayerRadiusMm &&
            z>=MinZ+ArenaSimulation.PlayerRadiusMm && z<=MaxZ-ArenaSimulation.PlayerRadiusMm;
        public static bool Locate(RavenLead lead,out long x,out long z)
        {
            switch(lead)
            {
                case RavenLead.Guide: x=GuideX;z=GuideZ;return true;
                case RavenLead.Life: x=LifeX;z=LifeZ;return true;
                case RavenLead.Death: x=DeathX;z=DeathZ;return true;
                case RavenLead.Dream: x=DreamX;z=DreamZ;return true;
                case RavenLead.Open: case RavenLead.Enter: x=DoorX;z=DoorZ;return true;
                case RavenLead.Leave: x=ExitX;z=ExitZ;return true;
                default:x=z=0;return false;
            }
        }
    }

    internal sealed class RavenHistory
    {
        internal const string Prefix="ashen.raven.";
        private int _ritual;
        internal bool Eligible { get; private set; }
        internal bool Inside { get; private set; }
        internal bool Visited { get; private set; }
        internal bool Open => _ritual>=5;
        internal bool Has(RavenLead lead)=>lead<=RavenLead.Open && lead>=RavenLead.Guide && _ritual>(int)lead;
        internal static string Key(RavenLead lead)=>Prefix+lead.ToString().ToLowerInvariant();
        internal bool Allowed(RavenLead lead)
        {
            if(!Eligible || lead<RavenLead.Guide || lead>RavenLead.Leave)return false;
            if(lead==RavenLead.Enter)return Open&&!Inside;
            if(lead==RavenLead.Leave)return Inside;
            return !Inside && _ritual==(int)lead;
        }
        private void Apply(RavenLead lead)
        {
            if(lead==RavenLead.Enter){ Inside=true;Visited=true; }
            else if(lead==RavenLead.Leave)Inside=false;
            else _ritual++;
        }

        // Reconstruct from canonical history, in order. A later bell choice cannot legalise an earlier raven event.
        internal bool Replay(MemoryArchive archive)
        {
            foreach(var ev in archive.Events)
            {
                if(ev.Context==SerachHistory.Key(SerachLead.Silence)||ev.Context==SerachHistory.Key(SerachLead.Shatter))Eligible=true;
                if(!ev.Context.StartsWith(Prefix,StringComparison.Ordinal))continue;
                if(!Enum.TryParse(ev.Context.Substring(Prefix.Length),true,out RavenLead lead) ||
                    !Allowed(lead) || Key(lead)!=ev.Context ||
                    ev.Kind!=MemoryKind.Visit || ev.Actor!="player" || ev.Target!="player" || !ev.Essential ||
                    ev.Importance!=SerachLore.TopicImportance || ev.CauseEventId.HasValue)return false;
                for(int i=0;i<8;i++)if(ev.Impact[(RelationshipAxis)i]!=0)return false;
                Apply(lead);
            }
            return true;
        }
    }

    public sealed partial class CharacterProgression
    {
        private RavenHistory _raven;
        private MemoryArchive _ravenSource;
        private int _ravenCount;
        internal RavenHistory Raven
        {
            get
            {
                var source=Social.Forge?.Archive;
                int count=source?.Events.Count??0;
                if(_raven==null || _ravenSource!=source || _ravenCount!=count)
                {
                    _raven=new RavenHistory();
                    if(source!=null && !_raven.Replay(source))_raven=new RavenHistory();
                    _ravenSource=source;_ravenCount=count;
                }
                return _raven;
            }
        }
        public bool RavenProtectionEligible=>Raven.Eligible;
        public bool RavenRefugeOpen=>Raven.Open;
        public bool RavenRefugeVisited=>Raven.Visited;
        public bool InRavenRefuge=>Raven.Inside;
        public bool HasRavenLead(RavenLead lead)=>Raven.Has(lead);

        internal bool RestoreRavenRefuge()
        {
            var archive=Social.Forge?.Archive;
            if(archive==null)return true;
            var state=new RavenHistory();
            return state.Replay(archive) && (!state.Inside || InCourt && !InKilnYard);
        }

        internal bool RecordRavenLead(RavenLead lead)
        {
            if(!InCourt || InKilnYard || !Raven.Allowed(lead))return false;
            Social.EnableForge();
            var forge=Social.Forge;
            forge.Archive.Append(MemoryKind.Visit,"player","player",forge.ProcessedTicks,SerachLore.TopicImportance,true,
                RavenHistory.Key(lead),new RelationshipChange());
            return true;
        }
    }

    public sealed partial class ArenaSimulation
    {
        public bool InRavenRefuge=>Progression.InCourt && Progression.InRavenRefuge;
        public bool AtRavenRefugeDoor=>InCourt && Progression.RavenRefugeOpen && !GameOver &&
            Near(RavenRefuge.DoorX,RavenRefuge.DoorZ,RavenRefuge.DoorReach);
        public bool AtRavenRefugeExit=>InRavenRefuge && !GameOver && Near(RavenRefuge.ExitX,RavenRefuge.ExitZ,RavenRefuge.DoorReach);
        public bool TryLocateRavenLead(RavenLead lead,out long x,out long z)
        {
            x=z=0;
            return InCourt && !GameOver && lead>=RavenLead.Guide && lead<=RavenLead.Open &&
                Progression.Raven.Allowed(lead) && RavenRefuge.Locate(lead,out x,out z) && Near(x,z,RavenRefuge.Reach);
        }
        public bool TryFollowRavenLead(RavenLead lead)=>TryLocateRavenLead(lead,out _,out _) && Progression.RecordRavenLead(lead);

        private ArenaSimulation TraverseRavenRefuge()
        {
            if(GameOver || LootOnGround || (!AtRavenRefugeDoor && !AtRavenRefugeExit))return null;
            if(!TryCopyProgressionForTravel(out var p) || !p.RecordRavenLead(InRavenRefuge?RavenLead.Leave:RavenLead.Enter))return null;
            return new ArenaSimulation(_runSeed,p,CryptDepth,_lootCatalog,_journeyMaps);
        }
    }
}
