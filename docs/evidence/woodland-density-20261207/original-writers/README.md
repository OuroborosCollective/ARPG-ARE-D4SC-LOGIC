# Originalschreiber der historischen Wildwald-Spielstände

Dieser Ordner belegt, woher die Original-Spielstände der Tests stammen. Die Dateien sind eingefrorene Kopien; ihre Bytes werden nicht nachbearbeitet.

- `WoodlandFixtureExporter.cs` schrieb die Stände mit dem unveränderten Core der jeweiligen Revision.
- `legacy-`, `main-` und `pr-source-manifest.json` binden die drei Quellstände (16 Gegner erste Anlage, Kammweg-Wald auf main, 24 Gegner aus dem damaligen PR-Zweig) an ihre Dateihashes.
- `*-originals.json` enthalten die exportierten Stände, `*-source-readback.json` die Rücklesungen vor dem Build, nach dem Build und nach dem Export.
- `WoodlandCollisionOriginals.cs` und `WoodlandCollisionFixtureContract.cs` sind die Kopien, die auch unter `Assets/Tests/PlayMode/` liegen.

Der Stand mit acht toten Gegnern liegt getrennt unter [`../eight-dead-original-writer/`](../eight-dead-original-writer/). Was öffentlich ist und was lokal bleibt, steht in [`../PUBLIC-EVIDENCE.md`](../PUBLIC-EVIDENCE.md); die Ergebnisse stehen in [`../recovery-acceptance.md`](../recovery-acceptance.md) und [`../main-886-acceptance.md`](../main-886-acceptance.md).
