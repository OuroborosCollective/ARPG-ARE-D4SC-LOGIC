---
run_id: "ASHEN-105"
task_id: "BA-001"
producer: ba
status: draft
revision: 1
---

# Validierungen

| Validation ID | Related REQ | Input | Valid behavior | Invalid behavior | Claim IDs |
| --- | --- | --- | --- | --- | --- |
| VAL-001 | REQ-001 | Gemeinsame ID für Hof und Krypta | Außenhimmel bleibt im Hof und wird innerhalb der Krypta ausgeblendet. | Himmel im unterirdischen Spielraum | CLAIM-001 |
| VAL-002 | REQ-002 | Kamera wird um 180 Grad gedreht | Die Landmarke bleibt auf dem gleichen Weltazimut. | Spiegelverkehrte oder kamerafeste Fernziele | CLAIM-002 |
| VAL-003 | REQ-003 | Ein gespeicherter Stand wird bei einer anderen Host-Uhrzeit geladen | Die Nachtprojektion lässt sich aus dem gespeicherten Zeitstand reproduzieren. | Harte Helligkeitssprünge oder Rückkehr von Tageslicht | CLAIM-003 |
| VAL-004 | REQ-004 | Eine dunkle Kampffläche liegt am Rand einer Feuerstelle | Ausholbewegung und Fluchtweg bleiben aus der Spielkamera erkennbar. | Blendung oder unlesbare Angriffe | CLAIM-004 |
| VAL-005 | REQ-005 | Gegner verfolgt die Figur bis zur Dorfgrenze oder ein Checkpoint wird geladen | Die Figur kann im Dorf sicher stehen. Die Feindbelegung außerhalb lässt sich aus dem Weltzustand rekonstruieren. | Feinde am Dorf- oder Rückkehrspawn | CLAIM-005 |
| VAL-006 | REQ-006 | Nahkampfangriff bei engem Zugang oder mehrere Gegner gleichzeitig | Mindestens ein gangbarer Rückweg oder nutzbares Reaktionsfenster bleibt. | Unvermeidbare Trefferketten | CLAIM-006 |
| VAL-007 | REQ-007 | Save nach dem Aufnehmen eines Gegenstands, danach Rückkehr und neuer Versuch | Das erneute Laden desselben Zustands dupliziert keine Belohnung. | Duplikation oder dauerhaft leeres Farmgebiet | CLAIM-007 |
| VAL-008 | REQ-008 | Die Spielerfigur verlässt das Schloss und lädt ihren letzten gültigen Fortschritt | Rückweg, gespeicherte Freischaltungen und sichere Siedlungen bleiben erreichbar. | Bloße Kulisse ohne betretbaren Anschluss | CLAIM-008 |
