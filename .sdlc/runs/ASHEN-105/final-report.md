---
run_id: ASHEN-105
task_id: PM-004
producer: pm
status: ready_for_product_owner_review
revision: 1
---

# Dauernacht, Rotwellen und Klippenburg

Der private Haupteditor enthält den Weltmerge `0a7f00a0f1f4f67649633a9c0c8de6e383eccee6` und den direkt folgenden Metadatenstand `ae1db89f75d05f0c667a91bf295d41c108ec1335`. Dazu gehören die geschlossenen Innenräume, sichtbare Nachbargebiete in Reiserichtung, dauerhafte Mondnacht, örtliches Feuer- und Fensterlicht, Gegner in Gefahrengebieten, sichere Dörfer und die Reise durch Rotwellen in die modular gebaute Klippenburg. Wiederholbare Höhlen, gespeicherte Belohnungen und ausweichbare Angriffe wurden durch die Spieleingaben geprüft.

Die drei technischen Stufen für Umsetzung, Integration und unabhängige QC bestanden. 20 gezielte native PlayMode- und 26 EditMode-Fälle liefen vollständig. Am Endstand bestanden 24.346 Core-Prüfungen, 66 Projektvorprüfungen, 76 Director-Tests, der C#-Build und die Konfigurationsprüfung. Der Inhaltsabgleich umfasst 196 produktbezogene Dateipfade des Haupteditors. Die 145 gebundenen Asset-Abhängigkeiten wurden auf Bytes und Unity-GUID geprüft. Der laufende Editor hat alle korrigierten Importer über ihre fortbestehenden Objektreferenzen aufgelöst.

Die technischen Einzelbelege stehen in `artifacts/mobile/implementation-summary.md`, `artifacts/integration/integration-report.md` und `artifacts/qc/`. Die Vorher-/Nachher-Bilder, nativen XML und Hashlisten liegen in `/var/lib/unityarpg/.local/share/are-arpg/vollmond-welt-20261203`. Messungen auf einem physischen Android-Gerät und ein subjektiver Spieltest durch den Product Owner fanden in dieser Runde nicht statt.

Das Paket ist für die menschliche Abnahme bereit. Der Product Owner hat über diesen geprüften Endstand noch keine Entscheidung abgegeben.
