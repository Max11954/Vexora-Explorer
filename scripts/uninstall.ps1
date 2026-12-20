param(
    [switch]$Silent,
    [switch]$KeepSettings,
    [string]$InstallDir = (Join-Path $env:LOCALAPPDATA 'Programs\Vexora Explorer')
)

# Vexora Explorer – vollstaendiger Deinstaller (benoetigt keine Administratorrechte).
# Stellt zuerst den normalen Windows Explorer wieder her und entfernt dann Programm,
# Verknuepfungen, Autostart und Registry-Eintraege. Persoenliche Dateien bleiben unberuehrt.
$ErrorActionPreference = 'Stop'
$appName = 'Vexora Explorer'
$runKeyPath = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
$runValueName = 'VexoraExplorer'

# Hilfsskript (Explorer-Ersetzung) laden: lokal neben diesem Skript oder aus dem Repository.
$helperLocal = @(
    (Join-Path $PSScriptRoot 'explorer-replacement.ps1'),
    (Join-Path $PSScriptRoot 'scripts\explorer-replacement.ps1'),
    (Join-Path $env:TEMP 'VexoraExplorer-explorer-replacement-run.ps1')
) | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
if (-not $helperLocal) {
    $helperLocal = Join-Path $env:TEMP 'VexoraExplorer-explorer-replacement-run.ps1'
    try {
        Invoke-WebRequest -UseBasicParsing -Uri 'https://raw.githubusercontent.com/Max11954/Vexora-Explorer/main/scripts/explorer-replacement.ps1' -OutFile $helperLocal -Headers @{ 'User-Agent' = 'Vexora-Explorer-Setup' }
    } catch {
        Write-Host ('Das Deinstallationsskript konnte nicht geladen werden: ' + $_.Exception.Message) -ForegroundColor Red
        exit 1
    }
}
. $helperLocal

function Remove-PathWithRetry([string]$path, [int]$attempts = 12) {
    for ($i = 1; $i -le $attempts; $i++) {
        if (-not (Test-Path -LiteralPath $path)) { return $true }
        try {
            Remove-Item -LiteralPath $path -Recurse -Force -ErrorAction Stop
            return $true
        } catch {
            Start-Sleep -Milliseconds 350
        }
    }
    return (-not (Test-Path -LiteralPath $path))
}

try {
    if (-not $Silent) {
        Write-Host ''
        Write-Host '  Vexora Explorer deinstallieren' -ForegroundColor Cyan
        Write-Host '  -------------------------------' -ForegroundColor DarkGray
        Write-Host "  Installationsordner: $InstallDir"
        Write-Host '  Der normale Windows Explorer wird wiederhergestellt.'
        Write-Host '  Entfernt werden: Programm, Desktop- und Startmenue-Verknuepfungen, Autostart, Registry-Eintraege.'
        if (-not $KeepSettings) { Write-Host '  Ebenfalls entfernt werden: lokale Einstellungen, Favoriten und zwischengespeicherte Updates.' }
        Write-Host '  Ihre Dateien und Ordner bleiben unberuehrt.'
        Write-Host ''
        $answer = Read-Host 'Vexora Explorer wirklich deinstallieren? (J/N)'
        if ($answer -notmatch '^(j|ja|y|yes)$') {
            Write-Host 'Deinstallation abgebrochen.' -ForegroundColor Yellow
            exit 0
        }
    }

    Write-Host 'Vexora Explorer wird deinstalliert...' -ForegroundColor Cyan

    # 1. Laufende Instanzen aus diesem Installationsordner beenden.
    $normalizedInstall = $InstallDir.TrimEnd('\')
    Get-Process -Name 'VexoraExplorer' -ErrorAction SilentlyContinue | ForEach-Object {
        try {
            if ($_.Path -and $_.Path.StartsWith($normalizedInstall, [System.StringComparison]::OrdinalIgnoreCase)) {
                Stop-Process -Id $_.Id -Force -ErrorAction SilentlyContinue
            }
        } catch { }
    }
    Start-Sleep -Milliseconds 700

    # 1b. Windows Explorer wiederherstellen und Autostart entfernen.
    Restore-VexoraExplorerReplacement
    try {
        if (Test-Path -LiteralPath $runKeyPath) {
            Remove-ItemProperty -Path $runKeyPath -Name $runValueName -ErrorAction SilentlyContinue
        }
    } catch { }
    Write-Host '  Windows Explorer wiederhergestellt.' -ForegroundColor DarkGray

    # 2. Verknuepfungen entfernen.
    $desktop = [Environment]::GetFolderPath('Desktop')
    $programs = [Environment]::GetFolderPath('Programs')
    $links = @(
        (Join-Path $desktop 'Vexora Explorer.lnk'),
        (Join-Path $programs 'Vexora Explorer.lnk'),
        (Join-Path $programs 'Vexora Explorer\Vexora Explorer.lnk')
    )
    foreach ($link in $links) {
        if (Test-Path -LiteralPath $link) {
            Remove-Item -LiteralPath $link -Force -ErrorAction SilentlyContinue
            Write-Host "  Verknuepfung entfernt: $link" -ForegroundColor DarkGray
        }
    }
    $startFolder = Join-Path $programs 'Vexora Explorer'
    if (Test-Path -LiteralPath $startFolder) {
        Remove-PathWithRetry $startFolder 3 | Out-Null
    }

    # 3. Registry-Eintraege des Benutzers entfernen (keine Administratorrechte noetig).
    $uninstallKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\VexoraExplorer'
    $appPathKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\App Paths\VexoraExplorer.exe'
    foreach ($key in @($uninstallKey, $appPathKey)) {
        if (Test-Path -LiteralPath $key) {
            Remove-Item -LiteralPath $key -Recurse -Force -ErrorAction SilentlyContinue
        }
    }
    foreach ($key in @('HKCU:\Software\Vexora\Explorer', 'HKCU:\Software\Vexora')) {
        if (Test-Path -LiteralPath $key) {
            try {
                $subKeys = @(Get-ChildItem -LiteralPath $key -ErrorAction SilentlyContinue)
                $values = @(Get-Item -LiteralPath $key -ErrorAction SilentlyContinue).Property
                if ($subKeys.Count -eq 0 -and $values.Count -eq 0) {
                    Remove-Item -LiteralPath $key -Force -ErrorAction SilentlyContinue
                }
            } catch { }
        }
    }

    # 4. Installationsordner entfernen.
    if (Test-Path -LiteralPath $InstallDir) {
        if (Test-Path -LiteralPath (Join-Path $normalizedInstall 'uninstall.bat')) {
            # Der Deinstaller wurde ueber uninstall.bat in genau diesem Ordner gestartet.
            # Windows kann den Ordner erst loeschen, nachdem die Batchdatei beendet ist.
            # Deshalb wird das restliche Entfernen still und verzoegert angestossen.
            $cmd = 'ping 127.0.0.1 -n 3 >nul & rmdir /s /q "' + $normalizedInstall + '"'
            Start-Process -FilePath 'cmd.exe' -ArgumentList '/c', $cmd -WindowStyle Hidden | Out-Null
            Write-Host '  Der Installationsordner wird in wenigen Sekunden entfernt.' -ForegroundColor DarkGray
        } else {
            $removed = Remove-PathWithRetry $InstallDir 12
            if (-not $removed) {
                # Falls ein noch laufender Explorer-Handle den Ordner sperrt, wird der Rest verzoegert entfernt.
                $cmd = 'ping 127.0.0.1 -n 3 >nul & rmdir /s /q "' + $normalizedInstall + '"'
                Start-Process -FilePath 'cmd.exe' -ArgumentList '/c', $cmd -WindowStyle Hidden | Out-Null
                Write-Host '  Der Installationsordner wird in wenigen Sekunden entfernt.' -ForegroundColor DarkGray
            }
        }
    }

    # 5. Lokale Einstellungen und Update-Zwischenspeicher entfernen (optional).
    if (-not $KeepSettings) {
        $settings = Join-Path $env:APPDATA 'Vexora\Explorer'
        $localData = Join-Path $env:LOCALAPPDATA 'Vexora\Explorer'
        Remove-PathWithRetry $settings 6 | Out-Null
        Remove-PathWithRetry $localData 6 | Out-Null
        foreach ($parent in @((Join-Path $env:APPDATA 'Vexora'), (Join-Path $env:LOCALAPPDATA 'Vexora'))) {
            if (Test-Path -LiteralPath $parent) {
                $children = @(Get-ChildItem -LiteralPath $parent -Force -ErrorAction SilentlyContinue)
                if ($children.Count -eq 0) { Remove-Item -LiteralPath $parent -Force -ErrorAction SilentlyContinue }
            }
        }
    }

    Write-Host ''
    Write-Host 'Vexora Explorer wurde erfolgreich entfernt. Der normale Windows Explorer ist wieder aktiv.' -ForegroundColor Green
    if ($KeepSettings) { Write-Host 'Die lokalen Einstellungen wurden auf Wunsch beibehalten.' -ForegroundColor DarkGray }
} catch {
    Write-Host ''
    Write-Host ('Deinstallation fehlgeschlagen: ' + $_.Exception.Message) -ForegroundColor Red
    exit 1
}

if (-not $Silent) {
    Write-Host ''
    Read-Host 'Zum Beenden Eingabetaste druecken' | Out-Null
}
exit 0
