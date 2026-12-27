using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.IO;
using AreArpg.Core;
using AreArpg.UnityClient;
using H=AreArpg.Core.HungerAction;

internal static class QuestRegression
{
    static int checks, failures;
    static void Check(bool ok,string label)
    {
        checks++;
        if(!ok){failures++; Console.WriteLine("FAIL "+label);}
    }
    static void Must(bool ok,string label) { if(!ok) throw new Exception("Fixture failed "+label); }
    static T Fixture<T>(Type t,string name,params object[] args) =>
        (T)t.GetMethod(name,BindingFlags.NonPublic|BindingFlags.Static).Invoke(null,args);
    static string Read(ArenaSimulation w, string step, params (long x,long z)[] targets)
    {
        var before=w.Progression.SaveString();
        var v=new HudProbe(w); string text=v.Text; v.Update();
        Check(before==w.Progression.SaveString(),step+" display read-only");
        Check(v.Dots.SequenceEqual(targets),step+" markers expected "+string.Join(",",targets)+" actual "+string.Join(",",v.Dots));
        for(int i=0;i<targets.Length;i++)
        {
            double dx=targets[i].x-w.PlayerXmm,dz=targets[i].z-w.PlayerZmm;
            double radius=Math.Sqrt(dx*dx+dz*dz);
            double scale=radius==0?0:Math.Min(0.0036,70/radius);
            Check(v.Pixels.Count>i && Math.Abs(dx*scale-v.Pixels[i].x)<0.001 && Math.Abs(dz*scale-v.Pixels[i].y)<0.001,step+" minimap bearing and clamp "+i);
        }
        return text;
    }
    static void Move(ArenaSimulation w,long x,long z)=>HunterEncounterTests.Move(w,x,z);
    static readonly int[][] Orders={new[]{0,1,2},new[]{0,2,1},new[]{1,0,2},new[]{1,2,0},new[]{2,0,1},new[]{2,1,0}};
    static void Investigate(bool freight,int[] order,bool force,HungerChoice choice)
    {
        string id=(freight?"freight":"store")+"-"+string.Join("",order)+"-"+force+"-"+choice;
        var w=freight?AschenzollTests.Station():Fixture<ArenaSimulation>(typeof(InvestigationJourneyTests),"Mill",choice);
        if(!freight){Move(w,0,24000); w=w.TryTraversePassage();}
        var steps=freight?new[]{H.InspectFreightNotice,H.InspectFreightCage,H.ReadFreightManifest}:new[]{H.StoreBandage,H.StoreTracks,H.InspectSeal};
        var words=freight?new[]{"Aushang","Käfig","Frachtbeleg"}:new[]{"Verband","Schleifspur","Siegel"};
        (long x,long z)[] sites=freight?new[]{(-5000L,-12000L),(15500L,-4000L),(-3000L,-1000L)}:new[]{(-6500L,0L),(6500L,-3000L),(0L,18000L)};
        int mask=0;
        void Observe(string phase)
        {
            int next=Array.FindIndex(steps,a=>(mask&(1<<Array.IndexOf(steps,a)))==0);
            string t=Read(w,id+phase,sites[next<0?2:next]);
            if(next>=0)
            {
                Check(t.Contains(words[next]),id+phase+" missing "+words[next]+" / "+t);
                for(int i=0;i<3;i++) if(i!=next) Check(!t.Contains(words[i]),id+phase+" stale or unrelated "+words[i]+" / "+t);
                Check(!t.Contains("Original")&&!t.Contains("brechen"),id+phase+" premature choice / "+t);
            }
            else Check(freight?t.Contains("festsetzen")&&t.Contains("freigeben"):t.Contains("öffnen")&&t.Contains("brechen"),id+" choice / "+t);
        }
        void Go(int i)
        {
            var a=sites[i];
            if(!freight){Move(w,0,w.PlayerZmm);Move(w,0,a.z);}
            if(freight && i==1){Move(w,11000,-4000);Move(w,13950,-4000);}else Move(w,a.x,a.z);
        }
        Observe(" start");
        Must(!w.ActOnHunger(steps[0]).Accepted,"remote clue "+id);
        Observe(" remote denied");
        foreach(int i in order)
        {
            Go(i);
            Check(w.TryGetWorldStorySite(steps[i],out long x,out long z,out int speaker)&&(x,z)==sites[i]&&speaker==-1,id+" exact site "+i);
            Must(w.ActOnHunger(steps[i]).Accepted,"read "+id+" "+i+" at "+w.PlayerXmm+","+w.PlayerZmm+" reach "+ArenaSimulation.NpcInteractionRadiusMm);
            mask|=1<<i;
            Observe(" after "+i);
            Check(!w.TryGetWorldStorySite(steps[i],out _,out _,out _)&&!w.ActOnHunger(steps[i]).Accepted,id+" duplicate "+i);
            w=WoodlandTests.Reload(w); Observe(" reload "+i);
        }
        Go(2);
        Must(w.ActOnHunger(freight?(force?H.ReleaseFreight:H.SecureFreight):(force?H.BreakSeal:H.OpenSeal)).Accepted,id+" choice");
        if(!freight)
        {
            string t=Read(w,id+" opened",(0,24000));
            Check(!t.Contains("Schleifspur")&&!t.Contains("Verband")&&t.Contains("Krypta"),id+" opened / "+t);
            return;
        }
        var f=w.Progression.Freight;
        if(force)
        {
            for(int i=0;i<10;i++) w.Step();
            Check(Read(w,id+" moving",(15500,f.CargoZ)).Contains("Folge"),id+" moving");
            for(int i=0;i<500&&f.MotionTicks<FreightState.JourneyTicks;i++)w.Step();
            Check(Read(w,id+" arrived",(15500,14000)).Contains("Rampe"),id+" arrived");
            Move(w,11000,14000);Move(w,13950,14000);
            Must(w.ActOnHunger(H.InspectFreightArrival).Accepted,id+" arrival");
        }
        else
        {
            Check(Read(w,id+" pickup",(-3000,-1000)).Contains("Originalbeleg"),id+" pickup");
            Must(w.ActOnHunger(H.TakeFreightOriginal).Accepted,id+" original");
        }
        Check(Read(w,id+" return",(0,-18000)).Contains("Ilyan"),id+" return");
    }
    static void NewQuest(H decision)
    {
        var fresh=CharacterProgression.CreateEntryProfile();
        var log=HudProbe.QuestMilestones(fresh);
        Check(log.Count>4&&log.All(pair=>!pair.Value&&!pair.Key.Contains("Speicher")&&!pair.Key.Contains("Mühle")&&!pair.Key.Contains("Ilyan")),"undiscovered chapter names");
        var w=Fixture<ArenaSimulation>(typeof(HungerJourneyTests),"Village");
        string t=Read(w,"before acceptance");
        Check(!t.Contains("Ilyan")&&!t.Contains("Mara")&&!t.Contains("Wegzeichen"),"not accepted / "+t);
        Fixture<object>(typeof(HungerJourneyTests),"Contact",w,0);
        Must(w.ActOnHunger(H.HearIlyan).Accepted,"accept");
        Check(Read(w,"first accepted",(0,24000)).Contains("Aschestraße"),"new objective after acceptance");
        Move(w,0,24000); w=w.TryTraversePassage();
        Check(Read(w,"road",(2350,-2000)).Contains("Wegzeichen"),"find visible trail");
        Move(w,0,-2000); Must(w.ActOnHunger(H.InspectTrail).Accepted,"trail");
        t=Read(w,"trail read",(0,24000));
        Check(t.Contains("Mühle")&&!t.Contains("Wegzeichen"),"trail -> mill / "+t);
        Move(w,0,24000); w=w.TryTraversePassage();
        Check(Read(w,"mill",(-4000,-2000)).Contains("Verbandszeug"),"mill supplies");
        Move(w,0,-2000); Move(w,-4000,-2000);Must(w.ActOnHunger(H.InspectShelter).Accepted,"shelter");
        Check(Read(w,"return to village",(0,-24000)).Contains("Dorf"),"village");
        Move(w,0,-2000);Move(w,0,-24000);w=w.TryTraversePassage();
        Check(Read(w,"south road",(0,-24000)).Contains("Dorf"),"south road");
        Move(w,0,-24000);w=w.TryTraversePassage();
        var a=w.Npcs.First(n=>n.Id==0);var b=w.Npcs.First(n=>n.Id==1);
        t=Read(w,"supply alternatives",(a.Xmm,a.Zmm),(b.Xmm,b.Zmm));
        Check(t.Contains("Mara")&&t.Contains("Ilyan")&&!t.Contains("Betten"),"decision / "+t);
        Fixture<object>(typeof(HungerJourneyTests),"Contact",w,decision==H.Protect?0:1);
        Must(w.ActOnHunger(decision).Accepted,"supply decision");
        Check(Read(w,"supply delivered",(0,24000)).Contains("Mühle"),"mill next");
        Move(w,0,24000); w=w.TryTraversePassage(); Move(w,0,24000);w=w.TryTraversePassage();
        Check(Read(w,"revisit",(-4000,5000)).Contains("Betten"),"empty beds");
        Move(w,0,5000); Move(w,-4000,5000); Must(w.ActOnHunger(H.InspectBeds).Accepted,"beds");
        Check(Read(w,"after beds",(0,24000)).Contains("Speicher"),"leave mill");
    }
    // An invalid or stale input must not advance, reward, teach, or reveal the next objective.
    static void Blocked(ArenaSimulation w,string phase,params H[] actions)
    {
        var before=w.Progression.SaveString();var hash=w.ComputeWorldHash();
        var hud=new HudProbe(w);hud.Update();
        string text=hud.Text;
        foreach(var a in actions)
        {
            string key=phase+" denied "+a;
            Check(!w.TryGetWorldStorySite(a,out _,out _,out _),key+" no target");
            var result=w.ActOnHunger(a);
            Check(!result.Accepted,key+" no interaction");
            Check(!(new[]{"Tierkäfig","Käfig","Frachtbeleg","Originalbeleg","Nordwechsel","Aschenzoll","Sockel im Nordsaal","Siegel im alten Speicher"}).Any(s=>(result.Text??"").Contains(s)),key+" no spoiler / "+result.Text);
            Check(before==w.Progression.SaveString()&&hash==w.ComputeWorldHash(),key+" no write or reward");
            var after=new HudProbe(w);after.Update();
            Check(after.Text==text&&after.Dots.SequenceEqual(hud.Dots),key+" stable HUD");
        }
        Check(CharacterProgression.TryLoad(before,out var p)&&p.SaveString()==before,phase+" clean reload");
    }
    static void Unaccepted()
    {
        var w=Fixture<ArenaSimulation>(typeof(HungerJourneyTests),"Village");
        Blocked(w,"village",H.InspectTrail,H.InspectShelter,H.InspectBeds,H.Reveal,H.Protect,H.Replace,H.StoreBandage,H.StoreTracks,
            H.InspectSeal,H.OpenDungeonSeal,H.BreakDungeonSeal,H.InspectCryptTrace,H.OpenInnerDoor,H.InspectRoyalBrand,H.ReportCrypt,
            H.ReportRoyalBrand,H.BeginDungeonRun,H.InspectEmberPedestal,H.AcceptTransportLead,H.InspectCubs,H.SpareCubs,H.SkinCubs,
            H.ReportCubs,H.OrganizeCubProtection,H.CraftPeltArmor,H.InspectFreightNotice,H.InspectFreightCage,H.ReadFreightManifest,
            H.SecureFreight,H.ReleaseFreight,H.TakeFreightOriginal,H.InspectFreightArrival,H.ReportFreightEvidence);
        Move(w,0,24000);
        string before=w.Progression.SaveString();
        Check(w.TryTraversePassage()==null&&w.Progression.HungerStage==0&&before==w.Progression.SaveString(),"no bypass at road gate");
        var station=AschenzollTests.Station();
        Move(station,-3000,-1000);
        Blocked(station,"at desk before clues",H.TakeFreightOriginal,H.ReleaseFreight,H.SecureFreight);
        Must(station.ActOnHunger(H.ReadFreightManifest).Accepted,"read authorized manifest");
        Blocked(station,"only read",H.TakeFreightOriginal,H.ReleaseFreight,H.SecureFreight,H.ReadFreightManifest);
        Move(station,-5000,-12000);Must(station.ActOnHunger(H.InspectFreightNotice).Accepted,"notice after transport accepted");
        Move(station,13500,-4000);Must(station.ActOnHunger(H.InspectFreightCage).Accepted,"inspect authorized cage");
        Move(station,-3000,-1000);
        Blocked(station,"all clues before choice",H.TakeFreightOriginal);
        Must(station.ActOnHunger(H.ReleaseFreight).Accepted,"release branch");
        Blocked(station,"other branch",H.SecureFreight,H.TakeFreightOriginal,H.ReportFreightEvidence);
    }
    static void PreSerach(int index)
    {
        var saves=File.ReadAllLines(Path.Combine(AppContext.BaseDirectory,"Fixtures","serach-quest-v1-f60219a-saves.txt"));
        var w=SerachEmberTests.World(saves[index].Substring(17));
        string initial=w.Progression.SerachQuestToken;
        foreach(var site in new[]{SerachSite.NorthGrave,SerachSite.BellGuard,SerachSite.ChildChapel,SerachSite.OpenGrave})
        {
            string id="serach "+index+" "+site;
            var spot=site==SerachSite.ChildChapel?SerachEmberTests.ChapelDoorSpot:SerachEmberTests.Spot(site);
            Must(SerachEmberTests.Walk(w,spot),id+" walk");
            Check(w.Progression.SerachQuestToken==initial&&w.Progression.SerachQuestObjective==-1,id+" walking did not start quest");
            string save=w.Progression.SaveString(); ulong hash=w.ComputeWorldHash();
            Check(!w.CanReadSerachNorthGrave&&!w.TryReadSerachNorthGrave(),id+" no clue");
            Check(!w.CanOpenChildChapel&&!w.TryOpenChildChapel(),id+" no seal interaction");
            foreach(var choice in new[]{SerachEmberChoice.SpeakAndTake,SerachEmberChoice.Take,SerachEmberChoice.Extinguish})
                Check(!w.CanTakeSerachEmber(site)&&!w.TryTakeSerachEmber(site,choice),id+" reject "+choice);
            Check(save==w.Progression.SaveString()&&hash==w.ComputeWorldHash(),id+" no side effects");
            w=SerachEmberTests.World(save);
            Check(w.Progression.SaveString()==save&&w.Progression.SerachQuestObjective==-1,id+" reload unchanged");
            string t=Read(w,id);
            Check(!t.Contains("Nordgrab")&&!t.Contains("Funken")&&!t.Contains("Kinderkapelle"),id+" no preview");
        }
    }
    static void FollowUp()
    {
        var p=CharacterProgression.CreateEntryProfile();
        for(int i=0;i<4;i++)p.DiscoverHungerClue();
        p.ChooseHungerSupply(HungerChoice.Protect);p.TravelHunger(2,false);
        p.Investigation.Active=true;p.Investigation.Clues=7;p.Investigation.Approach=SealApproach.Investigated;
        p.Investigation.TraceFound=true;p.Investigation.Reported=true;
        p.Rattler.Active=true;p.Rattler.Creature.Health=0;p.Rattler.Creature.LootGranted=true;p.Rattler.BrandExamined=true;
        var w=new ArenaSimulation(71,p,1,LootCatalog.Version1);
        var n=w.Npcs.First(a=>a.Id==0);
        string t=Read(w,"royal report",(n.Xmm,n.Zmm));
        Check(t.Contains("Ilyan")&&!t.Contains("Aschenzoll"),"report brand / "+t);
        Fixture<object>(typeof(HungerJourneyTests),"Contact",w,0);
        Must(w.ActOnHunger(H.ReportRoyalBrand).Accepted,"brand report");
        t=Read(w,"lead still unaccepted");
        Check(!t.Contains("Immergr")&&!t.Contains("Aschenzoll")&&!t.Contains("Wald"),"lead not accepted / "+t);
        w=WoodlandTests.Reload(w);
        Blocked(w,"before transport acceptance",H.InspectFreightCage,H.InspectFreightNotice,H.ReadFreightManifest,H.TakeFreightOriginal,H.ReportFreightEvidence,H.InspectCubs);
        Fixture<object>(typeof(HungerJourneyTests),"Contact",w,0);
        Must(w.ActOnHunger(H.AcceptTransportLead).Accepted,"accept transport");
        Check(Read(w,"accepted lead",(0,24000)).Contains("Mühle"),"accepted transport");
        var mill=WoodlandTests.Accepted();
        Check(Read(mill,"forest road",(-20000,18000)).Contains("Wald"),"forest exit");
        var forest=mill.TryTraversePassage();
        Check(Read(forest,"station ahead",(0,48000)).Contains("Aschenzoll"),"continue to station");
    }
    static void RepeatDungeon()
    {
        var w=CryptDungeonTests.Enter();
        var run=w.Progression.Dungeon.Run;
        CryptDungeonTests.WalkFight(w,0,ArenaSimulation.ReturnPassageZmm);
        w=w.TryTraversePassage();
        Must(w!=null && w.Progression.EntryAct==5 && w.Progression.Dungeon.Active &&
            w.Progression.Dungeon.NeedsNewRun,"retreat to storehouse");
        Move(w,0,18000);
        Check(!w.TryGetStoryDestination(H.BeginDungeonRun,out _,out _,out _) &&
            !w.ActOnHunger(H.BeginDungeonRun).Accepted,"seal cannot restart an active dungeon");
        var north=(0L,ArenaSimulation.PassageZmm);
        var text=Read(w,"retreat",north);
        Check(text.Contains("Norden") && text.Contains("Krypta") && !text.Contains("Siegel"),"return route / "+text);
        w=WoodlandTests.Reload(w);
        Check(Read(w,"retreat reload",north)==text,"saved route to the crypt");
        bool previous=UiText.English;
        try
        {
            UiText.English=true;
            var en=Read(w,"retreat EN",north);
            Check(en.Contains("north") && en.Contains("crypt") && !en.Contains("seal"),"return route EN / "+en);
        }
        finally { UiText.English=previous; }
        Move(w,0,ArenaSimulation.PassageZmm);
        w=w.TryTraversePassage();
        Must(w!=null && w.InDungeon,"northern passage re-enters crypt");
        var d=w.Progression.Dungeon;
        Check(d.Run==run+1 && d.Depth==1 && !d.NeedsNewRun,"northern passage starts exactly one new run");
        var map=d.Current.Layout;
        Must(map.HasKey && !d.Current.KeyTaken,"new floor has a key");
        Check(Read(w,"new run",(map.KeyXmm,map.KeyZmm)).Contains("Schlüssel"),"new run points to its own key");
    }
    static void Dungeon(ulong seed)
    {
        var w=CryptDungeonTests.Enter(false,seed);
        void Walk(long x,long z) => Fixture<object>(typeof(CryptDungeonTests),"WalkFight",w,x,z,false,true);
        for(int depth=1;depth<=3;depth++)
        {
            Must(w!=null&&w.Progression.Dungeon.Depth==depth,"entered "+depth);
            var f=w.Progression.Dungeon.Current;
            var map=f.Layout;
            string id="dungeon "+seed+"/"+depth;
            Must(map.HasKey&&!f.KeyTaken,"key expected "+id);
            string t=Read(w,id+" locked",(map.KeyXmm,map.KeyZmm));
            Check((t.Contains("Schlüssel")||t.Contains("Schluessel"))&&!t.Contains("Verband")&&!t.Contains("Riegel"),"locked "+id+" / "+t);
            w=WoodlandTests.Reload(w);
            Check(Read(w,id+" save",(map.KeyXmm,map.KeyZmm))==t,"saved "+id);
            Walk(map.KeyXmm,map.KeyZmm);
            Check(w.Progression.Dungeon.Current.KeyTaken,id+" real key collected");
            var picked=new HudProbe(w);picked.Update();
            Check(!picked.Dots.Contains((map.KeyXmm,map.KeyZmm))&&!picked.Text.Contains("Schlüssel")&&!picked.Text.Contains("Schluessel"),id+" key removed");
            CryptDungeonTests.ClearFloor(w);
            if(depth==2)
            {
                Walk(0,15000);
                t=Read(w,id+" clue",(0,15000));
                Check(t.Contains("Verband")&&!t.Contains("Riegel"),"clue first / "+t);
                Must(w.ActOnHunger(H.InspectCryptTrace).Accepted,"fresh bandage");
                t=Read(w,id+" bolt",(0,15000));
                Check(t.Contains("Riegel")&&!t.Contains("Verband"),"bolt second / "+t);
                Must(w.ActOnHunger(H.OpenInnerDoor).Accepted,"inner door");
            }
            if(depth<3)
            {
                t=Read(w,id+" leave",(0,24000));
                Check(!t.Contains("Riegel")&&!t.Contains("Verband"),id+" leave / "+t);
                Walk(0,24000);w=w.TryTraversePassage();
            }
        }
        Walk(w.Progression.Rattler.Creature.Xmm,w.Progression.Rattler.Creature.Zmm);
        Must(w.ActOnHunger(H.InspectRoyalBrand).Accepted,"inspect brand");
        void ReturnRoute(string step)
        {
            var text=Read(w,step,(0,ArenaSimulation.ReturnPassageZmm));
            Check(text.Contains("Ilyan"),step+" pending report / "+text);
        }
        for(int depth=3;depth>=1;depth--)
        {
            Walk(0,ArenaSimulation.ReturnPassageZmm);
            w=w.TryTraversePassage();
            Must(w!=null && (depth==1 ? w.Progression.EntryAct==5 : w.Progression.Dungeon.Depth==depth-1),"leave depth "+depth);
            ReturnRoute("brand after depth "+depth);
        }
        w=WoodlandTests.Reload(w);
        for(int act=5;act>=3;act--)
        {
            ReturnRoute("brand act "+act);
            Move(w,0,ArenaSimulation.ReturnPassageZmm);
            w=w.TryTraversePassage();
            Must(w!=null && w.Progression.EntryAct==act-1,"return from act "+act);
        }
        Fixture<object>(typeof(HungerJourneyTests),"Contact",w,0);
        var ilyan=w.Npcs.First(n=>n.Id==0);
        Check(Read(w,"brand hand-in",(ilyan.Xmm,ilyan.Zmm)).Contains("Brandmal"),"brand ready for Ilyan");
        Must(w.ActOnHunger(H.ReportRoyalBrand).Accepted,"report brand");
        Check(!Read(w,"brand reported").Contains("Brandmal"),"report cleared");
        for(int act=2;act<5;act++)
        {
            Move(w,0,ArenaSimulation.PassageZmm);
            w=w.TryTraversePassage();
            Must(w!=null && w.Progression.EntryAct==act+1,"advance from act "+act);
        }
        Check(Read(w,"repeat after report",(0,ArenaSimulation.PassageZmm)).Contains("Krypta"),"next run available after report");
    }
    static void Serach()
    {
        var saves=File.ReadAllLines(Path.Combine(AppContext.BaseDirectory,"Fixtures","serach-quest-v1-f60219a-saves.txt"));
        var w=SerachEmberTests.World(saves[2].Substring(17));
        void Walk(long[] spot)=>Must(SerachEmberTests.Walk(w,spot),"Serach walk "+string.Join(",",spot));
        void Spot(string word,long x,long z)
        {
            string t=Read(w,"serach "+word,(x,z));
            Check(t.Contains(word,StringComparison.OrdinalIgnoreCase),"serach expected "+word+" / "+t);
            w=SerachEmberTests.World(w.Progression.SaveString());
            Check(Read(w,"serach reload "+word,(x,z))==t,"stable "+word);
        }
        Walk(SerachEmberTests.SerachSpot);
        Check(!Read(w,"offered").Contains("Nordgrab"),"offered");
        Must(w.TryAnswerSerachQuest(SerachQuestLine.Request,SerachQuestAnswer.Decline,out _),"decline");
        Check(!Read(w,"declined").Contains("Nordgrab"),"declined");
        Must(w.TryAnswerSerachQuest(SerachQuestLine.None,SerachQuestAnswer.Accept,out _),"accept after refusing");
        Spot("Nordgrab",-104000,37000);
        Walk(SerachEmberTests.Spot(SerachSite.BellGuard));
        Must(!w.TryTakeSerachEmber(SerachSite.BellGuard,SerachEmberChoice.SpeakAndTake),"later pickup locked");
        Spot("Nordgrab",-104000,37000);
        Walk(SerachEmberTests.Spot(SerachSite.NorthGrave));
        Must(w.TryReadSerachNorthGrave(),"read name");
        Spot("Glockenwacht",-410,58260);
        var states=new List<SerachEmberState>();
        foreach(var s in new[]{SerachSite.BellGuard,SerachSite.ChildChapel,SerachSite.OpenGrave})
        {
            if(s==SerachSite.ChildChapel)
            {
                Spot("Tür",0,64000);
                Walk(SerachEmberTests.ChapelDoorSpot);
                Must(w.TryOpenChildChapel()&&!w.CanTakeSerachEmber(s),"door first");
                Spot("kapelle",0,65400);
            }
            if(s==SerachSite.OpenGrave)Spot("Grab",-54000,-11000);
            Walk(s==SerachSite.ChildChapel?SerachEmberTests.ChapelInsideSpot:SerachEmberTests.Spot(s));
            Must(w.TryTakeSerachEmber(s,SerachEmberChoice.SpeakAndTake)&&!w.CanTakeSerachEmber(s),"collect "+s);
            states.Add(SerachEmberState.Spoken);
        }
        Spot(HudProbe.Published?"Laterne":"Serach",-2500,54500);
        Walk(SerachEmberTests.SerachSpot);
        SerachEmberTests.Report(Check,w,"journal",states,0,true);
        Check(Read(w,"ready for turn-in",(-2500,54500)).Contains(HudProbe.Published?"Laterne":"Serach"),"ready");
        Must(w.TryAnswerSerachQuest(SerachQuestLine.ReturnGood,SerachQuestAnswer.Complete,out _),"turn in");
        Check(!Read(w,"Serach done").Contains("Nordgrab"),"completed");
    }
    static void Both(bool first,bool pelt)
    {
        var w=AschenzollTests.Station();
        var p=w.Progression;
        p.Woodland.CubsInspected=true;
        p.Woodland.Choice=pelt?CubChoice.Skinned:CubChoice.Spared;
        Move(w,-3000,-1000);Must(w.ActOnHunger(H.ReadFreightManifest).Accepted,"manifest");
        Move(w,-5000,-12000);Must(w.ActOnHunger(H.InspectFreightNotice).Accepted,"notice");
        Move(w,13500,-4000);Must(w.ActOnHunger(H.InspectFreightCage).Accepted,"cage");
        Move(w,-3000,-1000);Must(w.ActOnHunger(H.SecureFreight).Accepted&&w.ActOnHunger(H.TakeFreightOriginal).Accepted,"evidence");
        p.TravelHunger(2,false); w=new ArenaSimulation(71,p,1,LootCatalog.Version1);
        void See(int who,string word)
        {
            var n=w.Npcs.First(a=>a.Id==who);
            string t=Read(w,"two tasks "+word,(n.Xmm,n.Zmm));
            Check(t.Contains(word)&&!t.Contains(who==0?"Mara":"Ilyan")&&!t.Contains("Nordwechsel"),"only active "+word+" / "+t);
        }
        void Give(int who,H action)
        {
            Fixture<object>(typeof(HungerJourneyTests),"Contact",w,who);
            See(who,who==0?"Ilyan":pelt?"Felle":action==H.ReportCubs?"Jungen":"Schutz");
            Must(w.ActOnHunger(action).Accepted&&!w.ActOnHunger(action).Accepted,"one-time "+action);
            w=WoodlandTests.Reload(w);
        }
        See(0,"Ilyan");
        if(first){Give(0,H.ReportFreightEvidence);See(1,pelt?"Felle":"Jungen");}
        Give(1,pelt?H.CraftPeltArmor:H.ReportCubs);
        if(!pelt)
        {
            if(first)See(1,"Schutz");else See(0,"Ilyan");
            Give(1,H.OrganizeCubProtection);
        }
        if(!first){See(0,"Ilyan");Give(0,H.ReportFreightEvidence);}
        var done=Read(w,"both finished");
        Check(!done.Contains("Ilyan")&&!done.Contains("Mara")&&!done.Contains("Nordwechsel"),"finished tasks cleared / "+done);
    }
    static void SlateReturn()
    {
        var station = AschenzollTests.Station();
        var p = station.Progression;
        p.Freight.Clues = 7;
        p.Freight.Choice = FreightChoice.Secured;
        p.Freight.OriginalCollected = p.Freight.Reported = true;
        p.RememberAlchemistCurfewHint();
        p.RememberMetMasterAlchemist();
        p.RememberAcceptedAlchemistEscape();
        p.RememberAlchemistFjordAdmission();
        p.RememberAlchemistFjordCrossing();
        for (var stage = PilotFjordGuestStage.Requested; stage <= PilotFjordGuestStage.CrescentKnown; stage++)
            Must(p.AdvancePilotFjordGuestStage(stage), "guest " + stage);
        p.SetPilotNorthVisit(new OpenWorldPilotNorthVisit(default, -1));
        Must(p.RecordSlateStep(SlateStage.Lesson), "lesson");
        string offer = Read(station, "no investigation before acceptance");
        Check(!offer.Contains("Umschlagplatz"), "no future transport target");
        Must(p.RecordSlateStep(SlateStage.Accepted), "accept investigation");
        string active = Read(station, "accepted return via north", (0,-15000));
        Check(active.Contains("Ressourcenland") && !active.Contains("Schieferstadt"), "only the next return route");
        p.SetPilotNorthVisit(null);
        Check(Read(station, "no spoke station", (0,-18000)).Contains("Wald"), "station forest exit");
        p.TravelHunger(8,false);
        var forest = new ArenaSimulation(71,p,1,LootCatalog.Version1);
        Check(Read(forest, "return via forest", (0,-48000)).Contains("Mühle"), "forest leads to mill");
        foreach (var act in new[] { 4, 3 })
        {
            p.TravelHunger(act,false);
            var road = new ArenaSimulation(71,p,1,LootCatalog.Version1);
            Check(Read(road, "return via act " + act, (0,ArenaSimulation.ReturnPassageZmm)).Contains("Dorf"),
                "return route goes south " + act);
        }
        p.TravelHunger(2,false);
        var village = new ArenaSimulation(71,p,1,LootCatalog.Version1);
        string trail = Read(village, "accepted eastern investigation",
            (ResourceLandExpedition.EntranceXmm, ResourceLandExpedition.EntranceZmm));
        Check(trail.Contains("Ressourcenland") && !trail.Contains("Halbmond"), "start through actual village gate");
        foreach (var step in new[] { SlateStage.Tracks, SlateStage.Vessel, SlateStage.Letter, SlateStage.Revealed,
                                     SlateStage.Guard, SlateStage.Reception })
            Must(p.RecordSlateStep(step), "progress " + step);
        Read(village, "no marker after reception");
    }

    static void Run(string id,Action a){try{a();}catch(Exception e){Check(false,"SETUP "+id+" "+e);}}
    static int Main()
    {
        Run("pre-accept",Unaccepted);
        for(int i=0;i<5;i++)Run("unaccepted Serach "+i,()=>PreSerach(i));
        Run("Serach",Serach);
        HudProbe.Published=true;Run("Serach authored",Serach);HudProbe.Published=false;
        foreach(ulong seed in new ulong[]{123,321,710})Run("crypt "+seed,()=>Dungeon(seed));
        Run("repeat dungeon",RepeatDungeon);
        Run("transport",FollowUp);
        Run("slate return",SlateReturn);
        foreach(var d in new[]{H.Protect,H.Reveal,H.Replace}) Run("accept",()=>NewQuest(d));
        foreach(bool first in new[]{true,false})foreach(bool pelt in new[]{true,false}) Run("two tasks",()=>Both(first,pelt));
        foreach(var order in Orders)foreach(bool force in new[]{false,true})
        {
            Run("freight",()=>Investigate(true,order,force,HungerChoice.Reveal));
            foreach(var c in new[]{HungerChoice.Reveal,HungerChoice.Protect,HungerChoice.Replace})
                Run("store",()=>Investigate(false,order,force,c));
        }
        Console.WriteLine("Quest audit checks="+checks+" failed="+failures);
        return failures==0?0:1;
    }
}
