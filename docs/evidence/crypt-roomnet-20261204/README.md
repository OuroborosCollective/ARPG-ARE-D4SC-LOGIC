# Krypta unter der Mühle als Raumnetz v2 (Issue #223)

Stand 4. Dezember 2026, Code-Commit `2dc67e8` auf Main `48dfba1d` (mit der Rollen-Taktik aus #221). Owner-Entscheidung vom selben Tag: den vorhandenen `DungeonBuilderV2` an die Krypta anschließen, Raumarten bestimmen die Gegnergruppen, alte Spielstände bleiben auf Revision 1.

## Was neu ist

- Neue Läufe (`Begin`, `NextRun`) legen jede der drei Ebenen aus `DungeonBuilderV2.BuildCompact` an: 7 bis 9 Räume, Schleifen, Schlüsselraum, Tor, Endraum und die drei Sonderräume Schrein, Falle und Schatz. `DungeonBuilderV2.Build` bleibt bytegleich.
- Die Räume liegen auf festen Plätzen desselben 13×13-Zellenrasters. Eingang im Süden und Nordsaal mit Abstieg im Norden bleiben an ihrem Ort. Riegel und Verband (Ebene II), der Rattler (Ebene III) und die Fallplatte der Mittelachse (Ebene I) bleiben erreichbar.
- Der Nordsaal ist der Endraum. Ein Tor ist sein einziger Zugang. Es öffnet, wenn der Held den Schlüssel aufnimmt, oder sobald die Ebene geräumt ist. Ein geschlossenes Tor blockiert auch Bewegung und Sicht der Kreaturen.
- Der Schrein heilt einmal je Ebene 200, so viel wie ein kleiner Heiltrank, und nur, wenn der Held verletzt ist.
- Die Fallenplatten warnen fünf Ticks (Reaktionsbudget aus #127) und treffen dann mit 40 Umgebungsschaden, so viel wie ein Ghulschlag. Takt: alle 30 Ticks.
- Der Schatzraum hat eine sichere Truhe. Eine zweite Truhe steht mit 75 % in einem gewöhnlichen Raum.
- Gegnergruppen nach Raumart, Familie Untote, höchstens acht je Ebene: Elite im Nordsaal (Ebene I–II), Schützengalerie im Schlüsselraum (zwei Fernkämpfer, ein Schild), Hinterhalt im Schatzraum (Schild, zwei Schwarm), eine Schwarmkreatur im Fallenraum, Schwarmnester in gewöhnlichen Räumen. Schrein und Eingang bleiben frei. Leben nach dem Muster von Revision 1 je Gestalt.

## Spielstand

- Dungeon-Token `3` speichert Schlüssel und Schrein je Ebene. Token `2` lädt weiter die feste erste Krypta, bytegleich.
- Gespeicherte Abklingzeiten sind jetzt je Rolle begrenzt: Ein Fernkämpfer hält 22 Ticks, Legacy-Kreaturen weiter 17.
- Beute aus der letzten Ebene akzeptiert beide Layouts; der Spielstand bindet jede Beute weiter an eine Kreatur seiner Ebene.
- Beim Bau fiel auf, dass `CryptDungeonLayout.Monster` Familie und Rolle nicht mitkopierte. Das ist behoben; Revision 1 hat ohnehin keine Rollen.

## Draufsichten

[floors.txt](floors.txt) zeigt je drei Ebenen für die Seeds 20261204 und 77 (SHA-256 `da83b99976f1e95051cbb54ef06b3cc60e304089556418cd24192843f677bff7`). Zeichen: `E` Eingang, `v` Abstieg, `T` Tor, `K` Schlüssel, `S` Schrein, `^` Fallenplatten, `C` Truhe, `L` Elite, `R` Fernkämpfer, `B` Schild, `w` Schwarm, `#` Wand. Erzeugt mit einem Wegwerf-Programm, das nur `CryptDungeonLayout.Create(seed, depth, 2)` aufruft.

## Prüfung

- Core: 26.194 Assertions. Neu in `CryptRoomNetworkTests`: 120 Seeds × 3 Ebenen auf Determinismus, Anker, Tor als einzigen Zugang, Schlüssel ohne Tor erreichbar, begehbare Story-Orte, Kreaturen, Truhen und Schrein, Gruppen; Spielstand-Rundlauf mit Token 3, altes Token 2 unverändert, manipulierte Flags abgelehnt; Schlüssel öffnet das Tor und übersteht das Speichern; Schrein wartet, heilt einmal; Falle warnt fünf Ticks und trifft nur auf ihrem Tick.
- Die bestehenden Tests, die über `CryptDungeonTests.Enter` in die Krypta gehen (Krypta, Beute, letzte Ebene), laufen jetzt über das Raumnetz, weil neue Läufe es nutzen. Ihr Wegläufer holt bei geschlossenem Tor zuerst den Schlüssel. Die Speichertests für Legacy-Kreaturen laufen über die feste erste Krypta (`EnterFixed`), wie sie alte Spielstände halten.
- Unity-Compile-Replay: MemoryForge, WorldForge.Core, Core, Runtime und PlayMode-Tests ohne Fehler. Der PlayMode-Test der Krypta holt bei geschlossenem Tor ebenfalls zuerst den Schlüssel und prüft Tor- und Schlüsselanzeige.
- Kampfmatrix auf `dd03f53`: bytegleich zu #221 (SHA-256 `884eb8d2…`). Die Arena-Begegnungen sind unberührt.
- Positions-Durchlauf (das Prüfprogramm aus dem Review von #222, auf Revision 2 umgestellt): Seeds 123, 5 und 2024, je Rolle 11.886 bis 17.254 Paare aus Held und Kreatur, 150 Ticks. Keine Kreatur pendelt, keine bleibt bei anfänglicher Sicht ohne Schlag stehen. Wer ohne Sicht beginnt und keinen Weg von höchstens drei Zellen hat, bleibt gewollt stehen (66 bis 116 Paare). Verwundete Kreaturen mit Geist fliehen und bleiben dann stehen. Der erste Durchlauf zeigte tausende Stillstände; sie kamen daher, dass das Prüfprogramm eine Welt für alle Paare wiederverwendete und der Held auf den neuen Fallenplatten starb. Mit zurückgesetzten Lebenspunkten je Paar verschwanden sie.
- Die drei Regressionsfälle aus dem Review von #222 laufen auf der festen ersten Krypta (`EnterFixed`), auf deren Koordinaten sie gefunden wurden.

## Unabhängiges Review

Ein eigener Agent prüfte den Stand `969ca4d` (Codex am Nutzungslimit, CodeRabbit rate-limitiert): 4000 Seeds × 3 Ebenen auf Erreichbarkeit, 400 vollständige Drei-Ebenen-Läufe mit Laden nach jedem Tick, Zwillingsläufe mit Neuladen, 35.000 manipulierte Tokens. Keinen im Spiel erreichbaren Softlock oder Speicherfehler. Gefunden und behoben:

- Ein manipulierter Spielstand konnte den Helden bei geschlossenem Tor in den Nordsaal setzen; er wäre dort eingesperrt gewesen. Solche Stände werden jetzt abgelehnt (`BehindClosedGate`). Ein bestehender Testaufbau hatte genau diesen Zustand gebaut; er nimmt jetzt den Schlüssel.
- Wald- und Reisespielstände prüften Abklingzeiten noch gegen die alte Grenze; sie nutzen jetzt die Rollen-Grenze (heute ohne Wirkung, dort gibt es keine Rollen-Kreaturen).
- Auf Ebene III nannte der Zieltext den Schlüssel nicht; jetzt nennt er Schlüssel und Rattler.
- Testlücken: Kreatur im geschlossenen Tor, Torsperre für den ganzen Körper, Erreichbarkeit aller Kreaturen, Truhen, Schrein und Falle, und ein Wegläufer, der bei unerreichbarem Schlüssel endlos rekursiert hätte. Die beiden neuen Speicher-Tests werden ohne ihre Korrektur rot.

## Grenzen

- Kein Unity-PlayMode-, APK- oder Gerätelauf. Ob Tor, Schlüssel, Schreinleuchten und Fallenwarnung im Bild gut lesbar sind, hat niemand gesehen. Sie sind schlichte Formen aus dem vorhandenen Bestand.
- Fallentakt (30 Ticks) und Gruppengrößen sind Kalibrierkandidaten.
- Laufende Läufe aus alten Spielständen bleiben bis zum nächsten neuen Lauf in der festen Krypta.
