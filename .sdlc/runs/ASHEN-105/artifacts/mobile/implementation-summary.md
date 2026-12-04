---
run_id: ASHEN-105
task_id: MOB-001
producer: frontend
status: reviewed
revision: 1
---

# Dauernacht und Reise zur Klippenburg

Der private Haupteditor enthält den Weltumbau im Merge `0a7f00a0f1f4f67649633a9c0c8de6e383eccee6`. Der direkte Folgecommit `ae1db89f75d05f0c667a91bf295d41c108ec1335` vervollständigt Unity-Metadaten. Die fachliche Ausgangsbasis war `dee256d3649250b6b1af82b335dfbeb154a99955` einschließlich des gesicherten privaten Arbeitsstandes.

| Kriterien | Ausgeführte Beobachtung |
| --- | --- |
| AC-001 und AC-002 | Die Spielkamera durchlief Krypta, Hof, Schlossroute und geschlossenen Saal. Der Procedural-Cave-Test prüfte den Untergrund beim echten Gebietswechsel. Zwei geometrische Auswertungen ergeben 23 unterschiedliche Landmarken-Ziel-Paare an 13 Außenorten. Vom Westwald liegen Bärenhöhle, Mühle und Zoll in ihren zugehörigen Richtungen. |
| AC-003 und AC-004 | Das frühere Tageslicht bei einem frischen Spiel löste die Vorprobe aus. Danach liefen die Prüfungen für Mondscheibe, Sternfeld, bewegte Wolken, erneut geladene Spielzeit, Fackeln, lokale Fenster-/Feuerbeleuchtung und Sichtbarkeit des Wächters im Herrenhaus. Vergleichsbilder stammen aus der Unity-Spielkamera. |
| AC-005 und AC-006 | Gegner besetzen passende Stellen im begehbaren Außenland, den Kryptaetagen, der Farmroute und der Burg. In den Rückzugsabschnitt Rotwellens drangen sie auch beim Verfolgen nicht ein. Im Core-Replay fiel die Torwache nach fünf spielergesteuerten Treffern und einer ausgewerteten Rolle. Von 1.200 LP blieben 1.070. Fünf Schlossgegner benötigten 4–6 nichtkritische eigene Treffer im Starterprofil und kündigten ihre Angriffe 0,4–0,8 Sekunden vorher an. |
| AC-007 und AC-008 | Der native Spieler betrat, durchlief und verließ die vierstöckige Nebenhöhle. Die Höhle erneuerte sich bei äußerem Wiedereintritt, interne Rückkehr und Laden erhielten die gebuchten Belohnungen. Die wiederholbare Wildwood-Expedition und die Reise durch Rotwellen über den Schlossweg in die modulare Klippenburg liefen über die Spielwege, einschließlich des tatsächlich bedienbaren Saaltors. |

Der Abnahmeordner ist `/var/lib/unityarpg/.local/share/are-arpg/vollmond-welt-20261203`. Das Inhalts- und GUID-Readback von 184 Projektdateien und 145 Asset-Abhängigkeiten ist in `main-editor-readback.json` mit SHA-256 `881461713130c0c9d24d1c22083f30f21a39efb9c099c1d5048bcc1d6790efd3` belegt. Danach änderten sich sechs davon ausschließlich im MonoImporter-Block. `monoimporter-repair.json` führt alle 18 ergänzten Meta-Dateien mit Vorher-/Nachherhashes auf. Elf gingen in den eigenen Folgecommit ein. Sieben waren bereits lokale Hilfsskripte. `monoimporter-native.json`, SHA-256 `6bb0072f6909f56931655117ebfaf49ed1921be0ddee1b4608f60bde5c30d5d9`, bestätigt für alle 18 dieselbe originale GUID, das echte Unity-MonoScript, die lokale Objekt-ID 11500000 und den MonoImporter im offenen Haupteditor.

Der native Prüfarbeitsplatz führte 20 von 20 gezielten PlayMode-Tests und 26 von 26 EditMode-Tests aus. SHA-256 der PlayMode-XML ist `2d8a3232d07b4d7e039a3bc09d7b5f51be0204887edb64820b6a766804083761`, die EditMode-XML hat `d535cd2b11fc8ed8032d80db574f5301f49e770d7c81bd64edfe18ff0c30b81f`. Im Haupteditor-Arbeitsbestand liefen 24.346 Core-Prüfungen, Build, 66 mobile Vorprüfungen, 76 Director-Tests und die Projektstrukturprüfung. Die Collector-Aufträge stehen einzeln in der Laufakte. Dieser Durchlauf enthält keinen Android-Gerätelauf und keine Messung der empfundenen Schwierigkeit einer Spielergruppe.
