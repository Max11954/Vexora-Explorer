# Architektur

## Überblick

Vexora Explorer ist eine WPF-Anwendung auf .NET 8 (`net8.0-windows`) mit dem MVVM-Muster. Sie hat keine NuGet-Abhängigkeiten und verwendet ausschließlich Bibliotheken des .NET-Frameworks und von Windows (WPF, Win32/Shell über P/Invoke, `System.IO.Compression`, `System.Text.Json`).

```
src/VexoraExplorer/
  App.xaml(.cs)            Start (normal oder --tray im Hintergrund), Theme-Ressourcen, Infobereich-Symbol, Update-Watcher, globale Fehlerbehandlung, Startdiagnose
  GlobalUsings.cs          gemeinsame using-Direktiven (System.IO, System.Net.Http, Models)
  Models/                  Datenmodelle und reine Logik (ohne UI)
    AppInfo.cs             Produkt-, Versions- und Repository-Konstanten
    AppSettings.cs         persistente Einstellungen
    Enums.cs               Aufzählungen und Auswahloptionen
    FileFormatting.cs      Dateitypen, Kategorien, Größen- und Datumsformatierung
    FileSystemItem.cs      Modellelement (Name, Pfad, Größe, Datum, Flags, Ordnerfarbe)
    FileSystemSorter.cs    Sortierlogik
    OperationModels.cs     Fortschritt und Ergebnis von Dateioperationen
    UpdateModels.cs        Update-Info, Download-Ergebnis, Fortschritt
    ReleaseNotes.cs        Release-Hinweise (Markdown) in Benachrichtigungstext umwandeln
    ThemePalette.cs        Farbpaletten, Akzentoptionen
    ObservableObject.cs, RangeObservableCollection.cs  Benachrichtigungs-Basis
  Services/                Geschäftslogik, unabhängig von der UI
    FileSystemService.cs   Verzeichnis laden, Suche, Erstellen, Umbenennen, Löschen, Papierkorb, Statistiken
    FileOperationService.cs Kopieren/Verschieben inkl. Konfliktlösung, Fortschritt, Abbruch, Schutzprüfung
    PathSafety.cs          Pfadnormalisierung, Schutz von Systempfaden, Namensprüfung
    SpecialPaths.cs        Desktop, Downloads, Dokumente, Bilder, Videos, Musik, Laufwerke, Netzwerk
    SettingsService.cs     Laden/Speichern/Sanitizing der Einstellungen (JSON)
    PreviewService.cs      lokale Vorschau für Text, Bilder, DOCX/XLSX/PPTX
    ClipboardService.cs    Zwischenablage für Dateipfade (Kopieren/Ausschneiden/Einfügen, auch Explorer-kompatibel)
    IconService.cs         Datei-/Ordner-/Laufwerkssymbole (Shell-Bilder, Fallbacks)
    ShellService.cs        Standardprogramm öffnen, „Öffnen mit“, Papierkorb, Laufwerke
    UpdateService.cs       GitHub-Updateprüfung, Download, SHA-256, Entpacken, Updater-Start
    UpdateWatcher.cs       periodische Hintergrundprüfung, meldet jede neue Version genau einmal
    WinEHotkey.cs          Low-Level-Tastatur-Hook für Windows+E (Windows 11 26H2 umgeht den opennewwindow-Eintrag); öffnet Vexora mit „Dieser PC“, abgesichert gegen Mehrfachauslösung bei mehreren Instanzen
    ExplorerIntegration.cs prüft lesend, ob die Explorer-Ersetzung aktiv ist (steuert Win+E-Hook und Explorer-Übernahme)
    ExplorerTakeover.cs     WinEvent-Hook (EVENT_OBJECT_SHOW) für neue Explorer-Fenster (CabinetWClass): Ort über Shell.Application lesen, Explorer-Fenster schließen, Vexora Explorer mit demselben Ort öffnen; MapLocationToArgument entscheidet, was übernommen wird
    TrayIcon.cs            Infobereich-Symbol (WinForms NotifyIcon) mit Menü und Windows-Benachrichtigung
    ThemeManager.cs        Laufzeitwechsel Dunkel/Hell/Akzent
    AppLog.cs              lokales Protokoll (nur Datei, keine Telemetrie)
    AppEvents.cs, IDialogService.cs  Entkopplung von UI und Diensten
  ViewModels/
    MainViewModel.cs       Zustand des Hauptfensters: Tabs, Navigation, Auswahl, Befehle, Dialoge
    TabViewModel.cs        Zustand eines Tabs: Pfad, Verlauf, Sortierung, Ansicht, Suche
    Commands.cs            ICommand-Implementierungen
  Views/
    MainWindow.xaml(.cs)   Hauptfenster mit Seitenleiste, Symbolleiste, Dateiliste, Vorschau
    SettingsWindow, InputWindow, MessageWindow, ConflictWindow, ColorWindow,
    PropertiesWindow, UpdateWindow, DialogService.cs
  Controls/
    VirtualizingWrapPanel.cs  eigenes virtualisierendes Panel für Symbole/Kacheln/Liste/Details
    FileIcon.xaml(.cs)        Symbolsteuerelement
  Themes/
    Dark.xaml, Light.xaml     Farbpaletten
    Controls.xaml             globale Steuerelementstile
```

Der Test-Runner liegt getrennt unter `tests/VexoraExplorer.Tests` (Konsolen-EXE, `net8.0-windows`, Projektverweis auf die App).

## Datenfluss

1. `MainWindow` bindet an `MainViewModel`; Eingaben werden als Commands ausgeführt oder im Code-Behind an das ViewModel delegiert.
2. `MainViewModel` hält `Tabs` (`TabViewModel`) mit je eigener `ObservableCollection<FileSystemItem>` und lädt Verzeichnisse über `FileSystemService.LoadDirectoryAsync` (asynchron, mit Fortschritt und Abbruch).
3. `FileSystemService` und `FileOperationService` führen Dateizugriffe in `Task.Run` aus, melden Fortschritt über `IProgress<OperationProgress>` und brechen über `CancellationToken` ab. Ergebnisse werden als unveränderliche Modelle zurückgegeben.
4. Dialoge werden über `IDialogService`/`DialogService` angesprochen; die Fenster sind schlanke WPF-Dialoge und geben Werte zurück.
5. Einstellungen werden über `SettingsService` als JSON gespeichert. Ordnerfarben, Favoriten und Nutzungszähler liegen im selben Einstellungsobjekt.
6. `UpdateService` nutzt einen eigenen `HttpClient`, erlaubt Downloads nur von HTTPS-Hosts unter github.com/.github.com/.githubusercontent.com (und HTTP-Loopback für Tests) und prüft die SHA-256-Prüfsumme vor dem Entpacken.

## Schutzmechanismen

- `PathSafety`: Normalisierung, Erkennung geschützter Systempfade (Windows, Programme, Programme (x86), Benutzerprofil-Stammordner, Laufwerkswurzeln u. a.), Prüfung auf ungültige Namen und unzulässige Ziele. Schreibende Operationen (`DeleteAsync`, `RenameAsync`, `FileOperationService`) prüfen vorab und werfen `FileOperationException`.
- `FileOperationService`: prüft Quelle und Ziel, kopiert in temporäre Dateien und ersetzt erst danach (bei Konflikten mit Bestätigung), rekursiver Ordnerinhalt, Abbruch zwischen Dateien.
- Papierkorb über `SHFileOperationW` mit `FOF_ALLOWUNDO`; endgültiges Löschen über `Directory.Delete`/`File.Delete`.
- Fehler werden lokal protokolliert (`AppLog`), die App zeigt verständliche Meldungen und stürzt bei erwartbaren Dateifehlern nicht ab.

## Updates und Installation

- Release-Assets: `VexoraExplorer-win-x64.zip` und `SHA256SUMS.txt`.
- Der Installer (`scripts/install.ps1`) und der Deinstaller (`scripts/uninstall.ps1`) sind PowerShell-Skripte, die über `install.bat`/`uninstall.bat` gestartet werden. Beide arbeiten nur im Benutzerkontext (HKCU, `%LOCALAPPDATA%`, `%APPDATA%`).
- `scripts/install.ps1` ist ein Umschalter: Ist Vexora Explorer bereits installiert, wird der Explorer wiederhergestellt und die App entfernt (Einstellungen bleiben); sonst wird installiert und der Explorer ersetzt.
- `scripts/explorer-replacement.ps1` enthält die gemeinsame Logik für Explorer-Ersetzung und Wiederherstellung: Sicherung des Originalzustands als JSON, Schreiben der `HKCU\Software\Classes`-Werte (Folder, Directory, Drive, CLSID für „Dieser PC“ und Windows+E), `SHChangeNotify` und das exakte Zurückschreiben bzw. Entfernen selbst angelegter Schlüssel.
- `scripts/apply-update.ps1` wird mit der App ausgeliefert und tauscht nach dem Beenden die Dateien aus.
- Windows+E: Auf Windows 11 26H2 (Build 26300) schickt Windows Win+E direkt an den Explorer und umgeht den `opennewwindow`-Eintrag. `WinEHotkey` (`WH_KEYBOARD_LL`) fängt Win+E deshalb in jeder laufenden Vexora-Instanz ab, solange `ExplorerIntegration.IsReplacementActive()` wahr ist, schluckt das Loslassen der Windows-Taste (damit das Startmenü nicht aufgeht) und startet ein neues Vexora-Fenster mit „Dieser PC“. Eine Sperrdatei in `%TEMP%` stellt sicher, dass bei mehreren Instanzen nur ein Fenster aufgeht. Auf älteren Builds bleibt der Registry-Eintrag als Rückfallweg.
- Haupt-Explorer ohne offenes Fenster: `App.OnMainWindowClosed` beendet die App im normalen Modus nur, wenn die Explorer-Ersetzung nicht aktiv ist oder noch eine andere Vexora-Instanz läuft. Sonst bleibt die Instanz im Hintergrund (Infobereich) weiter aktiv, damit Win+E-Hook und Explorer-Übernahme nicht verloren gehen. Beendet wird über das Infobereich-Menü (`ExitApplication`).
- Explorer-Übernahme: `ExplorerTakeover` registriert einen `SetWinEventHook` auf `EVENT_OBJECT_SHOW` (out-of-context). Erscheint ein neues Fenster der Klasse `CabinetWClass`, liest die App nach kurzer Verzögerung Ort und Namen über `Shell.Application` (`Windows()`), wandelt sie mit `MapLocationToArgument` um und schließt das Explorer-Fenster per `WM_CLOSE`. Danach startet sie `VexoraExplorer.exe <Ort>`. Datei-URLs werden zu lokalen/UNC-Pfaden, „Dieser PC“/Start zu `Dieser PC`; Papierkorb, Systemsteuerung, Netzwerk und unbekannte Sonderorte werden nicht übernommen.
- Automatische Updates: `UpdateWatcher` prüft im Hintergrund (ca. 8 s nach Start, danach alle 6 h) und meldet eine neue Version genau einmal. `App` zeigt die Meldung per `TrayIcon` (WinForms-`NotifyIcon`, Balloon-Tip = Windows-Benachrichtigung) und öffnet bei Klick den Update-Dialog. Der Autostart `--tray` startet die App ohne Fenster im Infobereich.
- `App.xaml` nutzt `ShutdownMode=OnExplicitShutdown`: Im normalen Modus beendet das Schließen des Hauptfensters die App, im Hintergrundmodus läuft sie mit Infobereich-Symbol weiter, bis „Beenden“ gewählt wird.

## Threading

- UI-Thread: WPF-Bindung, Dialoge, Theme-Wechsel.
- Hintergrund: Datei-E/A, Suche, Vorschau, Update-Download/Entpacken. Fortschritt wird über `IProgress` auf den UI-Thread gemarshallt.

## Virtualisierung

`VirtualizingWrapPanel` implementiert `IScrollInfo` und virtualisiert die Elemente in allen fünf Ansichten. Ein einzelnes Panel bleibt dauerhaft eingebunden; `ItemWidth`, `ItemHeight` und `StretchItems` werden per DataTrigger auf die aktive Ansicht umgeschaltet. Dadurch werden nur sichtbare Elemente erzeugt und der RAM-Verbrauch bleibt auch bei großen Ordnern niedrig.
