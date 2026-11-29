# Gemeinsame Abnahme für PR #166

Ausgangspunkt ist `32b771b32049aa4f63ab8384a88f800a13bbb1a6`. Zwei unabhängige GitHub-Abfragen ergaben 18 offene Issues. Der [Plan](../../../tasks/plan.md) nennt die Abnahmekriterien aller 18. Im offenen PR bleiben die GitHub-Issues bis zur tatsächlichen Abnahme sichtbar.

## Herkunft der Prüfungen

| Fläche | Geprüfter Pfad |
| --- | --- |
| Core und Persistenz | Release-Build des echten C#-Core inklusive historischer Checkpoints, WorldForge-Binärdateien, Kampfaktionen und zwei unabhängiger Spielwelten |
| NPC-Wirkung | Spielerhandlung im Lager, eigenes und berichtetes Wissen, Begrüßung, Chronik und Wiederladen, unabhängig wiederholbar über das Diagnosewerkzeug |
| Unity-Projektion | Separat ausgeführte EditMode- und PlayMode-Serien im lizenzierten Editor 6000.6.8f1 |
| Autorenwerkzeuge | Chromium mit dokumentiertem Testtransport, echte Blender-Exporte und Reimporte, native Unity-Importfälle getrennt ausgewertet |
| Betriebsdienst | Lesender Status des vorhandenen Directors, seines Containers und seines Unity-Projekts auf dem VPS |
| Android | Build, Paketidentität, native Bibliotheken, Signatur und Alignment als eigenständige Prüffläche |

Auf `92dd16f3693b8058b0b26baa0a2a13474cb9e1c0` bestanden im isolierten Checkout 24.490 Core-Prüfungen, 71 Preflights, 12 WorldForge-Fälle, 39 ArtForge-Prüfungen, 45 Fadenwerk-Validator- und vier Fadenwerk-JSON-Prüfungen. Das Lager-Replay wurde unabhängig bis zum Kaltstart wiederholt, SHA-256 des Receipts `f4b90f7d6c2076b4b68d78658c055bcce84508d116229b3df2f9dfa71a25eff6`. GitHub meldete für Core und Neuro-Hub im ersten Versuch Erfolg. Die separate lizenzabhängige GitHub-Unity-Lane wurde übersprungen. [CI-Lauf 46227479410](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/actions/runs/46227479410)

Die Vergleichsreihe auf dem öffentlichen Ausgangsstand enthält alle PlayMode-Fälle der voreingestellten Auswahl. Das XML weist 244 Fälle aus, davon 182 bestanden, 11 fehlgeschlagen und 51 übersprungen, Dauer 166,13 s. XML-SHA-256 `7f3bddff16552d44df4c5644ecedfd94eba9d14d58faa461f702b747fa3b2057`. Zwei Fehler betrafen die alte Zählung von 23 Ausrüstungsgegenständen. Bei weiteren Fehlern fehlten private Figuren, Waffen oder Landschaftsmodelle. Zeitvergleiche mit privaten Assets erfordern dieselbe Asset-Auswahl auf beiden Revisionen.

Die regelbasierten Ashen-Berater lasen Architektur, Katalog und 18 GitHub-Issues auf der Ausgangsrevision. Der Snapshot hatte SHA-256 `7bbb1892f3ef7248574425831bc0c2508c9488c315d5573c2acc2034460207df`. Der produktive Beratungsaufruf endete mit Exit 2. Tag und gepinnte Image-ID fehlten im lokalen Docker-Bestand. Die produktive Neuro-Revision `588b81344ac427520724e6da390bb20e30c8b0b9`, das konfigurierte Unity-Projekt `d4c84d8f1948423662a71a5a92cf98f8d8f3786a` und der GitHub-Ausgangspunkt waren verschieden. Ein neuer Deployment-Pin verlangt einen gesonderten Betriebsabgleich.

Blender 4.5.16 verarbeitete den Wegstein, Maras Gürtel und Orsels Belohnungsstab, einschließlich zweier zusätzlicher Stab-Jobs mit den drei tatsächlich gebundenen 2048²-Karten. Acht Exporte wurden zurückgelesen. Beim texturierten Stab änderte sich die Albedo. Alpha, Normal- und Metall-/Rauheitskarte, Geometrie und Rig wurden beim Vergleich erhalten. SHA-256 des zusätzlichen FBX-Rückimports `1acc1578fafaadfd1c582f41a6e68b55887e7030d34825a56bc372d7f352bc4d`. Private Quelldaten und Ergebnisdateien verblieben im privaten Prüfspeicher.

Für #127 beschreibt der [Kampfbericht](../combat-matrix-20261129/README.md) Szenarien, Aktionspolitiken, Ticks, Seed-/Affixvergleiche und die Save-Grenze. Für #70 dokumentiert der [Kartenabgleich](../regions-20261129/road-mill-extension.md) die historischen Positionen und Anforderungen an den neuen Regionalspielstand.
