# Siedlungen und großes Ressourcenland (#204) – Paket A

Paket A legt fest, **wem** Siedlungen, Personen, Gebäude und Waren gehören, und wie alte Spielstände in die neue Welt kommen. Grundlage sind Issue #204 und die Owner-Entscheide vom 2026-12-08. Dieses Dokument beschreibt den Plan. Umgesetzt sind bisher nur die reinen Regeln in `Assets/Scripts/Core/SettlementRules.cs`.

## Regeln (umgesetzt)

`SettlementRules` enthält nur Ganzzahl-Funktionen ohne eigenen Zustand. Alle Siedlungen nutzen dieselben Regeln.

| Regel | Formel | Herkunft |
| --- | --- | --- |
| Produktion je Ausbau | 10.000 + 500·u Basispunkte der Grundproduktion | R08; additiv, Owner 2026-12-08 |
| Produktionsrest | je Zyklus Rest + Basis·(20+u); Auszahlung Rest / 20; gespeichert bleibt Rest mod 20 | §6.3 |
| Konstruktions-HP | HP₀ + 335·u | R08 |
| Wachplätze | G₀ + floor(u/3); ein Platz schützt erst, wenn eine Wache ihn besetzt | R08 |
| Höchststufe | 12·(k+1) im New-Game+-Durchlauf k | Owner 2026-12-08 |
| Wiederbelebung | 10 × höchster Skill im Todes-Schnappschuss; Level 0 kostet nichts | R11; Owner 2026-12-08 |
| Neuer Bewohner | 500 Rationen, einmalig, auf Stufe 0 | R12 |
| Wohnraum | Zuzug nur, solange Bewohner + 1 ≤ Betten + Überbelegungs-Spielraum | Owner 2026-12-08 |

Noch nicht festgelegt und deshalb Parameter: HP₀, P₀, G₀, der Überbelegungs-Spielraum und die Ausbaukosten. Ungültige Eingaben werfen eine Ausnahme statt still geklemmt zu werden.

Einen New-Game+-Zähler gibt es im Code noch nicht. Bis es ihn gibt, ist k = 0.

Abgeleitet, nicht ausdrücklich entschieden: Die Antwort „12 Stufen je Durchlauf, jedes New Game+ immer 12 weitere“ setzt voraus, dass Gebäude und Stufen ins New Game+ übergehen. Ebenso offen ist die Lesart der Obergrenze. Der Code liest sie kumulativ und je Gebäude, ein Gebäude kann in NG+1 also von 0 bis 24 aufholen. Beides bestätigt der Owner vor der NG+-Integration. Die vollständige Übernahmematrix aus §15 bleibt offen.

## Zuständigkeiten (Plan)

Keine Parallelstruktur. Die bestehenden Owner werden erweitert. Die Pfade unten beziehen sich auf main `99ddda75`.

- **Siedlung:** `VillageEconomyState` (VillageEconomyState.cs) ist heute die einzige Gemeinde, nämlich Aschengrenze. Sie wird die erste Instanz eines Siedlungsvertrags mit eigener ID. Fjorddorf und Schieferstadt bekommen eigene Instanzen mit eigenem Commons, eigenen Quellen und eigenem Wohnraum. Die Bilanz „Start + gemacht + erhalten − verbraucht − ausgegeben“ bleibt pro Siedlung bestehen.
- **Personen:** `VillageResidentState` bekommt einen Skill-Schnappschuss und einen Lebenszustand (lebend oder offener Tod mit Ereignis-ID, Tick, Ort und Ursache). Story-NPCs, Gefährten (Orsels Erholung) und Serach bleiben eigene Verträge (§10.3).
  - **ID:** Die ID ist heute `"resident.village." + Ordinal` (VillageEconomyState.cs:46). Das ist eine Position in der Bevölkerung von Aschengrenze; sie kollidiert bei einer zweiten Siedlung und ändert sich bei einem Umzug, beides gegen §10.2.
  - **Neues Schema:** Neue Personen bekommen eine stabile, siedlungsunabhängige ID, vergeben aus einem gespeicherten Zähler. Der Wohnort ist ein eigenes Feld; ein Umzug ändert ihn, nicht die ID.
  - **Migration:** Bestehende Archiv-Schlüssel `resident.village.N` werden genau einmal auf das neue Schema abgebildet. Ihr AC17-Gedächtnis bleibt erhalten.
- **Gebäude:** `VillageBuildingSites` bekommt pro Gebäude eine Ausbaustufe u, aktuelle HP und Wachzuweisungen. Die Werte rechnet `SettlementRules`.
- **Bevölkerung:** `Population = 3 + MainQuestsCompleted` (VillageServices.cs) bleibt für die Story-Bewohner gültig. Zugezogene zählen zusätzlich und sind durch Betten und den Spielraum begrenzt.
- **Waren:** Rationen für Zuzug und Wiederbelebung kommen aus dem Commons der Siedlung, nicht aus dem Vorrat des Spielers.

## Save-Migration (Plan)

- **Wirtschaft:** Der Leser akzeptiert heute nur Revision 1 oder die aktuelle Revision 2. Revision 3 fügt Lebenszustand, Skills und Siedlungs-ID hinzu. Die Leser für 1 und 2 bleiben für immer erhalten.
- **Träge Hebung:** Der Schreiber schreibt Revision 3 erst, wenn ein Zustand sie braucht, zum Beispiel ein Toter, ein Skill über 0 oder eine zweite Siedlung. Alte Stände bleiben bis dahin bytegleich und behalten ihren Welt-Hash.
- **Häuser:** Das Token `houses` (heute exakt 2 + 3 Teile) bekommt eine Version 2, nach derselben trägen Hebung. Pro Gebäude enthält sie Stufe, HP, Wachen und den Produktionsrest (0–19) je erzeugter Ware. Ohne gespeicherten Rest würde Laden ihn löschen, das verbietet §6.3.
- **Prüfung beim Laden:** Neue Prüfungen kommen in die `Restore…`-Kette in `SaveSections.cs`, nach Houses und Economy. Geprüft wird:
  - Ein offener Tod wird genau einmal bezahlt.
  - Wiederbelebung und Zuzug verdoppeln weder Personen noch Rationen.
  - Stufen halten die Obergrenze ein.
  - Jeder Produktionsrest liegt in 0 ≤ r < 20.
  - Personen-IDs sind eindeutig.
- **Welt-Hash:** Neue Felder gehen nur ein, wenn sie vorhanden sind (Tag + Hash, wie bei `MixEconomy` und `MixHouses`), die Produktionsreste eingeschlossen.
- **Bestehende Lücke:** Laut statischer Lesung mischt `ComputeWorldHash` die Sections `village`, `regions`, `crafting`, `companion` und `resource-land.v1` nicht. Das wird in Paket A geprüft und entweder begründet oder geschlossen.

## Konflikte mit bestehendem Code

- **Dorfuhr im Wildwald:** Während eines Wildwald-Ausflugs steht die Dorfuhr still. Ferntransporte und Produktion in Paket D brauchen dagegen eine gemeinsame Zeit (§12.3). Die Lösung wird vor Paket D festgelegt.
- **Zwei Kampfschleifen:** `WildwoodFightState` ist eine eigene Kampfschleife. Paket F braucht einen gemeinsamen Treffervertrag.
- **Beute:** Wächter-Beute im Wildwald geht in die Rationen des Spielers. Für den Zuzugspreis zählt nur das Commons der Siedlung.
- **Hof:** Im Hof ist `IsVillage` false. Eine Gemeinde in Aschenwacht braucht ein eigenes Gating.

## Prüfpunkte für Paket E (Tod, Wiederbelebung, Zuzug)

- **Bett:** Behält ein offener Tod sein Bett? Wenn nicht, darf eine Wiederbelebung die harte Wohnraumgrenze trotzdem nicht umgehen. Die Wiederbelebung prüft dann dieselbe Grenze wie ein Zuzug.
- **Missbrauch:** Die kostenlose Wiederbelebung bei Level 0 braucht vor der Umsetzung Regeln für Berechtigung, Ort und Zeit, gegen Teleport, Opfer-Spam und doppelte Güter oder XP (§10.1).
- **Schnappschuss:** Der abrechenbare Skill kommt aus dem Todes-Schnappschuss, nie aus späterer Ausrüstung oder einem Berufswechsel.

## Pakete

A Regeln und Zuständigkeiten → B drei Ortsinstanzen → C Zentralzone und Erzstollen → D Versorgung und Transport → E Personen, Tod und Zuzug → F Wachen und Angriffe → G Handel und Lernen → H Gesamtabnahme. Jedes Paket arbeitet mit Core-Test (vorher rot), nativem PlayMode-Lauf und Wolfram-Gegenprobe.
