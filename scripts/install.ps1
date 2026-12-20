param(
    [switch]$Silent,
    [switch]$NoLaunch,
    [string]$InstallDir = (Join-Path $env:LOCALAPPDATA 'Programs\Vexora Explorer'),
    [string]$SourceZip = '',
    [string]$SourceChecksum = ''
)

# Vexora Explorer - Installer und Wiederherstellung (benoetigt keine Administratorrechte).
# 1) Erster Aufruf: laedt das neueste Release von GitHub, prueft die SHA-256-Pruefsumme,
#    installiert die App und ersetzt den Windows Explorer (Ordner, Laufwerke, "Dieser PC", Windows+E).
# 2) Erneuter Aufruf: stellt den Windows Explorer wieder her und entfernt Vexora Explorer.
#    Persoenliche Dateien und Einstellungen bleiben erhalten.
$ErrorActionPreference = 'Stop'
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

$repoOwner = 'Max11954'
$repoName = 'Vexora-Explorer'
$assetName = 'VexoraExplorer-win-x64.zip'
$checksumName = 'SHA256SUMS.txt'
$apiUrl = "https://api.github.com/repos/$repoOwner/$repoName/releases/latest"
$exeName = 'VexoraExplorer.exe'
$runKeyPath = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
$runValueName = 'VexoraExplorer'
$uninstallKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\VexoraExplorer'

function Write-Step([string]$message) { Write-Host "  $message" -ForegroundColor DarkGray }
function Write-Ok([string]$message) { Write-Host "  $message" -ForegroundColor Green }
function Write-Info([string]$message) { Write-Host $message -ForegroundColor Cyan }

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

function Get-ChecksumForAsset([string]$checksumFile, [string]$fileName) {
    foreach ($rawLine in (Get-Content -LiteralPath $checksumFile -Encoding UTF8)) {
        $line = $rawLine.Trim()
        if (-not $line) { continue }
        $parts = $line -split '\s+', 2
        if ($parts.Length -ne 2) { continue }
        $hash = $parts[0].Trim().ToLowerInvariant()
        $file = $parts[1].Trim().TrimStart('*')
        if ($file.StartsWith('./')) { $file = $file.Substring(2) }
        if (([System.IO.Path]::GetFileName($file) -ieq $fileName) -and $hash -match '^[0-9a-f]{64}$') {
            return $hash
        }
    }
    return $null
}

# Hilfsskript (Explorer-Ersetzung) laden: lokal neben diesem Skript oder aus dem Repository.
$helperLocal = @(
    (Join-Path $PSScriptRoot 'explorer-replacement.ps1'),
    (Join-Path $PSScriptRoot 'scripts\explorer-replacement.ps1'),
    (Join-Path $env:TEMP 'VexoraExplorer-explorer-replacement-run.ps1')
) | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
if (-not $helperLocal) {
    $helperLocal = Join-Path $env:TEMP 'VexoraExplorer-explorer-replacement-run.ps1'
    try {
        Invoke-WebRequest -UseBasicParsing -Uri "https://raw.githubusercontent.com/$repoOwner/$repoName/main/scripts/explorer-replacement.ps1" -OutFile $helperLocal -Headers @{ 'User-Agent' = 'Vexora-Explorer-Setup' }
    } catch {
        Write-Host ('Das Installationsskript konnte nicht geladen werden: ' + $_.Exception.Message) -ForegroundColor Red
        exit 1
    }
}
. $helperLocal

function Stop-VexoraInstances([string]$installDir) {
    $normalized = $installDir.TrimEnd('\')
    Get-Process -Name 'VexoraExplorer' -ErrorAction SilentlyContinue | ForEach-Object {
        try {
            if ($_.Path -and $_.Path.StartsWith($normalized, [System.StringComparison]::OrdinalIgnoreCase)) {
                Stop-Process -Id $_.Id -Force -ErrorAction SilentlyContinue
            }
        } catch { }
    }
    Start-Sleep -Milliseconds 600
}

function Remove-VexoraShortcuts {
    try {
        $desktop = [Environment]::GetFolderPath('Desktop')
        $programs = [Environment]::GetFolderPath('Programs')
        $links = @(
            (Join-Path $desktop 'Vexora Explorer.lnk'),
            (Join-Path $programs 'Vexora Explorer.lnk'),
            (Join-Path $programs 'Vexora Explorer\Vexora Explorer.lnk')
        )
        foreach ($link in $links) {
            if (Test-Path -LiteralPath $link) { Remove-Item -LiteralPath $link -Force -ErrorAction SilentlyContinue }
        }
        $startFolder = Join-Path $programs 'Vexora Explorer'
        if (Test-Path -LiteralPath $startFolder) { Remove-PathWithRetry $startFolder 3 | Out-Null }
    } catch { }
}

$installedExe = Join-Path $InstallDir $exeName
$isInstalled = (Test-Path -LiteralPath $installedExe) -or (Test-Path -LiteralPath $uninstallKey) -or (Test-VexoraExplorerReplacement)
$tempRoot = Join-Path $env:TEMP ('VexoraSetup-' + [Guid]::NewGuid().ToString('N'))

try {
    # ------------------------------------------------------------------
    # Erneuter Aufruf: Windows Explorer wiederherstellen und Vexora entfernen.
    # ------------------------------------------------------------------
    if ($isInstalled) {
        if (-not $Silent) {
            Write-Host ''
            Write-Host '  Vexora Explorer entfernen - Windows Explorer wiederherstellen' -ForegroundColor Cyan
            Write-Host '  ------------------------------------------------------------' -ForegroundColor DarkGray
            Write-Host '  Sie haben den Installationsbefehl erneut eingegeben.'
            Write-Host '  Der normale Windows Explorer wird wiederhergestellt.'
            Write-Host '  Ihre Dateien, Favoriten und Einstellungen bleiben erhalten.'
            Write-Host '  Entfernt werden nur das Programm, die Verknuepfungen und die Explorer-Ersetzung.'
            Write-Host ''
        }

        Write-Step 'Beende laufende Vexora-Explorer-Instanzen...'
        Stop-VexoraInstances $InstallDir

        Write-Step 'Stelle den Windows Explorer wieder her...'
        Restore-VexoraExplorerReplacement
        Write-Ok 'Windows Explorer ist wieder der Standard (Ordner, Laufwerke, Dieser PC, Windows+E).'

        try {
            if (Test-Path -LiteralPath $runKeyPath) {
                Remove-ItemProperty -Path $runKeyPath -Name $runValueName -ErrorAction SilentlyContinue
            }
        } catch { }
        Remove-VexoraShortcuts
        foreach ($key in @($uninstallKey, 'HKCU:\Software\Microsoft\Windows\CurrentVersion\App Paths\VexoraExplorer.exe')) {
            if (Test-Path -LiteralPath $key) { Remove-Item -LiteralPath $key -Recurse -Force -ErrorAction SilentlyContinue }
        }

        if (Test-Path -LiteralPath $InstallDir) {
            $removed = Remove-PathWithRetry $InstallDir 6
            if (-not $removed) {
                $normalized = $InstallDir.TrimEnd('\')
                $cmd = 'ping 127.0.0.1 -n 3 >nul & rmdir /s /q "' + $normalized + '"'
                Start-Process -FilePath 'cmd.exe' -ArgumentList '/c', $cmd -WindowStyle Hidden | Out-Null
                Write-Host '  Der Programmordner wird in wenigen Sekunden entfernt.' -ForegroundColor DarkGray
            }
        }

        Write-Host ''
        Write-Ok 'Fertig: Der Windows Explorer ist wiederhergestellt, Vexora Explorer wurde entfernt.'
        Write-Host '  Ihre Dateien und Einstellungen wurden nicht geloescht.' -ForegroundColor DarkGray
        Write-Host '  Mit demselben Befehl installieren Sie Vexora Explorer jederzeit wieder.' -ForegroundColor DarkGray
        Write-Host ''
        if (-not $Silent) {
            Read-Host 'Zum Beenden Eingabetaste druecken' | Out-Null
        }
        exit 0
    }

    # ------------------------------------------------------------------
    # Erster Aufruf: installieren und Windows Explorer ersetzen.
    # ------------------------------------------------------------------
    if (-not $Silent) {
        Write-Host ''
        Write-Host '  Vexora Explorer installieren' -ForegroundColor Cyan
        Write-Host '  ----------------------------' -ForegroundColor DarkGray
        Write-Host '  Vexora Explorer ersetzt den normalen Windows Explorer:'
        Write-Host '  Ordner, Laufwerke, "Dieser PC" und Windows+E oeffnen Vexora Explorer.'
        Write-Host ''
        Write-Host '  WICHTIG: Wenn Sie diesen Befehl spaeter noch einmal eingeben, wird' -ForegroundColor Yellow
        Write-Host '  alles wieder wie vorher: Der normale Windows Explorer wird wieder' -ForegroundColor Yellow
        Write-Host '  hergestellt. Es werden keine Ihrer Dateien oder Ordner geloescht.' -ForegroundColor Yellow
        Write-Host ''
        Write-Host '  Kostenlos, ohne Telemetrie, ohne Administratorrechte.'
        Write-Host ''
    }

    New-Item -ItemType Directory -Path $tempRoot -Force | Out-Null
    $zipPath = Join-Path $tempRoot $assetName
    $sumPath = Join-Path $tempRoot $checksumName
    $version = '1.1.0'

    if ($SourceZip) {
        Write-Info 'Installiere aus lokaler Datei...'
        if (-not (Test-Path -LiteralPath $SourceZip)) { throw "Die Quelldatei wurde nicht gefunden: $SourceZip" }
        Copy-Item -LiteralPath $SourceZip -Destination $zipPath -Force
        if ($SourceChecksum -and (Test-Path -LiteralPath $SourceChecksum)) {
            Copy-Item -LiteralPath $SourceChecksum -Destination $sumPath -Force
        } elseif (Test-Path -LiteralPath ($SourceZip + '.sha256')) {
            Copy-Item -LiteralPath ($SourceZip + '.sha256') -Destination $sumPath -Force
        }
    } else {
        Write-Info 'Suche das neueste Release auf GitHub...'
        $headers = @{ 'User-Agent' = 'Vexora-Explorer-Setup'; 'Accept' = 'application/vnd.github+json' }
        # Bewusst Invoke-WebRequest + ConvertFrom-Json: Invoke-RestMethod liefert in Windows PowerShell 5.1
        # verschachtelte JSON-Arrays (assets) nicht zuverlaessig als enumerierbare Liste.
        $apiResponse = Invoke-WebRequest -Uri $apiUrl -Headers $headers -UseBasicParsing
        $apiText = $apiResponse.Content
        if ($apiText -is [byte[]]) { $apiText = [System.Text.Encoding]::UTF8.GetString($apiText) }
        $release = $apiText | ConvertFrom-Json
        $tag = [string]$release.tag_name
        if ($tag) { $version = $tag.TrimStart('v', 'V') }
        $assets = @($release.assets)
        $asset = @($assets | Where-Object { $_.name -ieq $assetName }) | Select-Object -First 1
        $sumAsset = @($assets | Where-Object { $_.name -ieq $checksumName }) | Select-Object -First 1
        if (-not $asset) { throw "Im Release $tag wurde kein Paket ($assetName) gefunden." }
        if (-not $sumAsset) { throw "Im Release $tag wurde keine Pruefsummendatei ($checksumName) gefunden." }

        Write-Info 'Lade Vexora Explorer herunter...'
        $ProgressPreference = 'Continue'
        Invoke-WebRequest -UseBasicParsing -Uri $asset.browser_download_url -OutFile $zipPath -Headers @{ 'User-Agent' = 'Vexora-Explorer-Setup' }
        Invoke-WebRequest -UseBasicParsing -Uri $sumAsset.browser_download_url -OutFile $sumPath -Headers @{ 'User-Agent' = 'Vexora-Explorer-Setup' }
        $ProgressPreference = 'SilentlyContinue'
    }

    if (Test-Path -LiteralPath $sumPath) {
        Write-Step 'Pruefe SHA-256-Pruefsumme...'
        $expected = Get-ChecksumForAsset $sumPath $assetName
        if (-not $expected) { throw "In $checksumName wurde keine Pruefsumme fuer $assetName gefunden." }
        $actual = (Get-FileHash -LiteralPath $zipPath -Algorithm SHA256).Hash.ToLowerInvariant()
        if ($actual -ne $expected) { throw 'Die SHA-256-Pruefsumme des Pakets stimmt nicht ueberein. Die Installation wurde abgebrochen.' }
        Write-Ok 'Pruefsumme in Ordnung.'
    } elseif (-not $SourceZip) {
        throw "Die Pruefsummendatei $checksumName fehlt. Aus Sicherheitsgruenden wird nichts installiert."
    } else {
        Write-Host '  Hinweis: Keine Pruefsummendatei angegeben (nur bei lokaler Testinstallation).' -ForegroundColor Yellow
    }

    $extractDir = Join-Path $tempRoot 'extract'
    Write-Step 'Entpacke Paket...'
    Expand-Archive -LiteralPath $zipPath -DestinationPath $extractDir -Force
    $sourceExe = Join-Path $extractDir $exeName
    if (-not (Test-Path -LiteralPath $sourceExe)) {
        $nested = @(Get-ChildItem -LiteralPath $extractDir -Filter $exeName -File -Recurse -ErrorAction SilentlyContinue) | Select-Object -First 1
        if ($nested) {
            $extractDir = $nested.DirectoryName
            $sourceExe = $nested.FullName
        } else {
            throw "Das Paket ist unvollstaendig ($exeName fehlt)."
        }
    }

    # Laufende Instanzen aus dem Zielordner beenden, damit Dateien ersetzt werden koennen.
    Stop-VexoraInstances $InstallDir

    Write-Step "Installiere nach $InstallDir ..."
    if (-not (Test-Path -LiteralPath $InstallDir)) { New-Item -ItemType Directory -Path $InstallDir -Force | Out-Null }
    $destRoot = (Resolve-Path -LiteralPath $InstallDir).Path.TrimEnd('\')
    $copied = $false
    for ($attempt = 1; $attempt -le 12; $attempt++) {
        try {
            Get-ChildItem -LiteralPath $extractDir -Recurse -File -Force | ForEach-Object {
                $relative = $_.FullName.Substring($extractDir.Length).TrimStart('\')
                $target = Join-Path $destRoot $relative
                $targetDir = Split-Path -Parent $target
                if (-not (Test-Path -LiteralPath $targetDir)) { New-Item -ItemType Directory -Path $targetDir -Force | Out-Null }
                Copy-Item -LiteralPath $_.FullName -Destination $target -Force
            }
            $copied = $true
            break
        } catch {
            Start-Sleep -Milliseconds 500
        }
    }
    if (-not $copied) { throw 'Die Programmdateien konnten nicht kopiert werden.' }
    $installedExe = Join-Path $destRoot $exeName
    if (-not (Test-Path -LiteralPath $installedExe)) { throw 'Die Installation war unvollstaendig (VexoraExplorer.exe fehlt).' }
    Write-Ok 'Programmdateien kopiert.'

    # Verknuepfungen im Startmenue und auf dem Desktop erstellen.
    try {
        $shell = New-Object -ComObject WScript.Shell
        $desktop = [Environment]::GetFolderPath('Desktop')
        $programs = [Environment]::GetFolderPath('Programs')
        $startFolder = Join-Path $programs 'Vexora Explorer'
        if (-not (Test-Path -LiteralPath $startFolder)) { New-Item -ItemType Directory -Path $startFolder -Force | Out-Null }
        $shortcutTargets = @(
            (Join-Path $desktop 'Vexora Explorer.lnk'),
            (Join-Path $startFolder 'Vexora Explorer.lnk')
        )
        foreach ($linkPath in $shortcutTargets) {
            $shortcut = $shell.CreateShortcut($linkPath)
            $shortcut.TargetPath = $installedExe
            $shortcut.WorkingDirectory = $destRoot
            $shortcut.IconLocation = "$installedExe,0"
            $shortcut.Description = 'Vexora Explorer - Datei-Explorer'
            $shortcut.Save()
        }
        Write-Ok 'Verknuepfungen erstellt (Desktop und Startmenue).'
    } catch {
        Write-Host ('  Hinweis: Verknuepfungen konnten nicht vollstaendig erstellt werden: ' + $_.Exception.Message) -ForegroundColor Yellow
    }

    # Eintrag unter "Apps und Features" (nur Benutzer, HKCU).
    try {
        if (-not (Test-Path -LiteralPath $uninstallKey)) { New-Item -Path $uninstallKey -Force | Out-Null }
        $uninstallBat = Join-Path $destRoot 'uninstall.bat'
        $uninstallCmd = if (Test-Path -LiteralPath $uninstallBat) { '"' + $uninstallBat + '"' } else { 'powershell.exe -NoProfile -ExecutionPolicy Bypass -File "' + (Join-Path $destRoot 'uninstall.ps1') + '"' }
        $sizeKb = 0
        try {
            $sizeKb = [int][Math]::Ceiling((Get-ChildItem -LiteralPath $destRoot -Recurse -File -Force -ErrorAction SilentlyContinue | Measure-Object -Property Length -Sum).Sum / 1KB)
        } catch { }
        $values = @{
            DisplayName = 'Vexora Explorer'
            DisplayVersion = $version
            Publisher = 'Vexora'
            InstallLocation = $destRoot
            DisplayIcon = "$installedExe,0"
            UninstallString = $uninstallCmd
            QuietUninstallString = "$uninstallCmd -Silent"
            NoModify = 1
            NoRepair = 1
            InstallDate = (Get-Date -Format 'yyyyMMdd')
            URLInfoAbout = "https://github.com/$repoOwner/$repoName"
            URLUpdateInfo = "https://github.com/$repoOwner/$repoName/releases/latest"
        }
        if ($sizeKb -gt 0) { $values['EstimatedSize'] = $sizeKb }
        foreach ($name in $values.Keys) {
            $propType = 'String'
            if ($values[$name] -is [int]) { $propType = 'DWord' }
            New-ItemProperty -Path $uninstallKey -Name $name -Value $values[$name] -PropertyType $propType -Force | Out-Null
        }
        Write-Ok 'Deinstallations-Eintrag registriert.'
    } catch {
        Write-Host ('  Hinweis: Registry-Eintrag konnte nicht erstellt werden: ' + $_.Exception.Message) -ForegroundColor Yellow
    }

    # Windows Explorer ersetzen (nur Benutzerkonto, jederzeit umkehrbar).
    Write-Step 'Ersetze Windows Explorer fuer Ordner, Laufwerke, Dieser PC und Windows+E...'
    Enable-VexoraExplorerReplacement -ExePath $installedExe
    Write-Ok 'Windows Explorer ersetzt: Ordner, Laufwerke, Dieser PC und Windows+E oeffnen jetzt Vexora Explorer.'

    # Autostart im Hintergrund, damit neue Updates gemeldet werden.
    try {
        if (-not (Test-Path -LiteralPath $runKeyPath)) { New-Item -Path $runKeyPath -Force | Out-Null }
        Set-ItemProperty -Path $runKeyPath -Name $runValueName -Value ('"' + $installedExe + '" --tray')
        Write-Ok 'Update-Hinweise aktiviert (Vexora Explorer startet beim Anmelden im Hintergrund).'
    } catch {
        Write-Host ('  Hinweis: Hintergrundstart fuer Update-Hinweise nicht moeglich: ' + $_.Exception.Message) -ForegroundColor Yellow
    }

    Write-Host ''
    Write-Ok "Vexora Explorer $version wurde erfolgreich installiert."
    Write-Host '  Der Windows Explorer wurde ersetzt: Ordner, Laufwerke, Dieser PC und Windows+E oeffnen Vexora Explorer.'
    Write-Host ''
    Write-Host '  WICHTIG - Alles wieder rueckgaengig machen:' -ForegroundColor Yellow
    Write-Host '  Geben Sie diesen Installationsbefehl einfach noch einmal ein. Dann wird' -ForegroundColor Yellow
    Write-Host '  der normale Windows Explorer wiederhergestellt und Vexora Explorer entfernt.' -ForegroundColor Yellow
    Write-Host '  Es werden keine Ihrer Dateien oder Ordner geloescht.' -ForegroundColor Yellow
    Write-Host ''
    Write-Host "  Direkt starten: $installedExe" -ForegroundColor DarkGray
    Write-Host '  Starten Sie die App ueber die Verknuepfung oder direkt.'

    if (-not $NoLaunch) {
        Start-Process -FilePath $installedExe -WorkingDirectory $destRoot | Out-Null
        Write-Ok 'Vexora Explorer wurde gestartet.'
    }
    Write-Host ''
    if (-not $Silent) {
        Read-Host 'Zum Beenden Eingabetaste druecken' | Out-Null
    }
    exit 0
} catch {
    Write-Host ''
    Write-Host ('Vorgang fehlgeschlagen: ' + $_.Exception.Message) -ForegroundColor Red
    Write-Host 'Bitte pruefen Sie die Internetverbindung und versuchen Sie es erneut.' -ForegroundColor Yellow
    if (-not $Silent) {
        Read-Host 'Zum Beenden Eingabetaste druecken' | Out-Null
    }
    exit 1
} finally {
    try { Remove-PathWithRetry $tempRoot 4 | Out-Null } catch { }
}
