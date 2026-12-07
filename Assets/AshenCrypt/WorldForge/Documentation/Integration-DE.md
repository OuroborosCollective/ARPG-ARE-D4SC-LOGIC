# Core-Integration (ARE / Ashen Crypt)

World Forge erzeugt zwei Dinge:

1. **Kulisse in Unity:** Terrain-Kacheln, Splatmaps, Terrain-Bäume, Details, Prefabs, `ForgedPoi`-Marker. Das ist reine Präsentation.
2. **Core-Map** (`WF_<Profil>_CoreMap.bytes`): eine ganzzahlige Karte für die autoritative Simulation. Sie wird bei *Generate All* bzw. *Respawn* geschrieben, wenn *exportCoreMapAfterBuild* aktiv ist, oder per Knopf *Export Core Map*. Die Datei wird am `ForgedWorld`-Root als `coreMap` verknüpft.

## Format (Version 1, little-endian)

`"WFMAP"`, Version (byte), OriginX/Z (int64 mm), Abstand (int32 mm), Knoten X/Z (int32), Höhen (int32 mm je Knoten), begehbare Zellen (Bitfeld), Hindernisse (x, z int64 mm, Radius int32 mm, Flags byte: 1 = blockiert Bewegung, 2 = blockiert Sicht), POIs (Id, Art, x, z, Radius, Tags), am Ende **FNV-1a 64** über alle Bytes davor. `ForgedWorldMap.FromBytes` lehnt falsche Magie, Version, Länge oder Prüfsumme mit `FormatException` ab. Nichts wird stillschweigend repariert.

Begehbar ist eine Zelle, wenn ihr Gefälle ≤ `maxWalkableSlope` ist (Standard 38°). Die Klippen am Rand und steile Kraterwände sind damit automatisch Wände.

## API (`AshenCrypt.WorldForge.Core`, `noEngineReferences`)

```csharp
ForgedWorldMap map = ForgedWorldMap.FromBytes(bytes);
bool ok   = map.CanStand(xMm, zMm, ArenaSimulation.PlayerRadiusMm); // Zellen + Hindernisse
long y    = map.HeightMm(xMm, zMm);                                  // ganzzahlig bilinear
bool see  = map.HasSight(axMm, azMm, bxMm, bzMm);                    // 250-mm-Schritte wie WoodlandLayout
var camp  = map.FindPoi("ashborn_camp");                             // Id, Kind, Xmm, Zmm, RadiusMm, Tags
var homes = map.FindPois(ForgedPoiKind.NpcHome);
ulong h   = map.ContentHash;                                         // für World-Hash / Save-Bindung
```

Ohne Gleitkomma, Uhr oder RNG. Damit sind die Regeln aus `AGENTS.md` für autoritative Logik erfüllt.

## Anschluss an den bestehenden Core (Vorschlag, nicht automatisch ausgeführt)

1. `Assets/Scripts/Core/AreArpg.Core.asmdef` → `"references": ["AshenCrypt.MemoryForge", "AshenCrypt.WorldForge.Core"]`.
2. Eine Zone-Klasse analog zu `WoodlandLayout` hält eine `ForgedWorldMap` und leitet `CanStand/HeightMm/HasSight` daran weiter. Spawns und NPC-Anker kommen aus `map.Pois` (z. B. `SpawnZone`, `NpcHome`, `NpcWorkplace` für Memory-Forge-Tagesabläufe).
3. Die Runtime lädt die Bytes über `ForgedWorld.coreMap.bytes` (oder `Resources`) und übergibt sie dem Core. Der Core liest keine Unity-Objekte.
4. `Tests/CoreVerification/CoreVerification.csproj`: `<Compile Include="../../Assets/AshenCrypt/WorldForge/Core/*.cs" LinkBase="WorldForge" />`. Dann kann der .NET-Lauf die Karte ohne Unity prüfen.
5. Save-/World-Hash: `map.ContentHash` mischen, damit ein Save nicht still auf eine andere Karte geladen wird.

Story- und Gameplay-Entscheidungen (welche Zone, welche Gegner wo) bleiben beim Besitzer. World Forge liefert nur Geometrie und Anker.

## Prüfung

- `Tests/Editor/WorldForgeEditModeTests.cs`, 9 Tests. Golden-Werte für Seed, RNG und Rauschen, Poisson, Determinismus des Höhen-Stacks, Kachelkanten, Core-Map-Roundtrip, Ablehnung beschädigter Daten. Dazu kommt **ein exakter Abgleich der mitgelieferten Referenzkarte mit der Python-Referenz** (48 Höhen, 48 CanStand, 38 Sichtlinien).
- Der Unity-Editor-Lauf dieser Tests steht noch aus (siehe LIES_MICH_ZUERST).

## Gebaute Orte aus einem Rechteckplan (Rotwellen-Fjord)

Nicht jede Karte entsteht aus Gelände-Rauschen. Für gebaute Orte (Hafen, Burg) backt `WFPlanBake` einen ganzzahligen Rechteckplan in dasselbe WFMAP-Format: Böden werden begehbare Zellen, Gebäude, Mauern und Pfeiler bleiben gesperrte Zellen (damit blockieren sie auch die Sicht), Höhen kommen je Knoten aus dem Plan. Rechtecke müssen auf dem Raster liegen, sonst bricht der Bake ab.

Der Rotwellen-Fjord mit der Klippenburg (Akt 10, westlich der Aschenzoll-Station) ist so gebaut:

- Plan: `Editor/WFRotwellenFjordPlan.cs` (15 Parzellen, 12 Hindernisse, Throntreppe 0 → 2,4 m), Raster 1 m, x −70…−12 m, z −22…138 m.
- Zonenanker: je Parzelle ein POI `fjord.<id>` mit Tags `fjord-zone,place=<raum>,name=<Name>,rect=W:E:S:N` (mm), dazu der Pflichtanker `arrival` am Fährsteg. Gebäudeanker (Version 2): je Gebäude/Pfeiler ein POI `fjord.bau.<id>` mit `fjord-building,place=…,name=…,rect=…`; der Anker selbst steht 1,5 m vor der ersten erreichbaren Seite. Der Core liest beides als `FjordLayout` (Teilräume, Grundrisse); Präsentation und `FjordBaukunst` bauen daraus, nicht aus einem zweiten Plan.
- Veröffentlicht: `Assets/Resources/ARE/RegionalMaps/fjord.rotwellen.v2.bytes`, Hash `EF8F886F1C9BEC72` (`BorderlandMaps.FjordHash`). Wie bei den übrigen Grenzregionen wird eine veröffentlichte Datei nie überschrieben; eine andere Karte braucht eine neue Version.
- Erzeugen ohne Unity: `dotnet run --project Tests/WorldForgeCoreVerification -c Release -- --bake-fjord` (schreibt nur, wenn die Datei fehlt, sonst prüft es Byte-Gleichheit). Im Editor: *Tools › World Forge › Grenzregion › Rotwellen-Fjord backen*. Beide backen denselben Plan.
- Prüfung: `WorldForgeCoreVerification` backt den Plan erneut und vergleicht mit der veröffentlichten Datei; alle Anker müssen mit dem Spielerradius erreichbar sein. `CoreVerification/FjordWorldTests` prüft Begehbarkeit, Wände, Sicht, Höhen, den echten Weg Station → Fährsteg → Hafen → Klippenweg → Vorburg → Rittersaal → Hochsitz und den Spielstand.
