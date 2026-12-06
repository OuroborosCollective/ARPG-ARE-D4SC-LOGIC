# Wiederherstellung: 24 Gegner in neuen Wald-Durchläufen

## Auftrag und Herkunft

Der Owner übergab am 6. Dezember 2026 den Verlauf des CodeRabbit-Auftrags `5847cec3-2172-4720-b53e-03521c15c4c6`. Darin wählte er eine um etwa 50 Prozent höhere Gegnerdichte, konkret 24 statt 16 Gegner in neu erzeugten Wald-Durchläufen. Die unveröffentlichte Fortsetzung soll gegen den aktuellen ARPG-Hauptstand integriert und als überprüfbarer Pull Request veröffentlicht werden.

Betroffen ist der prozedurale Wald zwischen Mühle und Aschenzoll (`WoodlandLayout`, Akt 8), dessen bisherige Population 16 beträgt. Die sechs festen Wachen des getrennten Ressourcenlands sind nicht Teil dieser Änderung.

## Verbindlicher Integrationsumfang

- Neue Durchläufe erhalten 24 Gegner. Bereits gespeicherte Durchläufe behalten 16 bis zum regulären nächsten Run.
- Laden, Respawn und Bärenhöhlen-Rückkehr lösen keinen Generationswechsel aus.
- Historische Gelände-, Gegner-, Truhen-, RNG- und Beutefolgen sowie Speicherstände bleiben reproduzierbar. Neue IDs erhalten die bestehenden Familien und Beuteregeln.
- Aktuelle ARPG-Grenzen für Kampfspeicherung, Nordwechsel, Ausrüstung, Beuteherkunft und 100-ms-Ticks bleiben erhalten. Ältere Editor-Dateien werden nicht vollständig über neueren main-Code kopiert.
- Tatsächliche Core-Regressionen, unabhängige Prüfung und native Projektion werden getrennt belegt. Historische Testergebnisse ersetzen keine Prüfung des Integrationsstands.
- Private Assets, Zugangsdaten, das DOCX-Logbuch und andere offene Editor-/Lore-Arbeiten gehören nicht zu diesem PR.

## Ausgangsstand

ARPG-main: `9ef9b1d2801cf607c47612430425dc8c06a6fdf8`. Vier relevante Dateien wurden aus dem vorhandenen Haupteditor gelesen; sie enthalten zusätzlich ältere oder unabhängige Änderungen und dienen deshalb als Vergleichsquelle. Der ursprüngliche CodeRabbit-SDLC-Lauf wurde in dieser Repository-Revision nicht veröffentlicht. Dieser Lauf rekonstruiert den belegten Auftrag, ohne seinen verlorenen Zustand oder seine Evidence zu erfinden.
