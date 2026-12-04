---
run_id: "ASHEN-105"
task_id: "PM-001"
producer: pm
status: draft
revision: 1
---

# Bestand und Prüfpunkte

## Existing patterns

Git-Basis des privaten Haupteditors ist `dee256d3649250b6b1af82b335dfbeb154a99955` mit privaten Ergänzungen. Das regionale Reisegraph-Modell `Assets/Scripts/Core/RegionNetwork.cs` hat den SHA-256 `9fbc6af45010d86fc40aa52e1fe3d615c384af92866a2b1091657969055b46aa`. Die Komposition der prozeduralen Wege in `JourneyLayout.cs` hat `148cb3627d8039aad9073394dcb3685a869893ed3e0e9aa8b59e27f63fad4d75`. Die bisherige Zuordnung der Horizontkulissen in `WorldHorizonSite.cs` hat `f7a51c79ccd4bf1e6282e412ce4a7610b8044235797ddcd260fbf8e87940f039`.

Der Weg über Aschengrenze, Aschestraße und Mühle verzweigt bei der Mühle nordwestlich in den Wald. Vom Wald führt der westliche Ausgang bei (−36, 0) m zur Bärenhöhle, der nördliche bei (0, 48) m nach Aschenzoll und der südliche bei (0, −48) m zur Mühle. Die Vorwärts- und Rückkehranker der prozeduralen Nebenhöhle stammen aus dem geladenen Weltplan. Die bisherige Kulissenauswahl kennt Innengebiets-IDs für Speicher, verborgene Krypta, Rattlernest, Bärenhöhle und beide prozeduralen Untergrundsysteme. Im vorhandenen regionalen Reisegraph enden die gespeicherten Gebietskennungen bei „Reise jenseits Aschenzoll“. Für Rotwellen und Schloss wird deshalb die neu implementierte, im Spiel erreichte Verbindung geprüft.

## Affected applications

Unity-Client für Android und seine bestehende lokale C#-Simulation. Das verfügbare Privatmaterial für Schlossbau und Dorfgestaltung liegt im geschützten Editorprojekt.

## Delivery risks

Ein auf den Spieler gedrehter Horizont, ein voller Tageszyklus, Gegner im sicheren Dorf oder ein Gegner unmittelbar am Rückkehrpunkt können auf Standbildern unentdeckt bleiben. Die räumlichen Prüfungen brauchen Kameradrehung, Ortswechsel, Rückkehr und Reladen. Kampfbelege brauchen vorab berechnete Budgets sowie vollständige echte Begegnungen. Ein Klick in die Szenenauswahl ersetzt den Hin- und Rückweg durch beide Schlossseiten nicht.
