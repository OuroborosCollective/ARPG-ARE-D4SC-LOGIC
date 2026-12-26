using System;
using System.Globalization;
using System.Linq;
using System.Numerics;
using System.Text;
using AshenCrypt.MemoryForge;

namespace AreArpg.Core
{
    public enum CompanionStatus { Unavailable, Following, Waiting, Dead }
    /// <summary>After recruitment, owns the hunter's live state. Road retains the historical encounter outcome.</summary>
    public sealed class CompanionState
    {
        public CompanionStatus Status { get; internal set; }
        public bool HasJoined => Status!=CompanionStatus.Unavailable;
        public int Health { get; internal set; }
        public const int MaximumHealth=700;
        public int Hunger { get; internal set; }
        public int Fatigue { get; internal set; }
        public int Area { get; internal set; }
        public ulong AreaSeed { get; internal set; }
        public int AreaDepth { get; internal set; }
        public long Xmm { get; internal set; }
        public long Zmm { get; internal set; }
        public long PreviousXmm { get; internal set; }
        public long PreviousZmm { get; internal set; }
        public int AttackCooldown { get; internal set; }
        public int AttackFlash { get; internal set; }
        public int TargetId { get; internal set; }=-1;
        public BigInteger TotalExperience { get; private set; }
        public BigInteger LifetimeKills { get; internal set; }
        private readonly BigInteger[] _practice=new BigInteger[4];
        public BigInteger Level => CharacterProgression.LevelForExperience(TotalExperience);
        public BigInteger PracticeExperience(int slot) => _practice[slot];
        public BigInteger PracticeLevel(int slot) => CharacterProgression.LevelForExperience(_practice[slot]);
        public BigInteger WeaponOrdinal { get; internal set; }
        public BigInteger ShieldOrdinal { get; internal set; }
        public ulong LastPracticeTick { get; private set; }
        internal bool Practice(ulong tick,int slot,int effectiveAmount)
        {
            if(Status!=CompanionStatus.Following||Health<=0||effectiveAmount<=0||tick<=LastPracticeTick)return false;
            var gain=PracticeRules.ExperienceFromEffectiveAmount(effectiveAmount);_practice[slot]+=gain;TotalExperience+=gain;LastPracticeTick=tick;return true;
        }
        internal string Token()
        {
            object[] values={2,(int)Status,Health,Hunger,Fatigue,Area,AreaSeed,Xmm,Zmm,PreviousXmm,PreviousZmm,AttackCooldown,AttackFlash,TargetId,TotalExperience,_practice[0],_practice[1],_practice[2],_practice[3],WeaponOrdinal,ShieldOrdinal,LastPracticeTick,AreaDepth};
            // Version 6 names the two authored Aschenwacht places: Area 1, seed 0 for the court, 1 for the kiln yard.
            // It also applies to a waiting hunter while the player is elsewhere; older area contracts stay unchanged.
            if(Area==1||LifetimeKills>0||Area>10){values[0]=Area==1?6:Area==CharacterProgression.NordwechselAct?5:Area>10?4:3;values=values.Concat(new object[]{LifetimeKills}).ToArray();}
            return string.Join(",",values.Select(x=>Convert.ToString(x,CultureInfo.InvariantCulture)));
        }
        internal static bool TryRead(string token,CharacterProgression p,out CompanionState state, BorderlandMaps borderland = null)
        {
            state=null;var f=token.Split(',');bool legacy=f.Length==22&&f[0]=="1";
            bool journey=f.Length==24&&f[0]=="4"&&p.Journey.Active;
            bool rift=f.Length==24 && f[0]=="5" && p.EntryAct==CharacterProgression.NordwechselAct;
            bool court=f.Length==24 && f[0]=="6" && p.EntryAct>=2;
            bool attributed=f.Length==24&&(f[0]=="3"||journey||rift||court);
            if(!legacy&&!attributed&&(f.Length!=23||f[0]!="2")||p.Social.Forge==null||!p.Road.Rescued)return false;
            var n=new BigInteger[f.Length];for(int i=0;i<n.Length;i++)if(!BigInteger.TryParse(f[i],NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out n[i])||n[i].ToString(CultureInfo.InvariantCulture)!=f[i])return false;
            if(n[1]<1||n[1]>3||n[2]<0||n[2]>MaximumHealth||(n[1]==3)!=(n[2]==0)||n[3]<0||n[3]>1000||n[4]<0||n[4]>1000||
                (court?n[5]!=1:n[5]<2||n[5]>(rift?CharacterProgression.NordwechselAct:journey?12:10))||n[6]<0||n[6]>ulong.MaxValue)return false;
            if(court && (n[6]>2 || n[22]!=0 || n[6]==2 && !p.RavenRefugeVisited))return false;
            if(rift && (n[5]!=CharacterProgression.NordwechselAct || n[6]!=0)) return false;
            long positionLimit = journey && n[5] == 11 ? p.Journey.Route.Geometry.PositionLimitMm : journey ? 70000L : 60000L;
            bool regional = borderland != null && (n[5] == 3 || n[5] == 4);
            if (regional) positionLimit = 128000;
            bool fjord = borderland != null && borderland.FjordSaveScope && n[5] == 10 && !journey && !court && !rift;
            if (fjord) positionLimit = BorderlandMaps.FjordSaveBoundMm;
            bool outerRoute = false;
            for (int i = 7; i <= 10; i++)
            {
                if (!court && (n[i] < -positionLimit || n[i] > positionLimit)) return false;
                if (n[i] < -70000 || n[i] > 70000) outerRoute = true;
            }
            if (court)
            {
                // This token is inside the legacy base, before the outer court.visit section is restored.
                // Validate its own explicit place against that place's baked geometry, including the Totenhain.
                for (int i = 7; i <= 9; i += 2)
                    if (n[6]==2 ? n[i]<long.MinValue || n[i]>long.MaxValue || n[i+1]<long.MinValue || n[i+1]>long.MaxValue || !RavenRefuge.CanStand((long)n[i],(long)n[i+1]) : !CourtPosition(n[i], n[i+1], n[6] == 1)) return false;
            }
            else if (regional)
            {
                for (int i = 7; i <= 9; i += 2)
                    if (!BorderlandMaps.InCore((long)n[i], (long)n[i + 1]) &&
                        !borderland.CanStand((int)n[5], (long)n[i], (long)n[i + 1])) return false;
            }
            else if (fjord)
            {
                for (int i = 7; i <= 9; i += 2)
                    // Beyond the old ±60 m bound or west of the station only the bake decides.
                    if ((n[i] < BorderlandMaps.FjordEdgeXmm || n[i] > 60000 || BigInteger.Abs(n[i + 1]) > 60000) &&
                        !borderland.CanStandAct10((long)n[i], (long)n[i + 1])) return false;
            }
            else if (outerRoute)
            {
                // A waiting hunter can remain on a previous route run. Check that run against the retained map. Route
                // revisions only grow and a later one only adds floor, so the current revision covers every earlier run.
                var layout = (ulong)n[6] == p.Journey.RouteSeed ? p.Journey.Route.Geometry :
                    new JourneyRouteLayout(p.Journey.Maps.Resolve(p.Journey.MapHash), (ulong)n[6], p.Journey.RouteRevision, p.Journey.RouteEncounterTier);
                if (!layout.CanStand((long)n[7], (long)n[8]) || !layout.CanStand((long)n[9], (long)n[10])) return false;
            }
            if(n[11]<0||n[11]>100||n[12]<0||n[12]>3||n[13]<-1||n[13]>int.MaxValue)return false;
            for(int i=14;i<=21;i++)if(n[i]<0)return false;
            if(n[14]!=n[15]+n[16]+n[17]+n[18]||n[21]>p.Social.Forge.ProcessedTicks)return false;
            var c=new CompanionState{Status=(CompanionStatus)(int)n[1],Health=(int)n[2],Hunger=(int)n[3],Fatigue=(int)n[4],Area=(int)n[5],AreaSeed=(ulong)n[6],Xmm=(long)n[7],Zmm=(long)n[8],PreviousXmm=(long)n[9],PreviousZmm=(long)n[10],AttackCooldown=(int)n[11],AttackFlash=(int)n[12],TargetId=(int)n[13],TotalExperience=n[14],WeaponOrdinal=n[19],ShieldOrdinal=n[20],LastPracticeTick=(ulong)n[21]};
            for(int i=0;i<4;i++)c._practice[i]=n[15+i];
            if(legacy&&c.AreaSeed!=0&&(c.Area==6||c.Area==7))
            {
                if(!p.Dungeon.Active||c.AreaSeed!=unchecked(p.Dungeon.Seed+(ulong)p.Dungeon.Depth))return false;
                c.AreaSeed=p.Dungeon.Seed;c.AreaDepth=p.Dungeon.Depth;
            }
            // Crypt bonus floor (#188): depth 4. The place may belong to an earlier run (a fallen or waiting hunter stays
            // where he was), so the limit does not follow the floors of the current run.
            else if(!legacy){if(n[22]<0||n[22]>(journey?6:4))return false;c.AreaDepth=(int)n[22];}
            if(attributed){if(n[23]<(journey||rift||court?0:1)||n[23]>p.LootOrdinal)return false;c.LifetimeKills=n[23];}
            if(c.AreaDepth>0&&c.Area!=6&&c.Area!=7&&!(journey&&c.Area==12))return false;
            if(journey&&(c.Area<11||c.Area==11&&c.AreaDepth!=0||c.Area==12&&(c.AreaDepth<1||c.AreaDepth>p.Journey.FloorCount)))return false;
            foreach(var ordinal in new[]{c.WeaponOrdinal,c.ShieldOrdinal})if(ordinal>0&&(!p.Items.Any(x=>x.KillOrdinal==ordinal)||ordinal==p.Equipment.Weapon?.Ordinal||ordinal==p.Equipment.Shield?.Ordinal))return false;
            var weapon=c.WeaponOrdinal>0?p.Equipment.ForItem(p.Items.FirstOrDefault(x=>x.KillOrdinal==c.WeaponOrdinal)):null;
            var shield=c.ShieldOrdinal>0?p.Equipment.ForItem(p.Items.FirstOrDefault(x=>x.KillOrdinal==c.ShieldOrdinal)):null;
            if(c.WeaponOrdinal>0&&(weapon==null||weapon.Definition.Family==WeaponFamily.Shield)||c.ShieldOrdinal>0&&(shield==null||shield.Definition.Family!=WeaponFamily.Shield||weapon==null||weapon.Definition.TwoHanded))return false;
            // A dead companion must have a recorded death. A non-dead one may still carry it: the companion was
            // revived by Orsel at the mill (up to three times) and the death stays a MemoryForge fact.
            if (c.Status == CompanionStatus.Dead &&
                !p.Social.Forge.Archive.Events.Any(e => e.Kind == MemoryKind.Death && e.Target == "hunter" && e.Context == "companion.death" && e.Essential)) return false;
            if(p.Social.Forge.Archive.Get("hunter")?.Controller.ArchetypeId!="companion")return false;
            state=c;return true;
        }

        private static bool CourtPosition(BigInteger x, BigInteger z, bool kiln)
        {
            long minX = kiln ? KilnLayout.MinXmm : CourtLayout.MinXmm;
            long minZ = kiln ? KilnLayout.MinZmm : CourtLayout.MinZmm;
            long width = kiln ? KilnLayout.Columns * KilnLayout.CellMm : CourtLayout.Columns * CourtLayout.CellMm;
            long depth = kiln ? KilnLayout.RowCount * KilnLayout.CellMm : CourtLayout.RowCount * CourtLayout.CellMm;
            return x >= minX && x < minX + width && z >= minZ && z < minZ + depth &&
                (kiln ? KilnLayout.CanStand((long)x, (long)z) : CourtLayout.CanStand((long)x, (long)z));
        }
    }
    public sealed partial class CharacterProgression
    {
        public CompanionState Companion { get; private set; }=new CompanionState();
        private string CompanionPayload()
        {
            string body=ForgePayload();if(!Companion.HasJoined||Journey.Active)return body;
            string prior=body+"|"+HashText(body).ToString("X16",CultureInfo.InvariantCulture);
            return "AC18|"+Convert.ToBase64String(Encoding.UTF8.GetBytes(prior))+"|"+Companion.Token();
        }
        private static bool TryLoadCompanion(string saved,WeaponMasteryState restoring,out CharacterProgression progress, BorderlandMaps borderland = null)
        {
            progress=null;var f=saved.Split('|');if(f.Length!=4||f[3]!=HashText(string.Join("|",f,0,3)).ToString("X16",CultureInfo.InvariantCulture))return false;
            try
            {
                byte[] bytes=Convert.FromBase64String(f[1]);if(Convert.ToBase64String(bytes)!=f[1])return false;
                string inner=new UTF8Encoding(false,true).GetString(bytes);
                if(!inner.StartsWith("AC17|",StringComparison.Ordinal)||!TryLoadRestoring(inner,restoring,out var p,borderland: borderland)||!CompanionState.TryRead(f[2],p,out var c,borderland))return false;
                p.Companion=c;progress=p;return true;
            }
            catch(Exception e) when(e is FormatException||e is ArgumentException||e is OverflowException){return false;}
        }
    }
    public sealed partial class ArenaSimulation
    {
        public SocialResult FeedCompanion()
        {
            var c=Progression.Companion;var r=new SocialResult{SpeakerId=3};
            if(!CanManageCompanionEquipment||c.Health<=0||!Progression.Social.CareForCompanion(c))
            {r.Text="Der Jäger muss in deiner Nähe sein, Hilfe benötigen und du musst Proviant besitzen.";return r;}
            var forge=Progression.Social.Forge;
            var e=forge.Archive.Append(MemoryKind.Help,"player","hunter",forge.ProcessedTicks,5000,false,"companion.provision",new RelationshipChange(trust:1200,gratitude:2000,familiarity:500));
            forge.Archive.Perceive("hunter",e.Id,KnowledgeOrigin.Self,forge.ProcessedTicks,new EpisodeDetails("food","","provision"));
            r.Accepted=true;r.Text="Jäger: Danke für den Proviant. Ich erinnere mich an deine Hilfe.";return r;
        }
        private ulong CompanionAreaSeed => InRavenRefuge?2UL:InKilnYard?1UL:InJourney?JourneySeed:InForest?Progression.Woodland.Seed:InDungeon?Progression.Dungeon.Seed:0;
        private int CompanionAreaDepth => InJourneyCave?Progression.Journey.Depth:InDungeon?Progression.Dungeon.Depth:0;
        public bool CompanionPresent => !InPilotRedCryptTechnical&&Progression.Companion.HasJoined&&Progression.Companion.Area==CurrentAreaId&&Progression.Companion.AreaSeed==CompanionAreaSeed&&Progression.Companion.AreaDepth==CompanionAreaDepth;
        private void BindCompanion(bool passageArrival=false)
        {
            var forge=Progression.Social.Forge;if(forge==null)return;
            if(Progression.EntryAct==3||Progression.Companion.HasJoined)forge.Ensure("hunter","companion");
            var c=Progression.Companion;
            // Immergrün: the hunter does not enter the city yet. He keeps his place on the road and is bound again there.
            if(InImmergruen)return;
            if(c.Status==CompanionStatus.Following&&(passageArrival||!CompanionPresent))
            {
                c.Area=CurrentAreaId;c.AreaSeed=CompanionAreaSeed;c.AreaDepth=CompanionAreaDepth;c.Xmm=c.PreviousXmm=PlayerXmm;c.Zmm=c.PreviousZmm=PlayerZmm;
                foreach(var offset in new[]{(-1200L,0L),(1200L,0L),(0L,-1200L),(0L,1200L)})
                    if(CanStand(PlayerXmm+offset.Item1,PlayerZmm+offset.Item2)){c.Xmm=c.PreviousXmm=PlayerXmm+offset.Item1;c.Zmm=c.PreviousZmm=PlayerZmm+offset.Item2;break;}
            }
        }
        /// <summary>Owner 7.12. (Option A): after a restart (death, then re-entry) a following, living companion appears
        /// beside the player as on an area change. Waiting, dismissed and dead companions keep their place.
        /// Call on the new simulation; true when the companion was moved.</summary>
        public bool RejoinCompanionAfterRestart()
        {
            var c=Progression.Companion;
            if(GameOver||c.Status!=CompanionStatus.Following||c.Health<=0||!CompanionPresent)return false;
            long x=c.Xmm,z=c.Zmm,px=c.PreviousXmm,pz=c.PreviousZmm;
            BindCompanion(true);
            return c.Xmm!=x||c.Zmm!=z||c.PreviousXmm!=px||c.PreviousZmm!=pz;
        }
        public SocialResult RecruitHunter()
        {
            var c=Progression.Companion;var r=new SocialResult();
            if(GameOver||Progression.Social.Forge==null||c.Status==CompanionStatus.Dead||c.Status==CompanionStatus.Following)return r;
            long x=c.HasJoined?c.Xmm:HunterEncounter.HunterX,z=c.HasJoined?c.Zmm:HunterEncounter.HunterZ;
            if(c.HasJoined?!CompanionPresent:Progression.EntryAct!=3||!Progression.Road.Rescued)return r;
            if(DistanceSquared(PlayerXmm,PlayerZmm,x,z)>FixedMath.Square(2400)||!CombatSight(PlayerXmm,PlayerZmm,x,z))return r;
            if(!c.HasJoined&&!Progression.Road.FavorClaimed&&!InteractHunter(false).Accepted)return r;
            Progression.Social.Forge.Ensure("hunter","companion");
            if(!c.HasJoined){c.Health=Progression.Road.HunterHealth;c.Xmm=c.PreviousXmm=x;c.Zmm=c.PreviousZmm=z;c.Area=CurrentAreaId;c.AreaSeed=CompanionAreaSeed;}
            c.Status=CompanionStatus.Following;r.Accepted=true;r.SpeakerId=3;r.Text="Jäger: Du hast mich gerettet. Ich komme mit dir. Meine Erfahrung werde ich mir selbst verdienen.";return r;
        }
        public SocialResult DismissCompanion()
        {
            var c=Progression.Companion;var r=new SocialResult();
            if(GameOver||!CompanionPresent||c.Status!=CompanionStatus.Following||DistanceSquared(PlayerXmm,PlayerZmm,c.Xmm,c.Zmm)>FixedMath.Square(3500))return r;
            if(InJourney||!(Progression.EntryAct==2||Progression.EntryAct==3||Progression.EntryAct==4||Progression.EntryAct==10)||Monsters.Any(e=>!e.IsDead&&DistanceSquared(c.Xmm,c.Zmm,e.Xmm,e.Zmm)<FixedMath.Square(14000)))
            {r.Text="Bringe den Jäger zuerst an einen sicheren Ort im Dorf, an der Straße, der Mühle oder der Handelsstation.";return r;}
            c.Status=CompanionStatus.Waiting;c.TargetId=-1;r.Accepted=true;r.SpeakerId=3;r.Text="Jäger: Ich warte hier auf dich.";return r;
        }
        private void MoveCompanion(long x,long z,long speed)
        {
            var c=Progression.Companion;long dx=x-c.Xmm,dz=z-c.Zmm,d=FixedMath.IntegerSqrt(dx*dx+dz*dz);if(d==0)return;
            long step=Math.Min(d,speed),nx=c.Xmm+dx*step/d,nz=c.Zmm+dz*step/d;
            if(CanStand(nx,nz)){c.Xmm=nx;c.Zmm=nz;}else if(CanStand(nx,c.Zmm))c.Xmm=nx;else if(CanStand(c.Xmm,nz))c.Zmm=nz;
        }
        private void StepCompanion()
        {
            var c=Progression.Companion;if(!CompanionPresent)return;
            c.PreviousXmm=c.Xmm;c.PreviousZmm=c.Zmm;
            if(c.Status!=CompanionStatus.Following||c.Health<=0||GameOver)return;
            // While the player is inside a village house the companion waits where it stands, in front of the door.
            if(InsidePlace!=VillagePlace.None)return;
            // A withdrawn companion stays off the field and does not fight until recovered.
            if(Progression.CompanionRecovery.Wounded)return;
            if(c.AttackCooldown>0)c.AttackCooldown--;if(c.AttackFlash>0)c.AttackFlash--;
            var forge=Progression.Social.Forge;var mind=forge.Archive.Get("hunter");
            if(forge.ProcessedTicks%20==0)c.Hunger=Math.Min(1000,c.Hunger+1);
            MonsterState target=null;long best=FixedMath.Square(14000);
            foreach(var enemy in Monsters.OrderBy(e=>e.Id))
            {
                if(enemy.IsDead||enemy.Kind==4||SleepingWarlord(enemy))continue;
                long d=DistanceSquared(c.Xmm,c.Zmm,enemy.Xmm,enemy.Zmm);
                if(d<best&&CombatSight(c.Xmm,c.Zmm,enemy.Xmm,enemy.Zmm)){target=enemy;best=d;}
            }
            c.TargetId=target?.Id??-1;
            long ally=DistanceSquared(c.Xmm,c.Zmm,PlayerXmm,PlayerZmm);
            var actions=target==null?(ally<FixedMath.Square(800)?ActionSet.Of(ForgeAction.Follow):ActionSet.Of(ForgeAction.Wait,ForgeAction.Follow,ForgeAction.Rest)):ActionSet.Of(ForgeAction.Follow,ForgeAction.Attack,ForgeAction.Flee);
            var frame=new ObservationFrame(actions,new[]{new Observation(Feature.Danger,target!=null?10000:0),new Observation(Feature.Hostility,target!=null?10000:0),new Observation(Feature.Injury,(CompanionState.MaximumHealth-c.Health)*10000/CompanionState.MaximumHealth),new Observation(Feature.AllyDistance,(int)Math.Min(10000,FixedMath.IntegerSqrt(ally))),new Observation(Feature.Fatigue,c.Fatigue*10),new Observation(Feature.Trust,FixedPoint.Clamp(mind.RelationshipTo("player").Trust))});
            bool changed=mind.DecisionState.LastObservations==null||mind.DecisionState.LastObservations[Feature.Danger]!=frame[Feature.Danger];
            var decision=UtilityEvaluator.Decide(mind.Controller,frame,mind.DecisionState,forge.ProcessedTicks,changed,mind.Cognition);
            LearningEvidence?.CaptureDecision(mind,frame,forge.ProcessedTicks,decision,"ArenaSimulation.StepCompanion");
            if(ShadowEvaluation!=null&&ShadowRotation.ShouldCapture(mind,forge.ProcessedTicks))
                ShadowEvaluation.Capture(mind,frame,forge.ProcessedTicks,decision,"ArenaSimulation.StepCompanion");
            int oldFatigue=c.Fatigue, oldHealth=c.Health, targetHealth=target?.Health??0;
            if(decision.Action==ForgeAction.Attack&&target!=null)
            {
                if(best>FixedMath.Square(CompanionWeaponDefinition.RangeMm))MoveCompanion(target.Xmm,target.Zmm,260);
                else if(c.AttackCooldown==0)
                {
                    var weapon = CompanionWeaponDefinition;
                    int factor = 10000 + PracticeRules.DamageBonusBp(c.PracticeLevel(0)) + CompanionBonus(WeaponAffix.Power);
                    long power = 65 + weapon.BasePower;
                    if (CombatV2)
                    {
                        // The recruited hunter supports the hero. Use his own item, skill and the target's armour.
                        int basis = CompanionWeapon?.Power ?? WeaponItem.RegionalPower(weapon);
                        int armor = target.Role == MonsterRole.None ? CombatRules.ArmorBp(target.Kind) : RiftArmorBp(target, true);
                        power = basis * (long)WeaponProfiles.For(weapon).DamageBp / 10000 * 45 / 100;
                        power = Math.Max(1, power * factor / (10000 + armor));
                        power = CombatRules.Taper(power, target.MaxHealth / 12);
                    }
                    else power = power * factor / 10000;
                    int damage = (int)Math.Min(target.Health, power);
                    target.Health -= damage;
                    InterruptRiftCast(target);
                    c.AttackCooldown=Math.Max(1,(CompanionWeaponDefinition.StrikeCooldown*(10000-CompanionBonus(WeaponAffix.Haste))+9999)/10000);c.AttackFlash=3;
                    c.Health=Math.Min(CompanionState.MaximumHealth,c.Health+(int)((long)damage*CompanionBonus(WeaponAffix.Siphon)/10000));
                    c.Practice(forge.ProcessedTicks,0,damage);RememberCreatureAssault(target,"hunter");
                    if(target.Kind==5)FinishRattler(new SkillResult(),false);else ResolveMonsterDefeat(target,new SkillResult(),false);
                }
            }
            else if(decision.Action==ForgeAction.Flee&&target!=null)MoveCompanion(c.Xmm+(c.Xmm==target.Xmm?1000:c.Xmm-target.Xmm),c.Zmm+c.Zmm-target.Zmm,300);
            else if(decision.Action==ForgeAction.Rest){c.Fatigue=Math.Max(0,c.Fatigue-3);c.Health=Math.Min(CompanionState.MaximumHealth,c.Health+1);}
            else if(ally<FixedMath.Square(800))MoveCompanion(c.Xmm+(c.Xmm==PlayerXmm?1000:c.Xmm-PlayerXmm),c.Zmm+c.Zmm-PlayerZmm,450);
            else if(ally>FixedMath.Square(1800)){MoveCompanion(PlayerXmm,PlayerZmm,target==null?PlayerSpeedMmPerTick:450);if(forge.ProcessedTicks%10==0)c.Fatigue=Math.Min(1000,c.Fatigue+1);}
            int effect=0;
            if(decision.Action==ForgeAction.Attack&&target!=null)effect=targetHealth-target.Health;
            if(decision.Action==ForgeAction.Rest)effect=oldFatigue-c.Fatigue+c.Health-oldHealth;
            if(decision.Action==ForgeAction.Follow&&ally>FixedMath.Square(1800))
                effect=ally.CompareTo(DistanceSquared(c.Xmm,c.Zmm,PlayerXmm,PlayerZmm));
            if(decision.Action==ForgeAction.Flee&&target!=null)
                effect=DistanceSquared(c.Xmm,c.Zmm,target.Xmm,target.Zmm).CompareTo(best);
            mind.Cognition.RecordOutcome(decision.Action,forge.ProcessedTicks,effect);
            LearningEvidence?.CaptureOutcome(mind,decision.Action,forge.ProcessedTicks,effect,
                decision.Action==ForgeAction.Attack?"damage":decision.Action==ForgeAction.Rest?"recovery":
                decision.Action==ForgeAction.Follow?"follow-approach":"escape",targetId:decision.Action==ForgeAction.Attack?target?.Mind?.Id:mind.Id);
        }
    }
    public sealed partial class SocialLedger
    {
        internal bool CareForCompanion(CompanionState c)
        {
            if(Provisions.IsZero||c.Health<=0||c.Health==CompanionState.MaximumHealth&&c.Hunger<400&&c.Fatigue<300)return false;
            Provisions--;c.Hunger=Math.Max(0,c.Hunger-400);c.Fatigue=Math.Max(0,c.Fatigue-300);c.Health=Math.Min(CompanionState.MaximumHealth,c.Health+120);return true;
        }
    }
}
