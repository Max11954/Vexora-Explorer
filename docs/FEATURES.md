# Funktionen

## Windows-Explorer-Ersetzung

- Der Installationsbefehl macht Vexora Explorer zum Datei-Explorer des Benutzerkontos: Ordner, Laufwerke, „Dieser PC“ und Windows+E (Taskleisten-Symbol) öffnen Vexora Explorer statt dem Windows Explorer
- Windows+E öffnet auch auf Windows 11 26H2 Vexora Explorer („Dieser PC“): Dort schickt Windows Win+E direkt an den Explorer und umgeht den Registry-Eintrag, deshalb fängt die App Win+E zusätzlich per Tastatur-Hook ab, solange die Explorer-Ersetzung aktiv ist
- **Haupt-Explorer ohne offenes Fenster:** Schließt man das letzte Vexora-Fenster, läuft Vexora Explorer im Infobereich weiter (Hinweis-Benachrichtigung). Windows+E und der Explorer-Ersatz bleiben dadurch aktiv. Beenden über das Symbol im Infobereich (Rechtsklick → Beenden); nach der Anmeldung startet der Hintergrundbetrieb über den Autostart
- **Explorer-Übernahme:** Öffnet Windows trotzdem ein Explorer-Fenster (angeheftetes Taskleisten-Symbol, Verknüpfungen, `explorer.exe <Ordner>`), wird es geschlossen und Vexora Explorer öffnet denselben Ordner. Start/„Dieser PC“ wird zu „Dieser PC“; Papierkorb, Systemsteuerung und andere Sonderorte bleiben beim Windows Explorer
- Der bisherige Registry-Zustand wird vorher gesichert; der normale Windows Explorer wird bei erneutem Ausführen des Installationsbefehls (oder über den Deinstaller) exakt wiederhergestellt
- Keine Administratorrechte nötig, keine Änderungen an Systemdateien; Desktop, Taskleiste, Systemdialoge, „Öffnen mit“ und Papierkorb bleiben beim Windows Explorer
- Beim Öffnen mehrerer Ordner (Mehrfachauswahl im Explorer) startet Vexora Explorer mit dem ersten Ordner

## Automatische Updates und Benachrichtigungen

- Hintergrundprüfung gegen GitHub Releases ca. 8 Sekunden nach dem Start und danach alle 6 Stunden (nur öffentliche Release-Daten, keine persönlichen Daten)
- Windows-Benachrichtigung über das Vexora-Symbol im Infobereich, wenn eine neuere Version auf GitHub veröffentlicht wurde: „Update X.Y.Z verfügbar – Öffnen Sie Vexora Explorer, um das Update zu installieren. Was ist neu: …“
- Klick auf die Benachrichtigung öffnet Vexora Explorer und den Update-Dialog; jede Version wird nur einmal gemeldet
- Update-Dialog mit installierter Version, neuer Version, „Was ist neu“ (Release-Hinweise) und manueller Prüfung
- Download nur von erlaubten GitHub-Adressen, Prüfung per SHA-256, Entpacken in einen Zwischenspeicher, Austausch der Dateien durch `apply-update.ps1` mit Neustart
- Infobereich-Symbol mit Menü: Vexora Explorer öffnen, Nach Updates suchen, Beenden; Autostart im Hintergrund (`--tray`) nach der Anmeldung

## Dateien und Ordner

| Funktion | Beschreibung |
| --- | --- |
| Öffnen | Ordner per Doppelklick/Enter öffnen, Dateien mit dem Standardprogramm öffnen |
| Erstellen | Neuer Ordner (Strg+Umschalt+N), neue Dateien über das Kontextmenü bzw. Dialoge |
| Umbenennen | F2 oder Kontextmenü; Dateiendung bleibt geschützt, Konflikte werden abgefangen |
| Löschen | Entf → Papierkorb (Windows-Papierkorb, wiederherstellbar); Umschalttaste+Entf → endgültig; Bestätigungsdialog mit Anzahl und Namen (abschaltbar in den Einstellungen) |
| Kopieren / Ausschneiden / Einfügen | Strg+C, Strg+X, Strg+V; Konfliktlösung pro Datei (Ersetzen, Überspringen, Umbenennen, für alle) |
| Verschieben | Ausschneiden/Einfügen sowie Drag-and-drop auf Ordner |
| Mehrfachauswahl | Strg-Klick, Umschalt-Klick, Strg+A |
| Kontextmenü | Öffnen, Öffnen mit, Kopieren, Ausschneiden, Einfügen, Umbenennen, Löschen, Eigenschaften, Ordnerfarbe, Favorit |
| Eigenschaften | Alt+Enter: Name, Pfad, Typ, Größe, Erstell-/Änderungsdatum; bei Ordnern rekursive Größenberechnung mit Fortschritt |
| Fehlerbehandlung | Fehlgeschlagene Vorgänge werden gesammelt gemeldet, andere Elemente werden weiter verarbeitet; Abbrechen laufender Vorgänge möglich |

## Anzeige und Ansichten

- **Fünf Ansichten:** Große Symbole, Kleine Symbole, Kacheln, Liste, Details (Umschalter in der Symbolleiste, Standard in den Einstellungen wählbar)
- **Sortierung:** Aufsteigend/Absteigend per Spaltenkopf; in der Detailansicht nach Name, Änderungsdatum, Typ, Größe, Erstelldatum; Ordner werden gruppiert
- **Versteckte Dateien:** Ein-/ausblenden in den Einstellungen; ausgeblendete Elemente erscheinen grau
- **Dateiendungen:** Ein-/ausblenden in den Einstellungen
- **Statuszeile:** Anzahl Elemente, Auswahl, Größe; Fortschrittsanzeige bei langen Vorgängen
- **Vorschauleiste:** Text- und Quelldateien, Bilder (PNG, JPG, GIF, BMP, TIFF, ICO) und Office-Dokumente (DOCX, XLSX, PPTX) werden lokal gelesen und angezeigt; ein-/ausblendbar

## Navigation

- **Seitenleiste:** Favoriten, Schnellzugriff (Desktop, Downloads, Dokumente, Bilder, Videos, Musik), Dieser PC mit Laufwerkskarten (inklusive USB- und Netzlaufwerken), Netzwerk
- **Adressleiste:** Pfad direkt eingeben (Strg+L) oder Breadcrumbs nutzen
- **Verlauf:** Zurück (Alt+Links), Vorwärts (Alt+Rechts), Übergeordneter Ordner (Alt+Auf, Rücktaste)
- **Aktualisieren:** F5
- **Netzwerk:** UNC-Pfade (`\\Server\Freigabe`) und Netzlaufwerke werden über die Adressleiste, die Netzwerkansicht oder „Netzwerkadresse öffnen“ angesprochen
- **Häufig verwendet:** Ordner werden nach Nutzung gezählt und erscheinen in der Schnellzugriffszone
- **Favoriten:** Strg+D oder Kontextmenü; in der Seitenleiste abgelegt
- **Tabs:** Strg+T neuer Tab, Strg+W schließen, Strg+Tab / Strg+Umschalt+Tab wechseln; jeder Tab hat einen eigenen Verlauf
- **Fenster:** Strg+N öffnet ein neues Fenster; Fenstergröße und -position werden gespeichert

## Suche

- Suchfeld in der Symbolleiste (Strg+F oder F3), Suche beim Tippen bzw. Enter
- Filter: Dateityp (Alle Typen, Dokumente, Bilder, Videos, Musik, Archive, Ausführbare Dateien), Änderungsdatum (Beliebig, Heute, Letzte 7 Tage, Letzte 30 Tage, Dieses Jahr), Unterordner ein-/ausschließen
- Ergebnisse werden mit Name, Ordner und Typ angezeigt und können direkt geöffnet oder bearbeitet werden
- Abbrechen laufender Suchen, Leeren per Esc oder Schaltfläche

## Personalisierung

- **Design:** Dunkel und Hell, Umschaltung live in den Einstellungen; Akzentfarben (Blau, Cyan, Violett, Grün, Orange, Rot)
- **Einstellungen:** Design, Akzentfarbe, Standardansicht, Standardsortierung, Startordner (zuletzt verwendeter Ordner, Desktop, Downloads, Dokumente, Dieser PC), Bestätigung vor Löschen, versteckte Dateien, Dateiendungen, Vorschauleiste, Suche in Unterordnern
- **Ordnerfarben:** Farbe pro Ordner über das Kontextmenü, gespeichert in den Einstellungen
- **Fensterzustand:** Position, Größe und Maximierung werden gespeichert

## Tastenkürzel

| Kürzel | Aktion |
| --- | --- |
| Strg+L | Adressleiste bearbeiten |
| Strg+F / F3 | Suche fokussieren |
| Alt+Links / Alt+Rechts | Zurück / Vorwärts |
| Alt+Auf / Rücktaste | Übergeordneter Ordner |
| F5 | Aktualisieren |
| F2 | Umbenennen |
| Enter | Auswahl öffnen |
| Entf | In den Papierkorb (mit Bestätigung) |
| Umschalt+Entf | Endgültig löschen (mit Bestätigung) |
| Alt+Enter | Eigenschaften |
| Strg+C / X / V | Kopieren / Ausschneiden / Einfügen |
| Strg+A | Alles auswählen |
| Strg+T / Strg+W | Neuer Tab / Tab schließen |
| Strg+Tab / Strg+Umschalt+Tab | Nächster / vorheriger Tab |
| Strg+N / Strg+Umschalt+N | Neues Fenster / Neuer Ordner |
| Strg+D | Favorit umschalten |
| Esc | Adressbearbeitung/Suche/Auswahl abbrechen |

## Sicherheit und Datenschutz

- Löschen nur nach Bestätigung (Standard); die Einstellung „Bestätigung vor dem Löschen“ kann bewusst deaktiviert werden
- Systemordner und Systemlaufwerke (z. B. Windows, Programme, Benutzerprofil-Stammordner, Laufwerkswurzel) sind gegen Löschen, Umbenennen, Verschieben und Überschreiben geschützt; das Löschen von Elementen mit Kindern wird nur innerhalb geschützter Grenzen zugelassen
- Keine Telemetrie, keine Analyse, keine Konten, keine Zugangsdaten, keine Cloud-Anbindung
- Einzige Netzwerkverbindung: die automatische und manuelle Update-Prüfung gegen `api.github.com` und der Download von github.com/.githubusercontent.com; Download-Adressen werden auf erlaubte Hosts geprüft und das Paket wird per SHA-256 verifiziert
- Die Explorer-Ersetzung betrifft nur `HKCU` des angemeldeten Benutzers und wird bei erneutem Installationsbefehl bzw. bei der Deinstallation vollständig zurückgenommen
- Alle Protokolle und Einstellungen bleiben lokal
