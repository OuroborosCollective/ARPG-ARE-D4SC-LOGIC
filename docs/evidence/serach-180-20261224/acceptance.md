# Serach Vey und die verbrannte Chronik

[Auftrag #180](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/issues/180) · [PR #866](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/pull/866) · 24.12.2026

Ausgangsrevision `c51b0a881aa838d16b3a6834b38243a6ae598b90`. Der Owner hat die Ausarbeitung und Platzierung der Logbuchentwürfe vom 7. Dezember, der Folgeentscheidungen und des Lesepults aus Magic Props bestätigt. Grundlage sind ASCHENWACHT (1).md, die sechs Kommentare zu #180 und die Beschlüsse zu #182, #189, #267 und #268.

## Spielweg und Prüfstellen

| Ort | Aktion und Grenze |
|---|---|
| Pilgerweg im Glockenhof, x 0 m, z 47 m | Das aufgeschlagene Buch zwischen den Kerzen öffnen. Erst „Chronik lesen“ schreibt einen Besuch. „Erneut lesen“ zeigt den Text ohne weiteren Eintrag. Der Name und die erste Warnung sind beide erforderlich. |
| Vorhof, z 30 m und 40 m | Werkstattbuch und Ordensbuch lesen. Bei z 24 m die drei Platten untersuchen. Nach dem Laternenabschluss und der Warnung bei Serach nachfragen. Die Platten stehen für die Wächter und sind von den Erinnerungsfunken und dem Gedenkgrab getrennt. |
| Fernstraße, Burgtor und Burg | Der Schlot erscheint als Erinnerung am Ende der Fernstraße, die Stimme als Fiebertraum am Tor. An den Thronstufen, 2,5 m vor dem Kartenpunkt `throne`, löst eine ausdrückliche Aktion den dritten Moment aus. Kein automatischer Thronwechsel. |
| Glockenhof | „Die letzte Wache“ an Spur 6 lesen. Den letzten Eid lösen oder dem Dorf widmen. Die Turmspur 7 und das Ordensbuch führen unabhängig davon zum Klöppel bei z 49 m. Er wird in der Dorfschmiede neu gegossen. Läuten, Stille und Zerstörung sind endgültige Alternativen. Nur Läuten unterdrückt den Ascheregen im Glockenhof. |
| Serach | Das Geständnis geht der persönlichen Antwort voraus. Eine positive Antwort begründet die Freundschaft. Flammenwahl und Befreiung sind eigene Schritte. Bleibt Serach Mensch und wird verschont, kann das Amt gesondert angenommen werden. Sein Tod eröffnet stattdessen das Gespräch mit dem roten Ahnengeist. Annahme der Einladung verleiht keine Clanfreundschaft. |

## Technik

- Die fachliche Prüfung folgt dem lokalen Director-Katalog für Lore/Dialog, Questdesign, NPCs, Persistenz und Tests. Das GitHub-CI prüft die Offline-Verträge. Keine Live-Beratung auf dem VPS belegt.
- `ChronicleSerach.cs` liest Ereignisse in Archivfolge. Private Erkenntnisse des Helden sind Besuche, persönliche Gespräche erfordern Serachs eigene Wahrnehmung. Der innere Forge-Datensatz lädt vor den AC22-Sektionen. Die Prüfung gegen Amtsentscheidung, Gestalt und Hofspuren erfolgt nach dem Einlesen der Sektionen. Bestehende Save-Registry, Spieldauer und Tickrate bleiben erhalten.
- Der erste Versuch scheiterte an einem unzulässigen Bezeichner. Die Archivschlüssel sind jetzt kleingeschrieben. Das Laufziel am Ritter wurde auf die nächste freie Zelle der Originalspur korrigiert. Der vorab angelegte Test schlug zunächst bereits beim Kompilieren wegen der noch fehlenden API fehl. Das ist kein Verhaltensnachweis.
- Die UI gibt genau den Tick für die ausstehende Bestätigung frei. Die Leseseite bleibt pausiert. Das deutsche Original und 89 englische Einträge verwenden die vorhandene Texttabelle.
- Wolfram bestätigte die Grenzen der vorhandenen Formel `(600 + i - j) / 10` bei ganzzahligem Jitter zwischen −150 und 150 mit 30 und 90 Sekunden. Die neue Gewichtung von 500 internen Einheiten pro gesprochenem Namen liefert vor weiteren Einflüssen 0, 5, 10 oder 15 Punkte. Die Zuordnung ist eine Ausarbeitungsentscheidung. Der Abschlussbericht wird nur einmal persönlich besprochen.

## Privates Lesepult

`Assets/Editor/EntryWorldArtBuilder.cs` ruft den Variantenbau auf. Bei einer einzigen passenden Quelle aus Magic Props erzeugt Unity das private Prefab `Assets/Resources/ARE/Visuals/Serach_Chronicle.prefab`. Bei mehreren Treffern ist die manuelle Wahl über **ARE ARPG → Art → Build Serach Chronicle from Magic Props** möglich. Ein vorhandener privater Bake bleibt beim automatischen Aufbau erhalten. Der Shader dunkelt die oberen Ränder ab und färbt den Sockel unregelmäßig moosig. Das Quellmodell bleibt unverändert.

Ohne private Dateien erscheint ein separates Ersatzpult. Sichtprüfung im privaten Projekt muss Quelle, Ausrichtung, tatsächliche Seitenränder, Fuß, Licht und Trefferfläche bestätigen. Die neue Sprachausgabe hängt von vollständigen privaten Aufnahmen ab. Die bestehende Stimme bleibt für vorhandene Zeilen erhalten.

## Grenzen

Die Core-Tests nutzen für das Umgießen einen vorbereiteten Schmiedebeleg und für den Reiseabschnitt eine vorbereitete Chroniklektüre. Die eigentliche Leseaktion wird separat in der Hofsimulation getestet. Die Erinnerungsbilder sind Textszenen. Der Ritter erhält einen gespeicherten Eidstatus. Eigenständige Kampffolgen, eine simulierte Laufbahn der Roten, der Dungeonanker und neue autonome Berufe sind keine abgenommenen Ergebnisse dieses PRs. Es gibt keinen Tablet-, APK- oder privaten Art-Nachweis.

## Ausführungsbelege

Revision `f9850646225d7e8ce974609af87fe6ad61e0f74d` wurde über GitHub für alle 21 geänderten Dateien zurückgelesen. [Core und Begleitprüfungen](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/actions/runs/51524029149) und [Test Guard](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/actions/runs/51524029115) bestanden. 37.147 deterministische Core-Assertions einschließlich Lesen vor der Begegnung, gleicher Replay-Hash, drei Glockenausgänge und zweier Lebenswege für jede Flammenwahl. Der Python-Preflight meldet 496 Tests mit einem ausgelassenen privaten Materialtest. Unity-PlayMode wird separat pro PR-Head ermittelt. Ein älterer grüner Lauf belegt die neuen Unity-Seiten nicht.


## Fortsetzung 2026-12-24

Basis main `d7a68a7f35213814f3902b95468577159a62a525`. Die reale Quelle in der privaten Unity-Cloud-Sammlung ist Blue Olive Studio, Magic Spellbook & Book Stand – Wizard Props. Die URP-Kombination Magic Book-Stand 4 enthält das offene Buch und den Ständer als verschachtelte Prefabs. Die frühere Namensprüfung ließ den tatsächlichen Paketordner nicht zu; die isoliert ausgeführte unveränderte Pfadprüfung war RED, die neue Prüfung GREEN für acht Fälle einschließlich Ablehnung des bloßen Pults, geschlossenen Buchs und Built-In-Varianten. Die entsprechenden EditMode-Fälle sind hinzugefügt, aber noch nicht nativ ausgeführt. Die Methode selbst wird in .NET geprüft, nicht Unity simuliert.

Private Quellen mit ihren Original-Metas rückgeladen: 12 abhängige Assets (24 Dateien); zwei übrige GUIDs gehören zum installierten URP-Paket. Blender importierte die beiden tatsächlichen FBX-Meshes: 44 und 504 Dreiecke. Nichts davon wird öffentlich veröffentlicht. Kein Nachweis einer gebauten oder gerenderten Unity-Chronik. Pallisade läuft mit älterem HEAD und lokalen Änderungen; keine zweite Unity-Instanz, kein Überschreiben des Editors. Director meldete Revisionsabweichung; die lokalen Katalogabteilungen Core, Quests, Lore und Prefab-Platzierung sind die Orientierung, keine Live-Beratung behauptet.

Der Core-Test stellt nur das bereits gebaute Schmiedegebäude als Vorbedingung bereit. Klöppel bergen, Aschenwacht verlassen, tatsächlich zum Dorfhaus laufen, an der Tür in die Schmiede gehen, Klöppel genau einmal gießen und durch echte Passage zurück zum Hof kehren erzeugen alle Ereignisse selbst. Nach kaltem Laden bleiben die drei Glockenausgänge exklusiv und unabhängig von Serachs Flamme. Vollständiger Core-Lauf mit authored World Forge Karten: **37.154 Assertions, Exit 0**, SHA-256 des Ausführungsprotokolls `69e3a7bc93c9faa20b94ae66e2b85a9dae429edab3940d418ece3c93402c7782`. Vorherige Läufe mit unvollständiger isolierter Eingabekopie bzw. falschem Fußpunkt bleiben als Versuche erhalten; der Endlauf enthält alle benötigten Quellen. Kein neuer PlayMode-, Build- oder Release-Nachweis; spätere native Sichtprüfung und neue Sprachausgabe sind offen.
