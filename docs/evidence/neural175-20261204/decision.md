# Issue #175 und #176 – keine Controller-Aktivierung

Stand 4. Dezember 2026, Main `8c5d310c0dac72fea873c1fb8c97d846c6e5f9c9`.

#175 erlaubt eine neue Controller-Version nur, wenn Teil 3 (#174) einen belastbaren Mehrwert zeigt und der Owner sie freigibt. Für den negativen Fall verlangt das Issue: keine Aktivierung, eine dokumentierte Entscheidung und die verbleibenden Grenzen. Das Integrationshandbuch #176 sagt in Abschnitt 9 ebenso: „Keine Aktivierung bei unklarem Resultat.“ Dieser Beleg hält den negativen Fall fest.

## Entscheidung

Es wird keine neue Controller-Version aktiviert, zugewiesen oder migriert. Die ausgelieferte Utility mit den Release-v1-Hashes bleibt der einzige Spawn-Controller. Der Shadow-Observer bleibt opt-in und ist standardmäßig nicht gesetzt.

## Gründe

| Teil | Ergebnis | Beleg |
|---|---|---|
| #172 Daten und Baseline | abgeschlossen; Lern-Evidence und Utility-Baseline | [Abnahme](../learning172-20261130/acceptance.md) |
| #173 Offline-Kandidat | Netz H2 auf der Validierung mit Fehler 3406 schlechter als die einfache kalibrierte Utility (0); abgelehnt, nicht registriert | [Abschlussbelege](../neural173/final-20261204/README.md) |
| #174 Shadow-Evaluation | Infrastruktur zwillingsgeprüft; ohne admissiblen #173-Kandidaten keine Aktivierung; 3-von-100-Rotation nur für den opt-in Observer | [Abnahme](../shadow174-20261201/acceptance.md), [Aktivierung](../shadow174-activation-20261201/acceptance.md) |

Damit fehlt beides, was #175 voraussetzt: ein Kandidat mit nachgewiesenem Mehrwert und eine Owner-Freigabe. Die quantitativen Gates aus #176 Abschnitt 8 (mindestens +5 Prozentpunkte Szenario-Erfolg mit gepaartem 95-%-Intervall über null) wurden von keinem Kandidaten erreicht; der einzige Kandidat scheitert schon am Vergleich mit der einfachen Utility.

## Was den ausgelieferten Zustand schützt

Diese Core-Prüfungen bestanden auf `8c5d310c0dac72fea873c1fb8c97d846c6e5f9c9` (26.137 Assertions insgesamt):

- `forge-release-manifest-pins-reviewed-policy-bytes`: Die Registry nimmt je Archetyp nur die geprüften Release-v1-Bytes an. Der #173-Kandidat für `traveler` hat den Hash `cf1727c2…`, das Manifest erwartet `627ed161…`.
- `forge-historical-registration-cannot-bypass-archetype-manifest`: Eine historische Registrierung umgeht das Manifest nicht.
- `forge-explicit-migration-has-pinned-source-target-and-regression-receipt`: Migration nur explizit mit gepinnten Hashes und Regressionsbeleg.
- `offline173-new-immutable-artifact-not-registered` und `offline173-candidate-cannot-override-illegal-action`: Der Kandidat bleibt unregistriert und kann keine verbotene Aktion erzwingen.
- `shadow-evaluation-has-explicit-opt-in-host-boundary` und `shadow-rotation-activation-does-not-change-authoritative-tick-*`: Der Observer ändert weder Entscheidung noch Spielstand noch World-Hash.

## Wann #175 wieder aufgenommen wird

Ein neues Issue, sobald ein Kandidat die Gates aus #176 Abschnitt 8 auf einem eingefrorenen Holdout erfüllt und der Owner die Promotion freigibt. Dann gelten R12 bis R16 aus #175 unverändert: Versionen, Migration nur über `TryMigrate`, Save-Rundlauf, 100-ms-Tick, Rollback und native Unity-Läufe.

## Grenzen

Dieser Beleg ändert keinen Code. Er ist keine Runtime-, Unity-, APK- oder Gerätebehauptung. Das Handbuch #176 bleibt als Dokument im Issue erhalten; es wird mit diesem Beleg geschlossen, weil alle vier Teile entschieden sind.
