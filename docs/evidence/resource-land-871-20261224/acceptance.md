# Ressourcenland #871 – Test-first-Reparatur (24.12.2026)

Basis `8c0d7435cb2b9ed193c297f1b7181892f94b88b3`; kein Release-Nachweis.

## Reproduktion und Reparatur

- Das normale Dorf-HUD wird beim echten Wechsel abgeschaltet. Der reduzierte Expedition-IMGUI-Ersatz zeigte nur die drei gemeldeten Felder. Native Probe RED: fehlendes HUD, ein sichtbarer Gegner, acht mögliche Encounter-Slots. Neuer eigener Canvas mit tatsächlicher Expeditionsgesundheit, Ausdauer, Wegfindung, Gegnerhinweis und bestehenden Bewegung-/Schlag-/Rollen-Eingaben. Das Dorf-HUD bleibt während der Expedition geparkt und kehrt beim tatsächlichen Rückweg zurück, kein zweiter Core- oder Save-Owner.
- Native gebundene Steinslots lasen eine echte Farbpaletten-Textur, kein bloßer Magenta-Shaderfehler. Der gezielte Wildwood-Deko-Bindungsschritt ersetzt nur die betreffenden Materialslots durch projektexistierenden RoughSlate mit neutralen/mosigen Tönen; Ursprungsassets, Meshes, Collider und übrige Regionen unverändert.
- Am echten Spawn liegt der sichtbare Pilgerweg 48 mm oberhalb des unveränderten DEM. Die Figur stand auf DEM statt sichtbarem Weg. Die neue Präsentation wertet Welt-Dreiecke des tatsächlich gebundenen passiven Weges innerhalb eines engen Höhenfensters aus; Autorität und Kollision bleiben DEM-basiert. Unabhängige Messung durch temporären Test-MeshCollider, einschließlich 2-mm-Randprobe bei einem Float-Rundungsproblem am vorhandenen Welt-Offset. 23 aufeinanderfolgende Ziele auf der tatsächlichen Wegmittellinie werden im realen Fixed-Tick-Core bis auf höchstens 550 mm erreicht; native Eintritts- und Rückkehrprüfung bestätigt Bodenabgleich und HUD.
- Die erste Begegnung liegt 27,4 m vom Spawn, die zweite 135,5 m. Die Sichtprojektion hat den bestehenden 78-m-Radius. Ein sichtbarer Gegner am Eingang entspricht dieser bisherigen Verteilung, keine fehlende Spawn-Instanz belegt. Anzahl, Werte, Saves und Belohnungen bleiben unverändert; Designentscheidung über zusätzliche Begegnungen offen. Issue bleibt deshalb offen.

## Ausgeführte Belege

- Core am exakten Basis-Checkout (keine Core-Änderungen in diesem PR): `dotnet run --project Tests/CoreVerification/CoreVerification.csproj -c Release`: **37.187**, Exit 0; Log SHA-256 `f1559bc24c6ce8b1c17bc4879316fcef6f56b1cabae372e2fc9420d4771a8f02`.
- Echter nativer HUD-RED: Run `native-probe2`, 1 Fehler erwartet, Probe-Readback SHA-256 `690d97569a76cdc2b6149c1e7a25b16d5e2b7623edad655b76bc9bbc1c21e1bb`.
- Stein RED Run `eb22c004699140b993a6e0f982bf99f5`, Status-SHA `158bb578c49d95645400d8a5eea1547640ee8d12fe11c8b8f32d071dc2c13c7f`; GREEN 1/1 ohne Skip, Status-SHA `5f90544bf8611c4339b1d016ffb00e4029a0dfb0e879ac41171684808a178e5d`.
- Echter Weg-RED Run `5e876c32ce8842be8395122ca1d00e6c`, erwartet 47,598 m, tatsächlich 47,550 m Figurenmittelpunkt; Status SHA-256 `6e655e2d0194951463dab48eb4297131d47cbc697585035a3d8d2ea57c9a18e4`.
- Pallisade Native Unity PlayMode `ResourceLandPlayTests`, Run `0853b7bb18b54282aad51c74a1238e2f`: **7/7 bestanden, 0 Fehler/Skips**, 191,91 s. Eintritt/Rückkehr, sichtbarer Boden und tatsächlicher HUD, Kaltstart, fehlerhafte Eintrittsroute, zerstörter Runtime-Host sowie Fixed-Tick-Pfad. Status-SHA `09dcd47037705299ae408ded384d2c1f48c8ecab30f9be4b126b479f2f8f4a0e`. Bestehende native lokale Sammel-Änderungen bewusst erhalten; kein behaupteter kompletter identischer Native-Checkout. Der PR erhält den kanonischen aktuellen Sammelpfad.
- Director-Routing advisory-only; tatsächliche Tests und Quelldaten entscheiden. Frische PR-Pflichtchecks, Review, genauer Head und Merge-Evidenz separat nachhalten. Kein Geräte- oder Store-Release.

## Review-Nachprüfung

- Hosted Core-Check des ersten Heads: deterministischer Teil grün, Python-Preflight RED wegen exakt fehlendem Übersetzungsschlüssel Ausdauer. Englischtabelle ergänzt, lokaler tatsächlicher Tabellen-Preflight **8/8 grün**, SHA-256 `f3ab7257c24aa2ce000275fc8c1931f43a06699f16030de9cc82ec0b6201d477`.
- Echter nativer Save-Readback-Test verwendet einen absichtlich fehlerhaften Fixture-Checkpoint. Primär- und Backupspeicher blieben unverändert, aber der Expedition-Canvas erschien weiter. RED Run `6427f32b987e48df9decf4126d4652e8`, SHA-256 `89220d5bee9409815be009acdd6d168c18daa9a9bbde127f0bf4211bfc227033`. Bei Speicherfehler wird nun der Expedition-Canvas deaktiviert, nur das tatsächliche Fehlerpanel des normalen Canvas dargestellt, keine geparkte Dorf-Spielsteuerung.
- Erneuter echter nativer Run d0aca3c1660c468da3740897377865fe: 1/1 grün, keine Skips, 48,41 s. Status SHA-256 41416d5eb975e6dbb5f3164f78ee07b90effaf98ae35578e327d49ef5d0c9355. Frische Hosted-Gates am korrigierten Head folgen.
