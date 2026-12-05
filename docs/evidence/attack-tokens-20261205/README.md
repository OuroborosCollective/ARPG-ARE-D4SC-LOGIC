# Gruppenregel: höchstens zwei Gegner schlagen zugleich (Issue #127)

Stand 5. Dezember 2026, Code-Commit `c553477` auf Main `f531b0ce`. Owner-Entscheidung vom selben Tag: Höchstens zwei Gegner schlagen gleichzeitig auf den Helden ein, die übrigen lauern im Ring und rücken nach. Das setzt aus Abschnitt 4 des Issues um: „Kein unfairer Gleichzeitigkeitspuls von drei Gegnern“.

## Regel

- Gilt nur unter Kampf v2, für Legacy-Kreaturen und Rollen-Gegner. Kampf v1 und die Sonderbegegnungen (Straßenbär, Rattler, Aschbeter) bleiben, wie sie waren.
- Vor dem Zug der Kreaturen wird jeden Tick bestimmt, wer einen Platz hat. Gespeichert wird dafür nichts: Die Plätze folgen aus Positionen, laufenden Warnungen, Abklingzeiten und dem Tick.
- Eine laufende Warnung behält ihren Platz. Der Puls des Glutwächters behält seinen eigenen Takt und belegt einen Platz, solange er angekündigt ist.
- Eine Elite, die in Reichweite auf ihre Lücke wartet, behält einen Platz. Die übrigen Plätze gehen in der Reihenfolge der Kreaturen-IDs reihum; die Reihenfolge rückt alle zwölf Ticks um eine Kreatur weiter, damit niemand ewig wartet.
- Wer keinen Platz hat, wartet 2,6 m vor dem Helden: Schildträger vor ihm, Schwarmkreaturen auf ihrer Seite, alle anderen dort, wo sie stehen. Fernkämpfer halten ihr Band und weichen weiter zurück, wenn der Held nahe kommt. Niemand geht zum Warten außer Sicht.
- Schläge, die dem Begleiter gelten, zählen nicht mit.
- Bei zwei oder weniger Anwärtern ändert sich nichts.
- Regelrevision Kampf v2: 4 → 5. Ringabstand und Takt der Reihenfolge sind Kalibrierkandidaten.

## Messung: stehender Held, 300 Ticks, Lebenspunkte jeden Tick aufgefüllt

Dasselbe Szenario auf Main und auf diesem Stand (Seed 4711, Wegwerf-Programm gegen die Core-Quellen):

| Gruppe | Größte Zahl gleichzeitiger Schläge | Ticks mit drei oder mehr | Verlorene LP | Ticks mit Treffer | Begonnene Schläge je Kreatur |
|---|---|---|---|---|---|
| Vier Ghule, Main | 4 | 85 | 2.720 | 17 | 17, 17, 17, 17 |
| Vier Ghule, Regel | 2 | 0 | 2.640 | 50 | 17, 17, 17, 17 |
| Sechs Ghule, Main | 4 | 85 | 4.080 | 34 | 17 je Kreatur |
| Sechs Ghule, Regel | 2 | 0 | 2.600 | 49 | 12, 12, 10, 11, 11, 11 |
| Raumgruppe (2 Schützen, Schild, 2 Schwarm), Main | 4 | 58 | 2.790 | 47 | 14, 14, 17, 17, 17 |
| Raumgruppe, Regel | 2 | 0 | 2.455 | 66 | 13, 13, 15, 15, 15 |
| Zwei Ghule, Main und Regel | 2 | 0 | 1.360 | 17 | 17, 17 |
| Ein Ritter, Main und Regel | 1 | 0 | 1.020 | 17 | 17 |

Lesart: Auf Main holen vier Ghule im selben Tick aus und treffen gemeinsam (17 Treffer-Ticks zu je vier Schlägen). Mit der Regel kommen dieselben Schläge in Paaren (50 Treffer-Ticks). Ab sechs Kreaturen ist der Druck gedeckelt: Es warten immer welche auf dem Ring. Bei vier Ghulen greifen die Erholungspausen von selbst ineinander; zwei Paare wechseln sich aus dem Stand ab, und der Ring ist nur am Anfang zu sehen.

## Prüfung

- Core: 26.252 Assertions. Neu in `AttackTokenTests` (20 Prüfungen): nie mehr als zwei Schläge zugleich bei vier und sechs Ghulen und bei der Raumgruppe; jede Kreatur kommt dran; Warten auf dem Ring bei sechs Ghulen; zwei Ghule unverändert (17 Treffer-Ticks, 1.360 LP); Kampf v1 unverändert (vier Schläge in einem Tick); Puls des Glutwächters im Takt und nie mehr als zwei Hiebe daneben; ein Kryptakampf und sein neu geladener Zwilling bleiben 80 Ticks im Takt; gleicher Kampf, gleiche Welt.
- Ein bestehender Testaufbau (Prolog-Krypta unter Kampf v2) ging davon aus, dass drei Kreaturen auf einem Punkt stehen bleiben; er läuft jetzt zur Beute.
- Kampfmatrix: alle 14.040 Zeilen bis auf `world_hash` identisch zu Main (Einzelgegner sind nicht betroffen). SHA-256 der neuen Datei `a1c02618…`.
- Testläufer auf 150 Raumnetz-Ebenen unter Kampf v2: auf Main und mit der Regel je 56 Ebenen geräumt, 94-mal gefallen, kein Lauf blockiert. Der Testläufer weicht nicht aus und blockt nicht; die Zahl sagt nur, dass die Regel keinen Lauf festfährt.
- Unity-Compile-Replay: Core, Runtime und PlayMode-Tests ohne Fehler. Preflight 73 (einer übersprungen), Director 86.

## Grenzen

- Kein Unity-PlayMode-, APK- oder Gerätelauf. Wie das Lauern im Bild wirkt, hat niemand gesehen.
- Die Messung ist ein stehender Held ohne Gegenwehr auf einem Seed. Sie zeigt die Richtung, keine Balance.
- Stagger/Poise, Bossphasen und waffenabhängiger Schutz aus #127 bleiben offen.
