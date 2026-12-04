---
run_id: ASHEN-105
task_id: PM-002
producer: pm
status: approved
revision: 1
---

# Anforderungen für die Umsetzung

Der PM hat am 3. Dezember 2026 den Auftrag und die acht Zuordnungen von FACT-001 bis FACT-008 zu CLAIM, REQ und AC mit gleicher Nummer gelesen und freigegeben. Die sieben BA-Dateien und die Fakten tragen jeweils Revision 1. Der Eingangsstand liegt auf `dee256d3649250b6b1af82b335dfbeb154a99955` mit aktiver lokaler Weiterentwicklung. Die SHA-256-Signaturen der gelesenen Reisequellen stehen im Discovery-Bericht. Projektstrukturprüfung durch den Collector unter isoliertem Netzwerk steht unter `evidence/commands/EVD-006b70c0944fc247/evidence.json`. Die Produktabnahme bleibt offen.

| Prüfziel | Umsetzung und spätere Abnahme |
| --- | --- |
| AC-001, AC-002 | Der offene Kryptavorhof ist außen. Geschlossene Kryptaetagen, bewohnte Innenräume, Höhlen und Schlossinneres müssen ohne Außensilhouette auskommen. Neben den Übergängen auch Kameradrehung, Ein- und Austritt und Rückkehr prüfen. An der Waldkreuzung zeigt Westen zur Bärenhöhle, Norden zum Aschenzoll und Süden zur Mühle. Alle neu erschlossenen Nachbarn an ihrer eigenen Reisegeometrie messen. |
| AC-003, AC-004 | Derselbe frische Spielstand, Ort, Blickwinkel und dieselben Ticks vor und nach dem Eingriff. Den früheren Mittag, Mondaufgang, Sterndurchblick, wechselnde Wolken sowie Glut, Fackel und beleuchtetes Wohnhaus prüfen. Der helle Vollmond lesbar über dem Horizont und Flächen unter Mondlicht sind verschiedene Beobachtungen. |
| AC-005, AC-006 | Gegner an den vorgesehenen Kampfstellen jeder Gefahrenzone tatsächlich aktivieren. Bewohnte Dorfgrenzen einschließlich Rotwellen und sichere Rückzüge respektieren. Je Gefahrenklasse LP, Schaden und Telegraphdauer auf dem bestehenden Simulationsschritt ausweisen. Ein durchgespielter, protokollierter Ausweich-, Rückzugs- und Siegesablauf ergänzt die Berechnung. |
| AC-007 | Für mehrere vorab gewählte Seeds Eintritt, Kampf, Beute, Speichern, Laden und vollständige Aus- und Wiedereintritte aufzeichnen. Der wiederhergestellte Versuch behält seine Belohnungsbuchung. Ein erneuerter Versuch muss über die vorhandene Core-Regel entstehen. |
| AC-008 | Hin- und Rückreise durch menschliche Gebiete, sichere rote Siedlung, Schlossweg und begehbares Schloss. Private modulare Bauteile und Material auf gerenderten Instanzen auf reale Quellen zurückführen. Laufzeit-, Asset- und Routingbelege sowie Bilder aus der Spielkamera gehören zur Übergabe. |

Der echte PlayMode-Vorlauf liegt in `/var/lib/unityarpg/.local/share/are-arpg/vollmond-welt-20261203/baseline.xml`, SHA-256 `6b6fefe99f85598aeea14fec304db9b3414d69ddcf4ced3e4bfb13432ce98eba`. Zwei Fälle liefen, einer bestand und einer schlug fehl. `OutsideIsMoonlitFromFreshSave` las 1,0 bei erwartetem Maximum 0,01. `NightDesignCameraSurvey` bestand und erzeugte die beiden Vorherbilder. Zu diesem Stand belegt das den Ausgangsfehler bei frischem Spiel. Es liegt darin keine Aussage über den Stand nach der Umsetzung.

Die mobile Zuordnung bezeichnet die bestehende Unity-Spielanwendung. Core bleibt Eigentümer von Reise, Entstehung der Gegner, Kampfzeit und einmaliger Beute. Die Darstellung liest diesen Zustand. Für die Zuteilung sind die bestehenden lokalen C#-Schnittstellen freigegeben. Bei Abschluss benötigt die unabhängige Prüfung die echten Collector-Ausgaben, die nativen Editor-Testprotokolle, die geänderten Dateisignaturen und die Spielkamera-Aufnahmen derselben Revision. Ein Android-Gerätelauf ist als eigene Plattformstufe zu kennzeichnen, falls er tatsächlich ausgeführt wird.
