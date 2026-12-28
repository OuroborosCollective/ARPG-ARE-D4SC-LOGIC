using System;
using System.IO;
using System.Collections.Generic;

namespace AreArpg.Core
{
    // Independent versioned outer-world encounter ledger. Historical watch slots 0..7
    // and their existing hero-health owner remain unchanged. No story/quest identity.
    internal sealed class PilotPackState
    {
        internal static readonly (int Site,int Member,WildwoodEncounter Definition)[] Roster=BuildRoster();
        private static (int,int,WildwoodEncounter)[] BuildRoster()
        {
            var result=new List<(int,int,WildwoodEncounter)>();
            for(int site=0;site<OpenWorldPilotPatrols.Count;site++)
            for(int m=0;m<OpenWorldPilotPatrols.MemberCount(site);m++)
            {
                var c=OpenWorldPilotPatrols.Centre(site);
                int hp=m==0?240:m==1?300:360,damage=m==0?95:m==1?118:150;
                result.Add((site,m,new WildwoodEncounter("Rudelgegner "+(m+1),"EntryEnemy"+m,c.X,c.Z,m,hp,damage,2+m,0,45+15*m)));
            }
            return result.ToArray();
        }
        internal ulong Tick;
        internal int ActiveSite=-1,Attacker=-1,Target=-1,Windup,Cooldown,AimX,AimZ,Action,Age,Startup,Total,Stamina=CombatV2Rules.StaminaMax,Regen,RollX,RollZ,HeroStagger;
        internal readonly int[] HP=new int[Roster.Length],X=new int[Roster.Length],Z=new int[Roster.Length],Stun=new int[Roster.Length];
        internal PilotPackState()
        {
            for(int i=0;i<Roster.Length;i++){HP[i]=Roster[i].Definition.MaxHealth;var q=OpenWorldPilotPatrols.Position(Roster[i].Site,Roster[i].Member,0);X[i]=q.X;Z[i]=q.Z;}
        }
        internal void Begin(int action,ActionTiming timing,int target)
        {
            Action=action;Age=0;Startup=timing.Startup;Total=timing.Total;Target=target;Stamina-=timing.Stamina;Regen=CombatV2Rules.StaminaRegenDelayTicks+1;
        }
        internal void EndAction(){Action=Age=Startup=Total=RollX=RollZ=0;Target=-1;}
        internal void Release()
        {
            ActiveSite=Attacker=-1;Windup=Cooldown=AimX=AimZ=HeroStagger=Regen=0;Stamina=CombatV2Rules.StaminaMax;EndAction();
        }
        internal bool MemberOf(int i,int site)=>i>=0&&i<Roster.Length&&Roster[i].Site==site;
        internal bool AliveAt(int site){for(int i=0;i<HP.Length;i++)if(MemberOf(i,site)&&HP[i]>0)return true;return false;}
        internal string Token()
        {
            using(var stream=new MemoryStream())
            {
                using(var w=new BinaryWriter(stream,System.Text.Encoding.UTF8,true))
                {
                    w.Write(1);w.Write(Tick);
                    foreach(var v in new[]{ActiveSite,Attacker,Target,Windup,Cooldown,AimX,AimZ,Action,Age,Startup,Total,Stamina,Regen,RollX,RollZ,HeroStagger})w.Write(v);
                    w.Write(HP.Length);
                    for(int i=0;i<HP.Length;i++){w.Write(HP[i]);w.Write(X[i]);w.Write(Z[i]);w.Write(Stun[i]);}
                }
                return Convert.ToBase64String(stream.ToArray());
            }
        }
        internal static bool TryRead(string raw,bool hasRoute,bool inMansion,out PilotPackState state)
        {
            state=null;if(raw==null||raw.Length>2048)return false;
            try
            {
                var s=new PilotPackState();
                using(var r=new BinaryReader(new MemoryStream(Convert.FromBase64String(raw),false)))
                {
                    if(r.ReadInt32()!=1)return false;s.Tick=r.ReadUInt64();
                    s.ActiveSite=r.ReadInt32();s.Attacker=r.ReadInt32();s.Target=r.ReadInt32();s.Windup=r.ReadInt32();s.Cooldown=r.ReadInt32();s.AimX=r.ReadInt32();s.AimZ=r.ReadInt32();
                    s.Action=r.ReadInt32();s.Age=r.ReadInt32();s.Startup=r.ReadInt32();s.Total=r.ReadInt32();s.Stamina=r.ReadInt32();s.Regen=r.ReadInt32();s.RollX=r.ReadInt32();s.RollZ=r.ReadInt32();s.HeroStagger=r.ReadInt32();
                    if(r.ReadInt32()!=s.HP.Length)return false;
                    for(int i=0;i<s.HP.Length;i++)
                    {
                        s.HP[i]=r.ReadInt32();s.X[i]=r.ReadInt32();s.Z[i]=r.ReadInt32();s.Stun[i]=r.ReadInt32();
                        var c=OpenWorldPilotPatrols.Centre(Roster[i].Site);
                        long dx=(long)s.X[i]-c.X,dz=(long)s.Z[i]-c.Z;
                        if(s.HP[i]<0||s.HP[i]>Roster[i].Definition.MaxHealth||s.Stun[i]<0||s.Stun[i]>3||
                           Math.Abs(dx)>18000||Math.Abs(dz)>18000||!ResourceLandExpedition.ValidPosition(s.X[i],s.Z[i],false))return false;
                    }
                    if(r.BaseStream.Position!=r.BaseStream.Length)return false;
                }
                if(s.ActiveSite< -1||s.ActiveSite>=OpenWorldPilotPatrols.Count||s.Attacker< -1||s.Attacker>=Roster.Length||s.Target< -1||s.Target>=Roster.Length||
                    s.Windup<0||s.Windup>11||s.Cooldown<0||s.Cooldown>18||s.Stamina<0||s.Stamina>100||s.Regen<0||s.Regen>5||s.HeroStagger<0||s.HeroStagger>4||
                    s.Action<0||s.Action>2||Math.Abs((long)s.RollX)>10000||Math.Abs((long)s.RollZ)>10000)return false;
                if(s.ActiveSite<0)
                {
                    if(s.Attacker!=-1||s.Target!=-1||s.Windup!=0||s.Cooldown!=0||s.Action!=0||s.HeroStagger!=0||s.Stamina!=100||s.Regen!=0)return false;
                }
                else if(!hasRoute||inMansion||!s.AliveAt(s.ActiveSite))return false;
                if(s.Windup>0)
                {
                    if(!s.MemberOf(s.Attacker,s.ActiveSite)||s.HP[s.Attacker]==0||s.Cooldown!=0||
                       !ResourceLandExpedition.ValidPosition(s.AimX,s.AimZ,false))return false;
                    var d=Roster[s.Attacker].Definition;
                    long dx=(long)s.X[s.Attacker]-s.AimX,dz=(long)s.Z[s.Attacker]-s.AimZ;
                    if(s.Windup>CombatV2Rules.EnemyWindupTicks(MonsterRole.None,d.Kind)||dx*dx+dz*dz>CombatV2Rules.EnemyImpactReachMm*CombatV2Rules.EnemyImpactReachMm)return false;
                }
                else if(s.Attacker!=-1||s.AimX!=0||s.AimZ!=0)return false;
                if(s.Action==0)
                {if(s.Target!=-1||s.Age!=0||s.Startup!=0||s.Total!=0||s.RollX!=0||s.RollZ!=0)return false;}
                else
                {
                    if(s.Age<=0||s.Age>=s.Total||s.Startup<1||s.Startup>7||s.Total<4||s.Total>14)return false;
                    if(s.Action==1&&(!s.MemberOf(s.Target,s.ActiveSite)||s.RollX!=0||s.RollZ!=0))return false;
                    if(s.Action==2&&(s.Target!=-1||s.Startup!=CombatV2Rules.Dodge.Startup||s.Total!=CombatV2Rules.Dodge.Total||
                        ((long)s.RollX*s.RollX+(long)s.RollZ*s.RollZ<9990L*9990||(long)s.RollX*s.RollX+(long)s.RollZ*s.RollZ>10002L*10002)))return false;
                }
                if(s.Token()!=raw)return false;state=s;return true;
            }
            catch(Exception e) when(e is FormatException||e is IOException||e is ArgumentException){return false;}
        }
    }

    public sealed partial class CharacterProgression
    {
        private const string PilotPackSection="openworld-packs.v1";
        internal PilotPackState PilotPacks {get;set;}
        private void SyncPilotPacks()
        {
            if(PilotPacks!=null)SetSection(PilotPackSection,PilotPacks.Token());
        }
        private bool RestorePilotPacks()
        {
            if(!_sections.TryGetValue(PilotPackSection,out var raw))return true;
            if(!PilotPackState.TryRead(raw,ResourceLandRoute.HasValue,ResourceLandRoute?.InMansion==true,out var s)||
               (s.ActiveSite>=0&&(WildwoodFight==null||WildwoodFight.Active>=0)))return false;
            PilotPacks=s;return true;
        }
    }

    public sealed partial class ResourceLandExpedition
    {
        private readonly bool _pilotPackEnabled;
        private PilotPackState Packs=>_pilotPackEnabled?_village?.Progression.PilotPacks:null;
        private static int PackIndex(int i)=>i-EncounterSlots;
        private static bool IsPackIndex(int i)=>i>=EncounterSlots;
        private int PackActiveIndex=>Packs?.ActiveSite>=0?NearestPack(Packs.ActiveSite): -1;
        private int PackCount=>Packs==null?0:PilotPackState.Roster.Length;
        private int _pilotLastHit=-1,_pilotLastAttacker=-1;
        public int PilotLastHitEncounter=>_pilotLastHit;
        public int PilotLastAttackerEncounter=>_pilotLastAttacker;
        public int EncounterAttackerIndex=>Packs?.Windup>0?Packs.Attacker+EncounterSlots:Fight?.Active??-1;
        public int EncounterWindupAt(int i)=>IsPackIndex(i)?(Packs?.Attacker==PackIndex(i)?Packs.Windup:0):(Fight?.Active==i?Fight.Windup:0);
        private int NearestPack(int site=-1)
        {
            var s=Packs;if(s==null||InMansion)return -1;
            long best=long.MaxValue;int index=-1;
            for(int i=0;i<s.HP.Length;i++)
            {
                if(s.HP[i]==0||(site>=0&&!s.MemberOf(i,site)))continue;
                long dx=Xmm-s.X[i],dz=Zmm-s.Z[i],d=dx*dx+dz*dz;
                if(d<best){best=d;index=i+EncounterSlots;}
            }
            return index;
        }
        private void BindPilotPacks()
        {
            if(_pilotPackEnabled&&_village.Progression.PilotPacks==null)_village.Progression.PilotPacks=new PilotPackState();
        }
        private bool TryPackMove(PilotPackState s,int i,long toX,long toZ,int speed)
        {
            long dx=toX-s.X[i],dz=toZ-s.Z[i],distance=FixedMath.IntegerSqrt(dx*dx+dz*dz);
            if(distance==0)return false;
            long x=s.X[i]+dx*Math.Min(speed,distance)/distance,z=s.Z[i]+dz*Math.Min(speed,distance)/distance;
            var c=OpenWorldPilotPatrols.Centre(PilotPackState.Roster[i].Site);
            if(Math.Abs(x-c.X)>18000||Math.Abs(z-c.Z)>18000||!CanStand(x,z)||Sheltered(x,z)||!GuardSight(s.X[i],s.Z[i],x,z))return false;
            // Do not collapse the formation into the hero or another pack member.
            if(Within(x,z,Xmm,Zmm,1100))return false;
            for(int j=0;j<s.HP.Length;j++)if(i!=j&&s.HP[j]>0&&s.MemberOf(j,PilotPackState.Roster[i].Site)&&Within(x,z,s.X[j],s.Z[j],850))return false;
            long run=FixedMath.IntegerSqrt((x-s.X[i])*(x-s.X[i])+(z-s.Z[i])*(z-s.Z[i]));
            if(run==0||Math.Abs(GroundAt(x,z)-GroundAt(s.X[i],s.Z[i]))*100>run*40+200)return false;
            s.X[i]=(int)x;s.Z[i]=(int)z;return true;
        }
        private void AdvancePackPatrols(PilotPackState s)
        {
            s.Tick=unchecked(s.Tick+1);
            for(int i=0;i<s.HP.Length;i++)
            {
                if(s.Stun[i]>0)s.Stun[i]--;
                if(s.HP[i]==0||s.MemberOf(i,s.ActiveSite)||InMansion)continue;
                var q=OpenWorldPilotPatrols.Position(PilotPackState.Roster[i].Site,PilotPackState.Roster[i].Member,s.Tick);
                TryPackMove(s,i,q.X,q.Z,280);
            }
        }
        private bool MovePilotPackHero(long x,long z,ref long speed,bool dodge)
        {
            var s=Packs;if(s==null||s.ActiveSite<0)return true;
            if(s.HeroStagger>0)return false;
            if(s.Action==2||(dodge&&s.Action==0&&s.Stamina>=CombatV2Rules.Dodge.Stamina))
            {
                if(s.Age<CombatV2Rules.Dodge.Startup+CombatV2Rules.Dodge.Active)return false;
                speed=speed*CombatV2Rules.SlowSteeringBp/10000;
            }
            else if(s.Action==1)speed=speed*CombatV2Rules.SlowSteeringBp/10000;
            return true;
        }
        private void AimPackRoll(PilotPackState s,long x,long z)
        {
            x=FixedMath.Clamp(x,-10000,10000);z=FixedMath.Clamp(z,-10000,10000);
            if(x*x+z*z<40000){int i=PackIndex(NearestPack(s.ActiveSite));x=Xmm-s.X[i];z=Zmm-s.Z[i];}
            if(x==0&&z==0)z=10000;
            x*=1000;z*=1000;long length=FixedMath.IntegerSqrt(x*x+z*z);s.RollX=(int)(x*10000/length);s.RollZ=(int)(z*10000/length);
        }
        private WildwoodCombatEvent HitPack(PilotPackState s,int i)
        {
            if(i<0||s.HP[i]==0||!Within(Xmm,Zmm,s.X[i],s.Z[i],_village.AttackRange(0))||!GuardSight(Xmm,Zmm,s.X[i],s.Z[i]))return WildwoodCombatEvent.None;
            var p=_village.Progression;var w=PilotPackState.Roster[i].Definition;var rng=Fight.Rng;
            if(p.WeaponAccuracyBp<10000&&rng.NextBasisPoints()>=p.WeaponAccuracyBp)return WildwoodCombatEvent.None;
            long damage=CombatRules.Damage(new CombatStats(p,0),SkillCatalog.Get(0).PowerBp,w.Kind,rng,out bool critical,w.MaxHealth);
            EncounterCritical=critical;
            int effective=(int)Math.Min(s.HP[i],damage);s.HP[i]-=effective;_pilotLastHit=i+EncounterSlots;
            Fight.HeroHealth=Math.Min(_village.MaxPlayerHealth,Fight.HeroHealth+(int)((long)effective*p.GearBonus(WeaponAffix.Siphon)/10000));
            p.RecordPractice(0,PracticeRules.ExperienceFromEffectiveAmount(effective));p.RecordWeaponPractice(effective);
            s.Stun[i]=w.Kind==2?1:2;
            if(s.HP[i]>0&&(s.Attacker!=i||w.Kind<2||effective*8>=w.MaxHealth))
            {
                // A light creature gives more ground than a heavy one; the same terrain/collision
                // owner bounds this displacement and the existing hit animation renders the reaction.
                long dx=s.X[i]-Xmm,dz=s.Z[i]-Zmm;
                if(dx!=0||dz!=0)TryPackMove(s,i,s.X[i]+dx,s.Z[i]+dz,w.Kind==0?180:w.Kind==1?120:60);
            }
            // Heavy members retain a telegraph through small blows, rather than being
            // permanently interrupted by a fast primary chain. Death always cancels it.
            if(s.Attacker==i&&(s.HP[i]==0||w.Kind<2||effective*8>=w.MaxHealth))
            {s.Attacker=-1;s.Windup=s.AimX=s.AimZ=0;s.Cooldown=Math.Max(s.Cooldown,5);}
            if(s.HP[i]>0)return WildwoodCombatEvent.HurtGuard;
            p.RecordKill();p.AwardJewelry(_village.ResourceLandWorldSeed);p.EarnExperience(w.Experience);p.Social.TakeSupplies(w.Coins,w.Rations);
            return WildwoodCombatEvent.HurtGuard|WildwoodCombatEvent.Reward;
        }
        private void PackRecoil(PilotPackState s,int i)
        {
            var w=PilotPackState.Roster[i].Definition;
            long dx=Xmm-s.X[i],dz=Zmm-s.Z[i];long len=FixedMath.IntegerSqrt(dx*dx+dz*dz);
            int strength=w.Kind==0?180:w.Kind==1?280:380;
            if(len>0)
            {
                long sx=dx*strength/len,sz=dz*strength/len;
                // The exact player terrain rule owns each recoil half-step, never Unity physics.
                for(int n=0;n<2;n++)if(!TryStep(sx/2,sz/2))break;
            }
            s.HeroStagger=w.Kind==0?2:w.Kind==1?3:4;s.EndAction();
        }
        private bool StepPilotPacks(bool strike,bool dodge,long steerX,long steerZ,out WildwoodCombatEvent events)
        {
            EncounterCritical=false;
            events=WildwoodCombatEvent.None;_pilotLastHit=_pilotLastAttacker=-1;
            var s=Packs;if(s==null||InMansion)return false;
            AdvancePackPatrols(s);
            if(Fight?.Active>=0)return false;
            if(s.ActiveSite<0)
            {
                int near=NearestPack();if(near<0||Sheltered(Xmm,Zmm))return false;
                int i=PackIndex(near);if(!Within(Xmm,Zmm,s.X[i],s.Z[i],6500)||!GuardSight(s.X[i],s.Z[i],Xmm,Zmm))return false;
                if(Fight==null)_village.Progression.WildwoodFight=new WildwoodFightState(_village.PlayerHealth,_village.ResourceLandWorldSeed^_village.CurrentTick^0x57494C44574F4F44UL);
                s.ActiveSite=PilotPackState.Roster[i].Site;events|=WildwoodCombatEvent.Spotted;
            }
            var centre=OpenWorldPilotPatrols.Centre(s.ActiveSite);
            if(Sheltered(Xmm,Zmm)||!Within(Xmm,Zmm,centre.X,centre.Z,24000))
            {s.Release();events|=WildwoodCombatEvent.Retreated;return true;}
            if(s.HeroStagger>0)s.HeroStagger--;
            if(s.HeroStagger==0&&s.Action==0)
            {
                if(dodge&&s.Stamina>=CombatV2Rules.Dodge.Stamina){s.Begin(2,CombatV2Rules.Dodge,-1);AimPackRoll(s,steerX,steerZ);events|=WildwoodCombatEvent.Dodge;}
                else {var timing=HeroStrike(_village.Progression);if(strike&&s.Stamina>=timing.Stamina){s.Begin(1,timing,PackIndex(NearestPack(s.ActiveSite)));events|=WildwoodCombatEvent.Swing;}}
            }
            if(s.Regen>0)s.Regen--;else if(s.Action!=1)s.Stamina=Math.Min(100,s.Stamina+CombatV2Rules.StaminaRegenPerTick);
            bool evading=false;
            if(s.Action!=0)
            {
                s.Age++;
                if(s.Action==1&&s.Age==s.Startup+1)events|=HitPack(s,s.Target);
                if(!s.AliveAt(s.ActiveSite)){s.Release();return true;}
                evading=s.Action==2&&s.Age>s.Startup&&s.Age<=s.Startup+CombatV2Rules.Dodge.Active;
                if(evading){long dx=s.RollX*WildwoodRollSpeedMmPerTick/10000,dz=s.RollZ*WildwoodRollSpeedMmPerTick/10000;if(!TryStep(dx,dz)&&dz!=0&&!TryStep(dx,0)&&dx!=0)TryStep(0,dz);}
                if(s.Age>=s.Total)s.EndAction();
            }
            // One committed token per group, stable ID ties. All living members approach; only one may damage on a tick.
            if(s.Windup>0&&--s.Windup==0)
            {
                int i=s.Attacker;var w=PilotPackState.Roster[i].Definition;_pilotLastAttacker=i+EncounterSlots;
                s.Cooldown=CombatV2Rules.EnemyRecoveryTicks(MonsterRole.None,w.Kind);
                if(!evading&&Within(Xmm,Zmm,s.X[i],s.Z[i],CombatV2Rules.EnemyImpactReachMm)&&Within(Xmm,Zmm,s.AimX,s.AimZ,1400)&&GuardSight(s.X[i],s.Z[i],Xmm,Zmm))
                {
                    Fight.HeroHealth=Math.Max(0,Fight.HeroHealth-_village.DamageAfterProtection(w.Damage));events|=WildwoodCombatEvent.HurtHero;
                    if(Fight.HeroHealth==0)
                    {
                        s.Release();Fight.HeroHealth=Math.Max(1,_village.MaxPlayerHealth/2);Xmm=_spawnX;Zmm=_spawnZ;InMansion=false;Remember();
                        events|=WildwoodCombatEvent.Routed;return true;
                    }
                    PackRecoil(s,i);
                }
                s.Attacker=-1;s.AimX=s.AimZ=0;
            }
            else if(s.Windup==0&&s.Cooldown>0)s.Cooldown--;
            int candidate=-1;int rotating=(int)(s.Tick%(ulong)s.HP.Length);
            for(int order=0;order<s.HP.Length;order++)
            {
                int i=(rotating+order)%s.HP.Length;
                if(s.HP[i]==0||!s.MemberOf(i,s.ActiveSite)||s.Stun[i]>0||s.Attacker==i)continue;
                if(!Within(Xmm,Zmm,s.X[i],s.Z[i],1350))TryPackMove(s,i,Xmm,Zmm,320);
                if(candidate<0&&Within(Xmm,Zmm,s.X[i],s.Z[i],CombatV2Rules.EnemyImpactReachMm)&&GuardSight(s.X[i],s.Z[i],Xmm,Zmm))candidate=i;
            }
            if(s.Windup==0&&s.Cooldown==0&&candidate>=0)
            {
                s.Attacker=candidate;s.Windup=CombatV2Rules.EnemyWindupTicks(MonsterRole.None,PilotPackState.Roster[candidate].Definition.Kind);s.AimX=(int)Xmm;s.AimZ=(int)Zmm;
            }
            return true;
        }
    }
}
