# Entwicklung

## Voraussetzungen

- Windows 10/11 x64
- .NET 8 SDK (enthalten im Entwicklungsordner unter `.tools/dotnet`, nicht im Repository)
- Git, PowerShell 5.1 oder neuer (für Installer-Skripte)
- Optional: Visual Studio 2022 oder VS Code mit C#-Erweiterung

## Projektstruktur

```
VexoraExplorer.sln            Solution mit App und Tests
src/VexoraExplorer/           WPF-App (net8.0-windows)
tests/VexoraExplorer.Tests/   automatischer Test-Runner (Konsole)
scripts/                      install.ps1, uninstall.ps1, explorer-replacement.ps1, apply-update.ps1
install.bat, uninstall.bat    Startdateien für die Ein-Befehl-Installation/Deinstallation
docs/                         Dokumentation
.github/workflows/            CI und Release-Workflow
```

Die App-Logik liegt in `Services/` und `Models/` und enthält keine UI-Abhängigkeiten. Neue Funktionen sollten dort umgesetzt und über den Test-Runner geprüft werden, bevor sie in `ViewModels/` und `Views/` angebunden werden.

## Bauen

Im Projektordner (hier mit lokalem SDK unter `V:\dotnet`; bei globaler SDK-Installation genügt `dotnet`):

```bat
V:\dotnet\dotnet.exe build VexoraExplorer.sln -c Release
```

Debug-App starten:

```bat
V:\dotnet\dotnet.exe run --project src\VexoraExplorer\VexoraExplorer.csproj -c Debug
```

Self-contained Release veröffentlichen (wie im Release-Workflow):

```bat
V:\dotnet\dotnet.exe publish src\VexoraExplorer\VexoraExplorer.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=false -o publish
```

Das Veröffentlichungsverzeichnis enthält `VexoraExplorer.exe` (Apphost), alle .NET-Bibliotheken, `apply-update.ps1`, `uninstall.bat`, `uninstall.ps1`, `explorer-replacement.ps1` und `LICENSE`.

## Tests

```bat
V:\dotnet\dotnet.exe run --project tests\VexoraExplorer.Tests\VexoraExplorer.Tests.csproj -c Debug
```

Der Runner arbeitet ohne Testframework, legt temporäre Dateien in `%TEMP%\VexoraExplorerTests-<GUID>` an und räumt sie auf. Details und Testumfang stehen in [TESTING.md](TESTING.md).

## Neue Funktionen entwickeln

1. **Logik zuerst:** Neue Dateioperationen in `FileSystemService`/`FileOperationService`, Pfadregeln in `PathSafety`, Einstellungen in `AppSettings` + `SettingsService.Sanitize`.
2. **Modelle erweitern:** z. B. `FileSystemItem` oder `OperationModels`; Models bleiben frei von UI-Typen.
3. **Tests ergänzen:** Testfall in `tests/VexoraExplorer.Tests/Program.cs` in der passenden Gruppe registrieren.
4. **ViewModel anbinden:** Command in `MainViewModel` (oder `TabViewModel`) ergänzen, `CanExecute` und Fehlerbehandlung (Dialog + `AppLog`) nicht vergessen.
5. **UI:** In `MainWindow.xaml` binden; neue Dialoge als `Window` mit `WindowStyle=None`, `AllowsTransparency=True`, `ResizeMode=NoResize`, `ShowInTaskbar=False`, `WindowStartupLocation=CenterOwner` anlegen (die Window-Eigenschaften direkt am Fenster setzen, nicht im Style `DialogWindowStyle`). Stile aus `Themes/Controls.xaml` und Farben aus `DynamicResource` verwenden, damit Hell/Dunkel funktionieren.
6. **Keine Platzhalter:** Jede sichtbare Schaltfläche braucht eine echte Implementierung; nicht fertige Funktionen werden nicht eingebaut.
7. **Prüfen:** Build, Test-Runner und ein manueller Test der Oberfläche mit echten Dateien.

### Hinweise

- UI-Texte sind deutsch. Formatierung über `FileFormatting`.
- Für Fortschritt `IProgress<OperationProgress>` verwenden, für Abbruch `CancellationToken` durchreichen.
- Datei-E/A nie auf dem UI-Thread.
- Keine externen URLs außer den Update-Endpunkten aufrufen; Downloads immer per SHA-256 prüfen.
- Keine Telemetrie, keine Zugangsdaten speichern.
- Die PowerShell-Skripte mit Umlauten als UTF-8 mit BOM speichern (Windows PowerShell 5.1 liest sonst falsch). Batchdateien beginnen mit `chcp 65001 >nul`.
- Die App nutzt WinForms nur für das Infobereich-Symbol (`TrayIcon.cs`). `UseWindowsForms` ist aktiv, die impliziten WinForms-/Drawing-Usings sind im Projekt aber entfernt, damit WPF-Typen (z. B. `Application`, `MessageBox`, `Button`) eindeutig bleiben; `TrayIcon.cs` importiert WinForms deshalb direkt.
- `App.xaml` verwendet `ShutdownMode=OnExplicitShutdown`. Das Beenden läuft über `App.ExitApplication()`; im Modus `--tray` bleibt die App ohne Fenster aktiv.
- Die Explorer-Ersetzung liegt in `scripts/explorer-replacement.ps1` (Funktionen `Enable-VexoraExplorerReplacement`, `Restore-VexoraExplorerReplacement`, `Test-VexoraExplorerReplacement`). Änderungen daran immer mit dem Roundtrip-Test prüfen: aktivieren, Registry vergleichen, wiederherstellen, Registry erneut vergleichen.
- Neue Update-Hinweise: `Models/ReleaseNotes.cs` (Text aus Markdown) und `Services/UpdateWatcher.cs` (Zeitplan, Duplikatschutz) sind ohne UI testbar; Tests in `ReleaseNotes`/`UpdateWatcher` ergänzen.

## Versionierung und Release

1. Version in `src/VexoraExplorer/VexoraExplorer.csproj` (`Version`, `FileVersion`, `AssemblyVersion`, `InformationalVersion`) und `Models/AppInfo.cs` (`Version`) erhöhen.
2. `docs/CHANGELOG.md` ergänzen.
3. `dotnet build` und Test-Runner ausführen.
4. Self-contained Release veröffentlichen, ZIP und `SHA256SUMS.txt` erzeugen.
5. Tag `vX.Y.Z` pushen. Der Workflow `.github/workflows/release.yml` baut das Paket erneut, legt das Release an (falls nicht vorhanden) und hängt die Assets an. Für das manuelle Release werden die lokal getesteten Dateien über die GitHub-API hochgeladen.
6. Update-Hinweis prüfen: Eine bereits installierte ältere Version muss die neue Version nach dem Veröffentlichen per Benachrichtigung melden und über den Update-Dialog installieren können.

## Fehlerdiagnose

- Lokales Protokoll: `%LOCALAPPDATA%\Vexora\Explorer\logs\app.log` (Start, Fehler, Update-Helfer unter `%TEMP%\VexoraExplorer-update.log`).
- Einstellungen zurücksetzen: `%APPDATA%\Vexora\Explorer\settings.json` löschen.
- Abstürze beim Start: Protokoll prüfen; `App.xaml.cs` fängt globale Fehler ab und schreibt sie in das Protokoll.

## Bekannte Grenzen

- Nur Windows x64.
- Vorschau unterstützt Text, Bilder und DOCX/XLSX/PPTX; PDF, Video- und Audiowiedergabe öffnen mit dem Standardprogramm.
- Drag-and-drop und Netzwerkfunktionen hängen von den Windows-Berechtigungen und der Umgebung ab.
