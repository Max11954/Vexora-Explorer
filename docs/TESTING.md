# Tests und Teststand

Stand: 20.12.2026, Version 1.2.0. Alle Angaben unten sind tatsächlich durchgeführte Läufe auf einem Windows-11-PC (Windows 11 26H2, Build 26300, x64). Was nicht geprüft wurde, steht ausdrücklich unter „Bekannte Testlücken“.

## Automatische Tests

Kommando:

```bat
dotnet run --project tests\VexoraExplorer.Tests\VexoraExplorer.Tests.csproj -c Release
```

Der Runner (`tests/VexoraExplorer.Tests/Program.cs`) führt **152 Prüfungen** in zehn Gruppen aus, ohne externes Testframework:

| Gruppe | Geprüfte Bereiche |
| --- | --- |
| PathSafety | Normalisierung, Systempfad-Schutz, ungültige Namen, Ziele, Schutz von Laufwerkswurzeln |
| SpecialPaths | Schnellzugriffspfade, Laufwerkserkennung, Desktop/Dokumente usw., Erkennung der Explorer-CLIDs (`::{20D04FE0-…}` Dieser PC, `::{52205fd8-…}` Windows+E) |
| FileSystemService | Verzeichnis laden, versteckte Dateien/Endungen, Sortierung, Suche mit Unterordnern und Filtern, Erstellen, Umbenennen, Konflikte, Statistiken, Papierkorb, endgültiges Löschen, Schutz von Systemdateien |
| FileOperationService | Kopieren, Verschieben, Konflikte (Überspringen/Umbenennen/Ersetzen), rekursive Ordner, Abbruch, Schutzprüfungen, Fehlerfälle |
| FileSystemSorter | Sortierung nach Name, Datum, Größe, Typ, auf-/absteigend, Ordner zuerst |
| SettingsService | Standardwerte, Speichern/Laden, NaN-Fensterwerte, defekte Datei, Sanitizing |
| UpdateService | Updateprüfung gegen lokalen HTTP-Server (Loopback), 404, ungültige Version, fehlende Assets, Download mit gültiger/falscher Prüfsumme, nicht erlaubte Hosts, Entpacken, Paket ohne EXE, Versionsvergleich |
| ReleaseNotes | Markdown-Hinweise in Klartext umwandeln (Überschriften, Listen, Fett/Kursiv, Code, Links), Zusammenfassung für die Benachrichtigung, Benachrichtigungstext (Version, „Was ist neu“), leere Hinweise |
| UpdateWatcher | Prüft nach kurzer Verzögerung, meldet jede neue Version genau einmal, keine Meldung bei gleicher/älterer Version, Fehler werden gemeldet und der Watcher läuft weiter |
| ExplorerTakeover | Umwandlung von Explorer-Orten: file-URL → Ordnerpfad, Laufwerkswurzel, UNC-Pfad; „Dieser PC“/Start/CLSIDs → Dieser PC; Papierkorb, Systemsteuerung, Web-Adressen und leere Angaben bleiben beim Windows Explorer |

Letzter Lauf: **152 bestanden, 0 fehlgeschlagen** (Release-Build, 0 Fehler, 0 Warnungen).

Hinweis: Der Test „Papierkorb“ verwendet den echten Windows-Papierkorb und legt dort eine kleine Testdatei ab; der Test „Geschützter Systempfad“ prüft eine echte Systemdatei (nur lesend/abwehrend). Die Tests benötigen keine Internetverbindung.

## Echte Tests mit GitHub (Release, Installation, Update)

Diese Tests liefen gegen das echte Repository und die echten Release-Assets von GitHub, nicht gegen Attrappen.

### Installation per Ein-Befehl-CMD

Getestet mit dem Befehl aus der README, in `cmd.exe`:

```bat
curl -fsSL https://raw.githubusercontent.com/Max11954/Vexora-Explorer/main/install.bat -o install.bat && .\install.bat
```

- Installation 1.1.0, 1.1.1, 1.1.2, 1.1.3 und 1.2.0 (jeweils mit `-Silent`, 1.1.0 zusätzlich ohne): Exit-Code 0, Prüfsumme „in Ordnung“, Installation nach `%LOCALAPPDATA%\Programs\Vexora Explorer`, Verknüpfungen, „Apps und Features“-Eintrag, Autostart (`--tray`), Explorer-Ersetzung aktiv, App gestartet.
- Installationsordner, Uninstall-Eintrag, Autostart-Wert, Sicherungsdatei und Verknüpfungen waren danach vorhanden; die installierte Version stimmt mit dem GitHub-Release überein.

### Explorer-Ersetzung und Wiederherstellung

- **Registry-Roundtrip (automatisiert, `.tools/test-replacement.ps1`):** Vorher-Zustand sichern, ersetzen, wiederherstellen → Registry vorher und nachher identisch, Sicherungsdatei entfernt, Exit-Code 0.
- **Ordner öffnen:** Nach der Ersetzung startet das Öffnen eines Ordners `VexoraExplorer.exe "<Ordner>"` statt des Windows Explorers.
- **Dieser PC:** `shell:MyComputerFolder` bzw. die CLSID `::{20D04FE0-3AEA-1069-A2D8-08002B30309D}` öffnet Vexora Explorer mit der Ansicht „Dieser PC“ (Laufwerkskarten C:, D:, V:).
- **Windows+E:** Auf Windows 11 26H2 (Build 26300) schickt Windows Win+E direkt an den Explorer und ignoriert den `opennewwindow`-Eintrag (`DirectLaunchHandlers\microsoft.windows.explorer` vorhanden). Seit 1.1.3 fängt der Tastatur-Hook Win+E ab: Simulierter Win+E-Hotkey auf dem Desktop → neues Vexora-Fenster mit „Dieser PC“ (Prozess mit Argument `Dieser PC`), **kein** Windows-Explorer-Fenster, bei zwei laufenden Vexora-Instanzen öffnet sich genau ein Fenster. Der gemischte Registry-Schlüssel (`HKCR\CLSID\{52205fd8-…}\shell\opennewwindow\command`) zeigt auf `VexoraExplorer.exe`.
- **Haupt-Explorer (1.2.0):** Vexora-Fenster geschlossen → Prozess läuft im Hintergrund weiter (Protokoll „Fenster geschlossen. Vexora Explorer läuft im Hintergrund weiter …“). Danach **ohne offenes Vexora-Fenster** simulierten Win+E-Hotkey gesendet → neues Vexora-Fenster mit „Dieser PC“ (Argument `Dieser PC`), 0 Explorer-Fenster. Ein zweites Vexora-Fenster schließen beendet nur diese Instanz; die Hintergrund-Instanz bleibt.
- **Explorer-Übernahme (1.2.0):** `explorer.exe C:\Windows` → das Explorer-Fenster wurde geschlossen, Vexora Explorer öffnete `C:\Windows` (Prozess mit Argument `C:\Windows`, Protokoll „Explorer-Fenster übernommen: 'file:///C:/Windows' -> Vexora Explorer (C:\Windows)“), 0 Explorer-Fenster übrig. `explorer.exe` ohne Argument → Vexora Explorer geöffnet (ohne Argument, Startordner), kein Explorer-Fenster. `explorer.exe shell:RecycleBinFolder` → Papierkorb-Fenster bleibt beim Windows Explorer (Protokoll „Fenster '' bleibt beim Windows Explorer“), kein Vexora-Fenster dafür.
- **Umschalter (Installationsbefehl noch einmal, ohne `-Silent`):** Hinweis „Vexora Explorer entfernen – Windows Explorer wiederherstellen … Ihre Dateien, Favoriten und Einstellungen bleiben erhalten“ wird angezeigt; Exit-Code 0; danach: Windows Explorer wiederhergestellt (alle 8 HKCU-Werte und selbst angelegte Schlüssel entfernt), Installationsordner, Autostart, Sicherung und Verknüpfungen entfernt, **Einstellungen unter `%APPDATA%\Vexora\Explorer` erhalten**, Testdaten unverändert (8 Einträge). Ordner öffnen startet keinen Vexora-Prozess mehr.
- **Deinstallation per Ein-Befehl (`uninstall.bat -Silent` von der Raw-URL, 1.1.2):** Exit-Code 0, „Windows Explorer wiederhergestellt“, Installationsordner, Registry-Werte, Autostart, Sicherung, Verknüpfungen und Einstellungen entfernt (ohne `-KeepSettings`); Testdaten unverändert.

### Automatischer Updater (echte Updates über GitHub)

Drei echte Updatezyklen, jeweils ausgelöst durch die Veröffentlichung eines neuen GitHub-Releases und die Benachrichtigung der laufenden App:

| Zyklus | Ergebnis |
| --- | --- |
| 1.1.0 → 1.1.1 | App-Protokoll „Update verfügbar: 1.1.1 (installiert: 1.1.0)“; Update-Dialog „Version 1.1.1 ist verfügbar“ mit „WAS IST NEU IN VERSION 1.1.1“; Download, Prüfsumme, „Update ist bereit“ → „Jetzt neu starten“ → `apply-update.ps1` kopiert, App neu gestartet, Version 1.1.1 |
| 1.1.1 → 1.1.2 | Update-Protokoll „Update erfolgreich abgeschlossen“, App-Protokoll „Version=1.1.2“, Hauptfenster zeigt `v1.1.2` und „Vexora Explorer 1.1.2“ |
| 1.1.2 → 1.1.3 (mit zwei laufenden Instanzen: Fenster + Hintergrund `--tray`) | App-Protokoll „Update verfügbar: 1.1.3 (installiert: 1.1.2)“ in beiden Instanzen; Update-Dialog zeigt „Version 1.1.3 ist verfügbar“ und die Hinweise als Klartext (keine `##`/`**`-Zeichen); Update-Protokoll: „Weitere Instanz beendet: PID 10628“, „Dateien kopiert“, „Update erfolgreich abgeschlossen“; App neu gestartet als 1.1.3, Hauptfenster `v1.1.3` und „Vexora Explorer 1.1.3“, Protokoll „Windows+E-Ersatz aktiv (Tastatur-Hook)“ |
| 1.1.3 → 1.2.0 | App-Protokoll „Update verfügbar: 1.2.0 (installiert: 1.1.3)“; Update-Dialog „Version 1.2.0 ist verfügbar“ mit Klartext-Hinweisen; Download, Prüfsumme, „Jetzt neu starten“ → Update-Protokoll „Update erfolgreich abgeschlossen“; App neu gestartet als 1.2.0 mit Protokoll „Windows+E-Ersatz aktiv“ und „Explorer-Übernahme aktiv“, Hauptfenster `v1.2.0` |

Hinweis: Beim ersten Zyklus (1.1.0 → 1.1.1) musste eine weitere laufende Instanz von Hand beendet werden, weil der damalige Update-Helfer nur die aktuelle Instanz beendete. Seit 1.1.2 beendet `apply-update.ps1` weitere Instanzen selbst (im dritten Zyklus nachgewiesen).

### Manuelle Tests der Oberfläche (Entwicklung)

Die App wurde in Debug- und Release-Build mit echten Testdaten unter `.tools/Testdaten` (nicht im Repository) bedient und visuell geprüft:

- Start, Hauptfenster, sauberes Beenden (Alt+F4), Speichern von Fensterposition und Einstellungen
- Navigation: Adressleiste (Strg+L), Breadcrumbs, Zurück/Vorwärts, Dieser PC mit Laufwerkskarten, Seitenleiste, Häufig verwendet, Favoriten (Strg+D)
- Alle fünf Ansichten (Große/Kleine Symbole, Kacheln, Liste, Details), Spaltenköpfe, Sortierung
- Suche mit Unterordnern und Filtern, sichtbarer Suchtext, Leeren
- Vorschau für Text, Bild (PNG gerendert) und DOCX (Text extrahiert)
- Neuer Ordner, Umbenennen, Löschen mit Bestätigungsdialog und Papierkorb, Kopieren/Einfügen (Strg+C/V), Eigenschaften (Alt+Enter), Ordnerfarbe (grün, gespeichert), Einstellungen (Dunkel→Hell live, versteckte Dateien), Update-Fenster
- Tabs: neuer Tab (Strg+T), Schließen-Schaltflächen
- Installer und Deinstaller (siehe oben)

## Bekannte Testlücken (ehrlich)

Folgende Punkte sind implementiert, wurden aber **nicht** vollständig geprüft und sollten vor breiter Nutzung manuell kontrolliert werden:

- **Windows-Benachrichtigungen (Balloon):** Die App meldet Updates und den Hintergrundbetrieb nachweislich über das Infobereich-Symbol (Protokoll, Aufruf ohne Fehler). Ob die Balloons (Update verfügbar, „läuft im Hintergrund weiter“) auf dem Bildschirm sichtbar erschienen, wurde nicht per Screenshot bestätigt. Auf Systemen mit deaktivierten Benachrichtigungen oder Fokus-Assistent wurde es nicht geprüft.
- **Explorer-Übernahme:** Getestet mit `explorer.exe <Ordner>`, `explorer.exe` ohne Argument und Papierkorb. Nicht getestet: Netzwerkpfade/UNC in einem Explorer-Fenster, mehrere gleichzeitig aufgehende Explorer-Fenster, sehr schnelles Schließen/Öffnen, sowie das Verhalten, wenn Vexora Explorer gar nicht läuft (dann bleibt das Explorer-Fenster normal offen, weil kein Prozess die Übernahme ausführt).
- **Windows+E:** Getestet mit einem simulierten Tastendruck über das Desktop-Tool, nicht mit einer physischen Tastatur – sowohl mit offenem Fenster als auch mit leerem Bildschirm (nur Hintergrund-Instanz). Auf älteren Windows-Builds (ohne Direktstart) wird der Tastatur-Hook ebenfalls aktiv, der reine Registry-Weg ohne Hook wurde dort nicht separat geprüft. Ist Vexora Explorer über das Infobereich-Menü komplett beendet („Beenden“), läuft kein Hook und kein Hintergrundbetrieb mehr; Win+E öffnet dann auf Windows 11 26H2 wieder den Windows Explorer, bis Vexora Explorer erneut gestartet wird. Gesperrter Bildschirm und Vordergrundfenster mit Administratorrechten wurden nicht geprüft.
- **Wiederherstellung ohne Sicherungsdatei:** Der Rückfallweg (Sicherung fehlt, Standardwerte werden gesetzt) ist implementiert, aber nicht separat getestet.
- **Deinstaller-Dialog ohne `-Silent`** (Bestätigungsabfrage) wurde nicht durchgeklickt; die stille Deinstallation und der Umschalter ohne `-Silent` wurden getestet.
- **Nur ein PC getestet:** Windows 11 26H2, Build 26300, x64. Andere Windows-Versionen (z. B. Windows 10, Windows 11 23H2/24H2) wurden nicht geprüft.
- **Ohne Schreibrechte / Sonderfälle:** Update oder Installation bei fehlenden Schreibrechten, vollem Datenträger oder gesperrten Dateien wurden nicht gezielt getestet.
- **Oberflächenfunktionen ohne UI-Durchlauf:** Drag-and-drop von Dateien auf Ordner; Mehrfachauswahl per Strg-/Umschalt-Mausklick (Tastatur Strg+A und Einzelauswahl wurden getestet); Kontextmenü-Aktionen außer Ordnerfarbe (an dieselben Commands wie Menü/Tastatur gebunden); „Mit Standardprogramm öffnen“ / „Öffnen mit“; Netzwerkansicht / „Netzwerkadresse öffnen“; Ausblenden von Dateiendungen in der Oberfläche (Logik im Service getestet).
- **Mehrfachauswahl im Explorer:** Öffnen mehrerer markierter Ordner startet Vexora Explorer nur mit dem ersten Ordner (bekannte Einschränkung, nicht separat getestet).
