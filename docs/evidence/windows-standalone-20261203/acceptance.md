# Windows-Standalone: Prüfprotokoll vom 3. Dezember 2026

## Stand und Auftrag

Der aktuelle Lieferweg ist ein eigenständiges Windows-x64-ZIP für Spieltests.
Die Steam-Veröffentlichung ist zurückgestellt; die vorbereitete Anbindung
bleibt optional. Ziel für den direkten Download sind `arelogic.space`,
`ashenkrypt.de` und zusätzlich itch.io. Dieses Protokoll trennt ausgeführte Prüfungen von noch offenen
Schritten. Es behauptet derzeit weder einen veröffentlichten Download noch
einen erfolgreichen Start auf einem Windows-PC.

Der vollständige Windows-Build ist erfolgreich abgeschlossen. Der abschließende
Eingabeabgleich, die getrennte Diagnoseablage, das versiegelte Player-Inventar
und das vollständige ZIP sind geprüft. Das fertige Archiv wurde vom Packager
wieder geöffnet und jede enthaltene Playerdatei gegen das Inventar gehasht.

## Herkunft

| Gegenstand | Identität |
| --- | --- |
| Ausgangs-main mit PR #213 | `83dca5d6aac78a9f84f1f24bf02552db9e77f03d` |
| Geprüfter Quellcommit | `74f57b6f6cbbe10c247b48ffe5846e5f6ee1b005` |
| Quellbaum | `171804c36dad89e6460fee79d4724ce28fb1647d` |
| Separater Packager-Commit | `7791c42d2a8075c7907e04d12130ca28f86f5bbb` |
| Unity | `6000.6.8f1`, Windows Build Support (Mono) |
| UnityBuildUploader | `1ef2c8056d90253250e064096d21fb31235e12c8` |
| Integration | [PR #214](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/pull/214) |

Der Paket-Pin ist in Manifest und Lockdatei identisch. Der tatsächliche native
Unity-Lauf hat das Paket aufgelöst und die Editor-Anbindung kompiliert. Das
installierte Windows-Modul ist separat zurückgelesen worden. Eine Installation
des Moduls ist für sich allein kein Build- oder Laufzeitnachweis.

## Berührte Flächen

| Fläche | Änderung und Grenze |
| --- | --- |
| Produktion | Desktop-Bedienhinweise in `MenuPresentation`; vorhandene Eingabewege bleiben erhalten. |
| Build und Veröffentlichung | Windows-Builder, deklarierte Eingaben, SHA-256-Inventar, ZIP-Prüfung und optionale Steam-Anbindung. |
| Tests | Native Editor-Fälle und portable Artefakt-Fixtures; Fixtures sind als solche zu verstehen. |
| Persistenz | Die bestehende Company-/Product-Identität bleibt erhalten; keine Änderung am Spielstandformat. |
| Effekte | Keine neue Effektlogik. |
| Core | Keine Änderung der Simulation oder ihres 100-ms-Takts. |
| Runtime-Projektion | Angepasste Hilfe ist im echten Unity-PlayMode geprüft; ein Windows-Playerlauf steht gesondert aus. |

## Tatsächlich ausgeführte Prüfungen

### Native Unity-Prüfungen

| Lauf | Quellstand | Ergebnis | Beleg |
| --- | --- | --- | --- |
| Erste zwei Editor-Suites | `2fc145b85e62205ae3a861da9e90094e68779b76` | 49 Fälle, 48 bestanden, 1 fehlgeschlagen | XML SHA-256 `a5b364666433fa131cb9fb0ddab7ae7ca969319229b4e3b963586d3e59866108` |
| Drei Editor-Suites nach Korrektur | `74f57b6f6cbbe10c247b48ffe5846e5f6ee1b005` | **75/75 bestanden**, Unity-Prozess Exit 0 | XML SHA-256 `79f2d21158ad90ef5d16b1bdd6397c6c2cb29be98d841a14a9cb49c6488f2f19` |
| Menü-/Pause-PlayMode-Regression | `2fc145b85e62205ae3a861da9e90094e68779b76` | **1/1 bestanden**, Unity-Prozess Exit 0 | XML SHA-256 `ebb439923122789a0653612b7505979a9bea1cde10c08a1bb77a1da1212824af` |

Die ersten Editor-Prüfungen fanden einen echten Fehler: Unity-Mono unter Unix
verschluckte Backslashes bei der Übergabe an einen nativen Prozess. Der
unveränderte Python-Prozesstest schlug zunächst fehl und bestand nach der
hostabhängigen Argumentquotierung. Es wurde keine Assertion entfernt. Die
abschließenden drei Suites prüfen den Windows-Buildvertrag, die Uploadgrenzen
und die Eingabetransaktion. Temporäre Git-Repositories und Dateisystem-Fixtures
prüfen dabei echte Hashes und Änderungen, aber keine laufende Windows-Simulation.

Der PlayMode-Fall `MenuButtonsOpenModalMenusThatPauseTheCore` wurde im echten
Unity-Editor ausgeführt. Seine beiden betroffenen Dateien sind im abschließenden
Quellstand bytegleich:

| Datei | SHA-256 |
| --- | --- |
| `Assets/Scripts/Runtime/MenuPresentation.cs` | `2607c11909e39ed4bdd2e0e317c4146320f6046acdd230a1064dbec32cea0a23` |
| `Assets/Tests/PlayMode/MobileUiRuntimeTests.cs` | `856958ff81e87ac5f338c5fbcc8b8919ce393d6e76c9a8df4e9bc533a6c6dbbf` |

### GitHub Actions und portable Prüfungen

[Workflow 47086969312](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/actions/runs/47086969312)
ist für den Quellcommit erfolgreich abgeschlossen. Alle vier Jobs bestanden.
Der Core-Job führte **26.137 deterministische Core-Assertions**, **90 portable
Projektprüfungen** mit einer ausdrücklich ausgelassenen Prüfung privater Assets
und **78 Director-Routingprüfungen** aus.

Der Core-Job prüfte den von GitHub erzeugten Testmerge
`28b0f8580b7923e222e2ac547dd6b24cc727e7c3`. Sein unabhängig per Git-API
zurückgelesener Baum ist exakt `171804c36dad89e6460fee79d4724ce28fb1647d`, also
identisch mit dem geprüften Quellstand. Die lizenzabhängige Unity-Actions-Pipeline
war übersprungen; sie wird nicht als Unity-Evidence verwendet. Die nativen
Unity-Belege stammen aus den oben aufgeführten tatsächlichen Editor-Prozessen.

Die portable Szenenprüfung akzeptiert ausschließlich die drei vorhandenen
Spielszenen in ihrer Buildreihenfolge. Eine Gegenprobe mit nur zwei Szenen zeigte
vor der Korrektur die zu weite Zulassung. Berichte ohne Hash der privaten
Eingaben oder ohne Rückstellungsbeleg werden ebenfalls zurückgewiesen.

Der spätere [Packager-CI-Lauf 47090790578](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/actions/runs/47090790578)
bestand ebenfalls mit allen vier Jobs. Der Core-Job führte 26.137 Assertions
und 95 portable Fälle aus, davon 94 bestanden und ein vorhandener Private-Asset-Skip.
Sein Testmerge `8a56b594900cc0c427c5b8c25c1746860b21f16f` hat den unabhängig
gelesenen Baum `e303e1d813896229b7198ca228cb9cba8a8cc900`, identisch mit dem
Packager-Commit `7791c42d2a8075c7907e04d12130ca28f86f5bbb`.

## Private Eingaben und Quellschutz

Der Builder erhält eine externe, NUL-separierte Deklaration der tatsächlich
bereitgestellten privaten Assets. Sie enthält **22.427 Dateien** und hat SHA-256
`8332319fd7d552f48f7908f913bb91b00562adb1cdcecd5f4511eff5821bacd1`.
Der Eingabevertrag erfasst außerdem die tatsächlich vorhandenen, ausdrücklich
zulässigen generierten ProjectSettings-Dateien. Die vollständigen Inventare und
originalen Settings verbleiben privat; sie gehören nicht in den Download.

Vor und nach dem Build werden die Quelldateien, Paket-Lockdatei, Deklaration,
Ausschlussregeln und privaten Eingabebytes geprüft. Nur drei konkret beobachtete
Unity-Serialisierungen sonst bytegleicher PlayerSettings dürfen rückgestellt
werden. Ein unbekannter Unterschied blockiert und bleibt zur Untersuchung
erhalten. Ein fehlgeschlagener Vorgang kann keine verifizierten Digests liefern.

## Tatsächlicher Windows-Build und Verpackung

Unity meldet `Succeeded`, `StandaloneWindows64`, `Mono2x`, **0 Fehler und 54
Warnungen**. Der Buildprozess beendete sich mit Exit 0. Der BuildReport hat
SHA-256 `acec7914b64b0be991ea50db4ca21af85daade9f0972e2c20aaef86ee6de4694`.
Sein Quellcommit bleibt `74f57b6f6cbbe10c247b48ffe5846e5f6ee1b005`; die spätere
Python-Verpackung verändert diese Herkunft nicht. Zwischen Spiel-Build und
Packager-Revision sind `Assets`, `Packages` und `ProjectSettings` unverändert.

Der Eingabebeleg wurde nach dem tatsächlichen Build mit `inputs-verified`
abgeschlossen. Vorher und nachher beträgt der Inventarhash
`ac4c0c96a057ee9c8bfae868a013913f0d3e42a5ec1b432d74391a3f273dcda1`.
Er umfasst 22.427 deklarierte private Dateien und 20 zulässige generierte Settings.
Der Rückstellungsbeleg hat SHA-256
`5339cf15bd5c09f9e63d78c230d3c43d6495e3d9210f1538b95d97f06f0ab88a`.
Danach waren getrackte Dateien sauber und kein Eingabevorgang mehr offen.

Das native Log enthält unter anderem veraltete Unity-API-Aufrufe, asynchrone
Aufrufe und Serialisierungshinweise in bestehenden Asset-Skripten sowie
SpeedTree-Shaderwarnungen für DX11/DX12. Diese Warnungen bleiben erhalten;
der erfolgreiche Build ist keine visuelle oder akustische Windows-Abnahme.
Der Original-Loghash lautet
`f7c7d9ca4ca6fd0ccf51074140314ac77ff7c223383bfe378c016df762c25252`.

Unity erzeugte neben dem Player einen ausdrücklich nicht auszuliefernden
Backupordner. Der neue `stage`-Schritt bewahrt dessen eine Datei mit 229.767 Bytes
außerhalb des Players und bestätigt vor/nach der Verschiebung identische Hashes.
Die beiden tatsächlichen DirectStorage-DLLs bleiben erhalten. Ihre Bytes stimmen
mit dem installierten offiziellen Windows-Mono-Modul überein; beide sind x64-PE-Dateien.

| Gegenstand | SHA-256 |
| --- | --- |
| Tatsächliches Packagerskript, bytegleich mit seinem Commit | `02cd0fc2dc424dc5af775570c4d108637d252c90dc6bfaec878f3341e175caa9` |
| Staging-Beleg | `56d0eeb45ead5b8937bdb932f1d230e9831c32667dbd96b159710f095518d7e1` |
| Player-Inventar: 207 Dateien | `9ad4cc0b9b93d858a51e5c26d125132cac7c74069b95756bd2ac75bdb0cf6631` |
| `dstorage.dll` | `cae65787f61514bec6f012f44546e68b19e39d8854a9ab52af813370d44b272a` |
| `dstoragecore.dll` | `cf85b19a92a8276f8baca0db9bbcd60735bad50768deb303d310e84d5f4fdd11` |

Die Packaging-Gegenprobe reproduzierte zuerst das fehlende Staging-Kommando und
die abgewiesenen DirectStorage-Dateien. Danach bestanden 22/22 gezielte Fälle
sowie 94 portable Prüfungen bei einem vorhandenen Private-Asset-Skip. Der
unabhängige Quellreview fand keinen Blocker. Am echten Build bestanden anschließend
`stage`, `seal`, `verify` und `pack`, jeweils mit Exit 0. Die Berichte behalten
`runtimeVerified: false`.

### Fertiger Downloadkandidat

| Merkmal | Wert |
| --- | --- |
| Datei | `AshenCrypt-Windows-x64-test-74f57b6.zip` |
| Größe | **892.008.677 Bytes** (rund 892 MB) |
| SHA-256 | `ae9fd26f4336e0d2aa303028b8e0bc93d19c0e55eacde9c4768699b3f1a40b37` |
| Inhalt | 207 Playerdateien und vier kleine Herkunftsberichte |
| ZIP-Prüfung | Alle Playerbytes und eingebetteten Belege nach Kompression erneut gelesen und verglichen |
| Windows-PC-Test | Ausstehend |
| Öffentlicher Download-Readback | Ausstehend |

Der vollständige Player liegt direkt im ZIP-Wurzelverzeichnis. Nach dem Entpacken
wird `AshenCrypt.exe` aus diesem Ordner gestartet; Begleitdateien bleiben daneben.
Die Website- und itch.io-Veröffentlichung müssen genau diese Archividentität
übernehmen beziehungsweise ihre tatsächlich ausgelieferten Bytes gesondert belegen.

## Reale SDLC-Fortsetzung

Der ursprüngliche Collector-Abbruch wegen fehlender attestierter Netzisolation
bleibt als historischer Fehler erhalten. [CI-Lauf 47089385867](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/actions/runs/47089385867)
führte auf `0b6f85a13c13419ac38dd879532c0e01884db7df` den tatsächlichen Collector
mit Node 24.16.0 in einem Container mit `--network none`, nur Loopback,
schreibgeschütztem Root-Dateisystem und abgegebenen Linux-Capabilities aus.
Der Container- und Runtime-Exitcode war jeweils 0; Task- und Gatezustände blieben
unverändert. Der Collector hat `EVD-bb7a5c277591bf67` erzeugt. Die tatsächlichen
Dateibytes wurden anhand ihrer Längen und SHA-256-Werte übernommen; anschließend
bestand `validate-run` auch im Arbeitscheckout. Dieser Konfigurationsnachweis
belegt weder einen Windows-Spielstart noch eine Website-Veröffentlichung.

Die spätere PM-/BA-Fortsetzung löst den dokumentierten Blocker über die reguläre
CLI auf und ergänzt den vom Owner gewünschten itch.io-Kanal. Sie erfindet keine
rückwirkende Ausführung der bereits vorhandenen Implementierung.
Der unabhängige BA- und PM-Review ist abgeschlossen: Das Requirements-Gate ist
regulär bestanden, `BA-001` und `PM-002` sind abgeschlossen, `MOB-001` ist bereit.
Integration, QC und finale Abnahme bleiben offen. Der Run bestand anschließend
erneut `validate-run`; seine Authority-Version ist 23. Ein bestandenes
Anforderungsgate ist keine bestandene Produktabnahme.

## Offene Nachweise

- Öffentliche HTTPS-Auslieferung und Vergleich des tatsächlich heruntergeladenen ZIP.
- Start, Eingabe, Grafik, Ton und Speichern/Laden auf einem echten Windows-x64-PC.
- Abschluss der formalen SDLC-Implementations-, Integrations- und QC-Übergaben.

Steam-Login, Steam-Upload, Branch-Aktivierung und Steam-Client-Abnahme sind für
diesen direkten Windows-Testdownload zurückgestellt. Es wurde keine neue
Steam-Veröffentlichung ausgeführt.

Die Bedien- und Betriebsanleitung steht in [Windows x64 und Steam Playtest](../../steam-playtest.md).
