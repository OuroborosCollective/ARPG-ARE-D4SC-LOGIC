---
run_id: "ASHEN-105"
task_id: "BA-001"
producer: ba
status: draft
revision: 1
---

# Abnahmekriterien

## AC-001

requirement_id: REQ-001
claim_ids: [CLAIM-001]

Given Eine Kamera ist im freien Hof.
When Die Figur betritt einen geschlossenen Innenraum und dreht sich vollständig.
Then Kein Außenhorizont, Mond oder Sternhimmel ist im Raum sichtbar. Beim Austritt kehrt die zur Außenstelle gehörige Ansicht zurück.

evidence_expected: Paar aus Innen-/Außenaufnahmen und Runtime-Prüfung aller betroffenen Raumarten.

## AC-002

requirement_id: REQ-002
claim_ids: [CLAIM-002]

Given Eine Figur steht am Wegkreuz des Waldes.
When Die Kamera blickt nacheinander nach Westen, Norden und Süden und die Figur benutzt die entsprechenden Übergänge.
Then Die sichtbaren Ziele passen zur Bärenhöhle im Westen, Aschenzoll im Norden und der Mühle im Süden. Rückkehr und Kameradrehung bewahren diese Zuordnung.

evidence_expected: Weltkoordinaten, Kamerarichtung, sichtbarer Nachbar und tatsächlich erreichtes Reiseziel aus derselben Revision.

## AC-003

requirement_id: REQ-003
claim_ids: [CLAIM-003]

Given Ein Freigebiet ist geladen.
When Die bestehende Zeitbasis durchläuft mehrere gespeicherte Phasen einschließlich des früheren Sonnenhöchststands.
Then Die Außenbeleuchtung bleibt nächtlich. Der Vollmond geht auf, Beleuchtung und Wolkendecke verändern sich und Sterne sind zumindest bei freiem Himmel sichtbar.

evidence_expected: Gerenderte Außenaufnahmen zu mehreren reproduzierbaren Ticks und Readback von Mondrichtung, Wolken und Außenlicht.

## AC-004

requirement_id: REQ-004
claim_ids: [CLAIM-004]

Given Ein Weg erreicht ein bewohntes Gebäude oder eine Feuerstelle.
When Die Figur nähert sich der Lichtquelle und wendet sich wieder ab.
Then Das Gebäude strahlt warm und lokal. Glut und Fackeln geben den Objekten in ihrer Umgebung ein erkennbares rotes oder warmes Licht, während das Gelände Mondlicht behält.

evidence_expected: Nah- und Distanzaufnahme derselben Stelle mit den gebundenen Licht- und Materialquellen.

## AC-005

requirement_id: REQ-005
claim_ids: [CLAIM-005]

Given Ein gültiger Spielstand besucht Siedlung, Wildnis, Höhle und Schloss.
When Die Figur geht bis zu den geplanten Begegnungen und anschließend zurück zur Dorfgrenze.
Then In bewohnten Dörfern erscheint kein feindlicher Spawn. Echte Gegner besetzen vorgesehene Kampfstellen außerhalb und in prozeduralen Höhlen.

evidence_expected: Inventar der begehbaren Zonen, Seed, Gegner-ID, Position und Kampfereignis, zusätzlich Negativprüfung der Dorfgrenzen.

## AC-006

requirement_id: REQ-006
claim_ids: [CLAIM-006]

Given Ein Gegner ist begehbar platziert und die vorgesehene Ausrüstung ist dokumentiert.
When Ein festes Eingabereplay zeigt Annäherung, Ausweichen oder Rückzug sowie einen erfolgreichen Kampf.
Then Das vorab berechnete Begegnungsbudget passt zur eingesetzten Ausrüstung. Gegenangriff und Rückzug sind möglich und der Kampfsieg wird von der Simulation gewertet.

evidence_expected: Je Klasse oder Gefahrenstufe Start-LP, Schaden, Telegraphdauer, gleichzeitige Angreifer und ein ausgeführtes Bewegungs-/Kampfreplay.

## AC-007

requirement_id: REQ-007
claim_ids: [CLAIM-007]

Given Eine echte Höhle ist mit festem Seed erreichbar.
When Die Figur tritt ein, kämpft, nimmt eine Belohnung, speichert, lädt, geht hinaus und kehrt zurück.
Then Eingang und Ausgang funktionieren. Der gespeicherte Versuch reproduziert Gegner und Belohnungsstand. Ein durch die Spielregeln erneuerter Versuch ermöglicht weiteres Farmen.

evidence_expected: Seed, Versuch, Checkpoint, Verlauf von HP und Belohnung vor/nach Laden sowie Hin- und Rückweg für mehrere Seeds.

## AC-008

requirement_id: REQ-008
claim_ids: [CLAIM-008]

Given Die Figur erreicht die vorgesehene Abzweigung in einem echten Fortschrittsstand.
When Sie durchquert die Rotwellen-Siedlung, folgt dem Schlossweg, betritt das Schloss und kehrt zurück.
Then Die zusammenhängende Route ist begehbar. Das Schloss nutzt nachgewiesene private modulare Bauteile. Das bewohnte Rotwellen-Gebiet bleibt sicher.

evidence_expected: Reisesequenz und Runtime-Readback von Schlossbauteilen und Materialquellen, Begehbarkeit der Schwellen sowie Aufnahme von Dorf, Weg und Schloss.
