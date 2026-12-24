using AreArpg.Core;
using UnityEngine;

namespace AreArpg.UnityClient
{
    public sealed partial class ArenaRuntime
    {
        private static readonly SerachLead[] HistoryLeads = (SerachLead[])System.Enum.GetValues(typeof(SerachLead));

        private static SerachLead LeadGroup(SerachLead a)
        {
            if (a == SerachLead.Silence || a == SerachLead.Shatter) return SerachLead.Ring;
            if (a == SerachLead.RenewGuard) return SerachLead.ReleaseGuard;
            if (a == SerachLead.Doubt || a == SerachLead.Condemn) return SerachLead.Forgive;
            if (a == SerachLead.Extinguish || a == SerachLead.Carry) return SerachLead.Preserve;
            if (a == SerachLead.Free) return SerachLead.Stay;
            if (a == SerachLead.Slay) return SerachLead.Spare;
            return a;
        }

        private static string LeadLabel(SerachLead a)
        {
            switch (a)
            {
                case SerachLead.Chronicle: return "Chronik lesen";
                case SerachLead.Ledger: return "Werkstattbuch lesen";
                case SerachLead.Nights: return "Ordensbuch lesen";
                case SerachLead.Tablets: return "Inschriften entziffern";
                case SerachLead.Schlot: return "Zum Schlot blicken";
                case SerachLead.Voice: return "Der Stimme folgen";
                case SerachLead.Throne: return "Dem König ins Gesicht sehen";
                case SerachLead.Clapper: return "Klöppel bergen";
                case SerachLead.Cast: return "Klöppel neu gießen lassen";
                case SerachLead.Ring: return "Glocke wiederherstellen";
                case SerachLead.Silence: return "Stille bewahren";
                case SerachLead.Shatter: return "Glocke endgültig zerstören";
                case SerachLead.Oath: return "Dem Eid lauschen";
                case SerachLead.ReleaseGuard: return "Die Wache entlassen";
                case SerachLead.RenewGuard: return "Den Eid dem Dorf widmen";
                case SerachLead.Family: return "Was hörtest du damals, Serach?";
                case SerachLead.Confess: return "Was geschah mit den drei Wächtern?";
                case SerachLead.Forgive: return "Ich verstehe dich. Ich bleibe dein Freund.";
                case SerachLead.Doubt: return "Ich brauche Abstand.";
                case SerachLead.Condemn: return "Du hattest kein Recht dazu.";
                case SerachLead.Preserve: return "Die Flamme bewahren";
                case SerachLead.Extinguish: return "Die Flamme löschen";
                case SerachLead.Carry: return "Die Flamme tragen";
                case SerachLead.Stay: return "Serach bleibt Dochtwächter";
                case SerachLead.Free: return "Serach als Menschen befreien";
                case SerachLead.Spare: return "Serach weiterleben lassen";
                case SerachLead.Slay: return "Serach töten und das Amt verlieren";
                case SerachLead.Office: return "Das Dochtwächteramt übernehmen";
                case SerachLead.RedOffer: return "Den roten Ahnengeist anhören";
                case SerachLead.RedAccept: return "Die Einladung der Roten annehmen";
                default: return "";
            }
        }

        private static string LeadPage(SerachLead a)
        {
            switch (a)
            {
                case SerachLead.Chronicle: return "Von jener, die einst Grün und Gold trug\nSie öffnete ihre Hände den Armen, während andere ihre Tore verschlossen. Wo Kinder hungerten, brachte sie Brot. Eines Tages verschwand sie, und mit ihr schwand das Grün aus unseren Ländern. Die Überlebenden nennen sie die Aschekönigin.";
                case SerachLead.Ledger: return "Werkstattbuch der Glockengießer Vey\nMein Sohn Serach besitzt nicht die kräftigsten Hände. Doch er hört, was andere überhören. Vielleicht wird er einmal über jene wachen, für die unsere Glocken erklingen.";
                case SerachLead.Nights: return "Drei Nächte der Stille\nWir brachten die Glocke zum Schweigen, um den letzten Läuter zu wecken. Sie schlug von selbst. Der Klöppel brach. In der zweiten Nacht erloschen die Nachtlaternen. In der dritten öffneten sich die Gräber. Serach stieg hinab.";
                case SerachLead.Tablets: return "Drei Platten, drei abgeschabte Namen. Im Spalt steckt ein Blatt. »Drei Erinnerungen wurden dem Feuer anvertraut. Möge der Hof überdauern, was von seinen Hütern geblieben ist.«";
                case SerachLead.Schlot: return "Der schwarze Schlot verschwindet. Ein blauer See, Vogelrufe, grünes Land. Eine Frau fragt: »Was nützt dir all dein Gold, wenn du niemanden mehr hast, mit dem du es teilen kannst?« Du kennst diesen Ort. Woher?";
                case SerachLead.Voice: return "Im Fiebertraum siehst du den höchsten Turm der Schieferstadt. Auf schwarzen Federn liegt eine Frau. »Bitte, lass mich ihnen helfen. Wir haben doch mehr als genug.« Du erkennst die Stimme. Vor dir legt sie ihren Schmuck neben einen goldenen Kelch.";
                case SerachLead.Throne: return "Der König hält dir den roten Kronenstein entgegen. Im achten Schliff siehst du dein eigenes Gesicht. Die Klippe. Eure letzte Auseinandersetzung. Du hast deine Frau getötet. Du bist das ausgestoßene Selbst des Königs von Immergrün. Die Aschekönigin war deine Frau.";
                case SerachLead.Clapper: return "Unter dem Pilgerstein liegt der zerbrochene Klöppel. Auf seiner Bruchkante erkennst du die Gussmarke der Familie Vey. Bring die Stücke in die Dorfschmiede.";
                case SerachLead.Cast: return "Der Schmied legt die Bruchstücke in die alte Form. »Die Rille muss offen bleiben. Sonst erstickt der Ton im Metall.« Der neue Klöppel ist bereit. Am Turm entscheidest du, ob er wieder schlagen soll.";
                case SerachLead.Ring: return "Der Klang der Hoffnung. Erst zittert der Turm, dann antwortet das Tal. Über dem Glockenhof reißt der Ascheregen auf.";
                case SerachLead.Silence: return "Du legst den Klöppel in die Mauernische. Die Glocke bleibt heil und still. Das Dorf behält seine eigenen Wachen.";
                case SerachLead.Shatter: return "Die Bronze bricht. Kein Klang dieser Glocke wird den Hof wieder schützen.";
                case SerachLead.Oath: return "In der Rüstung ist kein Atem. Aus dem Metall dringt der letzte Befehl: »Wache, bis du abgelöst wirst.« Nur der Eid hält den Ritter noch aufrecht.";
                case SerachLead.ReleaseGuard: return "»Deine Wache ist vorüber.« Ein letztes Knirschen im Helm. Zurück bleibt die leere Rüstung.";
                case SerachLead.RenewGuard: return "»Wache über die Lebenden in Aschengrenze.« Die Rüstung neigt sich zum Dorf hinab.";
                case SerachLead.Family: return "Ich bin Serach Vey, Sohn einer Glockengießerfamilie. Ich hütete die Nachtlaternen. Unter der Kapuze ist mein eigenes Gesicht. Wer mir zu lange in die Augen blickt, hört einen Namen, den er selbst vergessen hat.";
                case SerachLead.Confess: return "Du hast die Flamme selbst gemacht.\nSerach: Ja.\nDu hast die Erinnerungen der Hüter verbrannt.\nSerach: Ja.\nUnd du nennst dich noch immer ihr Hüter?\nSerach: Wer sonst sollte diesen Namen tragen?";
                case SerachLead.Forgive: return "Die Namen bleiben, auch wenn du mir vergibst. Setz dich zu mir, Freund.";
                case SerachLead.Doubt: return "Ich verstehe. Lass die Stille zwischen uns, solange du sie brauchst.";
                case SerachLead.Condemn: return "Dein Urteil trifft mich. Ich werde die Schuld selbst tragen.";
                case SerachLead.Preserve: return "Du hast die Flamme nicht heller gemacht. Du hast gelernt, neben ihr zu sehen.";
                case SerachLead.Extinguish: return "Endlich ist es dunkel. Nun werden wir erfahren, ob die Namen ohne mich weiterleben.";
                case SerachLead.Carry: return "Trag sie vorsichtig. Eine Flamme wärmt zuerst die Hand, die sie hält.";
                case SerachLead.Stay: return "Ich bleibe am Pilgerweg. Komm wieder, wenn die Nacht lang wird.";
                case SerachLead.Free: return "Ein Herzschlag. Mein eigener. Ich hatte vergessen, wie viel Lärm ein Mensch macht.";
                case SerachLead.Spare: return "Dann ist der nächste Morgen mein eigener. Das Amt steht dir offen.";
                case SerachLead.Slay: return "Serachs Herz verstummt. Neben der Laterne zeichnet sich ein roter Schatten ab.";
                case SerachLead.Office: return "Der Docht ist nun deiner. Ich werde meinen Weg als Mensch gehen.";
                case SerachLead.RedOffer: return "Ein roter Ahnengeist tritt vor. »Die Roten kennen deine Tat. Komm zu uns und zeige, ob wir dir vertrauen können.«";
                case SerachLead.RedAccept: return "Der Geist neigt den Kopf. Die Einladung gilt. Das Vertrauen der Roten musst du dir noch verdienen.";
                default: return "";
            }
        }

        private static string[] LeadPages(SerachLead a)
        {
            if (a == SerachLead.Family) return new[] { LeadPage(a),
                "Ich schwor: Keine Laterne darf erlöschen, solange irgendwo noch ein Name erinnert wird. Kein Toter darf aus seinem Grab gerufen werden, wenn sein Name nicht zuerst ausgesprochen wurde.",
                "Wenn die Krypta eines Tages wieder atmet, darf ich den Erwachten nicht töten – aber auch nicht blind führen.",
                "Die Asche reagiert auf deine Schritte. Bist du der Glutträger? Ich weiß es nicht. Eine sterbende Welt lässt sich auch mit der letzten Wärme noch verändern." };
            if (a == SerachLead.Confess) return new[] { LeadPage(a),
                "Du hast sie getötet.\nSerach: Nein. Ich habe sie vor dem Vergessen bewahrt. Das ist der grausamere Dienst.",
                "Du hättest sie gehen lassen können.\nSerach: Ich war jung. Junge Männer glauben, eine Flamme sei besser als Dunkelheit. Erst später lernen sie, dass manche Dunkelheit ein Grab ist, das man nicht öffnen darf.",
                "Als die Glocke verstummte, glaubte ich, ihr Schweigen durch eine Flamme ersetzen zu können. Ich opferte die Erinnerungen dreier Wächter, um das Dorf zu retten." };
            return new[] { LeadPage(a) };
        }

        private static string LeadPrompt(SerachLead a)
        {
            switch (a)
            {
                case SerachLead.Office: return "Serach lebt. Nimmst du das Amt des Dochtwächters an?";
                case SerachLead.Chronicle: return "Zwischen kalten Kerzenstümpfen liegt ein aufgeschlagenes Buch. Die Ränder sind verkohlt. Einige Zeilen haben das Feuer überstanden.";
                case SerachLead.Forgive: return "Serach hat die Erinnerungen der drei Wächter geopfert. Wie antwortest du ihm?";
                case SerachLead.Preserve: return "Diese Wahl bindet die Flamme endgültig. Über Serachs Leben und das Amt entscheidest du gesondert.";
                case SerachLead.Stay: return "Bleibt Serach im Dienst oder löst du seine Bindung? Als Mensch bleibt er am Leben.";
                case SerachLead.Spare: return "Serach ist ein sterblicher Mensch. Sein Tod ist endgültig und schließt das Dochtwächteramt aus.";
                case SerachLead.Ring: return "Der neue Klöppel passt. Nur der Klang schützt den Hof vor Ascheregen. Die Stille lässt die Glocke heil. Deine Wahl ist endgültig.";
                case SerachLead.ReleaseGuard: return "Der letzte Befehl. Soll der Ritter endlich ruhen oder seinen Eid dem Dorf widmen?";
                case SerachLead.Throne: return "Im roten Kronenstein spiegelt sich ein Gesicht. Willst du dich erinnern?";
                default: return UiText.T(LeadLabel(a)) + "?";
            }
        }

        private void AddHistoryTargets()
        {
            foreach (var a in HistoryLeads)
            {
                if (LeadGroup(a) != a || a >= SerachLead.Family && a < SerachLead.Office) continue;
                if (!_game.TryLocateSerachLead(a, out long x, out long z))
                {
                    if (a != SerachLead.Chronicle || !_game.CanReadBurntChronicle) continue;
                    x = ArenaSimulation.ChronicleX; z = ArenaSimulation.ChronicleZ;
                }
                string title = a == SerachLead.Office ? "Amt übernehmen" : a == SerachLead.Ring ? "Glocke" : a == SerachLead.ReleaseGuard ? "Letzter Eid" :
                    a == SerachLead.Throne ? "Kronenstein" : LeadLabel(a);
                AddWorldTarget(WorldTargetKind.History, (int)a, x, z, UiText.T(title), 1.1f);
            }
        }

        private void BeginHistory(WorldTarget target)
        {
            if (target.Kind == WorldTargetKind.History) target.Lead = (SerachLead)target.Id;
            if (target.Kind != WorldTargetKind.Serach || target.SerachQuestLine != SerachQuestLine.None) return;
            foreach (var a in HistoryLeads)
                if (a >= SerachLead.Family && a < SerachLead.Office && _game.TryLocateSerachLead(a, out _, out _))
                {
                    target.Lead = LeadGroup(a);
                    return;
                }
        }

        private void HistoryAnswers(WorldTarget target)
        {
            if (target.Pages != null)
            {
                if (target.Page + 1 < target.Pages.Length)
                    _worldAnswers.Add(("Weiter", () => target.Page++));
                return;
            }
            foreach (var a in HistoryLeads)
            {
                if (LeadGroup(a) != target.Lead) continue;
                if (a == SerachLead.Chronicle && _game.CanReadBurntChronicle && _game.Progression.HeroKnowsAshQueenName)
                {
                    _worldAnswers.Add(("Erneut lesen", () => target.Pages = LeadPages(SerachLead.Chronicle)));
                    continue;
                }
                if (!_game.TryLocateSerachLead(a, out _, out _)) continue;
                System.Action execute = () =>
                {
                    if (!_game.TryFollowSerachLead(a)) { _worldConversation = null; return; }
                    SaveCharacter();
                    target.Pages = LeadPages(a);
                    if (a == SerachLead.Slay) target.Kind = WorldTargetKind.History;
                };
                _serachQuestMutations.Add(execute);
                _worldAnswers.Add((LeadLabel(a), execute));
            }
        }
    }
}
