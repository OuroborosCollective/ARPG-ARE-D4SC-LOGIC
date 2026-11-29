# Combat v2 · belegter Teilfortschritt #127

29. November 2026 · [PR #168](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/pull/168).

[Issue #64](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/issues/64) wurde auf ausdrücklichen Benutzerwunsch als **closed/not_planned** geschlossen. Der nächste Entwicklungsschritt betrifft zwei konkrete Fehler aus #127; dessen weitere Anforderungen bleiben offen.

## Änderung

Die bestehende Eingabekette verband Folgeangriffe nur für ihre alten IK-Formen. Dolch, Einhandaxt, Einhandkeule, Zweihandkeule, Speer und Stab können jetzt ohne Schild ihre jeweils vier bereits vorhandenen Primärclips über denselben Recovery-Puffer abspielen. Alte Schwert-/Schild-/Großaxtketten, Heavy-Fallback und Bogen behalten ihre bisherigen Regeln.

Die Werte-/Fähigkeitenansicht verwendet unter Combat v2 die tatsächlichen Core-Regeln: Wundschluss erscheint als **Nicht erlernt**, **Stab fehlt** oder potenzielle Heilung aus Basis, Stab und wirksam getragener Rüstung. Abwehr erscheint als **Aktiv** oder **Parade**; Schildkunst beschreibt den Abschlag auf Treffer-Ausdauerkosten vor ganzzahliger Aufrundung. Der Hinweis auf Orsel bleibt nach ihrem Umzug gültig. Kampfversion 1 behält die bisherige Schutz-Heilung und passive Schildchance.

## Tatsächlich geprüfte Revisionen

| Stand | Commit |
| --- | --- |
| Ausgangs-main | `3a9aea0097b89f266b159e99a7c3c546b191247d` |
| Unveränderte Produktion mit neuen Tests | `b2cd3c52c02dd5d07b2fd547d9a861898d57faa9` |
| Native reparierte Quelle | `3860acfb2ab45f2f4706da99d78a8286ec99d225` |
| Tatsächlicher Core-CI-Checkout | `7da922997b07d03add8fb703df69a97325645831` |

Codehead und CI-Merge besitzen denselben vollständigen Tree `986cd92d649280f0607c3233e3862946095c7169`. Der Merge hat Ausgangs-main und Codehead als Eltern. Der Core-Tree bleibt `a6fcc9541adb9739f70e84eefada5e77afeb25a8`; der Unity-Testtree bleibt zwischen Gegenlauf und repariertem Lauf bytegleich: `743782bb555f97cfb75e553411429971aedf41b8`.

## Belege

- **Native Gegenprobe:** Unity 6000.6.8f1, sechs PlayMode-Fälle; fünf erwartete Fehler, echter V1-Fall bestanden, Exit 2.
- **Reparierter Stand:** zehn von zehn PlayMode-Fällen bestanden, Exit 0, keine Skips. Alle 24 neuen Primärclips wurden über echte akzeptierte Aktionen am Heldenrig beobachtet. Die Originalbank blieb unverändert.
- **Heilung:** echte Orsel-Lehre nach Zahlung von zwei Rationen; Vorschauen bei Basis 190 sind 152, 106 und 133 LP. Menülesen erhält Savebytes und WorldHash.
- **Regression:** 24.896 Core-Assertions, darunter 282 neue Kettenprüfungen; 71 Preflights und 78 Director-Tests bestanden.
- **GitHub:** [Run 46292848469](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/actions/runs/46292848469), Versuch 1, vier von vier Jobs und 55 von 55 Schritten erfolgreich. Der getrennte [lizenzgebundene Unity-Run](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/actions/runs/46292848462) war übersprungen und zählt nicht als Engine-Ausführung.
- **Sichtprüfung:** fünf unveränderte native Menüaufnahmen bei 1920×1080 beziehungsweise 2400×1080 ohne beobachteten Textbeschnitt oder Überlagerung in den aufgenommenen Zuständen.

Original-XML SHA-256 Gegenprobe: `d69b5cd7e761ead9a7bbb52948c6254e3b627c344e8389a37c901595381d4041`.

Original-XML SHA-256 reparierter Lauf: `43c03d12f3d5f23ecd8e1fb95a2b4093ff9adb8fb03afaed30cfa20f82b564f9`.

## Umfang und Grenzen

Drei Dateien der Runtime-Projektion und drei Testdateien ändern sich. Produktions-Core, Persistenz, Loot und 100-ms-/10-Hz-Takt behalten ihre bisherigen Eigentümer. Die mathematischen Abwehr-/Heilfaktoren wurden mit Wolfram geprüft; die Studio-Spezialistenprüfung nutzt die dokumentierte ChatGPT-Fallbackroute. Ein neuer entfernter Neuro-Modellstart wird nicht behauptet.

Die native Ausführung verwendet StandaloneLinux64 und den llvmpipe-Softwarerenderer. Sie belegt Funktion und Darstellung, keinen neuen APK-Build, physischen Gerätelauf oder Hardware-GPU-Durchsatz. Die frühere vollständige native Gesamtsuite wurde nicht wiederholt. #127 und die übergeordnete SDLC-Abnahme bleiben für den übrigen Umfang offen.

Dieser kurze Nachtrag enthält die neuen Prüffakten. Die historische Handoff-Datei bleibt unverändert. Vollständige Collector- und Betriebsprotokolle werden hier nicht veröffentlicht.
