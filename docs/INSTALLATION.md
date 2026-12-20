# Installation und Deinstallation

## Systemvoraussetzungen

- Windows 10 (1809 oder neuer) oder Windows 11, 64-Bit (x64)
- Keine Administratorrechte erforderlich (alles läuft im Benutzerkonto: HKCU, `%LOCALAPPDATA%`, `%APPDATA%`)
- Keine separate .NET-Installation erforderlich (das Release ist self-contained)
- Internetverbindung für Installation, Update-Prüfung und Update-Download

## Installation (ein Befehl in CMD)

```bat
curl -fsSL https://raw.githubusercontent.com/Max11954/Vexora-Explorer/main/install.bat -o install.bat && .\install.bat
```

Der Installer zeigt vor dem Kopieren den Hinweis an, dass Vexora Explorer den normalen Windows Explorer ersetzt und dass derselbe Befehl alles wieder rückgängig macht.

Ablauf:

1. `install.bat` lädt `scripts/install.ps1` von GitHub und startet es.
2. Das Skript fragt die neueste Version über die GitHub-Releases-API ab.
3. `VexoraExplorer-win-x64.zip` und `SHA256SUMS.txt` werden geladen.
4. Die SHA-256-Prüfsumme des Pakets wird geprüft. Bei Abweichung wird die Installation abgebrochen.
5. Das Paket wird entpackt und nach `%LOCALAPPDATA%\Programs\Vexora Explorer` kopiert.
6. Verknüpfungen auf Desktop und im Startmenü sowie ein Eintrag unter „Apps und Features“ (HKCU) werden angelegt.
7. **Windows Explorer wird ersetzt:** Ordner, Laufwerke, „Dieser PC“ und Windows+E öffnen Vexora Explorer. Der bisherige Registry-Zustand wird vorher unter `%LOCALAPPDATA%\Vexora\Explorer\explorer-replacement-backup.json` gesichert.
8. Autostart im Hintergrund wird eingerichtet (`HKCU\Software\Microsoft\Windows\CurrentVersion\Run`, Wert `VexoraExplorer` = `"…\VexoraExplorer.exe" --tray`), damit neue Updates per Windows-Benachrichtigung gemeldet werden.
9. Vexora Explorer wird gestartet.

### Was bedeutet „Windows Explorer ersetzen“ genau?

Ersetzt werden die Datei-Explorer-Aufrufe des angemeldeten Benutzers. Geschrieben werden nur Werte unter `HKCU\Software\Classes`:

| Aktion | Registry-Schlüssel (unter `HKCU\Software\Classes`) | Wert |
| --- | --- | --- |
| Ordner öffnen | `Folder\shell\open\command`, `Folder\shell\explore\command`, `Directory\shell\open\command` | `"…\VexoraExplorer.exe" "%1"` |
| Laufwerk öffnen | `Drive\shell\open\command` | `"…\VexoraExplorer.exe" "%1"` |
| „Dieser PC“ | `CLSID\{20D04FE0-3AEA-1069-A2D8-08002B30309D}\shell\open\command` | `"…\VexoraExplorer.exe" "Dieser PC"` |
| Windows+E / Taskleisten-Symbol | `CLSID\{52205fd8-5dfb-447d-801a-d0b52f2e83e1}\shell\opennewwindow\command` | `"…\VexoraExplorer.exe"` |

Zusätzlich wird bei `Directory\shell` und `Drive\shell` der Standardbefehl auf `open` gesetzt und bei allen Befehlen `DelegateExecute` geleert, damit Windows nicht den Explorer-Handler aufruft. Der Desktop, die Taskleiste, Systemdialoge, „Öffnen mit“ und der Papierkorb bleiben beim Windows Explorer. Windows aktualisiert die Zuordnungen sofort (`SHChangeNotify`).

**Windows+E auf Windows 11 26H2:** Neuere Windows-11-Builds (ab 26H2, Build 26300) schicken Windows+E direkt an den Windows Explorer und umgehen dabei den `opennewwindow`-Eintrag. Solange die Explorer-Ersetzung aktiv ist, fängt die App Windows+E daher zusätzlich per Tastatur-Hook ab und öffnet ein neues Vexora-Fenster mit „Dieser PC“.

**Immer aktiv (Haupt-Explorer):** Der Hintergrundstart `--tray` läuft ab der Anmeldung über den Autostart. Schließt man das letzte Vexora-Fenster, beendet sich die App nicht, sondern läuft im Infobereich weiter (mit Hinweis-Benachrichtigung), solange der Windows Explorer ersetzt ist. Beenden lässt sie sich über das Symbol im Infobereich (Rechtsklick → Beenden).

**Explorer-Übernahme:** Öffnet Windows trotzdem ein Explorer-Fenster (z. B. über das angeheftete Taskleisten-Symbol, eine Verknüpfung oder `explorer.exe <Ordner>`), schließt die laufende Vexora-Instanz das Explorer-Fenster und öffnet denselben Ordner in Vexora Explorer („Dieser PC“/Start → „Dieser PC“). Papierkorb, Systemsteuerung und andere Sonderorte bleiben beim Windows Explorer.

### Alles wieder rückgängig machen (derselbe Befehl)

Geben Sie den Installationsbefehl einfach noch einmal ein. Das Skript erkennt die vorhandene Installation und schaltet in den Wiederherstellungsmodus:

1. Laufende Vexora-Explorer-Instanzen werden beendet.
2. Der Windows Explorer wird wiederhergestellt: Die gesicherten Registry-Werte werden zurückgeschrieben, selbst angelegte Schlüssel werden entfernt.
3. Autostart-Eintrag, Verknüpfungen, „Apps und Features“-Eintrag und der Programmordner werden entfernt.
4. **Ihre Dateien und Ordner werden nicht gelöscht.** Favoriten und Einstellungen unter `%APPDATA%\Vexora\Explorer` bleiben erhalten, damit ein erneutes Installieren nichts vergisst.

Ein weiterer Aufruf desselben Befehls installiert Vexora Explorer wieder und ersetzt den Explorer erneut.

### Manuelle Installation (Release-ZIP)

1. Auf der [Release-Seite](https://github.com/Max11954/Vexora-Explorer/releases/latest) `VexoraExplorer-win-x64.zip` und `SHA256SUMS.txt` herunterladen.
2. Optional die Prüfsumme kontrollieren:

   ```bat
   certutil -hashfile VexoraExplorer-win-x64.zip SHA256
   ```

3. Das ZIP entpacken, zum Beispiel nach `%LOCALAPPDATA%\Programs\Vexora Explorer`.
4. `VexoraExplorer.exe` starten. Explorer-Ersetzung, Verknüpfungen, Autostart und Uninstall-Eintrag richtet nur der Installer ein.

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

### Ein-Befehl-Deinstallation (Alternative)

```bat
curl -fsSL https://raw.githubusercontent.com/Max11954/Vexora-Explorer/main/uninstall.bat -o uninstall.bat && .\uninstall.bat
```

Oder: Windows-Einstellungen → Apps → Installierte Apps → Vexora Explorer → Deinstallieren. Oder `uninstall.bat` im Installationsordner ausführen (fragt nach Bestätigung).

Der Deinstaller:

1. beendet laufende Vexora-Explorer-Instanzen aus dem Installationsordner,
2. **stellt den Windows Explorer wieder her** (wie der erneute Installationsbefehl) und entfernt den Autostart-Eintrag,
3. entfernt Desktop- und Startmenü-Verknüpfungen,
4. entfernt die Registry-Einträge unter `HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\VexoraExplorer` und `App Paths\VexoraExplorer.exe`,
5. entfernt den Installationsordner (bei Start über `uninstall.bat` im Installationsordner verzögert um wenige Sekunden, damit die Batchdatei sauber enden kann),
6. entfernt `%APPDATA%\Vexora\Explorer` und `%LOCALAPPDATA%\Vexora\Explorer` (Einstellungen, Update-Zwischenspeicher), sofern nicht `-KeepSettings` angegeben wurde.

Optionen: `-Silent` (keine Rückfragen), `-KeepSettings` (Einstellungen behalten), `-InstallDir <Pfad>`.

## Updates und Benachrichtigungen

- **Automatisch:** Die App prüft ca. 8 Sekunden nach dem Start und danach alle 6 Stunden im Hintergrund `https://api.github.com/repos/Max11954/Vexora-Explorer/releases/latest`. Es werden nur öffentliche Release-Daten abgerufen, keine persönlichen Daten übertragen.
- **Benachrichtigung:** Ist auf GitHub eine neuere Version veröffentlicht, erscheint eine Windows-Benachrichtigung über das Vexora-Symbol im Infobereich: „Update X.Y.Z verfügbar – Öffnen Sie Vexora Explorer, um das Update zu installieren. Was ist neu: …“. Ein Klick auf die Benachrichtigung (oder Doppelklick auf das Symbol) öffnet Vexora Explorer mit dem Update-Dialog. Jede Version wird nur einmal gemeldet.
- **Hintergrundstart:** Der Installer trägt Vexora Explorer mit `--tray` unter `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` ein. So läuft die Update-Prüfung nach der Anmeldung auch ohne offenes Fenster. Über das Infobereich-Symbol gibt es „Vexora Explorer öffnen“, „Nach Updates suchen“ und „Beenden“.
- **Manuell:** In Vexora Explorer Hilfe → „Nach Updates suchen“.
- **Ablauf:** Der Update-Dialog zeigt die neue Version und „Was ist neu“ (Release-Hinweise von GitHub). Nach „Herunterladen und installieren“ wird das Paket inklusive `SHA256SUMS.txt` geladen, die Prüfsumme geprüft und nach `%LOCALAPPDATA%\Vexora\Explorer\Updates\<Version>\app` entpackt. Nach „Jetzt neu starten“ beendet sich die App; `apply-update.ps1` wartet auf das Ende, kopiert die neuen Dateien in den Installationsordner und startet Vexora Explorer neu. Einstellungen, Explorer-Ersetzung und persönliche Dateien bleiben unberührt.
- Updateprotokoll: `%TEMP%\VexoraExplorer-update.log`
- Schlägt ein Update fehl, bleibt die bisherige Installation unverändert nutzbar; eine Neuinstallation mit dem Installationsbefehl ist möglich.

## Wo liegen die Daten?

| Zweck | Ort |
| --- | --- |
| Programm | `%LOCALAPPDATA%\Programs\Vexora Explorer` |
| Einstellungen, Favoriten, Ordnerfarben | `%APPDATA%\Vexora\Explorer\settings.json` |
| Sicherung des Explorers vor der Ersetzung | `%LOCALAPPDATA%\Vexora\Explorer\explorer-replacement-backup.json` (nur solange ersetzt) |
| Lokales Protokoll | `%LOCALAPPDATA%\Vexora\Explorer\logs\app.log` |
| Update-Zwischenspeicher | `%LOCALAPPDATA%\Vexora\Explorer\Updates` |
| Update-Helfer-Protokoll | `%TEMP%\VexoraExplorer-update.log` |
