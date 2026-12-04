# Art Forge A: Scan-Kapazität und Haupteditor
Stand: 24.11.2026. Lokale Owner-freigegebene Integration, kein GitHub-main-Merge.

- PR-Ausgangspunkt: d09e37259e45e934936ac2ee04aae1c35b72e330.
- RED Vertrag: 37040859c70c4def11c2779bfa0285e2fb8e3f1d, 37 PASS / 2 FAIL, Exit 1; Log SHA256 705e62603335c348b6b22a788c95a55b97f3d513a3344526adbd40434670eac8.
- RED Chromium: f81fbbb3afc1e63c3409ac29f19bd77cc5b69ff1, 0/9; JSON SHA256 ad641bc867b9c67702c8374e3cbed12175f4367956a0183c9ee7c191365f308d.
- GREEN Implementierung: 9d9a567af191b6d39d55e5d1e72f747e4fbfd55e; 39/39 C# (Log 4696b2621cf452a0dc5ea38b9c95499ec9a5aa41ec789a2df17e0e654a8dbeb8), 9/9 Chromium (JSON 3c1917f1602fb69aec84676eb84af2229f08a563fde4d5235c230a33b7b2b3ed).
- 62 Preflights, 5 Gateway-Tests, 23.143 Core-Assertions (Log f58810f94f987a7c03f23580b164d664173ee789877837ede87d43702a23bb8d) am GREEN-Implementierungsstand.
- Alte Browserharnesses zunächst 6/12 bzw. 11/13, da synthetische Server gebundene Abbruchabrufe noch nicht kannten. Originalberichte unverändert erhalten. Nach expliziter Prüfung des Abbruchs und Erhalt der Pollgrenzen auf 485c0e68d09b5d56df49690b6c21bc35563ff888: 12/12 Revisionsrennen (63688ea4b95b2957edae3d5be4e2774406adef50c0e1df62fe07904a6717cc3a), 13/13 Polling-Fälle (71a3d52c826e214292d3426c2fb37917f65b1e7553e420164bdf6a65f95a43d4).
- Neuer Transport: maximal acht offene Serveraufträge, nur abgeschlossene Tasks bei Kapazitätsdruck freigeben; Browser maximal zwei laufende Detailabrufe, letzte Auswahl zusammenfassen, gebundene Abmeldung beim Verlassen und fail-closed 410. Keine Änderung an Graphschema, Autorität, Spielständen oder Tick.
- Aktive lokale Integrationsbasis 976cb6faf30fbc0a76ab9f9b80128ecc1c0acdf9. Beide Dokumentationskonflikte sind reine Anhänge und wurden vollständig erhalten. Private Assets und lokale Editor-Einstellungen sind nicht Teil des Merge-Trees.
- Grenzen: Browserharnesses nutzen synthetische API-Antworten. Native Abbruchroute, Live-HTTP, physisches Gerät, PlayMode und Studio bleiben bis zu passenden echten Nachweisen offen. Die früheren sechs Baselinefehler und 52 Skips werden nicht umetikettiert.
