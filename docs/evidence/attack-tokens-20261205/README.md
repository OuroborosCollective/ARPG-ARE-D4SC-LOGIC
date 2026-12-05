# Gruppenregel: höchstens zwei Gegner schlagen zugleich (Issue #127)

Stand 5. Dezember 2026, Code-Commits `c553477` und `c3ab2e8` (Review-Runde) auf Main `f531b0ce`. Owner-Entscheidung vom selben Tag: Höchstens zwei Gegner schlagen gleichzeitig auf den Helden ein, die übrigen lauern im Ring und rücken nach. Das setzt aus Abschnitt 4 des Issues um: „Kein unfairer Gleichzeitigkeitspuls von drei Gegnern“.

## Regel

- Gilt nur unter Kampf v2, für Legacy-Kreaturen und Rollen-Gegner. Kampf v1 und die Sonderbegegnungen (Straßenbär, Rattler, Aschbeter) bleiben, wie sie waren.
- Im Kampf ist, wer lebt, den Helden sieht, höchstens 14 m entfernt ist und es auf ihn abgesehen hat. Wer wartet oder flieht oder den Begleiter als näheres Ziel hat, zählt nicht.
- Stehen mehr als zwei Kreaturen im Kampf, gibt es Züge. Die Kreaturen stehen in der Reihenfolge ihrer IDs; zwei Nachbarn sind am Zug. Alle sechs Ticks rückt der Zug um eine Kreatur weiter. Jede ist also zwölf Ticks lang am Zug und wartet dann, bis die Runde wieder bei ihr ist.
- Wer am Zug ist, tritt heran und schlägt zu, sobald ein Platz frei ist. Es gibt zwei Plätze. Eine laufende Warnung behält ihren Platz, auch wenn der Zug weitergerückt ist.
- Der Puls des Glutwächters braucht einen Platz wie jede Warnung. Ist er fällig, bekommt er den nächsten freien Platz vor allen anderen. Er verspätet sich um etwa eine laufende Warnung; im ungünstigsten gemessenen Fall um 13 Ticks.
- Wer nicht am Zug ist, wartet 2,6 m vor dem Helden auf dem Ring: Schildträger vor ihm, Schwarmkreaturen auf ihrer Seite, alle anderen dort, wo sie stehen. Nach dem Schlag steht eine Kreatur ihre Erholung ab und geht dann auf den Ring zurück. Fernkämpfer halten ihr Band, rücken aus der Ferne bis auf Schussweite auf und weichen weiter zurück, wenn der Held nahe kommt. Niemand geht zum Warten außer Sicht.
- Eine Elite wartet in Gruppen nicht auf ihre Lücke: Ist sie am Zug, schlägt sie zu. Allein oder zu zweit wartet sie wie bisher.
- Schläge, die dem Begleiter gelten, zählen nicht mit.
- Gespeichert wird dafür nichts. Die Züge folgen aus dem Tick und daraus, wer im Kampf ist; die Plätze aus den laufenden Warnungen.
- Bei zwei oder weniger Kreaturen im Kampf ändert sich nichts.
- Regelrevision Kampf v2: 4 → 5. Ringabstand (2,6 m) und Zugdauer (sechs Ticks) sind Kalibrierkandidaten.

## Messung: stehender Held, 300 Ticks, Lebenspunkte jeden Tick aufgefüllt

Dasselbe Szenario auf Main und auf diesem Stand (Seed 4711, Wegwerf-Programm gegen die Core-Quellen):

| Gruppe | Größte Zahl gleichzeitiger Warnungen | Ticks mit drei oder mehr | Verlorene LP | Ticks mit Treffer | Begonnene Schläge je Kreatur |
|---|---|---|---|---|---|
| Vier Ghule, Main | 4 | 85 | 2.720 | 17 | 17, 17, 17, 17 |
| Vier Ghule, Regel | 2 | 0 | 1.920 | 48 | 12, 12, 13, 12 |
| Sechs Ghule, Main | 4 | 85 | 4.080 | 34 | 17 je Kreatur |
| Sechs Ghule, Regel | 2 | 0 | 1.880 | 47 | 8 je Kreatur |
| Raumgruppe (2 Schützen, Schild, 2 Schwarm), Main | 4 | 58 | 2.790 | 47 | 14, 14, 17, 17, 17 |
| Raumgruppe, Regel | 2 | 0 | 1.750 | 48 | 11, 11, 9, 10, 10 |
| Zwei Ghule, Main und Regel | 2 | 0 | 1.360 | 17 | 17, 17 |
| Ein Ritter, Main und Regel | 1 | 0 | 1.020 | 17 | 17 |

Lesart: Auf Main holen vier Ghule im selben Tick aus und treffen gemeinsam, 17-mal mit je vier Schlägen. Mit der Regel kommt alle sechs Ticks eine Kreatur an den Zug; die Treffer verteilen sich auf 48 Ticks, meist einzeln, manchmal zu zweit. Eine Gruppe ab drei Kreaturen nimmt dem stehenden Helden etwa das 1,4-Fache dessen, was zwei Ghule nehmen, und das wächst mit der Gruppengröße nicht weiter. Vorher wuchs es mit jeder Kreatur.

Gerechtigkeit über 1.500 Ticks (aus den Core-Tests): sechs Ghule am Helden und zehn unbeteiligte in 30 m Entfernung 41 bis 42 Schläge je Kreatur, längste Pause 36 Ticks; acht und acht 31 bis 32, längste Pause 48; fünf und elf 49 bis 50; drei Eliten 81 bis 82. Keine Kreatur trat heran und ging ohne Schlag wieder.

## Prüfung

- Core: 26.268 Assertions. In `AttackTokenTests`: nie mehr als zwei Warnungen zugleich, der Puls eingeschlossen, bei vier und sechs Ghulen, bei der Raumgruppe und im Glutwächter-Kampf; ein fälliger Puls kommt nicht auf zwei frische Hiebe obendrauf und bekommt den Platz zuerst; jede Kreatur kommt dran; gerechte Züge, kurze Pausen und kein Hinein-und-Hinaus in drei Gruppengrößen; drei Eliten gleich oft; Warten auf dem Ring; zwei Ghule unverändert (17 Treffer-Ticks, 1.360 LP); Kampf v1 unverändert; ein Kryptakampf und sein neu geladener Zwilling bleiben 80 Ticks im Takt; gleicher Kampf, gleiche Welt.
- Ein bestehender Testaufbau (Prolog-Krypta unter Kampf v2) ging davon aus, dass drei Kreaturen auf einem Punkt stehen bleiben; er läuft jetzt zur Beute.
- Kampfmatrix: alle 14.040 Zeilen bis auf `world_hash` identisch zu Main (Einzelgegner sind nicht betroffen). SHA-256 der neuen Datei `a1c02618…`.
- Testläufer auf 150 Raumnetz-Ebenen unter Kampf v2: Main räumt 56 Ebenen und fällt 94-mal, mit der Regel 50 und 100; kein Lauf blockiert. Der Testläufer bleibt stehen, sobald ein Gegner näher als 4 m ist, weicht nicht aus und blockt nicht. Gegen Gegner, die auf 2,6 m warten, dauert sein Kampf länger. Die Zahl sagt, dass die Regel keinen Lauf festfährt; ein Balance-Urteil ist sie nicht.
- Unity-Compile-Replay: Core, Runtime und PlayMode-Tests ohne Fehler. Preflight 73 (einer übersprungen), Director 86.

## Reviews

CodeRabbit, Codex und ein eigener Review-Agent prüften `c553477`. Die Obergrenze hielt in rund 240.000 geprüften Ticks; behoben in `c3ab2e8`, jeder Punkt zuerst rot:

- Der Puls des Glutwächters konnte als dritte Warnung dazukommen. Er braucht jetzt einen Platz und bekommt ihn zuerst.
- Die erste Fassung vergab Plätze reihum über alle lebenden Kreaturen und nach der Uhr. Unbeteiligte Kreaturen verbrauchten Plätze in der Reihenfolge, hohe IDs kamen selten dran (21 gegen 77 Schläge), und eine Kreatur konnte herantreten, ihren Platz verlieren und wieder gehen (342-mal in 1.500 Ticks). Jetzt gelten feste Züge unter den Kreaturen im Kampf.
- Zwei Eliten behielten beide Plätze für immer. In Gruppen schlägt eine Elite jetzt in ihrem Zug zu.
- Zwei Testaussagen konnten nicht scheitern; sie sind ersetzt.
- Zweite Codex-Runde: Fällt der Begleiter mitten im Tick, ging eine Kreatur, die ihn als Ziel hatte, ohne Zug auf den Helden los und begann eine dritte Warnung. Jeder Schlagbeginn prüft jetzt selbst, ob ein Platz frei ist.

Ein zweites unabhängiges Review auf dem umgebauten Stand fand keinen Verstoß gegen die Obergrenze in rund einer Million Ticks (Krypta, Bonus-Etage, Jäger-Krypta, Kapitel 2, zufällige Arenakämpfe), keine Abweichung zwischen weitergespieltem und neu geladenem Kampf und für zwei oder weniger Kreaturen sowie Kampf v1 dieselbe Zustandsfolge wie Main. Behoben nach seinem Hinweis: Ein wartender Fernkämpfer in der Ferne rückte nicht auf; sein erster Pfeil kam nach 97 statt 26 Ticks.

## Grenzen

- Langsame Kreaturen (Gestalt 2, 2,3 m/s, neun Warn-Ticks) schaffen nicht jeden Zug: In einer Gruppe aus fünf solchen kam die langsamste auf 73 % der Schläge der schnellsten. Ghule und Ritter liegen bei 98 % und mehr.
- Warnungen des Straßenbären, des Rattlers und feindlicher Dorfbewohner zählen nicht zu den zwei Plätzen; diese Begegnungen haben ihre eigenen Regeln.

- Kein Unity-PlayMode-, APK- oder Gerätelauf. Wie das Lauern im Bild wirkt, hat niemand gesehen.
- Die Messung ist ein stehender Held ohne Gegenwehr auf einem Seed. Sie zeigt die Richtung, keine Balance.
- Die Regel begrenzt, wie viele Schläge zugleich angekündigt sind, und über die Zugdauer auch den Druck einer Gruppe. Ob Gruppen damit zu leicht werden, muss ein Spieltest zeigen.
- Stagger/Poise, Bossphasen und waffenabhängiger Schutz aus #127 bleiben offen.
