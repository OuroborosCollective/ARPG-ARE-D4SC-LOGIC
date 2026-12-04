# Evidence- und Produktionsvertrag

DIRECTOR_HOME bezeichnet das auf dem Host konfigurierte Installationsverzeichnis des vorhandenen Directors.

Sicherer Ablauf: aktuelle Projekt-Identitaet -> SHA/Memory/AGENTS -> Aenderungsgraph -> isolierter Diff -> lokaler Test -> Unity EditMode/PlayMode -> Artefakt/Signatur -> Samsung Galaxy Tab A9 -> unabh. Readback -> Memory.md -> Merge.

**Evidence-Grenzen**: `Quelle` (Git-SHA und Files), `Core` (deterministischer Test), `Unity` (echter Editor mit PID/Pin), `Build` (vollstaendiger Job + Artefakt-Hash), `Device` (adb/installierter Build/Geraeteidentitaet), `Runtime` (tatsaechlicher Tick/Gameplay), `Persistenz` (echtes Save/Restore) separat dokumentieren. Status `PASS`, `FAILED`, `BLOCKED`, `UNVERIFIED`, `QUEUED` nicht vermischen.

Der bestehende Editor- und Director-Host verbleibt `$DIRECTOR_HOME`. Dieses ChatGPT-Paket laesst die Host-Python-Runner am Ort und fuegt KEIN eigenes portables `mcp.json` hinzu; andernfalls wuerde ein lokaler StdIO-Pfad auf dem ChatGPT-Server als vermeintlich funktionierende Verbindung deklariert. Verwende den bereits vorhandenen Sovott-v2-Zugriff nur wenn tatsaechlich in dieser Sitzung verbunden.

## Bereits vorhandene Kataloge (VPS 2026-11-16)
44 Eintraege `official-unity-catalog.json`; 29 Eintraege `gamedev-catalog.json`; 15 `spec-workflow-catalog.json`. Damals alle Hashes lokal geprueft, heute erneut pruefen. 6 echte lokale Director-Aktionen; nicht noch einmal importieren.

Spezielle Host-Validatoren: `scripts/integration_audit.py`, `scripts/validate_quest_graph.py`, `scripts/validate_world_descriptor.py`, `scripts/asset_intake.py`. Diese Skripte laufen *nur* wenn der aktuelle Host sie wirklich ausfuehrt; nicht im ChatGPT-Skill-ZIP enthalten und nicht als bereits ausgefuehrt angeben.

## Arelogic-Cloud-Katalog

Der bestehende stdio-Launcher bietet die Aktion `asset_catalog` an. Die Implementierung liegt in `Tools/Director/cloud_catalog.py` und `Tools/Director/cloud_catalog_hook.py`. Der Hook ergänzt die Werkzeugliste und leitet nur diese Aktion weiter. Die Hostkonfiguration `cloud-assets.json` gehört in das permanente Director-Verzeichnis. Sie bindet Unity-Organisation und Projekt an den vorhandenen, revisionsgeprüften Unity-Cloud-Transport und dessen private Anmeldung.

`refresh` paginiert Unity Cloud und ersetzt den Index erst nach vollständig gelesener Antwortfolge. Die Abfrage zeigt den Zeitpunkt der gespeicherten Sicht. Kategorien beruhen auf Namen, Typen, Tags und Dateipfaden. Qualitätswerte sind nur vorhanden, wenn Unity sie liefert. Das Suchergebnis bewahrt Asset-ID, Cloud-Version und Änderungsmarke für die anschließende Abfrage. Ein fehlgeschlagener Abruf bleibt ein Fehler.

`stage` verlangt eine ausdrückliche Auswahl mit `execute=true`. Es löst Abhängigkeiten über deren konkrete Cloud-Versionen auf, speichert ausschließlich unterstützte Quell- und Metadateien im privaten Director-Verzeichnis und schreibt ihren SHA-256-Nachweis. Die vorhandene World-Forge-Prüfung bleibt beim Import ins private Editor-Verzeichnis aktiv. Der Katalog, Vorschaubilder, Quell- und Lizenzdateien bleiben auf dem autorisierten Host.

### Installation auf dem Director-Host

Kopiere `Tools/Director/cloud_catalog.py` und `Tools/Director/cloud_catalog_hook.py` nach `$DIRECTOR_HOME/scripts/`. Sichere die vorhandene `mcp_server.py`. Registriere den Hook mit dem konfigurierten Python im Verzeichnis `$DIRECTOR_HOME/scripts/`:

```sh
python3 -c 'from pathlib import Path; from cloud_catalog_hook import register_in_source; p = Path("mcp_server.py"); p.write_text(register_in_source(p.read_text()))'
```

Die private Datei `$DIRECTOR_HOME/cloud-assets.json` benötigt `schema` (`ashen.director.cloud-catalog.v1`), `organizationId` und `projectId` (kanonische UUIDs), `organizationNumber` (Ziffernfolge als String), `python` (Interpreterpfad), `clientRoot` (lokaler Checkout des gepinnten Cloud-Clients) und `authCache` (privater Anmeldecache). Starte eine neue Director-Sitzung und prüfe `tools/list` auf `asset_catalog`.
