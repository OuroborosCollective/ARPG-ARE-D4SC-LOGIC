using UnityEngine;
using UnityEngine.UI;

namespace AreArpg.UnityClient
{
    public sealed partial class ArenaRuntime
    {
        // The plates are illustrations. Opening a page reveals no map or quest state.
        private int _waybookPage = -1;
        private const string WaybookArt = "ARE/Waybook/";

        private readonly struct WaybookEntry
        {
            public readonly string Art, TitleDe, TitleEn, AdviceDe, AdviceEn;
            public WaybookEntry(string art, string titleDe, string titleEn, string adviceDe, string adviceEn)
            {
                Art = art;
                TitleDe = titleDe;
                TitleEn = titleEn;
                AdviceDe = adviceDe;
                AdviceEn = adviceEn;
            }
        }

        private static readonly WaybookEntry[] FieldNotes =
        {
            new WaybookEntry("Scholar", "Wo der Faden abreißt", "Picking up the thread",
                "Die Asche deckt die Spuren auf der Straße zu. Im Aufgabenbuch bleiben sie stehen. Lies nach einer Pause zuerst die letzte Nachricht und dann dein Ziel.",
                "Ash buries the tracks on the road. Your journal keeps them. When you return, read the last message first, then check your objective."),
            new WaybookEntry("SamuraiWarrior", "Eine Handbreit Platz", "One step to spare",
                "Wenn ein Gegner zum Schlag ausholt, schau auf den Boden hinter dir. Eine freie Seite ist mehr wert als ein zweiter Hieb vor einer Mauer.",
                "When a foe winds up, check the ground behind you. An open flank is worth more than a second blow with your back to a wall."),
            new WaybookEntry("Hunter", "Zu zweit auf der Straße", "Two on the road",
                "Öffne das Inventar, bevor du mit dem Jäger aufbrichst. An der ausgewählten Waffe siehst du, ob du sie ihm geben oder von ihm zurücknehmen kannst.",
                "Open your pack before setting out with the hunter. Select a weapon to see if you can lend it to him or take it back."),
            new WaybookEntry("Huntress", "Der Waldrand", "The edge of the wood",
                "Merke dir an der alten Mühle den Abzweig zum Waldweg. Wer dort weiterzieht, kann zur Bärenhöhle oder zum Aschenzoll gelangen. Prüfe vor dem Aufbruch dein Ziel.",
                "Remember the turn towards the forest at the old mill. The path leads on to the bear cave and the ash toll. Check your destination before leaving."),
            new WaybookEntry("LittleDemon", "Eine letzte Ration", "The last ration",
                "Hör Ilyan, Mara und Dorn zu, ehe du über die Vorräte entscheidest. Was dem einen durch die Nacht hilft, fehlt am nächsten Morgen vielleicht einem anderen.",
                "Hear Ilyan, Mara and Dorn out before you decide what to do with the food. What gets one person through the night may be missed by another at dawn."),
            new WaybookEntry("SkullBearer", "Mit leeren Händen", "Empty hands",
                "Nach einem Kampf lohnt sich der Blick zurück. Prüfe, was die Gefallenen hinterlassen haben, und sieh im Inventar nach, was du wirklich trägst.",
                "Look back after a fight. Check what the fallen left behind, then open your pack to see what you actually have equipped."),
            new WaybookEntry("InfernalDeathKnight", "Schweres Eisen", "Heavy iron",
                "Ein neuer Fund ersetzt deine Ausrüstung erst, wenn du ihn anlegst. Wähle das Stück im Inventar und vergleiche deine Werte vor dem nächsten Kampf.",
                "A new find only replaces your gear when you equip it. Select the piece in your pack and compare your stats before the next fight."),
            new WaybookEntry("HellbornWarlord", "Die Engstelle", "The narrow way",
                "Bleib beim ersten Gegner, wenn mehrere hinter ihm stehen. Lockst du den ganzen Saal zu dir, wird selbst ein breites Tor zu eng zum Ausweichen.",
                "Keep your attention on the first foe when others stand behind it. Draw the whole hall into the fight and even a wide gate can leave too little room to dodge."),
            new WaybookEntry("InfernalDestroyer", "Der Rückweg", "The way back",
                "Behalte in einer Höhle den letzten Durchgang im Blick. Präge dir vor dem Abstieg ein, auf welcher Seite der Kammer du angekommen bist.",
                "Keep the last passage in sight underground. Before you descend, remember which side of the chamber you came in on."),
            new WaybookEntry("InfernalArchmage", "Durch die Glut", "Through the embers",
                "Wenn Funken die Sicht auf den Boden verdecken, reduziere die Effekte in den Einstellungen. Achte beim nächsten Angriff auf die Bewegung der Gegner.",
                "If sparks obscure the ground, reduce effects in the settings. Watch the enemy's movements as the next attack begins."),
            new WaybookEntry("InfernalVoidheart", "Stimmen im Wind", "Voices in the wind",
                "Dreh die Musik leiser und lass die Stimmen hörbar. Ein Gespräch im Dorf kann dir den nächsten Schritt verraten, ehe du die Straße wieder betrittst.",
                "Turn down the music and keep voices audible. A conversation in the village can tell you your next step before you set foot on the road again."),
            new WaybookEntry("InfernalKing", "Was von uns bleibt", "What remains",
                "In der Aschenchronik kannst du deinen Weg nachlesen. Unter Filme findest du die bereits freigeschalteten Erinnerungen. Dieses Wegbuch verrät dir ihren Ausgang nicht.",
                "Retrace your journey in the Ash Chronicle. Films holds the memories you have unlocked. This guide leaves their endings to you.")
        };

        private void ShowWaybookPage(int page)
        {
            _waybookPage = page;
            BuildMenu();
        }

        private void BuildWaybook(RectTransform body, Vector2 size)
        {
            int index = _waybookPage, count = FieldNotes.Length;
            var note = FieldNotes[index];
            bool en = UiText.English;
            var panel = AshenUiTheme.Frame("FieldNotes", body, new Rect(Vector2.zero, size)).transform;
            var paper = Resources.Load<Texture2D>(WaybookArt + "Paper");
            if (paper != null)
            {
                var page = AshenUiTheme.Node("WaybookPaper", panel).gameObject.AddComponent<RawImage>();
                page.texture = paper;
                page.raycastTarget = false;
                AshenUiTheme.Stretch(page.rectTransform, 8f);
            }
            float height = Mathf.Min(400f, size.y - 36f, size.x * .43f);
            float width = height * .8f;
            float x = 26f;
            var plate = AshenUiTheme.Node("WaybookPlate", panel).gameObject.AddComponent<RawImage>();
            plate.texture = Resources.Load<Texture2D>(WaybookArt + note.Art);
            plate.raycastTarget = false;
            plate.enabled = plate.texture != null;
            if (plate.enabled)
            {
                float y = (size.y - height) * .5f;
                AshenUiTheme.Place(plate.rectTransform, new Rect(18f, y, width, height));
                var trim = AshenUiTheme.Image("GiltEdge", panel, AshenUiTheme.Bar, AshenUiTheme.Bronze, false);
                AshenUiTheme.Place(trim.rectTransform, new Rect(width + 20f, y, 2f, height));
                x = width + 44f;
            }

            float column = size.x - x - 24f;
            var number = AshenUiTheme.Label("Folio", panel, 14, AshenUiTheme.Bronze, TextAnchor.MiddleLeft, FontStyle.Bold);
            number.text = (en ? "FIELD GUIDE" : "WEGBUCH") + "     " + (index + 1).ToString("00") + "  /  " + count;
            AshenUiTheme.Place(number.rectTransform, new Rect(x, 20f, column, 24f));
            var title = AshenUiTheme.Label("WaybookTitle", panel, 25, AshenUiTheme.Parchment, TextAnchor.MiddleLeft, FontStyle.Bold);
            title.text = en ? note.TitleEn : note.TitleDe;
            AshenUiTheme.Place(title.rectTransform, new Rect(x, 48f, column, 54f));
            var rule = AshenUiTheme.Image("GiltRule", panel, AshenUiTheme.Bar, AshenUiTheme.BronzeDim, false);
            AshenUiTheme.Place(rule.rectTransform, new Rect(x, 109f, column, 2f));
            var hint = AshenUiTheme.Label("WaybookHint", panel, 18, AshenUiTheme.Parchment, TextAnchor.UpperLeft);
            hint.text = en ? note.AdviceEn : note.AdviceDe;
            hint.lineSpacing = 1.16f;
            AshenUiTheme.Place(hint.rectTransform, new Rect(x, 132f, column, size.y - 208f));
            float bw = Mathf.Min(136f, (column - 16f) / 3f), top = size.y - 62f;
            AshenUiTheme.MenuButton("WaybookBack", panel, new Rect(x, top, bw, 44f),
                en ? "QUESTS" : "AUFGABEN", () => ShowWaybookPage(-1), fontSize: 14);
            AshenUiTheme.MenuButton("WaybookPrev", panel, new Rect(x + column - bw * 2f - 8f, top, bw, 44f),
                en ? "PREVIOUS" : "ZURÜCK", () => ShowWaybookPage((index + count - 1) % count), fontSize: 14);
            AshenUiTheme.MenuButton("WaybookNext", panel, new Rect(x + column - bw, top, bw, 44f),
                en ? "NEXT" : "WEITER", () => ShowWaybookPage((index + 1) % count), new Color(.55f, .32f, .12f), 14);
        }
    }
}

