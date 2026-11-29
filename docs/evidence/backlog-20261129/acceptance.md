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

Der Owner hat den Speicherumfang für #127 präzisiert. Beim Laden werden die Lebenspunkte des Spielers und Zustand und Lebenspunkte der Gegner wiederhergestellt. Die laufende Kampfaktion wird beim Laden auf Ruhe gesetzt.

Im vollständigen PlayMode-Basislauf mit privaten Modellen auf der unveränderten Ausgangsrevision bestanden 207 von 244 Fällen, sieben schlugen fehl und 30 wurden übersprungen. NUnit meldete 722,68 s. XML-SHA-256 `08d304892188a7af39589ddbc9401f14b2bb8b4524a3f80930a01d328bca7a93`.

Der native EditMode-Lauf auf `92dd16f3693b8058b0b26baa0a2a13474cb9e1c0` meldete 365 bestanden, zehn fehlgeschlagen und 36 übersprungen. XML-SHA-256 `af95c78faaeed8ce8d8b17a7975b14c645efb9af415eb5e0118c9a38766ded9f`. Die drei nativen Importfälle ergaben zwei bestandene Remaps, für den Gürtel und den Stab. Beim Wegstein blieb der native Albedobeleg offen. Die übrigen Fehler lagen in Prüfungen der privaten Art-Kette und älteren Modellverträgen. Der Capture-Referenzlauf auf `f9aea629dbddb9370efcf26c002d12548e7cc02e` bestand mit 2/2 und SHA-256 `f63c9ae92368c590af594ad5465ebcc05db4d70c993b5c1ec1fc27195b79b464`.

Auf `c68e3f25f612e2ad3779d26fefb2ac836f066382` stieg die Core-Prüfung auf 24.492 Assertions. Der unabhängige Readback wiederholte das Lager-Replay mit SHA-256 `077ddd8f80f6af63d5ce0417da56314d0ac4cf1df00406d5149070ab112dcc84`. GitHub-Core und Neuro-Hub liefen im ersten Versuch erfolgreich. [CI-Lauf 46228368864](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/actions/runs/46228368864)

EditMode auf `92dd16f` bestätigte 1.540 private GameObjects im Asset-Eingang. 295/295 geriggte oder animierte Objekte, 32/32 Partikeleffekte und 36/36 Modelle des bekannten Waffenpakets blieben aus der automatischen Dekoration. Insgesamt wurden 366 Objekte geschützt, 832 zur Prüfung vorgelegt und 342 als Vorschläge klassifiziert. Die drei Quoten messen den Schutz identifizierbarer Kategorien. Die zwei Bau-Modus-Dispatcherfälle und die beiden Zustandsrezeptfälle bestanden. Der ArtForge-Dispatcher las 163 Knoten zurück und lehnte einen veralteten Stand ohne Szenenänderung ab. Beide Fadenwerk-Fälle für den Nordwechsel bestanden.

Der Chromium-Nachweis auf HTML-SHA-256 `556c9a830dcc8a8bd36b143a6a2e5878e4b92a5195a087dfc255bcb2995009b2` umfasst 73 bestehende Fälle und den ergänzten Test für die Zustandsvorschau. Der Browser lief gegen abgefangene HTTP-Antworten. SHA-256 des Browserbelegs `47b1b3d9ddb9c8ea6015be98b7ce972de81aaf74c3e7100d948f8954d0fcf8f1`. Unity-Dispatcher und browserseitige Transportprüfung ergänzen sich.
