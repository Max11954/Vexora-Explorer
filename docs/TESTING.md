# Tests und Teststand

## Automatische Tests

Kommando:

```bat
V:\dotnet\dotnet.exe run --project tests\VexoraExplorer.Tests\VexoraExplorer.Tests.csproj -c Debug
```

Der Runner (`tests/VexoraExplorer.Tests/Program.cs`) führt 119 Prüfungen in sieben Gruppen aus, ohne externes Testframework:

| Gruppe | Geprüfte Bereiche |
| --- | --- |
| PathSafety | Normalisierung, Systempfad-Schutz, ungültige Namen, Ziele, Schutz von Laufwerkswurzeln |
| SpecialPaths | Schnellzugriffspfade, Laufwerkserkennung, Desktop/Dokumente usw. |
| FileSystemService | Verzeichnis laden, versteckte Dateien/Endungen, Sortierung, Suche mit Unterordnern und Filtern, Erstellen, Umbenennen, Konflikte, Statistiken, Papierkorb, endgültiges Löschen, Schutz von Systemdateien |
| FileOperationService | Kopieren, Verschieben, Konflikte (Überspringen/Umbenennen/Ersetzen), rekursive Ordner, Abbruch, Schutzprüfungen, Fehlerfälle |
| FileSystemSorter | Sortierung nach Name, Datum, Größe, Typ, auf-/absteigend, Ordner zuerst |
| SettingsService | Standardwerte, Speichern/Laden, NaN-Fensterwerte, defekte Datei, Sanitizing |
| UpdateService | Updateprüfung gegen lokalen HTTP-Server (Loopback), 404, ungültige Version, fehlende Assets, Download mit gültiger/falscher Prüfsumme, nicht erlaubte Hosts, Entpacken, Paket ohne EXE, Versionsvergleich |

Letzter Lauf bei der Entwicklung: **119 bestanden, 0 fehlgeschlagen**.

Hinweis: Der Test „Papierkorb“ verwendet den echten Windows-Papierkorb und legt dort eine kleine Testdatei ab; der Test „Geschützter Systempfad“ prüft eine echte Systemdatei (nur lesend/abwehrend). Die Tests benötigen keine Internetverbindung.

## Manuelle Tests der Oberfläche

Die App wurde in Debug- und Release-Build mit echten Testdaten unter `.tools/Testdaten` (nicht im Repository) bedient. Getestet und visuell geprüft:

- Start, Hauptfenster, sauberes Beenden (Alt+F4), Speichern von Fensterposition und Einstellungen
- Navigation: Adressleiste (Strg+L), Breadcrumbs, Zurück/Vorwärts, Dieser PC mit Laufwerkskarten, Seitenleiste, Häufig verwendet, Favoriten (Strg+D)
- Alle fünf Ansichten (Große/Kleine Symbole, Kacheln, Liste, Details), Spaltenköpfe, Sortierung
- Suche mit Unterordnern und Filtern, sichtbarer Suchtext, Leeren
- Vorschau für Text, Bild (PNG gerendert) und DOCX (Text extrahiert)
- Neuer Ordner, Umbenennen, Löschen mit Bestätigungsdialog und Papierkorb, Kopieren/Einfügen (Strg+C/V), Eigenschaften (Alt+Enter), Ordnerfarbe (grün, gespeichert), Einstellungen (Dunkel→Hell live, versteckte Dateien), Update-Fenster (404 vor dem ersten Release)
- Tabs: neuer Tab (Strg+T), Schließen-Schaltflächen
- Installer: lokale Installation mit SHA-256-Prüfung, Verknüpfungen, Registry-Eintrag, Start der installierten Release-App, Deinstallation per `uninstall.bat -Silent` (Exit-Code 0, Ordner, Registry und Verknüpfungen entfernt)

## Bekannte Testlücken (ehrlich)

Folgende Funktionen sind implementiert, wurden aber bei der Entwicklung **nicht** automatisiert in der Oberfläche durchgeklickt und sollten vor einer breiten Nutzung manuell geprüft werden:

- Drag-and-drop von Dateien auf Ordner
- Mehrfachauswahl per Strg-/Umschalt-Mausklick (Tastatur Strg+A und Einzelauswahl wurden getestet)
- Kontextmenü-Aktionen (getestet wurde Ordnerfarbe; die übrigen Einträge sind an dieselben Commands wie Menü/Tastatur gebunden)
- „Mit Standardprogramm öffnen“ / „Öffnen mit“ und Netzwerkansicht/„Netzwerkadresse öffnen“ (Code vorhanden, kein UI-Durchlauf)
- Ausblenden von Dateiendungen in der Oberfläche (Logik im Service getestet)
- Update-Download und automatischer Dateiaustausch gegen ein echtes neueres Release (Updateprüfung gegen lokalen Testserver und 404-Fall sind getestet; der Updater `apply-update.ps1` wurde nicht gegen ein echtes neueres Release ausgeführt)
- Deinstaller-Dialog ohne `-Silent` (die stille Deinstallation wurde getestet)

Die Ein-Befehl-Installation über die Raw-URLs von GitHub wird nach dem Push gegen das echte Release geprüft; das Ergebnis wird hier ergänzt.
