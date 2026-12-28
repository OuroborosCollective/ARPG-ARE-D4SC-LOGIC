using System;
using System.Globalization;
using System.IO;
using System.Linq;

namespace AreArpg.Core
{
    /// <summary>Continuity for the existing village actors and player, serialized by CharacterProgression.</summary>
    internal sealed class ForgeVillageCheckpoint
    {
        internal ulong Tick,Rng0,Rng1,Seed;
        internal long X,Z,PreviousX,PreviousZ,DirectionX,DirectionZ;
        internal int Health,Resource;
        internal readonly int[] Cooldowns=new int[4];
        internal readonly long[][] People=new long[3][];
        internal string Token()
        {
            using(var stream=new MemoryStream())using(var w=new BinaryWriter(stream))
            {
                w.Write(1);w.Write(Seed);w.Write(Tick);w.Write(Rng0);w.Write(Rng1);
                foreach(long n in new[]{X,Z,PreviousX,PreviousZ,DirectionX,DirectionZ})w.Write(n);
                w.Write(Health);w.Write(Resource);foreach(int n in Cooldowns)w.Write(n);
                foreach(var person in People)foreach(long n in person)w.Write(n);
                return Convert.ToBase64String(stream.ToArray());
            }
        }
        internal static bool TryRead(string token,out ForgeVillageCheckpoint checkpoint)
        {
            checkpoint=null;if(token=="-")return true;
            try
            {
                byte[] bytes=Convert.FromBase64String(token);if(bytes.Length!=324||Convert.ToBase64String(bytes)!=token)return false;
                using(var r=new BinaryReader(new MemoryStream(bytes,false)))
                {
                    if(r.ReadInt32()!=1)return false;
                    var c=new ForgeVillageCheckpoint{Seed=r.ReadUInt64(),Tick=r.ReadUInt64(),Rng0=r.ReadUInt64(),Rng1=r.ReadUInt64(),X=r.ReadInt64(),Z=r.ReadInt64(),PreviousX=r.ReadInt64(),PreviousZ=r.ReadInt64(),DirectionX=r.ReadInt64(),DirectionZ=r.ReadInt64(),Health=r.ReadInt32(),Resource=r.ReadInt32()};
                    if((c.Rng0|c.Rng1)==0||c.Health<0||c.Resource<0||c.Resource>100||!Position(c.X,c.Z)||!Position(c.PreviousX,c.PreviousZ)||c.DirectionX < -10000||c.DirectionX>10000||c.DirectionZ < -10000||c.DirectionZ>10000)return false;
                    for(int i=0;i<4;i++){c.Cooldowns[i]=r.ReadInt32();if(c.Cooldowns[i]<0||c.Cooldowns[i]>1000)return false;}
                    for(int i=0;i<3;i++)
                    {
                        var n=new long[9];for(int j=0;j<9;j++)n[j]=r.ReadInt64();
                        if(!Position(n[0],n[1])||!Position(n[2],n[3])||n[4]<0||n[4]>CombatV2Rules.VillagerRecoveryTicks+CombatV2Rules.VillagerWindupTicks||n[5]<0||n[5]>10||n[6]<0||n[6]>1||n[7]<0||n[7]>8||n[8]!=i)return false;
                        c.People[i]=n;
                    }
                    checkpoint=c;return c.Token()==token;
                }
            }
            catch(Exception e) when(e is FormatException||e is IOException||e is ArgumentException){return false;}
        }
        private static bool Position(long x,long z)=>x>=-30000&&x<=30000&&z>=-30000&&z<=30000;
    }

    public sealed partial class CharacterProgression
    {
        // AC22 readers preserve optional sections. The v1 Forge token remains byte-for-byte
        // readable on older clients, even if they later advance the village without this field.
        private const string VillageFacingKey = "village.facing";
        private Func<string> _captureVillageFacing;

        private static string FacingToken(ulong anchor, long x, long z) =>
            FormattableString.Invariant($"1,{anchor:X16},{x},{z}");

        internal static string FacingForCheckpoint(string checkpoint, long x, long z) =>
            FacingToken(HashText(checkpoint), x, z);

        // The live producer and the checkpoint reader use the same fixed-point unit-vector contract.
        internal static bool IsVillageFacingVector(long x, long z)
        {
            if (x < -10000 || x > 10000 || z < -10000 || z > 10000) return false;
            long square = x * x + z * z;
            return (x == 0 || z == 0) ? square == 10000 * 10000 :
                square >= 9998 * 9998 && square <= 10002 * 10002;
        }

        private bool ReadVillageFacing(out ulong anchor, out int x, out int z)
        {
            anchor = 0; x = 0; z = 10000;
            if (!_sections.TryGetValue(VillageFacingKey, out var raw)) return true;
            if (raw.Length > 32) return false;
            var parts = raw.Split(',');
            var inv = CultureInfo.InvariantCulture;
            if (parts.Length != 4 ||
                !ulong.TryParse(parts[1], NumberStyles.AllowHexSpecifier, inv, out anchor) ||
                !int.TryParse(parts[2], NumberStyles.AllowLeadingSign, inv, out x) ||
                !int.TryParse(parts[3], NumberStyles.AllowLeadingSign, inv, out z) ||
                raw != FacingToken(anchor, x, z) || (x == 0 && z == 10000)) return false;
            return IsVillageFacingVector(x, z);
        }

        internal bool VillageFacingMatches(string checkpoint, out int x, out int z)
        {
            // A well-formed extension left behind by a v1 client belongs only to its
            // original actor checkpoint. Never turn it into movement or apply it to a walk.
            return ReadVillageFacing(out ulong anchor, out x, out z) &&
                (x != 0 || z != 10000) && !PilgrimWalk.HasValue && anchor == HashText(checkpoint);
        }

        internal void BindVillageFacing(Func<string> capture)
        {
            _captureVillageFacing = capture;
            if (capture == null) _sections.Remove(VillageFacingKey);
        }

        private void SyncVillageFacing()
        {
            // Before binding an actual simulation, retain the exact bytes on load / re-save.
            if (_captureVillageFacing == null) return;
            string token = _captureVillageFacing();
            if (token == null) _sections.Remove(VillageFacingKey);
            else SetSection(VillageFacingKey, token);
        }
    }

    public sealed partial class ArenaSimulation
    {
        private void RestoreVillageActors(ForgeVillageCheckpoint c)
        {
            foreach(var npc in Npcs)
            {
                var n=c.People[npc.Id];npc.Xmm=n[0];npc.Zmm=n[1];npc.PreviousXmm=n[2];npc.PreviousZmm=n[3];npc.AttackCooldownTicks=CombatV2?(int)n[4]:Math.Min(CombatV2Rules.VillagerRecoveryTicks,(int)n[4]);npc.InteractionCooldownTicks=(int)n[5];npc.PatrolIndex=(int)n[6];npc.Behavior=(NpcBehavior)n[7];
            }
        }

        private void BindVillageCapture(NpcForgeState forge)
        {
            forge.Capture = Progression.InCourt ? null : CaptureForgeVillage;
            Progression.BindVillageFacing(IsVillage && Progression.EntryAct == 2 && CombatV2
                ? (Func<string>)CaptureVillageFacing : null);
        }

        private void BindForge()
        {
            var forge=Progression.Social.Forge;if(forge==null){RestoreAnnouncedBlows();return;}
            foreach(var npc in Npcs)npc.Mind=forge.Archive.Get(NpcForgeState.Identity(npc.Id));
            if(IsVillage&&Progression.EntryAct==2&&ForgeVillageCheckpoint.TryRead(forge.Checkpoint,out var c)&&c!=null&&c.Seed==_runSeed)
            {
                CurrentTick=c.Tick;_rng.Restore(c.Rng0,c.Rng1);PlayerXmm=c.X;PlayerZmm=c.Z;PrevPlayerXmm=c.PreviousX;PrevPlayerZmm=c.PreviousZ;
                _directionXbp=c.DirectionX;_directionZbp=c.DirectionZ;PlayerHealth=Math.Min(MaxPlayerHealth,c.Health);Resource=c.Resource;Array.Copy(c.Cooldowns,Cooldowns,4);
                if (CombatV2 && Progression.VillageFacingMatches(forge.Checkpoint, out int fx, out int fz))
                {
                    FacingXbp = fx;
                    FacingZbp = fz;
                }
                RestoreVillageActors(c);
            }
            BindVillageCapture(forge);
            BindCompanion();
            BindForgePopulation();
            // Last, once player and companion stand where the save left them: every world is entered through here.
            RestoreAnnouncedBlows();
        }
        /// <summary>Explicit player restart preserves the village clock, actors and memories in the next saved checkpoint.</summary>
        public void PrepareVillagePlayerRestart()
        {
            var forge=Progression.Social.Forge;
            if(!IsVillage||Progression.EntryAct!=2||forge==null)return;
            if(!ForgeVillageCheckpoint.TryRead(CaptureForgeVillage(),out var c)||c==null)
                throw new InvalidOperationException("Cannot restart an invalid village checkpoint");
            c.X=c.PreviousX=0;
            c.Z=c.PreviousZ=Progression.HungerStage>0?(Progression.EntryFromNorth?21000L:-21000L):-23000L;
            c.DirectionX=c.DirectionZ=0;c.Health=MaxPlayerHealth;c.Resource=100;
            Array.Clear(c.Cooldowns,0,c.Cooldowns.Length);
            forge.Checkpoint=c.Token();
            // Saving must use this explicit restart, not the previous simulation's defeated player.
            // BindForge installs the new capture delegate after the checkpoint is read back.
            forge.Capture=null;
            Progression.BindVillageFacing(null);
        }
        private string CaptureVillageFacing()
        {
            if ((FacingXbp == 0 && FacingZbp == 10000) || !IsVillage || Progression.EntryAct != 2 ||
                Progression.PilgrimWalk.HasValue || VillagePlaceLayout.RoomAt(PlayerXmm, PlayerZmm) != VillagePlace.None)
                return null;
            return CharacterProgression.FacingForCheckpoint(CaptureForgeVillage(), FacingXbp, FacingZbp);
        }

        private string CaptureForgeVillage()
        {
            if(Progression.EntryAct!=2)return "-";
            // The pilot bridge parks the village simulation. Its movement input belongs only to
            // the transit and must not overwrite the parked village direction in a checkpoint.
            bool bridge=Progression.OpenWorldPilotTransit.HasValue;
            var c=new ForgeVillageCheckpoint{Tick=CurrentTick,Seed=_runSeed,Rng0=_rng.S0,Rng1=_rng.S1,X=PlayerXmm,Z=PlayerZmm,PreviousX=PrevPlayerXmm,PreviousZ=PrevPlayerZmm,DirectionX=bridge?0:_directionXbp,DirectionZ=bridge?0:_directionZbp,Health=PlayerHealth,Resource=Resource};
            // A room of a village house is no place a save knows: inside one, the player is saved in front of its door.
            var room=VillagePlaceLayout.RoomAt(PlayerXmm,PlayerZmm);
            if(room!=VillagePlace.None){c.X=c.PreviousX=VillagePlaceLayout.LeaveXmm(room);c.Z=c.PreviousZ=VillagePlaceLayout.LeaveZmm(room);c.DirectionX=c.DirectionZ=0;}
            Array.Copy(Cooldowns,c.Cooldowns,4);
            foreach(var npc in Npcs)c.People[npc.Id]=new[]{npc.Xmm,npc.Zmm,npc.PreviousXmm,npc.PreviousZmm,npc.AttackCooldownTicks,npc.InteractionCooldownTicks,npc.PatrolIndex,(long)npc.Behavior,npc.Id};
            return c.Token();
        }
    }
}
