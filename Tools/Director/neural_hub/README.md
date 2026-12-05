# Ashen Neural Hub – isolierter mcp-use-Pilot

28 Fachberater-Schnittstellen + `director_consult`, `director_snapshot`, `director_sources` und `director_source_discover`, dazu 28 Beratungs-Prompts. Nur lesende, regelbasierte Entwicklungsvorschläge anhand bereitgestellter GitHub-Issues; **keine 28 laufenden KI-Modelle**. mcp-use 2.12.7 und Zod 4.6.7. Unity 6000.6.8f1.

**Abnahmegrenzen:** `tools/list`, `tools/call`, `prompts/list` nur im isolierten MCP-Test; keine Unity-Projektausführung, kein externer Netzport, keine produktive Autorität. Der Server prüft die erwarteten Byte-Hashes gegen `docs/ARCHITECTURE.md` und `neural_catalog.json`. Git-Revision bleibt ein *claim* bis der Director sie selbst mit dem kanonischen Git-HEAD abgleicht. Der Server behandelt übergebene Issue-Daten als NICHT unabhängig verifiziert.

## Voraussetzungen für die vollständige Bridge-Abnahme

`director_bridge.py` ist der Host-Adapter hinter dem bestehenden autorisierten
Sovott-Broker. Ein Repository-Klon oder Hub-Image installiert weder den
Dienstnutzer `unityarpg` noch den kanonischen Director. Die Bridge verwendet
die vorhandenen Dateien
`/var/lib/unityarpg/.local/share/unity-game-director/project.json` und
`/var/lib/unityarpg/.local/share/unity-game-director/scripts/director.py`.
Der echte Runner muss `project_status` als `unityarpg` ausführen können;
derselbe Dienstnutzer liest unabhängig Git-HEAD und Remote des konfigurierten
Unity-Projekts. Root für die begrenzten Docker-/`runuser`-Operationen ersetzt
keine vorgelagerte Broker-Autorisierung.

Quell-SHA und Unity-Worktree-SHA sind getrennte Identitäten. Jede muss zum
eigenen tatsächlich gelesenen Checkout passen; beide müssen nicht identisch
sein. Der Quell-Checkout muss sauber sein. Der Director muss für den
konfigurierten Unity-Worktree `6000.6.8f1`, die erwartete Unity-SHA sowie leere
`tracked_changes` und `untracked_game_inputs` zurückmelden. Bestehende aktive
Unity-Worktrees und ihre Refs dürfen dafür nicht bereinigt, überschrieben oder
umgestellt werden.

Zur Abnahme gehören außerdem das unabhängig geprüfte unveränderliche
CI-Image, aktuelle Issue-Daten aus dem zugelassenen GitHub-Zugriff und Docker
mit Unterstützung für sämtliche bestehenden Isolations- und Ressourcengrenzen.
Der Probecontainer behält `--network none`, `--read-only`, `--cap-drop ALL`,
`--security-opt no-new-privileges`, `--memory 256m`, `--cpus 1` und
`--pids-limit 64`. Ein separater Probeaufruf ohne diese Ressourcenlimits ist
kein Nachweis für den vollständigen Bridge-Pfad.

Fehlt die autorisierte Director-Installation, bleibt der vollständige Aufruf
`BLOCKED`; eine darauf angewiesene QA-Abnahme bleibt `INCONCLUSIVE`.
Direkte Image-Prüfung, separater MCP-Probeaufruf und Cleanup-Komponententests
behalten ihre eigenen Beleggrenzen. Ihre Einzelergebnisse ergeben keine
gemeinsam ausgeführte Bridge-Antwort. Die externen Command-Doubles der
Unit-Tests sind ausdrücklich kein Installationsverfahren.

Eine verfügbare isolierte Abnahmeumgebung muss eine autorisierte Installation
des echten Runners mit belegter Herkunft und echten Dienstnutzer-/Git-Readbacks
enthalten. Sie darf weder die produktive Config umbiegen noch erfundene
`project_status`-Antworten liefern. Erst ein vollständiger Aufruf belegt die
gemeinsame Antwort mit `imageSource` und zwölf Quellhashes, Director-Readbacks
vor und nach dem Probeaufruf sowie verifizierter Container-Abwesenheit.
Abbrüche während des Probeaufrufs und während des Aufräumens brauchen eigene
Prozess-/Container-Readbacks. OAuth-/Broker-Abnahme und die übrigen Kriterien
von Issue #94 bleiben zusätzliche Grenzen; Unity-Runtime bleibt hier `false`.

## Container

Buildkontext ist das **Repository-Root**, nicht dieses Verzeichnis.

```sh
docker build -f Tools/Director/neural_hub/Dockerfile -t ashen-neural-hub:pilot .
docker run --rm --network none --read-only --cap-drop ALL --security-opt no-new-privileges \
  -e ASHEN_REPOSITORY_SHA="<EXAKTER_GIT_SHA>" \
  -e ASHEN_ARCHITECTURE_SHA256="<TATSAECHLICHER_DATEI_SHA256>" \
  -e ASHEN_CATALOG_SHA256="<TATSAECHLICHER_KATALOG_SHA256>" \
  -e ASHEN_SOURCES_SHA256="<TATSAECHLICHER_QUELLENREGISTER_SHA256>" \
  ashen-neural-hub:pilot
```

Die Konfiguration bindet **ausschließlich 127.0.0.1 innerhalb des Containers**. Kein `-p`, keine weitere Docker-Bridge und kein Sovott-Token. Über `docker exec` kann ein autorisierter lokaler Testclient in demselben Container laufen; ein Docker-Netzwerk-Tunnel wäre eine separate Sicherheits-/Auth-Aufgabe. Paketinstallation ist nur im Docker-Build gestattet. `package-lock.json` pinnt den vollständigen npm-Auflösungsbaum; der Dockerfile verwendet `npm ci --omit=optional --ignore-scripts`. Der getrennte Audit vom 18.11.2026 ergab **0 bekannte npm-Advisories** für den geprüften Stand, was keine allgemeine Sicherheitsgarantie ist. Das erste unveränderliche Pilot-Image wurde als `sha256:d95ebc34e8d2ce1e30b9aeebfba757f13e23db06826731fbb4f48af52f308f33` zu Git-SHA `3d6fd8882301a948d0855e1d928d96423b6a658e` geprüft. Produktivfreigabe, Authentifizierung und spätere Artefakt-/Versionsgleichheit sind noch offen.

Paketinstallation ist nur im Docker-Build gestattet; auf dem Host werden **keine** Abhängigkeiten installiert. `advisory.test.mjs` läuft im bereits gebauten Image mit denselben Container-Schutzoptionen (kein Host-`npm install`).

```sh
docker run --rm --network none --read-only --cap-drop ALL --security-opt no-new-privileges \
  ashen-neural-hub:pilot node --test advisory.test.mjs
```

`director_consult` liefert bestenfalls Vorschlagskandidaten, keine autorisierten Umsetzungen. Die nächsten notwendigen Schichten: echte repo-revisionsgebundene GitHub-Issue-Abfrage über autorisierte Sovott-Tools; zusätzliche technische Source/Skill-Provenienz und unabhängige Director-Review; aktualisierter Owner-Architekturvorschlag mit strengem CAS und Evidence.

### Echter isolierter Protokoll-Canary

`mcp_canary.mjs` eröffnet einen flüchtigen localhost-MCP-Server und überprüft echte JSON-RPC/SSE-Antworten: `initialize`, `tools/list` (30 Werkzeuge), `prompts/list` (28 Prompts), `tools/call` auf `director_snapshot`, `advice_world_design` und `director_consult`. Er hinterlässt keinen dauerhaften Container. Die Beratungsantwort bewertet GitHub-Issues nur als vom Director **gelieferte, nicht unabhängig verifizierte** Quelldaten. Das Image startet auch im Test mit `--network none`; keine Veröffentlichung mit `-p`.

### Externe Werkzeugquellen (13 separate Upstreams)

Die versionierte Datei `upstream_sources.json` bindet alle 13 vom Owner gelieferten Unity-Repositories an exakte Git-Commit-SHAs, originale Lizenz-Blob-SHAs, entdeckte `SKILL.md`-Pfade und bereits existierende Director-Fachgebiete. `director_sources` gibt den Katalogstatus aus; `director_source_discover` liefert eine begrenzte Empfehlungsliste für ein Fachgebiet. Keine Tool-Ausführung, kein Editor-Mutationstool und keine fremde KI-Autorität werden aktiviert. Die Quellenangaben und Toolzahlen stammen aus README-/Lizenz-/Tree-Inspektionen, die angeblichen Toolzahlen bleiben ausdrücklich **UNVERIFIED** als voll funktionierender Unity-6000.6.8f1-Toolumfang.

Besty gibt aktuell 873 REST-Skills an, nicht 839. AnkleBreaker unterscheidet 347 benannte Operationen, 80 MCP-Werkzeuge und 269 On-Demand-Funktionen und benutzt eine restriktive Sonderlizenz (keine ungeprüfte Übernahme in ein redistribuierbares Plugin). Offizielle Unity-Skills stehen unter Unity Companion License. Die 37 im offiziellen GitHub-Baum sichtbaren Skill-Dateien und die 44 lokal inventarisierten offiziellen Skillnamen gehören unterschiedlichen Snapshots an und dürfen nicht einfach doppelt addiert werden. Das Abgleichen von 88 lokalen Skills mit externen Inhalten ist eine getrennte Eignungsprüfung.

**Abnahme:** `node --test *.test.mjs` plus `mcp_canary.mjs` prüfen die echte Discovery; der CI-Job erzwingt dazu die SHA-256-Bindung über `ASHEN_SOURCES_SHA256`. Der Hub selbst hat weder Credentials noch Host-/Unity-Zugang. Beim Dockerbau kopiert die Allowlist ausschließlich Metadaten und eigenen Code, keine fremden Upstream-Pakete.

## CI-Image zum unabhängigen Host-Readback

Der Job `neural-image` in `.github/workflows/core-checks.yml` baut den vorhandenen Dockerfile auf der exakten PR-Head-SHA; bei Push/Dispatch gilt die jeweilige Event-SHA. Er löst das fest benannte Node-Basisimage vor dem Build auf einen unveränderlichen Registry-Digest auf und übergibt diesen als `NODE_IMAGE`. Der Lockfile bestimmt die npm-Pakete; Installation und Containerbau erfolgen ausschließlich in GitHub Actions.

Die neu gebaute Image-ID läuft mit `--network none --read-only --cap-drop ALL` und begrenzten Ressourcen durch die Node-Tests, beide MCP-Canaries und den Bridge-Probe-Einstieg. Die Issue-Eingabe ist ausdrücklich eine CI-Fixture. Erst nach erfolgreicher Prüfung exportiert der Job `ashen-neural-image-<source-sha>-<attempt>`: Docker-Archiv, Image-ID, OCI-Revisionslabel, Basisimage-Digest, Quellenhashes, Prüflog und `SHA256SUMS`. `provenance.json` unterscheidet Quellcommit und Event-Commit, damit ein PR-Merge-Ref nicht als getesteter Head ausgegeben wird.

`provenance.json` enthält neben der beobachteten CI-`imageId` zwei aus den Archivbytes geprüfte Identitäten: `imageConfigDigest` ist der SHA-256 des Image-Config-Blobs, `archiveManifestDigest` der SHA-256 des von `index.json` referenzierten OCI-Manifests. Der Export prüft dessen Größe, die Config-Verknüpfung und Layer-Reihenfolge sowie Config, RootFS, Architektur und Betriebssystem gegen den zuvor getesteten Container. Mehrdeutige oder fehlende OCI-Metadaten lassen den Export scheitern.

Nach `docker load` kann `.Id` je nach Docker-Image-Store den gebundenen Config- oder Manifestdigest anzeigen. Ein abweichender String allein beweist deshalb weder fremde Bytes noch Gleichheit. Vor der Übernahme sind der Archiv-SHA-256 und die vollständige Kette `index.json → Manifestblob → Configblob` aus den tatsächlichen Bytes zu prüfen; anschließend müssen geladene `.Id` zu einer dieser beiden gebundenen Identitäten sowie RootFS-Layer, Architektur, Betriebssystem und ausführungsrelevante Config-Felder (`User`, `Env`, `Entrypoint`, `Cmd`, `WorkingDir`, `Labels`, `ArgsEscaped`) zum CI-Readback passen. Die beobachtete Host-ID separat erfassen; niemals eine CI-ID stillschweigend umbenennen oder lediglich gleiche Labels als Identitätsnachweis verwenden.

Der Job veröffentlicht keinen Port, verwendet keine Produktions-Secrets und führt kein Deployment aus. Der vorhandene Neuro-Director übernimmt nur das unabhängig verifizierte Image; dessen aktueller Pin, Dienstnutzer und Unity-Revision bleiben eigene Betriebsgates.
