---
title: "Devlog #1 – Von der Krypta zum Windows-Test / From the crypt to the Windows playtest"
status: published
publication_url: "https://arelogic.itch.io/ashen-krypt-aschenlande/devlog/1827996/devlog-1-von-der-krypta-zum-windows-test-from-the-crypt-to-the-windows-playtest"
project_url: "https://arelogic.itch.io/ashen-krypt-aschenlande"
languages: [de, en]
editorial_source_revision: "1a3a8e5895912542c7d2c8691c051528fdc1639d"
game_source_revision: "74f57b6f6cbbe10c247b48ffe5846e5f6ee1b005"
---

**Deutsch / English — English version below.**

**Bildhinweis / Image note:** Die Bilder dieses Beitrags sind Konzeptkunst zur Rattler-Ausrüstung. Sie zeigen Gestaltungsentwürfe, keine Gameplay-Aufnahmen dieses Windows-Builds. / The images in this post are concept art for Rattler equipment. They show design studies, not gameplay captures of this Windows build.

## Deutsch

Willkommen bei **Ashen Krypt – Aschenlande**. In unserem ersten Devlog blicken wir auf die bisherige Entwicklung zurück: vom kleinen Kampfprototyp zu einer Welt mit Krypten, Dörfern, Begegnungen und dauerhaftem Fortschritt. Dazu kommt jetzt unser früher **Windows-Test auf itch.io** — **kostenlos, mit freiwilliger Spende**.

### Von der Arena in die Aschenlande

Anfang November standen Bewegung, Gegner, Kampfaktionen und Beute im Mittelpunkt. Darauf bauten Charakterfortschritt, Meisterschaftspunkte und wiederholbare Kryptenläufe auf. Erfahrung und Ausrüstung verbinden die einzelnen Expeditionen. Deshalb gehören Speichern, Laden und der Umgang mit älteren Spielständen zu den zentralen Entwicklungsaufgaben.

Die dokumentierte Welt ist inzwischen über die erste Arena hinausgewachsen. Zu ihren entwickelten Gebieten gehören Aschenwacht, Aschengrenze, Brennerhof und Glutklamm. Beim Nordwechsel verbindet ein tatsächlicher Gebietsübergang Aschenzoll mit der Glutklamm. In Unity wurden dabei auch Rückkehr und Wiederladen geprüft.

### Bewohner, Vorräte und Geschichten

In Aschengrenze entstand eine Dorfwirtschaft mit nachvollziehbaren Vorräten: Bewohner beschaffen Holz, stellen Bögen her, jagen, kochen und versorgen sich. Eine Dorftafel zeigt Bestände und Engpässe. Abgegebenes Material verändert die vorhandenen Vorräte. Weitere Entwicklungsschritte brachten Bauplätze und betretbare Räume für Schmiede, Krankenstube und Feldscheune.

Zur Arbeit daran gehören auch die weniger sichtbaren Fälle: abgebrochene Aufgaben, reserviertes Material oder doppelte Lieferungen. Solche Situationen wurden gezielt nachgestellt und korrigiert.

Die Chronik verbindet Ereignisse mit ihrer Herkunft. Berichte über Rettung, Tod, verweigerte Hilfe oder Leichenraub gelangen nach einem tatsächlich angenommenen Gespräch ins Wissen des Spielers. Geprüfte Unity-Abläufe verbinden Begegnung, Bericht, sichtbare Antwort und späteres Wiederladen. So bleibt nachvollziehbar, was dein Charakter erlebt oder erfahren hat.

### Kampf und Bildsprache

Waffenprofile, Folgeangriffe, Erholungsphasen und Animationen wurden enger miteinander verbunden. Für sechs zusätzliche Waffenprofile wurden insgesamt 24 vorhandene Primärclips über tatsächlich angenommene Aktionen am Heldenrig geprüft. Weitere Korrekturen betreffen Blickrichtung, Tempoeffekte sowie die Darstellung von Heilung und Abwehr.

Die jüngste Gegnerüberarbeitung enthält neue Ankündigungs- und Erholungsregeln. Deren Core-Verhalten ist geprüft; die visuelle Lesbarkeit der neuesten Warnungen braucht noch eine eigene Abnahme. Die Konzeptbilder in diesem Beitrag zeigen parallel die gestalterische Richtung für Rattler-Waffen und Rüstung.

![Konzeptstudie der Rattler-Waffen / Rattler weapon concept study](https://img.itch.zone/aW1hZ2UvNTUwODEyNS8zMzIyNTMxNC5wbmc=/original/LTzhHp.png)

*Konzeptbild: Knochen-, Obsidian- und Metallformen für Rattler-Waffen. Kein Gameplay-Screenshot. / Concept art: bone, obsidian and metal forms for Rattler weapons. Not a gameplay screenshot.*

### Werkzeuge und Integrationen

Wir entwickeln mit **Unity 6000.6.8f1** und einem eigenständigen C#-Spielkern. Die lokale Simulation arbeitet in festen Schritten von **100 Millisekunden**. Unity übernimmt Eingaben und Darstellung und kann Bewegungen zwischen diesen Schritten anzeigen. Die tatsächliche Bildrate hängt von der jeweiligen Ausführungsumgebung ab.

Die Entwicklungswerkzeuge umfassen Inhalte, Weltbau, Beratung und Prüfung. Dokumentiert sind echte **Blender-Exporte und Reimporte**, native **Unity-Importprüfungen** sowie begrenzte **Director-/MCP-Beratungsaufrufe**. Ausgewählte Abwehr- und Heilfaktoren wurden zusätzlich mit **Wolfram** gegengeprüft. Empfehlungen, ausgeführte Änderungen und deren beobachtete Wirkung werden jeweils getrennt festgehalten.

Für eine frühere Revision wurde bereits eine echte **Android-APK mit ARM64 und IL2CPP** gebaut und technisch geprüft. Dieser Nachweis umfasst keine Installation auf einem physischen Android-Gerät und keine Store-Freigabe.

### Der Windows-Test auf itch.io

Der neue Windows-x64-Build trägt die Spielrevision **`74f57b6`**. Unity hat den Build erfolgreich abgeschlossen. Das erzeugte ZIP ist **892.008.677 Bytes** groß, rund **892 MB**. Seine enthaltenen Dateien wurden nach dem Verpacken erneut gelesen und gegen die dokumentierten Prüfsummen verglichen. Der Upload auf itch.io ist abgeschlossen. Anschließend wurde die vollständige Datei über den öffentlichen, kostenlosen Downloadweg erneut geladen: Größe und SHA-256 stimmen exakt mit dem hochgeladenen ZIP überein.

Für die Windows-Integration bestanden **75 Editor-Testfälle**. Eine Menü-/Pause-Regression bestand ebenfalls auf dem vorherigen Quellstand; die betroffenen Dateien sind im finalen Stand nachweislich unverändert. Die begleitende Core-Prüfung bestand **26.137 Assertions**.

**Der Start und Spielbetrieb auf echter Windows-Hardware stehen weiterhin aus.** Das betrifft Grafik, Ton, Eingaben sowie Speichern und Laden. Dieser frühe Test soll helfen, diese Lücke mit konkreten Rückmeldungen zu schließen. Verlässliche Mindesthardware- und Leistungsangaben folgen erst nach entsprechenden Messungen.

Auf itch.io gilt **0 € oder eine freiwillige Spende**. Über den kostenlosen Downloadweg bekommst du dieselbe Testdatei ohne Zahlung. Steam bleibt vorerst zurückgestellt. Die Download-Verknüpfungen auf unseren eigenen Websites sind ein weiterer Arbeitsschritt und hier noch nicht als abgeschlossen ausgewiesen.

Bitte nennt bei Fehlerberichten die Version **`74f57b6`**, eure Hardware, die Schritte bis zum Problem und das beobachtete Ergebnis. Wir freuen uns besonders über Rückmeldungen zu Einstieg, Bewegung, Kamera, Kampf und dem Fortschritt nach einem Neustart.

**[Zum Windows-Test](https://arelogic.itch.io/ashen-krypt-aschenlande)** · **[Feedback auf GitHub](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/issues)**

---

## English

Welcome to **Ashen Krypt – Aschenlande**. In our first devlog, we look back at development so far: from a small combat prototype to a world with crypts, villages, encounters and persistent progression. We are also introducing our early **Windows playtest on itch.io** — **free, with optional donations**.

### From the arena into the Ashlands

At the beginning of November, development focused on movement, enemies, combat abilities and loot. Character progression, mastery points and repeatable crypt runs followed. Experience and equipment connect your expeditions. Saving, loading and handling older save files are therefore central development tasks.

The documented world has grown beyond the initial arena. Developed areas include Aschenwacht, Aschengrenze, Brennerhof and Glutklamm. The Nordwechsel transition connects Aschenzoll with Glutklamm. Returning through that transition and reloading the resulting state were also tested in Unity.

### People, supplies and stories

Aschengrenze gained a village economy with traceable supplies: inhabitants gather wood, make bows, hunt, cook and provide for themselves. A village board displays stock and shortages. Delivered materials change the available supplies. Later work added construction sites and enterable interiors for the forge, infirmary and field barn.

Development also covers less visible cases, including interrupted tasks, reserved materials and duplicate deliveries. These situations were reproduced and corrected in focused checks.

The chronicle connects events with their sources. Reports about rescues, deaths, refused help or corpse looting enter the player's knowledge after an accepted conversation. Verified Unity sequences connect an encounter, its report, the visible dialogue response and a later reload. This preserves a traceable record of what your character has experienced or learned.

### Combat and visual direction

Weapon profiles, follow-up attacks, recovery phases and animations have been brought closer together. For six additional weapon profiles, 24 existing primary clips were tested through accepted actions on the hero rig. Other corrections address facing direction, speed effects and the presentation of healing and defence.

The latest enemy work includes revised warning and recovery rules. Their Core behaviour has been checked; the visual readability of the newest warnings still needs its own review. The concept images in this post explore the visual direction for Rattler weapons and armour.

### Tools and integrations

We use **Unity 6000.6.8f1** and an independent C# game core. The local simulation advances in fixed **100-millisecond steps**. Unity handles input and presentation and can display movement between those steps. The actual frame rate depends on the execution environment.

Our development tools cover content, world building, advice and verification. Documented work includes real **Blender exports and reimports**, native **Unity import checks**, and bounded **Director/MCP advisory calls**. Selected defence and healing factors were also cross-checked with **Wolfram**. Recommendations, executed changes and their observed effects are recorded separately.

A real **ARM64/IL2CPP Android APK** was built and technically checked for an earlier revision. That evidence does not establish installation on a physical Android device or approval for a store release.

### The Windows playtest on itch.io

The new Windows-x64 build uses game revision **`74f57b6`**. Unity completed the build successfully. The resulting ZIP is **892,008,677 bytes**, approximately **892 MB**. After packaging, its included files were read again and compared against their documented checksums. The upload to itch.io has completed. The entire file was then downloaded again through the public, free download route: its size and SHA-256 match the uploaded ZIP exactly.

The Windows integration passed **75 Editor test cases**. A menu/pause regression also passed on the preceding source revision; the relevant files are demonstrably unchanged in the final revision. The accompanying Core verification passed **26,137 assertions**.

**Startup and gameplay on actual Windows hardware are still unverified.** This includes graphics, audio, input, and saving/loading. This early playtest is intended to help close that gap through specific feedback. Reliable minimum hardware requirements and performance figures will follow appropriate measurements.

On itch.io, the price is **€0 or an optional donation**. The free download route gives you the same test file without payment. Steam is postponed for now. Download links on our own websites remain a separate task and are not described here as completed.

When reporting issues, please include version **`74f57b6`**, your hardware, the steps leading to the issue and the observed result. We particularly welcome feedback on getting started, movement, camera controls, combat and progression after restarting.

**[Get the Windows playtest](https://arelogic.itch.io/ashen-krypt-aschenlande)** · **[Send feedback on GitHub](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/issues)**

---

### Entwicklungsnachweise / Development records

- [Architektur und Zuständigkeiten / Architecture and ownership](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/blob/1a3a8e5895912542c7d2c8691c051528fdc1639d/docs/ARCHITECTURE.md)
- [Dorfwirtschaft / Village economy](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/blob/1a3a8e5895912542c7d2c8691c051528fdc1639d/docs/evidence/npc-economy-20261121/acceptance.md)
- [Begegnungen und Chronik / Encounters and chronicle](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/blob/1a3a8e5895912542c7d2c8691c051528fdc1639d/docs/evidence/living-encounters171-20261129/acceptance.md)
- [Kampf und Darstellung / Combat and presentation](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/blob/1a3a8e5895912542c7d2c8691c051528fdc1639d/docs/evidence/combat127-20261129/acceptance.md)
- [Werkzeug- und Importprüfungen / Tool and import checks](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/blob/1a3a8e5895912542c7d2c8691c051528fdc1639d/docs/evidence/backlog-20261129/acceptance.md)
- [Windows-Build und Prüfung / Windows build and verification](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/blob/1a3a8e5895912542c7d2c8691c051528fdc1639d/docs/evidence/windows-standalone-20261203/acceptance.md)
