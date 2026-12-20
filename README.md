# Vexora Explorer

Vexora Explorer ist ein eigenständiger, schlanker Datei-Explorer für Windows 10 und Windows 11 im dunklen Vexora-Cloud-Design. Die App ist mit WPF auf .NET 8 geschrieben. Der Installationsbefehl **ersetzt den normalen Windows Explorer** (Ordner, Laufwerke, „Dieser PC“ und Windows+E öffnen Vexora Explorer). Wird derselbe Befehl noch einmal eingegeben, wird der Windows Explorer wiederhergestellt – es werden keine Dateien gelöscht. Die App prüft im Hintergrund automatisch auf Updates und meldet neue Versionen per Windows-Benachrichtigung.

![Version](https://img.shields.io/badge/Version-1.1.3-2f7df6) ![Plattform](https://img.shields.io/badge/Plattform-Windows%2010%20%7C%2011-2f7df6) ![.NET](https://img.shields.io/badge/.NET-8.0-2f7df6) ![Lizenz](https://img.shields.io/badge/Lizenz-MIT-2f7df6)

## Installation (ein Befehl in CMD)

Öffnen Sie die **Eingabeaufforderung (CMD)** und führen Sie diese eine Zeile aus:

```bat
curl -fsSL https://raw.githubusercontent.com/Max11954/Vexora-Explorer/main/install.bat -o install.bat && .\install.bat
```

Der Installer lädt das neueste Release von GitHub, prüft die SHA-256-Prüfsumme, installiert Vexora Explorer für den aktuellen Benutzer nach `%LOCALAPPDATA%\Programs\Vexora Explorer` und ersetzt den Windows Explorer im angemeldeten Benutzerkonto. Anschließend wird die App gestartet. Es werden keine Administratorrechte benötigt.

**Wichtig:** Wenn Sie denselben Befehl noch einmal eingeben, wird alles wieder wie vorher: Der normale Windows Explorer wird wiederhergestellt und Vexora Explorer wird entfernt. **Es werden keine Ihrer Dateien oder Ordner gelöscht.** Favoriten und Einstellungen bleiben ebenfalls erhalten.

- Installationsordner: `%LOCALAPPDATA%\Programs\Vexora Explorer`
- Verknüpfungen: Desktop und Startmenü
- Eintrag unter „Apps und Features“ (nur Benutzer, HKCU)
- Autostart im Hintergrund für Update-Hinweise (nur Benutzer, HKCU `Run`)
- Einstellungen: `%APPDATA%\Vexora\Explorer\settings.json`
- Protokoll: `%LOCALAPPDATA%\Vexora\Explorer\logs\app.log`

## Deinstallation

Der empfohlene Weg ist derselbe Installationsbefehl (siehe oben): Er stellt den Windows Explorer wieder her und entfernt Vexora Explorer.

Alternativ:

```bat
curl -fsSL https://raw.githubusercontent.com/Max11954/Vexora-Explorer/main/uninstall.bat -o uninstall.bat && .\uninstall.bat
```

Oder: Windows-Einstellungen → Apps → Installierte Apps → **Vexora Explorer** → Deinstallieren, oder `uninstall.bat` im Installationsordner. Der Deinstaller stellt den Windows Explorer wieder her, beendet laufende Instanzen und entfernt Programm, Verknüpfungen, Autostart und Registry-Einträge. Mit `-KeepSettings` bleiben die Einstellungen erhalten, mit `-Silent` läuft die Deinstallation ohne Rückfragen.

## Funktionen

- **Ersetzt den Windows Explorer:** Ordner, Laufwerke, „Dieser PC“ und Windows+E öffnen Vexora Explorer; umkehrbar mit demselben Befehl
- **Datei- und Ordnerverwaltung:** Öffnen, Erstellen, Umbenennen, Löschen (Papierkorb oder endgültig mit Umschalttaste + Entf), Kopieren, Ausschneiden, Einfügen, Verschieben, Drag-and-drop, Mehrfachauswahl, Kontextmenü, Eigenschaften, Größe und Änderungsdatum
- **Anzeige:** Versteckte Dateien und Dateiendungen ein-/ausblenden, fünf Ansichten (Große Symbole, Kleine Symbole, Kacheln, Liste, Details), Sortierung nach Name, Datum, Größe, Typ und weitere Spalten
- **Navigation:** Seitenleiste mit Schnellzugriff, Favoriten, Desktop, Downloads, Dokumente, Bilder, Videos, Musik, Dieser PC mit Laufwerkskarten, Netzwerkpfade, Zurück/Vorwärts, Übergeordneter Ordner, Aktualisieren, Adressleiste mit Breadcrumbs und Pfadeingabe
- **Suche:** Filter nach Name, Dateityp, Änderungsdatum und Unterordnern, Ergebnisse mit Pfadangabe
- **Vorschau:** Text, Bilder und Office-Dokumente (DOCX, XLSX, PPTX) direkt in der Vorschauleiste
- **Tabs und Fenster:** Mehrere Tabs, mehrere Fenster, Tastenkombinationen
- **Personalisierung:** Dunkel/Hell und Akzentfarben im Live-Wechsel, Favoriten, Ordnerfarben, individuelle Standardsortierung und -ansicht
- **Automatische Updates:** Hintergrundprüfung bei GitHub, Windows-Benachrichtigung bei neuer Version („Update verfügbar – öffnen Sie Vexora Explorer“), Update-Dialog mit „Was ist neu“, SHA-256-geprüfter Download und automatischer Dateiaustausch
- **Sicherheit:** Bestätigung vor dem Löschen, Schutz von Systemordnern und Systemlaufwerken, keine Telemetrie, keine gespeicherten Zugangsdaten

Die vollständige Liste mit Tastenkürzeln steht in [docs/FEATURES.md](docs/FEATURES.md).

## Dokumentation

| Dokument | Inhalt |
| --- | --- |
| [docs/INSTALLATION.md](docs/INSTALLATION.md) | Installation, Explorer-Ersetzung und Wiederherstellung, Updates, Systemvoraussetzungen |
| [docs/FEATURES.md](docs/FEATURES.md) | Alle Funktionen, Tastenkürzel, Einstellungen, Datenschutz |
| [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) | Aufbau, Komponenten, Datenfluss, Speicherorte |
| [docs/DEVELOPMENT.md](docs/DEVELOPMENT.md) | Entwicklungsumgebung, Build, Tests, Release, Entwicklung neuer Funktionen |
| [docs/TESTING.md](docs/TESTING.md) | Automatische Tests und manuelle Tests mit ehrlichem Teststand |
| [docs/CHANGELOG.md](docs/CHANGELOG.md) | Versionsverlauf |

## Release

Aktuelles Release: [Vexora Explorer v1.1.3](https://github.com/Max11954/Vexora-Explorer/releases/latest)

Paket: `VexoraExplorer-win-x64.zip` (self-contained, Windows x64, keine .NET-Installation nötig) mit `SHA256SUMS.txt`.

## Lizenz

[MIT](LICENSE)
