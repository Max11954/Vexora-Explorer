# Vexora Explorer

Vexora Explorer ist ein eigenständiger, schlanker Datei-Explorer für Windows 10 und Windows 11 im dunklen Vexora-Cloud-Design. Die App ist mit WPF auf .NET 8 geschrieben, läuft ohne Administratorrechte, speichert keine Zugangsdaten und sendet keine Telemetrie.

![Version](https://img.shields.io/badge/Version-1.0.0-2f7df6) ![Plattform](https://img.shields.io/badge/Plattform-Windows%2010%20%7C%2011-2f7df6) ![.NET](https://img.shields.io/badge/.NET-8.0-2f7df6) ![Lizenz](https://img.shields.io/badge/Lizenz-MIT-2f7df6)

## Installation (ein Befehl in CMD)

Öffnen Sie die **Eingabeaufforderung (CMD)** und führen Sie diese eine Zeile aus:

```bat
curl -fsSL https://raw.githubusercontent.com/Max11954/Vexora-Explorer/main/install.bat -o install.bat && .\install.bat
```

Der Installer lädt das neueste Release von GitHub, prüft die SHA-256-Prüfsumme und installiert Vexora Explorer für den aktuellen Benutzer nach `%LOCALAPPDATA%\Programs\Vexora Explorer`. Anschließend wird die App gestartet. Es werden keine Administratorrechte benötigt.

- Installationsordner: `%LOCALAPPDATA%\Programs\Vexora Explorer`
- Verknüpfungen: Desktop und Startmenü
- Eintrag unter „Apps und Features“ (nur Benutzer, HKCU)
- Einstellungen: `%APPDATA%\Vexora\Explorer\settings.json`
- Protokoll: `%LOCALAPPDATA%\Vexora\Explorer\logs\app.log`

## Deinstallation (ein Befehl in CMD)

```bat
curl -fsSL https://raw.githubusercontent.com/Max11954/Vexora-Explorer/main/uninstall.bat -o uninstall.bat && .\uninstall.bat
```

Alternativ: Windows-Einstellungen → Apps → Installierte Apps → **Vexora Explorer** → Deinstallieren, oder `uninstall.bat` im Installationsordner ausführen. Der Deinstaller beendet laufende Instanzen, entfernt Programm, Verknüpfungen, Registry-Einträge sowie lokale Einstellungen und Update-Zwischenspeicher. Mit `-KeepSettings` bleiben die Einstellungen erhalten, mit `-Silent` läuft die Deinstallation ohne Rückfragen.

## Funktionen

- **Datei- und Ordnerverwaltung:** Öffnen, Erstellen, Umbenennen, Löschen (Papierkorb oder endgültig mit Umschalttaste + Entf), Kopieren, Ausschneiden, Einfügen, Verschieben, Drag-and-drop, Mehrfachauswahl, Kontextmenü, Eigenschaften, Größe und Änderungsdatum
- **Anzeige:** Versteckte Dateien und Dateiendungen ein-/ausblenden, fünf Ansichten (Große Symbole, Kleine Symbole, Kacheln, Liste, Details), Sortierung nach Name, Datum, Größe, Typ und weitere Spalten
- **Navigation:** Seitenleiste mit Schnellzugriff, Favoriten, Desktop, Downloads, Dokumente, Bilder, Videos, Musik, Dieser PC mit Laufwerkskarten, Netzwerkpfade, Zurück/Vorwärts, Übergeordneter Ordner, Aktualisieren, Adressleiste mit Breadcrumbs und Pfadeingabe
- **Suche:** Filter nach Name, Dateityp, Änderungsdatum und Unterordnern, Ergebnisse mit Pfadangabe
- **Vorschau:** Text, Bilder und Office-Dokumente (DOCX, XLSX, PPTX) direkt in der Vorschauleiste
- **Tabs und Fenster:** Mehrere Tabs, mehrere Fenster, Tastenkombinationen
- **Personalisierung:** Dunkel/Hell und Akzentfarben im Live-Wechsel, Favoriten, Ordnerfarben, individuelle Standardsortierung und -ansicht
- **Sicherheit:** Bestätigung vor dem Löschen, Schutz von Systemordnern und Systemlaufwerken, keine Telemetrie, keine externen Datenübertragungen außer der Update-Prüfung auf GitHub, keine gespeicherten Zugangsdaten
- **Updates:** Update-Prüfung gegen GitHub Releases mit SHA-256-geprüftem Paket und automatischem Austausch über einen Update-Helfer

Die vollständige Liste mit Tastenkürzeln steht in [docs/FEATURES.md](docs/FEATURES.md).

## Dokumentation

| Dokument | Inhalt |
| --- | --- |
| [docs/INSTALLATION.md](docs/INSTALLATION.md) | Installation, Deinstallation, Systemvoraussetzungen, Updates |
| [docs/FEATURES.md](docs/FEATURES.md) | Alle Funktionen, Tastenkürzel, Einstellungen, Datenschutz |
| [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) | Aufbau, Komponenten, Datenfluss, Speicherorte |
| [docs/DEVELOPMENT.md](docs/DEVELOPMENT.md) | Entwicklungsumgebung, Build, Tests, Release, Entwicklung neuer Funktionen |
| [docs/TESTING.md](docs/TESTING.md) | Automatische Tests und manuelle UI-Tests mit ehrlichem Teststand |
| [docs/CHANGELOG.md](docs/CHANGELOG.md) | Versionsverlauf |

## Release

Aktuelles Release: [Vexora Explorer v1.0.0](https://github.com/Max11954/Vexora-Explorer/releases/latest)

Paket: `VexoraExplorer-win-x64.zip` (self-contained, Windows x64, keine .NET-Installation nötig) mit `SHA256SUMS.txt`.

## Lizenz

[MIT](LICENSE)
