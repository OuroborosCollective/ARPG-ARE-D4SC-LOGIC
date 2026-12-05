# Bonus-Etage der Krypta unter der Mühle (Issue #188, erster Teil)

Stand 5. Dezember 2026, Code-Commits `39012c8`, `0e222b6` und die zweite Review-Runde auf Main `617655df`. Owner-Entscheidung vom selben Tag: Bonus-Etage in der Krypta unter der Mühle, 12 % pro neuem Lauf, nach acht Läufen ohne Bonus-Etage sicher.

## Regel im Generator

- Beim Anlegen eines Raumnetz-Laufs (`CryptDungeonState.Begin`, `NextRun`) fällt die Entscheidung `DecideBonus`: Bonus, wenn der Zähler `RunsWithoutBonus` acht erreicht hat, sonst mit 12 % aus einem eigenen, an den Lauf-Seed gebundenen Zufallsstrom.
- Der Zähler zählt **durchgespielte Läufe ohne Fund**: Ein Lauf zählt, wenn der Rattler in ihm gefallen ist. Betreten und Verlassen zählt nicht. Erreicht der Held die vierte Etage, fällt der Zähler auf 0. Eine Bonus-Etage, die erzeugt, aber nicht erreicht wurde, verbraucht die Garantie nicht; der nächste Lauf hat sie wieder.
- Diese Auslegung von „nach acht Läufen ohne Fund“ habe ich nach dem Review gewählt, weil sonst achtmal Betreten und Verlassen die Garantie erschleicht. Der Owner kann sie ändern.
- Die Entscheidung wird gespeichert (Dungeon-Token `4`, Felder 9 und 10) und beim Laden nie neu ausgewürfelt. Läufe der festen ersten Krypta (Token `2`) und Raumnetz-Läufe aus Token `3` haben keine Bonus-Etage; ihr Zähler beginnt bei 0.

Gemessen über 20.000 durchgespielte Läufe eines Seeds: 3.442 Bonusläufe (17,2 % mit Garantie), gewürfelte Quote 11,45 % (Soll 12 %), längste Folge ohne Bonus-Etage acht Läufe.

## Im Spiel

- Ist die Ebene III geräumt und der Rattler besiegt, öffnet im Norden ein weiterer Abstieg. Der Zieltext nennt ihn, sobald das Brandmal untersucht ist.
- Ebene IV ist ein Raumnetz wie die anderen Ebenen, mit Schlüssel, Tor, Schrein, Falle, Schatzraum und Gegnergruppen. Im Nordsaal steht der vorhandene Glutwächter (Gestalt 3, 2.800 Leben wie in Kapitel 2) mit seinem Pulsangriff.
- Am Nordende des Saals steht sein Sockel. Die Aktion „AM SOCKEL: Inschrift lesen“ zeigt: „Ein Sockel mit achtkantigem Einlass. Die Inschrift endet: "Denn einst waren es vier."“ Das Lesen wird je Lauf gespeichert.
- Ebene IV gehört zum Kapitelzustand 6 wie Ebene I und II. Der Rattler (Kapitelzustand 7) wird dort nicht mitgeführt. Der Rückweg führt über Ebene III in den Speicher; der Held kommt dort von Norden an, der Rattler bleibt besiegt.
- Ein folgender Jäger kommt mit auf Ebene IV.
- Unter Beute-Revision 4 bleibt die „letzte Krypta“ Ebene III: Der Rattler lässt die königliche Beute fallen, der Glutwächter gewöhnliche Boss-Beute.

## Prüfung

- Core: 26.239 Assertions. Neu in `BonusFloorTests` (44 Prüfungen, mit den Regressionsfällen aus den Reviews): Garantie und Quote über 20.000 Läufe, reproduzierbare Folge, Ebene IV mit Glutwächter, Sockel und begehbaren Spawns über 60 Seeds, kein Abstieg ohne Bonuslauf, Abstieg nach dem Rattler, Speichern und Laden auf Ebene III und IV, Sockel nur aus der Nähe, Text mit Einlass und Schlusszeile, gespeichertes Lesen, angekündigter Puls des Glutwächters, Token 3 ohne Bonus-Etage, gefälschte Zähler abgelehnt.
- Unity-Compile-Replay: Core, Runtime und PlayMode-Tests ohne Fehler.
- Kampfmatrix bytegleich zu main (SHA-256 `884eb8d2…`); der Puls gilt nur auf der Bonus-Etage zusätzlich.

## Reviews

Codex, CodeRabbit und ein eigener Review-Agent prüften `39012c8`. Die Tests waren grün, obwohl drei Wege den Spielstand brachen; sie gingen diese Wege nicht. `0e222b6` behebt alles, jeder Punkt war zuerst rot:

- **Aufstieg von Ebene IV:** Der Held kam von Norden auf der Rattler-Ebene an; das lehnte der Lader ab. Der Spielstand war danach unlesbar und kein Durchgang mehr nutzbar. Jetzt für Bonusläufe mit freigeschalteter vierter Etage erlaubt.
- **Spielstände mit Token 3:** luden, aber ihr nächster Speicherstand nicht mehr. Der Zähler beginnt für sie bei 0 und wird so angenommen.
- **Jäger als Begleiter auf Ebene IV:** Der Begleiter-Spielstand erlaubte höchstens Tiefe 3. Die Grenze folgt jetzt der Etagenzahl des Laufs.
- **Lücken gegen manipulierte Stände:** Ebene IV ohne besiegten Rattler, Beute von Ebene IV außerhalb der Zähl- und Besitzprüfungen, zu hoher Garantie-Zähler. Alle Prüfungen gelten jetzt für jede Etage.
- **Sockel:** Jedes erneute Lesen hängte ein Erinnerungsereignis an. Nur das erste Lesen gilt als Tat; danach zeigt der Sockel nur noch den Text.
- **Kampf-v2-Umstellung:** kürzte die gespeicherten Abklingzeiten von Ebene IV nicht mit.

Die Prüfprogramme des Reviewers bestehen auf dem korrigierten Stand: Aufstieg und Wiederabstieg, Token-3-Stand nach erneutem Speichern, Begleiter auf Ebene IV, 50-mal Lesen ergibt ein Ereignis, manipulierte Stände abgelehnt.

Zweite Runde: Codex prüfte die Korrekturen und fand zwei weitere Punkte, beide behoben und zuerst rot:

- **Gefallener Jäger auf Ebene IV:** Er behält seinen Ort; hatte der nächste Lauf nur drei Etagen, lehnte der Lader den Spielstand ab. Die Tiefengrenze des Begleiters hängt nicht mehr am aktuellen Lauf.
- **Puls des Glutwächters:** Laufende Warnung und Abklingzeit gingen beim Speichern verloren; nach dem Laden war ein angekündigter Puls weg und ein abklingender sofort wieder bereit. Token 4 speichert für den Glutwächter beides. Ein Zwillingslauf (weiterspielen und neu laden) bleibt unter Kampf v1 und v2 Tick für Tick gleich; eine Warnung, die nicht zu ihrer Abklingzeit passt, wird abgelehnt.

## Offen und nicht Teil dieses Schritts

- Für #186: übriger Reimtext, Kronenstein, Einsetzen in den Sockel, Wiedererweckung und Begleiter, Verhalten nach dem Königsieg und in NG+.
- Für #189: Rückkehranker zum gefundenen Ort.
- Kein Unity-PlayMode-, APK- oder Gerätelauf. Sockel und Abstieg sind schlichte Formen aus dem vorhandenen Bestand.
