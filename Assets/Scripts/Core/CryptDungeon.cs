namespace AreArpg.Core
{
    public sealed partial class ArenaSimulation
    {
        public bool InDungeon { get { return Progression.Dungeon.Active && (Progression.EntryAct==6 || Progression.EntryAct==7); } }
        public bool DungeonForwardOpen { get { var d=Progression.Dungeon; return InDungeon && d.Current.Cleared &&
            ((d.Depth<3 && (d.Depth==1 || Progression.Rattler.Active)) ||
             // Bonus floor (#188): after the Rattler a further descent leads to the fourth floor.
             (d.Depth==3 && d.BonusFloor && Progression.Rattler.Creature.IsDead)); } }
        /// <summary>The fourth, bonus floor of a room-network run (#188), held by the ember warden.</summary>
        public bool InBonusFloor { get { return InDungeon && Progression.Dungeon.Depth==4; } }

        private SocialResult ActOnDungeon(HungerAction action)
        {
            if(action==HungerAction.BeginDungeonRun)
            {
                var r=new SocialResult {Text="Hier gibt es dafuer noch keinen neuen Hinweis."};
                if(GameOver || Progression.EntryAct!=5 || Progression.Dungeon.Active || Progression.Investigation.Approach==SealApproach.Undecided ||
                    DistanceSquared(PlayerXmm,PlayerZmm,0,18000)>FixedMath.Square(NpcInteractionRadiusMm)) return r;
                Progression.Dungeon.Begin(_rng.Next64()); Progression.Rattler.RestartDungeonRun(); SaveInvestigationPlayer();
                r.Accepted=true; r.Text="Ein neuer Vorstoss beginnt. Drei Kryptaebenen liegen vor dir. Bereits entdeckte Storyspuren bleiben erhalten."; return r;
            }
            if(action==HungerAction.OpenDungeonSeal || action==HungerAction.BreakDungeonSeal)
            {
                var r=ActOnInvestigation(action==HungerAction.OpenDungeonSeal ? HungerAction.OpenSeal : HungerAction.BreakSeal);
                if(r.Accepted) { Progression.Dungeon.Begin(_rng.Next64()); SaveInvestigationPlayer(); }
                return r;
            }
            if(action==HungerAction.InspectEmberPedestal)
            {
                // Bonus floor (#188): the pedestal with its eight-edged socket and the confirmed last line of its rhyme.
                var read=new SocialResult { Text="Hier gibt es dafuer noch keinen neuen Hinweis." };
                if(!InBonusFloor || GameOver) return read;
                var floor=Progression.Dungeon.Current;
                if(!floor.Layout.HasPedestal || DistanceSquared(PlayerXmm,PlayerZmm,CryptDungeonLayout.PedestalXmm,CryptDungeonLayout.PedestalZmm)>FixedMath.Square(NpcInteractionRadiusMm)) return read;
                read.Text="Ein Sockel mit achtkantigem Einlass. Die Inschrift endet: \"Denn einst waren es vier.\"";
                // Reading again shows the line but is no new deed: only the first reading is accepted and remembered.
                if(floor.PedestalSeen) return read;
                floor.PedestalSeen=true; SaveDungeonPlayer();
                read.Accepted=true;
                return read;
            }
            var result=new SocialResult { Text="Gehe nahe an eine noch geschlossene Truhe." };
            if(!InDungeon || GameOver) return result;
            int index=action==HungerAction.OpenWestChest?0:action==HungerAction.OpenEastChest?1:action==HungerAction.OpenVaultChest?CryptDungeonLayout.VaultChestIndex:-1;
            if(index<0) return result;
            var d=Progression.Dungeon; int bit=1<<index;
            if(!d.Current.Layout.HasChest(index)) return result;
            d.Current.Layout.Chest(index,out var x,out var z);
            if((d.Current.OpenChests&bit)!=0 || DistanceSquared(PlayerXmm,PlayerZmm,x,z)>FixedMath.Square(NpcInteractionRadiusMm) ||
                !d.Current.Layout.HasSight(PlayerXmm,PlayerZmm,x,z)) return result;
            d.Current.OpenChests|=bit;
            bool vault=index==CryptDungeonLayout.VaultChestIndex;
            GroundLoot.Add(new LootState { Id=vault?d.Current.Layout.VaultChestLootId:900+d.Depth*2+index,Xmm=x,Zmm=z,WeaponBonus=vault?d.Current.Layout.VaultChestBonus:12 });
            SaveDungeonPlayer(); result.Accepted=true; result.Text="In der Truhe liegen Schmiedefragmente. Sammle die Beute ein, um deine Waffe zu verbessern.";
            return result;
        }

        /// <summary>
        /// Room network of the crypt (revision 2, issue #223): the key opens the gate to the north hall, the shrine heals
        /// once like a small healing draught while the player is hurt, and the trap plates strike after their warning.
        /// </summary>
        private void StepRoomNetwork()
        {
            if(!InDungeon || GameOver) return;
            var floor=Progression.Dungeon.Current; var map=floor.Layout;
            if(!map.HasGate) return;
            long touch=FixedMath.Square(CryptDungeonLayout.TouchRadiusMm);
            if(!floor.KeyTaken && DistanceSquared(PlayerXmm,PlayerZmm,map.KeyXmm,map.KeyZmm)<=touch) floor.KeyTaken=true;
            if(map.HasShrine && !floor.ShrineUsed && PlayerHealth<MaxPlayerHealth && DistanceSquared(PlayerXmm,PlayerZmm,map.ShrineXmm,map.ShrineZmm)<=touch)
            { floor.ShrineUsed=true; PlayerHealth=System.Math.Min(MaxPlayerHealth,PlayerHealth+CryptDungeonLayout.ShrineHeal); }
            if(map.TrapStrikes(CurrentTick) && map.OnTrapPlates(PlayerXmm,PlayerZmm)) ReceiveEnvironmentalDamage(CryptDungeonLayout.TrapDamage);
            floor.RefreshGate();
        }

        private void SaveDungeonPlayer()
        { if(InDungeon) { Progression.Dungeon.Tick=CurrentTick; SaveInvestigationPlayer(); } }

        private ArenaSimulation TraverseDungeon(bool backwards)
        {
            if(GameOver || LootOnGround || (!backwards && !DungeonForwardOpen)) return null;
            if(!TryCopyProgressionForTravel(out var p)) return null;
            int depth=p.Dungeon.Depth+(backwards?-1:1);
            if(depth==0) { p.TravelHunger(5,true); p.Dungeon.NeedsNewRun=true; }
            else
            {
                bool firstBoss=depth==3 && p.Dungeon.UnlockedDepth<3;
                p.Dungeon.Depth=depth; p.Dungeon.UnlockedDepth=System.Math.Max(depth,p.Dungeon.UnlockedDepth);
                p.TravelHunger(depth==3?7:6,backwards);
                if(firstBoss)
                {
                    var r=p.Rattler; r.Creature.Xmm=r.Creature.PreviousXmm=0;
                    r.Creature.Zmm=r.Creature.PreviousZmm=17000; r.TargetX=0; r.TargetZ=17000;
                }
            }
            return new ArenaSimulation(_runSeed,p,CryptDepth,_lootCatalog,_journeyMaps);
        }

        public string DungeonObjective
        {
            get
            {
                var d=Progression.Dungeon;
                if(d.Depth==4)
                {
                    var warden=Monsters.Find(m=>m.Kind==3);
                    if(!d.Current.Cleared && d.Current.Layout.HasKey && !d.Current.KeyTaken)
                        return "Ebene IV, verborgen: Der Nordsaal mit dem Glutwaechter ist verriegelt. Finde den Schluessel in der Schuetzenkammer.";
                    if(warden!=null && !warden.IsDead) return "Ebene IV, verborgen: Besiege den Glutwaechter im Nordsaal.";
                    if(!d.Current.PedestalSeen) return "Ebene IV, verborgen: Der Glutwaechter ist besiegt. Untersuche seinen Sockel im Nordsaal.";
                    return LootOnGround ? "Sichere die gefallene Beute, bevor du die Ebene verlaesst." : "Die verborgene Ebene ist bezwungen. Im Sueden liegt dein Rueckweg.";
                }
                if(d.Depth==3 && d.BonusFloor && DungeonForwardOpen && !LootOnGround && Progression.Rattler.BrandExamined)
                    return "Der Rattler ist besiegt. Im Norden fuehrt ein verborgener Abstieg in eine vierte Ebene; im Sueden liegt dein Rueckweg.";
                if(d.Depth==3 && !Progression.Rattler.Creature.IsDead && d.Current.Layout.HasKey && !d.Current.KeyTaken && !d.Current.Cleared)
                    return "Ebene III: Der Nordsaal mit dem MaulwurfRattler ist verriegelt. Finde den Schluessel in der Schuetzenkammer.";
                if(d.Depth==3) return !Progression.Rattler.Creature.IsDead ? "Ebene III: Erkunde die Kammern und besiege den MaulwurfRattler im Nordsaal." :
                    !Progression.Rattler.BrandExamined ? RattlerObjective : "Der Rattler ist besiegt. Sichere deine Beute. Ein neuer Run beginnt nach dem Rueckzug in den Speicher und erneutem Abstieg.";
                if(!d.Current.Cleared && d.Current.Layout.HasKey && !d.Current.KeyTaken)
                    return "Ebene "+d.Depth+"/3: Der Nordsaal ist verriegelt. Finde den Schluessel in der Schuetzenkammer; Schrein, Fallenkammer und Schatzkammer liegen am Weg.";
                if(!d.Current.Cleared) return "Ebene "+d.Depth+"/3: Erkunde die Seitenkammern und besiege die Waechter. Halte nach Truhen mit optionaler Beute Ausschau.";
                if(LootOnGround) return "Sichere die gefallene Beute, bevor du die Ebene verlaesst.";
                if(d.Depth==2 && !Progression.Rattler.Active) return "Untersuche den frischen Verband im Nordsaal und oeffne den Riegel zur dritten Ebene.";
                return "Die Waechter sind besiegt. Der Abstieg im Norden fuehrt tiefer; im Sueden liegt dein Rueckweg.";
            }
        }
    }
}
