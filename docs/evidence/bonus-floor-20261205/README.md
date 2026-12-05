# Bonus-Etage der Krypta unter der Mühle (Issue #188, erster Teil)

Stand 5. Dezember 2026, Code-Commit `39012c8` auf Main `b989539c`. Owner-Entscheidung vom selben Tag: Bonus-Etage in der Krypta unter der Mühle, 12 % pro neuem Lauf, nach acht Läufen ohne Bonus-Etage sicher.

## Regel im Generator

- Beim Anlegen eines Raumnetz-Laufs (`CryptDungeonState.Begin`, `NextRun`) fällt die Entscheidung `DecideBonus`: Bonus, wenn der Zähler `RunsWithoutBonus` acht erreicht hat, sonst mit 12 % aus einem eigenen, an den Lauf-Seed gebundenen Zufallsstrom. Ein Bonuslauf setzt den Zähler auf 0, jeder andere zählt ihn hoch.
- „Ohne Fund“ heißt hier: ein Lauf ohne erzeugte Bonus-Etage. Ob der Held die vierte Etage betritt, ändert den Zähler nicht.
- Die Entscheidung wird gespeichert (Dungeon-Token `4`, Felder 9 und 10) und beim Laden nie neu ausgewürfelt. Läufe der festen ersten Krypta (Token `2`) und Raumnetz-Läufe aus Token `3` haben keine Bonus-Etage.

Gemessen über 20.000 Läufe eines Seeds: 3.442 Bonusläufe (17,2 % mit Garantie), gewürfelte Quote 11,45 % (Soll 12 %), längste Folge ohne Bonus-Etage acht Läufe.

## Im Spiel

- Ist die Ebene III geräumt und der Rattler besiegt, öffnet im Norden ein weiterer Abstieg. Der Zieltext nennt ihn, sobald das Brandmal untersucht ist.
- Ebene IV ist ein Raumnetz wie die anderen Ebenen, mit Schlüssel, Tor, Schrein, Falle, Schatzraum und Gegnergruppen. Im Nordsaal steht der vorhandene Glutwächter (Gestalt 3, 2.800 Leben wie in Kapitel 2) mit seinem Pulsangriff.
- Am Nordende des Saals steht sein Sockel. Die Aktion „AM SOCKEL: Inschrift lesen“ zeigt: „Ein Sockel mit achtkantigem Einlass. Die Inschrift endet: "Denn einst waren es vier."“ Das Lesen wird je Lauf gespeichert.
- Ebene IV gehört zum Kapitelzustand 6 wie Ebene I und II. Der Rattler (Kapitelzustand 7) wird dort nicht mitgeführt. Der Rückweg führt über Ebene III in den Speicher.

## Prüfung

- Core: 26.211 Assertions. Neu in `BonusFloorTests` (17 Prüfungen): Garantie und Quote über 20.000 Läufe, reproduzierbare Folge, Ebene IV mit Glutwächter, Sockel und begehbaren Spawns über 60 Seeds, kein Abstieg ohne Bonuslauf, Abstieg nach dem Rattler, Speichern und Laden auf Ebene III und IV, Sockel nur aus der Nähe, Text mit Einlass und Schlusszeile, gespeichertes Lesen, angekündigter Puls des Glutwächters, Token 3 ohne Bonus-Etage, gefälschte Zähler abgelehnt.
- Unity-Compile-Replay: Core, Runtime und PlayMode-Tests ohne Fehler.
- Kampfmatrix bytegleich zu main (SHA-256 `884eb8d2…`); der Puls gilt nur auf der Bonus-Etage zusätzlich.

## Offen und nicht Teil dieses Schritts

- Für #186: übriger Reimtext, Kronenstein, Einsetzen in den Sockel, Wiedererweckung und Begleiter, Verhalten nach dem Königsieg und in NG+.
- Für #189: Rückkehranker zum gefundenen Ort.
- Kein Unity-PlayMode-, APK- oder Gerätelauf. Sockel und Abstieg sind schlichte Formen aus dem vorhandenen Bestand.
