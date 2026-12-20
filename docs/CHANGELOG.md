# Änderungsverlauf

## 1.2.0 – 2026-12-20

### Neu

- **Vexora Explorer ist der Haupt-Explorer von Windows:** Windows+E, Taskleisten-Symbol, Verknüpfungen und „Dieser PC“ öffnen Vexora Explorer – auch wenn gerade kein Vexora-Fenster offen ist.
- **Hintergrundbetrieb nach Fensterschluss:** Schließt man das letzte Vexora-Fenster, läuft Vexora Explorer im Infobereich weiter (mit Hinweis-Benachrichtigung), solange der Windows Explorer ersetzt ist. So bleiben Windows+E und die Explorer-Übernahme immer aktiv; beenden über das Symbol im Infobereich (Rechtsklick → Beenden).
- **Explorer-Übernahme:** Öffnet Windows trotzdem ein Explorer-Fenster (angeheftetes Taskleisten-Symbol, Verknüpfungen, `explorer.exe <Ordner>`), wird es geschlossen und Vexora Explorer öffnet denselben Ordner. „Dieser PC“/Start wird zu „Dieser PC“; Papierkorb, Systemsteuerung und andere Sonderorte bleiben beim Windows Explorer.

## 1.1.3 – 2026-12-20

### Fehlerbehebung

- **Windows+E öffnet jetzt auch auf Windows 11 26H2 (Build 26300) Vexora Explorer.** Diese Builds schicken Windows+E direkt an den Windows Explorer und umgehen den `opennewwindow`-Registry-Eintrag. Solange Vexora Explorer den Explorer ersetzt, fängt ein Tastatur-Hook in der App Windows+E ab und öffnet ein neues Vexora-Fenster mit „Dieser PC“ (mehrere Instanzen sind abgesichert, damit nur ein Fenster aufgeht). Auf älteren Builds bleibt der Registry-Eintrag als Rückfallweg bestehen.

## 1.1.2 – 2026-12-20

### Verbesserungen

- Die Versionsanzeige im Hauptfenster (unten links und unten rechts) zeigt jetzt die tatsächlich installierte Version statt fest „1.0.0“.
- Der Update-Dialog zeigt die Release-Hinweise als lesbaren Klartext mit Aufzählungspunkten statt rohem Markdown.
- Der Update-Helfer (`apply-update.ps1`) beendet vor dem Dateiaustausch auch weitere laufende Vexora-Instanzen aus dem Installationsordner (z. B. den Hintergrundstart), damit die Updatedateien nicht gesperrt sind.
- Automatischer Test-Runner mit 138 Prüfungen.

## 1.1.1 – 2026-12-20

### Fehlerbehebungen

- „Dieser PC“ und Windows+E öffnen jetzt direkt die Dieser-PC-Ansicht. Windows übergibt beim Ersetzen des Explorers die CLSID (`::{20D04FE0-3AEA-1069-A2D8-08002B30309D}`, `::{52205fd8-5dfb-447d-801a-d0b52f2e83e1}`) als Argument; diese wird nun erkannt.
- Automatischer Test-Runner mit 135 Prüfungen.

## 1.1.0 – 2026-12-20

Vexora Explorer ersetzt jetzt den Windows Explorer und meldet Updates automatisch.

### Neu

- **Windows-Explorer-Ersetzung:** Der Installationsbefehl macht Vexora Explorer zum Datei-Explorer des Benutzerkontos. Ordner, Laufwerke, „Dieser PC“ und Windows+E öffnen Vexora Explorer. Der bisherige Registry-Zustand wird gesichert (`HKCU\Software\Classes`).
- **Ein Befehl als Umschalter:** Wird derselbe Befehl noch einmal eingegeben, wird der normale Windows Explorer wiederhergestellt und Vexora Explorer entfernt. Dateien, Ordner, Favoriten und Einstellungen bleiben erhalten. Der Installer weist vor der Installation darauf hin.
- **Autoupdater mit Benachrichtigung:** Vexora Explorer prüft im Hintergrund (nach dem Start und alle 6 Stunden), ob auf GitHub eine neuere Version veröffentlicht wurde, und meldet sie per Windows-Benachrichtigung: Update verfügbar, Explorer zum Installieren öffnen, „Was ist neu“. Ein Klick öffnet den Update-Dialog. Jede Version wird nur einmal gemeldet.
- **Hintergrundstart:** Autostart mit `--tray` (Infobereich-Symbol mit „Vexora Explorer öffnen“, „Nach Updates suchen“, „Beenden“), damit Update-Hinweise auch ohne offenes Fenster ankommen.
- Update-Dialog kennzeichnet die Release-Hinweise als „Was ist neu in Version X“.
- Deinstaller und erneuter Installationsbefehl stellen den Windows Explorer wieder her und entfernen den Autostart.

### Tests

- Automatischer Test-Runner mit 132 Prüfungen (neu: ReleaseNotes, UpdateWatcher, `shell:MyComputerFolder`).

## 1.0.0 – 2026-12-20

Erste stabile Version von Vexora Explorer.

### Enthalten

- Eigenständiger WPF-Datei-Explorer für Windows 10/11 x64 (self-contained, .NET 8)
- Dunkles Vexora-Cloud-Design mit blauen Akzenten, abgerundeten Flächen und Hell/Dunkel-Wechsel inklusive Akzentfarben
- Datei- und Ordnerverwaltung: Öffnen, Erstellen, Umbenennen, Löschen (Papierkorb und endgültig, mit Bestätigung), Kopieren, Ausschneiden, Einfügen, Verschieben, Drag-and-drop, Mehrfachauswahl, Kontextmenü, Eigenschaften
- Fünf Ansichten mit eigenem virtualisierenden Panel, Sortierung und Spaltenköpfen
- Seitenleiste mit Favoriten, Schnellzugriff, Häufig verwendet, Laufwerkskarten und Netzwerk; Adressleiste mit Breadcrumbs und Pfadeingabe; Zurück/Vorwärts/Aktualisieren
- Suche mit Typ-, Datums- und Unterordnerfiltern
- Vorschau für Text, Bilder und Office-Dokumente (DOCX, XLSX, PPTX)
- Tabs, mehrere Fenster, Tastenkombinationen
- Ordnerfarben, persönliche Einstellungen, Schutz von Systemordnern
- Update-Prüfung gegen GitHub Releases mit SHA-256-geprüftem Paket und Update-Helfer
- Installer und Deinstaller als Ein-Befehl-Lösung ohne Administratorrechte
- Automatischer Test-Runner mit 119 Prüfungen

### Sicherheit

- Keine Telemetrie, keine Zugangsdaten, keine Datenübertragung an Dritte
- Netzwerkzugriffe nur für Update-Prüfung und Update-Download von GitHub
