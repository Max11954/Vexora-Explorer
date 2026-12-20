# Installation und Deinstallation

## Systemvoraussetzungen

- Windows 10 (1809 oder neuer) oder Windows 11, 64-Bit (x64)
- Keine Administratorrechte erforderlich
- Keine separate .NET-Installation erforderlich (das Release ist self-contained)
- Internetverbindung nur für Installation, Update-Prüfung und Update-Download

## Installation

### Ein-Befehl-Installation (CMD)

```bat
curl -fsSL https://raw.githubusercontent.com/Max11954/Vexora-Explorer/main/install.bat -o install.bat && .\install.bat
```

Ablauf:

1. `install.bat` lädt `scripts/install.ps1` von GitHub und startet es.
2. Das Skript fragt die neueste Version über die GitHub-Releases-API ab.
3. `VexoraExplorer-win-x64.zip` und `SHA256SUMS.txt` werden geladen.
4. Die SHA-256-Prüfsumme des Pakets wird geprüft. Bei Abweichung wird die Installation abgebrochen.
5. Das Paket wird entpackt und nach `%LOCALAPPDATA%\Programs\Vexora Explorer` kopiert.
6. Verknüpfungen auf Desktop und im Startmenü sowie ein Eintrag unter „Apps und Features“ (HKCU) werden angelegt.
7. Vexora Explorer wird gestartet.

### Manuelle Installation (Release-ZIP)

1. Auf der [Release-Seite](https://github.com/Max11954/Vexora-Explorer/releases/latest) `VexoraExplorer-win-x64.zip` und `SHA256SUMS.txt` herunterladen.
2. Optional die Prüfsumme kontrollieren:

   ```bat
   certutil -hashfile VexoraExplorer-win-x64.zip SHA256
   ```

3. Das ZIP entpacken, zum Beispiel nach `%LOCALAPPDATA%\Programs\Vexora Explorer`.
4. `VexoraExplorer.exe` starten. Für Verknüpfungen und Uninstall-Eintrag empfiehlt sich der Installer.

### Optionen des Installers

`scripts/install.ps1` akzeptiert:

| Parameter | Bedeutung |
| --- | --- |
| `-Silent` | Keine Rückfrage am Ende (für Skripte) |
| `-NoLaunch` | App nach der Installation nicht starten |
| `-InstallDir <Pfad>` | Anderer Zielordner |
| `-SourceZip <Pfad>` | Lokale ZIP-Datei statt GitHub-Download (Entwicklung/Test) |
| `-SourceChecksum <Pfad>` | Lokale `SHA256SUMS.txt` zur lokalen ZIP-Datei |

## Deinstallation

### Ein-Befehl-Deinstallation (CMD)

```bat
curl -fsSL https://raw.githubusercontent.com/Max11954/Vexora-Explorer/main/uninstall.bat -o uninstall.bat && .\uninstall.bat
```

Oder: Windows-Einstellungen → Apps → Installierte Apps → Vexora Explorer → Deinstallieren. Oder `uninstall.bat` im Installationsordner ausführen (fragt nach Bestätigung).

Der Deinstaller:

1. beendet laufende Vexora-Explorer-Instanzen aus dem Installationsordner,
2. entfernt Desktop- und Startmenü-Verknüpfungen,
3. entfernt die Registry-Einträge unter `HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\VexoraExplorer` und `App Paths\VexoraExplorer.exe`,
4. entfernt den Installationsordner (bei Start über `uninstall.bat` im Installationsordner verzoegert um wenige Sekunden, damit die Batchdatei sauber enden kann),
5. entfernt `%APPDATA%\Vexora\Explorer` und `%LOCALAPPDATA%\Vexora\Explorer` (Einstellungen, Update-Zwischenspeicher), sofern nicht `-KeepSettings` angegeben wurde.

Optionen: `-Silent` (keine Rückfragen), `-KeepSettings` (Einstellungen behalten), `-InstallDir <Pfad>`.

## Updates

- In Vexora Explorer: Einstellungen → „Nach Updates suchen“ (oder Menü/Update-Schaltfläche im Fenster).
- Die App fragt `https://api.github.com/repos/Max11954/Vexora-Explorer/releases/latest` ab.
- Ist eine neuere Version verfügbar, wird das Release-Paket inklusive `SHA256SUMS.txt` geladen, die Prüfsumme geprüft und das Paket nach `%LOCALAPPDATA%\Vexora\Explorer\Updates\<Version>\app` entpackt.
- Nach Bestätigung beendet sich die App; `apply-update.ps1` wartet auf das Ende, kopiert die neuen Dateien in den Installationsordner und startet Vexora Explorer neu. Einstellungen und persönliche Dateien bleiben unberührt.
- Updateprotokoll: `%TEMP%\VexoraExplorer-update.log`
- Schlägt ein Update fehl, bleibt die bisherige Installation unverändert nutzbar; eine Neuinstallation mit dem Installationsbefehl ist möglich.

## Wo liegen die Daten?

| Zweck | Ort |
| --- | --- |
| Programm | `%LOCALAPPDATA%\Programs\Vexora Explorer` |
| Einstellungen, Favoriten, Ordnerfarben | `%APPDATA%\Vexora\Explorer\settings.json` |
| Lokales Protokoll | `%LOCALAPPDATA%\Vexora\Explorer\logs\app.log` |
| Update-Zwischenspeicher | `%LOCALAPPDATA%\Vexora\Explorer\Updates` |
| Update-Helfer-Protokoll | `%TEMP%\VexoraExplorer-update.log` |
