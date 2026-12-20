# Änderungsverlauf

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
