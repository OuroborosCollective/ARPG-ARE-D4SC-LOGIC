using System;

namespace AreArpg.Core
{
    public sealed partial class ArenaSimulation
    {
        public bool InWoodlandRegion => !InJourney && Progression.EntryAct>=8&&Progression.EntryAct<=10;
        public bool InForest => Progression.EntryAct==8;
        public const long MillForestXmm=-20000,MillForestZmm=18000;
        private bool Near(long x,long z,long radius=PassageRadiusMm) => DistanceSquared(PlayerXmm,PlayerZmm,x,z)<=FixedMath.Square(radius);
        public int WoodlandPassage
        {
            get
            {
                if(InJourney||!Progression.Woodland.Active) return 0;
                int act=Progression.EntryAct;
                if(act==4&&Near(MillForestXmm,MillForestZmm))return 8;
                if(act==8) { if(Near(0,-48000))return 4; if(Near(0,48000))return 10; if(Near(-36000,0))return 9; }
                // Pilot revisits use their actual Wildwood return connector, never the older
                // discrete forest exit. The first original story visit is not a pilot revisit.
                if(act==10&&Progression.PilotNorthVisit.HasValue)return 0;
                if((act==9||act==10)&&Near(0,-18000))return 8;
                return 0;
            }
        }
        public bool AtWoodlandPassage => WoodlandPassage!=0;
        public static bool CanStandInWoodland(int act,WoodlandLayout map,long x,long z)
        {
            if(act==8)return map.CanStand(x,z);
            if(act==9)return Math.Abs(x)<=10000&&z>=-20000&&z<=14000;
            return act==10&&Math.Abs(x)<=14000&&z>=-20000&&z<=20000;
        }
        private bool CombatSight(long ax,long az,long bx,long bz) => InPilotRedCryptTechnical ? RedCryptGeometry.HasSightWithGate(ax,az,bx,bz,PilotRedCryptGateEligible) : FjordActive ? PilotHubSpokeAllows(ax)&&PilotHubSpokeAllows(bx)&&FjordMaps.FjordSight(ax, az, bx, bz) : RegionalMap != null ?
            _journeyMaps.Borderland.HasSight(Progression.EntryAct, ax, az, bx, bz) : InKilnYard ? KilnHasSight(ax, az, bx, bz) : InJourney?JourneyGeometry.HasSight(ax,az,bx,bz):IsVillage&&Progression.EntryAct==2?EntryWorldLayout.HasSight(ax,az,bx,bz):InForest?Progression.Woodland.Layout.HasSight(ax,az,bx,bz):!InDungeon||Progression.Dungeon.Current.Layout.HasSight(ax,az,bx,bz);
        private void InitializeWoodland()
        {
            var w=Progression.Woodland;
            PlayerXmm=PrevPlayerXmm=0;
            PlayerZmm=PrevPlayerZmm=InForest?-45000:-15000;
            if(Progression.EntryAct==10&&Progression.PilotNorthVisit?.Spoke==OpenWorldPilotSpoke.South)
            {
                PlayerXmm=PrevPlayerXmm=OpenWorldPilotSpokeGeometry.LocalArrivalX(OpenWorldPilotSpoke.South);
                PlayerZmm=PrevPlayerZmm=OpenWorldPilotSpokeGeometry.LocalArrivalZ(OpenWorldPilotSpoke.South);
            }
            CurrentTick=w.Tick;
            if(InForest) { GroundLoot.AddRange(w.Loot); Monsters.AddRange(w.Monsters); }
            // A respawn resets the player checkpoint, never the surviving run's random stream.
            if((w.Rng0|w.Rng1)!=0)_rng.Restore(w.Rng0,w.Rng1);
            if(w.SavedAct!=Progression.EntryAct)return;
            PlayerXmm=PrevPlayerXmm=w.SavedX; PlayerZmm=PrevPlayerZmm=w.SavedZ;
            PlayerHealth=Math.Min(MaxPlayerHealth,w.SavedHealth);Resource=w.SavedResource;
            for(int i=0;i<4;i++)Cooldowns[i]=w.SavedCooldowns[i];
        }
        private void SaveWoodlandPlayer()
        {
            if(InPilotRedCryptTechnical){SavePilotRedCryptTechnicalPlayer();return;}
            SaveJourneyPlayer();
            if(!InWoodlandRegion)return;
            var w=Progression.Woodland;w.Tick=CurrentTick;
            w.SavedAct=Progression.EntryAct;w.SavedX=PlayerXmm;w.SavedZ=PlayerZmm;w.SavedHealth=PlayerHealth;w.SavedResource=Resource;
            for(int i=0;i<4;i++)w.SavedCooldowns[i]=Cooldowns[i];w.Rng0=_rng.S0;w.Rng1=_rng.S1;
            if(InForest) { w.Loot.Clear();w.Loot.AddRange(GroundLoot); }
        }
        private ArenaSimulation TraverseWoodland()
        {
            int target=WoodlandPassage,from=Progression.EntryAct;
            if(target==0||GameOver||LootOnGround)return null;
            SaveWoodlandPlayer();
            if(!TryCopyProgressionForTravel(out var p))return null;
            var w=p.Woodland;
            if(from==8&&(target==4||target==10))w.NeedsNewRun=true;
            if(target==10)w.ReachedAschenzoll=true;
            if(target==8&&from!=9)w.Enter();
            p.TravelHunger(target,false);
            var next=new ArenaSimulation(_runSeed,p,CryptDepth,_lootCatalog,_journeyMaps);
            long x=0,z=-15000;
            if(target==8) { x=from==9?-33000:0; z=from==4?-45000:from==10?45000:0; }
            if(target==4) { x=MillForestXmm+3000;z=MillForestZmm; }
            next.PlayerXmm=next.PrevPlayerXmm=x;next.PlayerZmm=next.PrevPlayerZmm=z;
            next.BindCompanion(true);
            if(target==9||from==9) next._rng.Restore(_rng.S0,_rng.S1);
            next.PlayerHealth=Math.Min(PlayerHealth,next.MaxPlayerHealth);next.Resource=Resource;
            for(int i=0;i<4;i++)next.Cooldowns[i]=Cooldowns[i];
            next.SaveWoodlandPlayer();next.SaveRoadPlayer();next.SaveInvestigationPlayer();
            return next;
        }
        /// <summary>An enemy attack: the shield trains on it and may block it completely; armour reduces what gets through.</summary>
        private void ReceiveDamage(int amount) { ReceiveHit(amount, false, 0, 0); }

        /// <summary>A blow on the player. Combat v2 lets a dodge or a raised guard facing the source decide first; the legacy
        /// rules keep the shield's passive block chance.</summary>
        private void ReceiveHit(int amount, bool hasSource, long fromX, long fromZ)
        {
            IncomingAttacks++;
            int afterGuard = GuardOrDodge(amount, hasSource, fromX, fromZ);
            if (afterGuard >= 0) { if (afterGuard > 0) ApplyProtectedDamage(afterGuard); return; }
            if (Progression.Equipment.Shield != null)
            {
                Progression.RecordShieldPractice(amount);
                if (_rng.NextBasisPoints() < Progression.BlockChanceBp) { BlockedAttacks++; return; }
            }
            ApplyProtectedDamage(amount);
        }

        /// <summary>Environmental damage such as the crypt's falling slab: never blocked by a shield, armour still applies.</summary>
        private void ReceiveEnvironmentalDamage(int amount) { ApplyProtectedDamage(amount); }

        /// <summary>Test/event hook for environmental damage that bypasses the shield block.</summary>
        internal void ApplyEnvironmentalDamage(int amount) { ReceiveEnvironmentalDamage(amount); }

        private void ApplyProtectedDamage(int amount)
        {
            PlayerHealth = Math.Max(0, PlayerHealth - DamageAfterProtection(amount));
            // An explicit commitment must not survive defeat or resume after
            // rest. Preserve the historical free-action death presentation.
            if (GameOver && CommittedTargetId.HasValue) EndAction();
        }

        internal int DamageAfterProtection(int amount)
        {
            int protection = Math.Min(6000, Progression.WornProtectionBp + (Progression.Woodland.ArmorCrafted ? 1000 : 0) +
                Progression.Crafting.DefenseBonusBp + Progression.Village.BuffetDefenseBp + Progression.GearBonus(WeaponAffix.Ward) +
                (Progression.Equipment.Shield?.Definition.BasePower ?? 0));
            return Math.Max(1, amount * (10000 - protection) / 10000);
        }

        /// <summary>Drink the highest available potion of a type; a heal potion raises the actual player health.</summary>
        public bool DrinkPotion(PotionType type)
        {
            if (Progression.PilgrimWalk.HasValue || GameOver) return false;
            // Combat v2: lifting the flask takes five ticks; the potion works and is used up only on the effect tick.
            if (CombatV2) return StartDrink(type);
            return DrinkNow(type);
        }

        private bool DrinkNow(PotionType type)
        {
            if (GameOver) return false;
            var crafting = Progression.Crafting;
            if (!crafting.DrinkPotion(type)) return false;
            if (type == PotionType.Heal) PlayerHealth = Math.Min(MaxPlayerHealth, PlayerHealth + crafting.LastHealAmount);
            SaveInvestigationPlayer(); SaveWoodlandPlayer(); SaveDungeonPlayer();
            return true;
        }
        public string BearFamilyContext => !Progression.Road.Started ? "Die Spuren führen zur Bärin an der Aschestraße. Über ihr Schicksal weißt du noch nichts." :
            Progression.Road.Bear.IsDead ? "Es sind die Jungen der Bärin von der Aschestraße. Ihre Mutter ist tot." : "Es sind die Jungen der Bärin von der Aschestraße. Ihre Mutter lebt.";
        private SocialResult ActOnWoodland(HungerAction action)
        {
            var result=new SocialResult {Text="Gehe zur passenden Person oder Fundstelle."};
            if(GameOver)return result;
            var w=Progression.Woodland;int act=Progression.EntryAct;
            if(action==HungerAction.AcceptTransportLead&&!w.Active&&act==2&&Progression.Rattler.Reported)
            {
                var npc=HungerContact(0);if(npc==null)return result;
                npc.InteractionCooldownTicks=10;w.Accept(_rng.Next64());
                result.Text="Ilyan: Verfolge den Transportweg. Westlich der Mühle führt der Waldpfad nach Aschenzoll. Dort werden die Frachtwagen abgefertigt.";
            }
            else if(!w.Active)return result;
            else if(action>=HungerAction.ForestChest0&&action<=HungerAction.ForestChest3&&InForest)
            {
                int index=(int)action-(int)HungerAction.ForestChest0;w.Layout.Chest(index,out var x,out var z);
                if(!w.Layout.HasChest(index)||(w.OpenChests&(1<<index))!=0||!Near(x,z,NpcInteractionRadiusMm)||!CombatSight(PlayerXmm,PlayerZmm,x,z))return result;
                w.OpenChests|=1<<index;GroundLoot.Add(new LootState {Id=300+index,Xmm=x,Zmm=z,WeaponBonus=12});
                result.Text="Unter dem verrotteten Deckel liegen Schmiedefragmente. Hebe sie auf.";
            }
            else if(act==9&&Near(0,5000,NpcInteractionRadiusMm))
            {
                if(action==HungerAction.InspectCubs&&!w.CubsInspected) {w.CubsInspected=true;result.Text=BearFamilyContext+" Drei Junge drängen sich im Nest zusammen.";}
                else if(w.CubsInspected&&w.Choice==CubChoice.Undecided&&action==HungerAction.SpareCubs)
                {w.Choice=CubChoice.Spared;result.Text="Du lässt die Jungen leben. Sprich persönlich mit Mara, um ihren Schutz zu organisieren.";}
                else if(w.CubsInspected&&w.Choice==CubChoice.Undecided&&action==HungerAction.SkinCubs)
                {w.Choice=CubChoice.Skinned;result.Text="Du tötest und häutest die drei Jungen. Du erhältst einmalig drei Felle. Mara kann daraus eine Fellrüstung herstellen; diese Jungen werden niemals Kriegsbären.";}
                else return result;
            }
            else if(act==2)
            {
                var npc=HungerContact(SocialLedger.MaraNpcId);if(npc==null)return result;
                if(action==HungerAction.ReportCubs&&w.Choice==CubChoice.Spared&&!w.CubsReported)
                {w.CubsReported=true;result.Text="Mara kennt nun den Standort der lebenden Jungen. Vereinbare noch ihre Versorgung.";}
                else if(action==HungerAction.OrganizeCubProtection&&w.CubsReported&&!w.ProtectionOrganized)
                {w.ProtectionOrganized=true;result.Text="Mara organisiert Futter und Schutz für die Jungen. Diese Hilfe kann später einer Fraktion Zugang zu Kriegsbären eröffnen.";}
                else if(action==HungerAction.CraftPeltArmor&&w.Pelts==3)
                {w.ArmorCrafted=true;result.Text="Mara verarbeitet deine drei Felle. Die Fellrüstung ist angelegt und verringert erlittenen Schaden um 10 %.";}
                else return result;
                npc.InteractionCooldownTicks=10;
            }
            else return result;
            SaveWoodlandPlayer();result.Accepted=true;return result;
        }
        private string WoodlandObjective
        {
            get
            {
                var w=Progression.Woodland;
                if(Progression.EntryAct==9)return !w.CubsInspected?"Untersuche das Nest in der Bärenhöhle.":w.Choice==CubChoice.Undecided?"Entscheide am Nest: Junge verschonen und Schutz suchen oder töten und Felle nehmen.":"Die Entscheidung bleibt bestehen. Kehre über den Höhleneingang in denselben Wald zurück.";
                string cubs=w.Choice==CubChoice.Spared&&!w.ProtectionOrganized
                    ?w.CubsReported?"Vereinbare bei Mara den Schutz der Bärenjungen.":"Berichte Mara persönlich von den verschonten Bärenjungen."
                    :w.Pelts>0?"Bringe Mara die drei Felle und lasse eine Fellrüstung herstellen.":null;
                if(Progression.EntryAct==10 || w.ReachedAschenzoll && Progression.Freight.EvidenceReady)
                    return FreightObjective+(cubs==null?"":"\nNebenaufgabe: "+cubs);
                if(cubs!=null)return cubs;
                if(InForest)return "Folge dem Waldweg nach Norden bis Aschenzoll. Eine Bärenhöhle liegt westlich der mittleren Lichtungen. Erkunde Abzweige und sichere Beute.";
                return "Folge von der Mühle dem westlichen Waldpfad nach Aschenzoll.";
            }
        }
    }
}
