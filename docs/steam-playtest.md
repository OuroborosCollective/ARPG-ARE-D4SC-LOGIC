# Windows x64 und Steam Playtest

Der aktuelle Lieferumfang ist ein **Windows-ZIP, unabhängig von Steam**. Die Steam-Abschnitte beschreiben den vorbereiteten, optionalen Betrieb für später; Steam-Anmeldung, Upload und Aktivierung sind aktuell nicht freigegeben. Diese Anleitung ist kein Nachweis eines ausgeführten Windows-Builds, eines erfolgreichen Uploads oder einer freigegebenen Steam-Version. Zu jeder Abnahme gehören der vollständige Git-Commit, das versiegelte Artefakt und die tatsächlich beobachteten Ergebnisse.

## 1. Voraussetzungen und Grenzen

| Bestandteil | Festgelegter Stand |
| --- | --- |
| Unity | `6000.6.8f1`, gültige Editor-Lizenz und verfügbares **Windows Build Support (Mono)** für diesen Editor/Host |
| Player | `StandaloneWindows64`, `Mono2x`, `AshenCrypt.exe` |
| Projektidentität | Company `OuroborosCollective`, Product `ARE Ashen Crypt`; für die vorhandene lokale Speicherung beibehalten |
| Build Uploader | `com.veugeljame.builduploader` **3.4.0**, Git-Pin `1ef2c8056d90253250e064096d21fb31235e12c8` |
| Lokale Werkzeuge | Git und Python **3.9 oder neuer**, jeweils für den Editor-Prozess erreichbar |

Der Pin steht in [manifest.json](../Packages/manifest.json); die Paketversion ist im [gepinnten Upstream-Paket](https://github.com/JamesVeug/UnityBuildUploader/blob/1ef2c8056d90253250e064096d21fb31235e12c8/package.json) nachlesbar. Die Integrationsgrenzen liegen in [WindowsSteamBuild.cs](../Assets/Editor/WindowsSteamBuild.cs), [SteamPlaytestUpload.cs](../Assets/Editor/SteamPlaytestUpload.cs) und [steam_playtest.py](../scripts/ci/steam_playtest.py).

Der Checkout muss auf einem vollständigen, kleingeschriebenen 40-stelligen Commit stehen. Getrackte Änderungen blockieren den Build. Der Windows-Eingabevertrag erlaubt ausschließlich drei beobachtete Unity-Serialisierungen in sonst bytegleichen PlayerSettings: Leerraum bei `ps4NPTitleSecret` und `metroCertificatePassword` sowie den automatisch erzeugten PS4-Packagingwert. Originalbytes und Rückstellung werden privat protokolliert. Alle anderen Änderungen bleiben erhalten und blockieren. Paketimport und authored Einstellungen vorher abschließen; während des Builds weder Checkout noch Quellen wechseln.

Die bestehenden lizenzierten Inhalte müssen lokal bereitgestellt sein: `EntryHero.prefab`, die Einstiegsszene, die Arena sowie die Wildwood-Szene mit zugehöriger `Wildwood.bytes`. Der Builder prüft die drei Szenen und das Spieler-Prefab; ein öffentlicher Quellcode-Checkout allein erfüllt diese Voraussetzung nicht. Private Quellassets werden nicht ins öffentliche Repository aufgenommen.

`ARE_WINDOWS_PRIVATE_INPUTS` muss auf eine **absolute Datei außerhalb des Projekts** zeigen. Sie enthält die vorab zugeordneten privaten Assetpfade relativ zur Projektwurzel, UTF-8 und jeweils NUL-terminiert. Sie stammt aus der tatsächlichen Bereitstellung des vorhandenen Spiels. Eine vorhandene Deklaration bei einem Fehler nicht blind neu erzeugen: zuerst fehlende oder unerwartete Dateien und deren Herkunft prüfen. Auch ignorierte `.meta`, `.cs`, `.dll` und `.rsp` zählen als Eingaben.

[WindowsBuildInputs.cs](../Assets/Editor/WindowsBuildInputs.cs) vergleicht diese Liste mit sämtlichen tatsächlich nicht getrackten Assets. Zusätzlich sind genau die dort aufgeführten, von Unity erzeugten ProjectSettings-Dateien zulässig. Dateien, Größen und SHA-256 werden vor und nach dem Build verglichen; fehlende, zusätzliche oder geänderte Eingaben blockieren. Die Liste, Git-Ausschlussregeln und Paket-Lockdatei müssen ebenfalls unverändert bleiben. Eine gleiche Dateiablage allein beweist noch keine Kopie aus dem Hauptprojekt; dafür die ursprünglichen und bereitgestellten Bytes separat vergleichen.

Die vollständigen Inventare und gegebenenfalls originalen Settings bleiben unter `Library/WindowsBuildInputs/<Transaktion>/` privat. Der Kandidatenbericht bindet sie mit `buildInputsSha256` und `settingsProjectionReceiptSha256`; das ZIP enthält keine privaten Quellinventare. Ein verbliebenes `pending.json` bedeutet eine unvollständige oder gescheiterte Transaktion. Deren Receipt und Originale vor einer neuen Transaktion untersuchen und erhalten.

Die Integration verwendet die bestehende Spielsimulation mit ihrem **100-ms-Takt** und die vorhandene Präsentation. Controller/Steam Input, Steam Cloud, Achievements, IL2CPP und neue Grafik- oder FPS-Profile sind kein Bestandteil dieses Ablaufs. Ein Linux- oder macOS-Buildhost ist erst verwendbar, wenn das passende Windows-Modul dort tatsächlich verfügbar und geprüft ist; andernfalls einen entsprechend eingerichteten Windows-Host verwenden.

## 2. Windows-Kandidaten bauen, versiegeln und verpacken

Die Beispiele verwenden **PowerShell**. Alle Beispielpfade sind Platzhalter; Verzeichnisse für Logs und private Konfiguration vorher außerhalb des Kandidaten anlegen. Das Projekt darf nicht gleichzeitig in einer zweiten Editor-Instanz geöffnet sein. Im Standalone-Profil muss **Mono** eingestellt sein; der Builder lehnt eine abweichende Plattform, Architektur oder Laufzeit ab.

```powershell
$AshenProject = "C:\path\to\ashen-crypt"
$AshenUnity = "C:\path\to\Unity.exe"
$AshenPython = "python"
$AshenPrivate = "C:\path\to\private-build-data"
$AshenSha = (git -C $AshenProject rev-parse HEAD).Trim()
$AshenVerifier = Join-Path $AshenProject "scripts\ci\steam_playtest.py"
$env:ARE_BUILD_SOURCE_SHA = $AshenSha
$env:ARE_WINDOWS_PRIVATE_INPUTS = Join-Path $AshenPrivate "windows-private-inputs.zlist"
$env:ARE_WINDOWS_CANDIDATE_DIR = Join-Path $AshenProject "Builds\Windows64\$AshenSha"

& $AshenUnity -batchmode -quit -projectPath $AshenProject -buildTarget Win64 `
  -executeMethod AreArpg.EditorTools.WindowsSteamBuild.BuildWindows64 `
  -logFile (Join-Path $AshenPrivate "windows-build.log") | Out-Host
if ($LASTEXITCODE -ne 0) { throw "Windows-Build fehlgeschlagen; Log prüfen." }
```

Alternativ im geöffneten Windows-x64-Editor: **ARE ARPG → Steam Playtest → 1. Build Windows x64 candidate**. Ohne `ARE_WINDOWS_CANDIDATE_DIR` ist `Builds/Windows64/<Commit>` der Standard. Ein anderer Kandidatenpfad muss absolut sein; innerhalb des Projekts ist nur ein Unterverzeichnis von `Builds` erlaubt. Symlinks/Junctions und nicht leere Kandidatenverzeichnisse werden abgelehnt. Nach einem gescheiterten Build dessen Verzeichnis zur Diagnose erhalten und für einen neuen Versuch einen neuen leeren Pfad wählen.

Der erfolgreiche Builder erzeugt `player/AshenCrypt.exe` mit Begleitdateien sowie `build-report.json`. Er prüft Unitys BuildReport, unveränderten Commit, Paket-Lock-Hash, saubere getrackte Quellen und identische private Eingaben vor/nach dem Build. Den ursprünglichen Build-Commit in `$AshenSha` beibehalten, auch wenn das Verpackungswerkzeug später aus einer neueren Revision ausgeführt wird. Danach:

```powershell
$AshenBackup = Join-Path $env:ARE_WINDOWS_CANDIDATE_DIR "player\AshenCrypt_BackUpThisFolder_ButDontShipItWithYourGame"
if (Test-Path $AshenBackup) {
  & $AshenPython $AshenVerifier stage `
    --candidate $env:ARE_WINDOWS_CANDIDATE_DIR --source-sha $AshenSha
  if ($LASTEXITCODE -ne 0) { throw "Diagnoseablage nicht bestätigt; Kandidat und Staging-Berichte prüfen." }
}

& $AshenPython $AshenVerifier seal `
  --candidate $env:ARE_WINDOWS_CANDIDATE_DIR --source-sha $AshenSha
if ($LASTEXITCODE -ne 0) { throw "Versiegelung fehlgeschlagen." }

& $AshenPython $AshenVerifier verify `
  --candidate $env:ARE_WINDOWS_CANDIDATE_DIR --source-sha $AshenSha
if ($LASTEXITCODE -ne 0) { throw "Artefaktprüfung fehlgeschlagen." }

& $AshenPython $AshenVerifier pack `
  --candidate $env:ARE_WINDOWS_CANDIDATE_DIR --source-sha $AshenSha `
  --output (Join-Path $AshenProject "Builds\AshenCrypt-Windows64-$AshenSha.zip")
if ($LASTEXITCODE -ne 0) { throw "ZIP-Prüfung fehlgeschlagen." }
```

`stage` verschiebt ausschließlich den exakt benannten Ordner `AshenCrypt_BackUpThisFolder_ButDontShipItWithYourGame` aus `player` nach `candidate/nonshipping/`. Vorher werden BuildReport und alle übrigen Player-Dateien geprüft; anschließend werden die erhaltenen Diagnosebytes und die übrigen Playerbytes unabhängig erneut gehasht. `staging-plan.json` und `staging-report.json` binden die übereinstimmenden Vorher-/Nachher-Hashes, Größen, den ursprünglichen Build-Commit und den Hash des tatsächlich ausgeführten Python-Skripts. `packager.gitHead` beschreibt dessen Checkout; `scriptMatchesGitHead` unterscheidet bytegleiche Commit-Versionen von lokalen Skriptänderungen. Ohne ermittelbare Git-Herkunft bleiben diese beiden Git-Angaben `null`.

Vorhandene Archive werden nicht zusammengeführt oder überschrieben. Ein Plan ohne abgeschlossenen Bericht bedeutet eine unvollständige Transaktion: Diagnoseablage und Berichte erhalten und untersuchen. Andere unerwartete Dateien werden weder verschoben noch gelöscht. Der unversiegelte, vollständig abgeschlossene `stage`-Schritt kann erneut geprüft werden; ein bereits versiegelter Kandidat wird nicht erneut umgebaut.

`seal` schreibt das Dateiverzeichnis mit Größen und SHA-256-Hashes in `manifest.json`; eine vorhandene Versiegelung wird geprüft statt ersetzt. `verify` liest die Dateien erneut und prüft bei gestagten Kandidaten auch die erhaltene Diagnoseablage und beide Staging-Berichte. Geprüft werden unter anderem Windows-x64-PE-Header, erforderliche Mono-/Spiel-Dateien, BuildReport und sichere Dateipfade. Quellcode, Zugangsdaten, Debugdateien oder unerwartete Player-Dateien führen zum Abbruch und müssen untersucht werden. Die exakt benannten `dstorage.dll` und `dstoragecore.dll` sind zulässige Player-Abhängigkeiten und werden ebenfalls als x64-PE-Dateien geprüft. Sie bleiben im ZIP: Unity dokumentiert in [UUM-131992](https://issuetracker.unity.com/issues/19483/dstoragedll-and-dstoragecoredll-are-present-when-enable-directstorage-setting-is-disabled), dass sie auch bei deaktiviertem DirectStorage enthalten sein können und ihr Entfernen den Playerstart verhindern kann.

`pack` erstellt ausschließlich ein **neues** ZIP außerhalb von `player`, mit dem Player im ZIP-Wurzelverzeichnis und Manifest/BuildReport sowie gegebenenfalls den beiden kleinen Staging-Berichten unter `evidence/`. Die private Diagnoseablage wird nicht verpackt; die Berichte enthalten deren Hash, Größe und kanonischen Ordnernamen, keine Diagnoseinhalte oder einzelnen Diagnosepfade. Das fertige Archiv wird zur Hashprüfung erneut gelesen. Das ZIP kann unabhängig von Steam an Windows-Tester gegeben werden. Exitcode `0` dieser Befehle bedeutet Artefaktprüfung; die erzeugte Evidence behält `runtimeVerified: false` und `steamReadbackVerified: false`. Eine PE-Prüfung führt das Spiel nicht aus.

Unity beschreibt `-buildTarget`, `-executeMethod` und die Prozessargumente in der [Editor-CLI-Referenz](https://docs.unity.com/en-us/engine/6000.6/manual/unity-editor/command-line-arguments/editor).

## 3. Steamworks und private Konfiguration vorbereiten

Der App-Verantwortliche legt in Steamworks aus der Haupt-App eine **separate Playtest-App** an. Deren Windows-Depot, Paketzuordnung und Windows-Startoption werden eingerichtet: ausführbare Datei `AshenCrypt.exe` relativ zur Installationswurzel. Die realen IDs werden aus Steamworks übernommen. Die Haupt-App-ID gehört nicht in `playtestAppId`. Die notwendigen Playtest-Assets, Reviews und Zugangsfreigaben sind eigene Schritte im [Steam-Playtest-Verfahren](https://partner.steamgames.com/doc/features/playtest).

Ein berechtigtes Buildkonto benötigt Zugriff auf diese Playtest-App und die zum Upload erforderlichen Rechte, insbesondere **Edit App Metadata**. Steamworks SDK samt ContentBuilder und dessen SteamCMD-Anmeldecache liegen außerhalb von Repository und Kandidat. Der SDK-Pfad darf auch kein übergeordnetes Verzeichnis dieser beiden sein. Es wird nur `candidate/player` als Depotinhalt übergeben.

`ARE_STEAM_CONFIG` verweist auf eine private UTF-8-JSON-Datei außerhalb von Repository und Kandidat. Sie darf höchstens 16 KiB groß sein und enthält **genau diese vier Felder**:

```json
{
  "playtestAppId": null,
  "windowsDepotId": null,
  "sdkPath": "C:\\path\\to\\private-steamworks-sdk",
  "buildUsername": "YOUR_BUILD_ACCOUNT"
}
```

Dies ist eine absichtlich nicht ausführbare Vorlage: beide `null` durch die tatsächlich vergebenen positiven Integer-IDs ersetzen, SDK-Pfad und Buildkonto eintragen. Der Uploader akzeptiert IDs bis `2147483647`; der Benutzername muss aus 1–64 Buchstaben, Ziffern, Unterstrichen, Punkten oder Bindestrichen bestehen. Zusätzliche oder doppelte Felder, Passwörter und Tokens werden abgelehnt.

Die einmalige SteamCMD-Anmeldung erfolgt interaktiv auf demselben Host, unter demselben Betriebssystemkonto und mit der vom SDK verwendeten SteamCMD-Installation. `+login <Buildkonto>` starten, Passwort und Steam Guard ausschließlich im lokalen Prompt eingeben, mit `info` die Verbindung prüfen und mit `quit` beenden. Den dabei erzeugten Cache privat erhalten; spätere Aufrufe verwenden den Kontonamen ohne Passwortargument. Der Wrapper prüft den vorhandenen Login erneut und führt keine interaktive Erstanmeldung durch. Das entspricht Valves [SteamPipe-CI-Anmeldeverfahren](https://partner.steamgames.com/doc/sdk/uploading).

Unter Windows verwendet der ContentBuilder `builder/steamcmd.exe` und dessen `config`-Verzeichnis. Unter Linux setzt der [gepinnte SteamSDK-Code](https://github.com/JamesVeug/UnityBuildUploader/blob/1ef2c8056d90253250e064096d21fb31235e12c8/Editor/Services/SteamworksService/Data/Steam/SteamSDK.cs) für SteamCMD ein eigenes `HOME` auf `ContentBuilder/builder_linux/home`. Die Anmeldung muss dieselbe Umgebung verwenden; die SteamCMD-Konsole des Pakets übernimmt diese Einstellung. Eine Anmeldung im normalen Benutzer-Home reicht dafür nicht. Auch dieser isolierte Cache bleibt außerhalb des Repositorys.

```powershell
$env:ARE_STEAM_CONFIG = Join-Path $AshenPrivate "steam-playtest.json"
$env:ARE_PYTHON = $AshenPython
```

`ARE_PYTHON` ist optional und bezeichnet die ausführbare Python-Datei ohne zusätzliche Argumente; Standard ist `python` im Windows-Editor, sonst `python3`. Keine Anmeldedateien, SDK-Dateien oder privaten Uploadberichte in Player oder Repository kopieren.

## 4. Steam-Preview und Upload

Preview und Upload müssen denselben sauberen Git-Commit wie das versiegelte Artefakt verwenden. Die Methoden prüfen Manifest und Dateien vor und nach dem Transport. Sie setzen die Buildbeschreibung auf `Ashen Crypt source=<Commit>;manifest=<Manifest-SHA256>` und lassen **`SetLive` leer**. Es wird kein Branch automatisch aktiviert.

Jede Operation reserviert ein neues Verzeichnis `candidate/attempts/<GUID>/` für `upload-attempt.json` und `upload-report.txt`; dessen Pfad erscheint im Unity-Log. Alle Zwischenstände dieser Operation bleiben in ihrem eigenen Verzeichnis außerhalb von `player`. Bestehende Versuch-Verzeichnisse und Symlinks/Junctions werden nicht als neue Berichtziele akzeptiert.

**Bei diesen asynchronen Methoden darf `-quit` nicht gesetzt sein.** Der Wrapper lehnt es ab und beendet den Batch-Editor selbst nach Abschluss:

```powershell
& $AshenUnity -batchmode -projectPath $AshenProject `
  -executeMethod AreArpg.EditorTools.SteamPlaytestUpload.PreviewBatch `
  -logFile (Join-Path $AshenPrivate "steam-preview.log") | Out-Host
if ($LASTEXITCODE -ne 0) { throw "Preview nicht bestätigt; Berichte prüfen." }
```

Die Preview verwendet ebenfalls den überprüften SteamCMD-Login. SteamPipe-Preview erzeugt Logs und Dateimanifeste, ohne einen Build hochzuladen. Frühere Versuchberichte sowie ältere `upload-attempt.json`/`upload-report.txt` im Kandidaten-Wurzelverzeichnis bleiben erhalten. Die Berichte privat aufbewahren und für jeden CLI-Aufruf einen neuen Logdateinamen wählen. Nach der Prüfung der Preview und der nativen Windows-Abnahme:

```powershell
& $AshenUnity -batchmode -projectPath $AshenProject `
  -executeMethod AreArpg.EditorTools.SteamPlaytestUpload.UploadBatch `
  -logFile (Join-Path $AshenPrivate "steam-upload.log") | Out-Host
if ($LASTEXITCODE -ne 0) { throw "Upload nicht bestätigt; Steam und Berichte prüfen." }
```

Interaktiv entsprechen dem die Menüpunkte **Preview Sealed Windows Candidate** und **Upload Sealed Windows Candidate**. Den projektspezifischen Wrapper verwenden; er prüft die Artefaktgrenzen vor der Übergabe an UnityBuildUploader.

Exitcode `0` verlangt einen positiven Upstream-Transportbericht, die SteamCMD-Abschlusszeile für die konfigurierte App und unveränderte Kandidatenbytes. Der Ergebnisstatus lautet dennoch `transport-complete-readback-unverified`. Bei Abbruch oder fehlender Abschlusszeile erst Steam und die Berichte prüfen, bevor erneut hochgeladen wird. Der Transportbericht belegt weder Branch-Zuordnung noch Installation oder Spielstart. Valves [SteamPipe-Dokumentation](https://partner.steamgames.com/doc/sdk/uploading) erklärt Preview, Depots, Builds und `SetLive`.

## 5. Native Windows-Abnahme und Desktop-Bedienung

Das ZIP auf einem **echten Windows-x64-System** vollständig entpacken und `AshenCrypt.exe` mit den zugehörigen Verzeichnissen starten. Für denselben Kandidaten mindestens Einstieg, Bewegung/Kamera, Kampf, Menüs, Arena und Wildwood prüfen. Auflösung/Skalierung, Alt-Tab/Fokuswechsel, Audio, normale Fensterbeendigung sowie Speichern und Laden in einem **neuen Player-Prozess** beobachten. Commit, Manifest- und ZIP-Hash, Windows-/Hardwareumgebung, Player-Log und konkrete Ergebnisse im Abnahmebericht festhalten. Unity-Editor-Tests, Linux-Tests und Dateiformatprüfungen ersetzen diese Abnahme nicht.

| Eingabe | Vorhandene Funktion |
| --- | --- |
| WASD / Pfeile | Kamerabezogene Bewegung |
| Rechte Maustaste ziehen / Mausrad | Kamera drehen / zoomen |
| Linksklick | Sichtbare HUD-/Weltaktionen auswählen |
| `1`, `2`, `4`; `3` halten | CombatV2: Fertigkeiten; Schutz halten |
| Leertaste / `Q` / `X` | CombatV2: ausweichen / Trank / erlernte Heilkunst |
| `E` | Aufheben |
| `F` / `V` / `B` / `H` | NPC grüßen / versorgen / angreifen / ausrauben |
| `K` / `I` / `L` / `O` | Held / Tasche / Quests / Begleiter |
| `P` / `U` / `F8` | Fähigkeiten / Werte / Optionen |
| `J` | Kontextabhängig Spuren bzw. Ressourcenland |
| Esc | Offenes Menü/Dialog schließen |
| `R` | Vorhandene Neustart-/Checkpoint-Aktion |

Im älteren Kampfmodus bleiben `1`–`4` Fertigkeitstasten. Die Belegung folgt [ArenaRuntime](../Assets/Scripts/Runtime/ArenaRuntime.cs) und [MenuPresentation](../Assets/Scripts/Runtime/MenuPresentation.cs); Aktionen hängen vom jeweiligen Spielzustand ab. Gemessene Bildraten und Darstellungsprobleme werden pro Testsystem erfasst, nicht aus dem Buildziel abgeleitet.

## 6. Steam-Readback und Freigabe

Nach einem Upload in Steamworks die **richtige Playtest-App, Windows-Depot-ID, neue Build-ID und Beschreibung mit Commit/Manifest-Hash** unabhängig abgleichen. Eine gewünschte Branch-Aktivierung erfolgt separat durch den App-Verantwortlichen; vorher den bisher aktiven Build für eine Rücknahme dokumentieren. Anschließend die tatsächlich aktive Zuordnung erneut prüfen. Erst ein über den Steam-Client installierter und gestarteter Build belegt den Steam-Verteilungsweg. Testerzugang und Playtest-Status werden separat in Steamworks freigegeben.

Das vorhandene `readback`-Kommando erfasst authentische Publisher-Antworten, implementiert aber noch **keine bestätigte semantische Prüfung ihres Antwortvertrags**. Ein berechtigter Publisher-Key wird ausschließlich als Umgebungsvariable `ARE_STEAM_PUBLISHER_KEY` auf dem vertrauenswürdigen Host bereitgestellt. Er gehört weder in die JSON-Konfiguration noch in Befehlsargumente, Player oder öffentliche Evidence. Valve dokumentiert die [Publisher-Authentifizierung](https://partner.steamgames.com/doc/webapi_overview/auth).

```powershell
$AshenSteamBuildId = Read-Host "Tatsächliche Build-ID aus Steamworks"
$AshenSteamBranch = Read-Host "Zu prüfender Branch; public bezeichnet den Standardbranch"
& $AshenPython $AshenVerifier readback `
  --candidate $env:ARE_WINDOWS_CANDIDATE_DIR --source-sha $AshenSha `
  --config $env:ARE_STEAM_CONFIG --build-id $AshenSteamBuildId `
  --branch $AshenSteamBranch `
  --output (Join-Path $AshenPrivate "readback-$AshenSha-$AshenSteamBuildId.json")
```

Die Ausgabedatei muss neu sein. Abgerufen werden ausschließlich `GetAppBuilds`, `GetAppBetas` und `GetAppDepotVersions` aus [ISteamApps](https://partner.steamgames.com/doc/webapi/ISteamApps). Das Ergebnis enthält Antwort-Hashes und redigierte Antworten; auch diese können private Kontometadaten enthalten.

**Capture-only endet absichtlich mit Exitcode `2` und `steamReadbackVerified: false`**, auch bei drei HTTP-200-Antworten. `RESPONSE_CONTRACT_UNVERIFIED` bedeutet „Antworten erfasst, Zuordnung unbestätigt“; `READBACK_CAPTURE_BLOCKED` bedeutet, dass mindestens ein Abruf scheiterte. Validierungsfehler liefern `1`; ungültige CLI-Argumente können ebenfalls `2` liefern. Daher immer Status und tatsächlich neu geschriebene Datei prüfen. Exitcode `2` darf in CI nicht als bestandene Freigabeprüfung behandelt werden.

Für eine automatisierte Steam-Freigabe bleibt ein strikter Parser anhand echter, berechtigt erfasster Antworten zu integrieren und zu testen. Bis dahin sind eine dokumentierte unabhängige Steamworks-Prüfung und die Installation/Abnahme über Steam erforderlich; die bestehende Capture-Datei darf nicht nachträglich auf „verified“ umetikettiert werden. Ein erfolgreicher Quellcode- oder Fixture-Test allein gibt keinen Windows- oder Steam-Build frei.
