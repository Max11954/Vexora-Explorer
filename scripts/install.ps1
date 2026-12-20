param(
    [switch]$Silent,
    [switch]$NoLaunch,
    [string]$InstallDir = (Join-Path $env:LOCALAPPDATA 'Programs\Vexora Explorer'),
    [string]$SourceZip = '',
    [string]$SourceChecksum = ''
)

# Vexora Explorer - Installer (benoetigt keine Administratorrechte).
# Laedt das Release-Paket von GitHub, prueft die SHA-256-Pruefsumme und installiert
# die App nach %LOCALAPPDATA%\Programs\Vexora Explorer inklusive Verknuepfungen.
$ErrorActionPreference = 'Stop'
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

$repoOwner = 'Max11954'
$repoName = 'Vexora-Explorer'
$assetName = 'VexoraExplorer-win-x64.zip'
$checksumName = 'SHA256SUMS.txt'
$apiUrl = "https://api.github.com/repos/$repoOwner/$repoName/releases/latest"
$exeName = 'VexoraExplorer.exe'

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
        if ($parts.Count -ne 2) { continue }
        $hash = $parts[0].Trim().ToLowerInvariant()
        $file = $parts[1].Trim().TrimStart('*')
        if ($file.StartsWith('./')) { $file = $file.Substring(2) }
        if (([System.IO.Path]::GetFileName($file) -ieq $fileName) -and $hash -match '^[0-9a-f]{64}$') {
            return $hash
        }
    }
    return $null
}

$tempRoot = Join-Path $env:TEMP ('VexoraSetup-' + [Guid]::NewGuid().ToString('N'))
$startedInstaller = $false

try {
    if (-not $Silent) {
        Write-Host ''
        Write-Host '  Vexora Explorer installieren' -ForegroundColor Cyan
        Write-Host '  ----------------------------' -ForegroundColor DarkGray
        Write-Host '  Kostenlos, ohne Telemetrie, ohne Administratorrechte.'
        Write-Host ''
    }

    New-Item -ItemType Directory -Path $tempRoot -Force | Out-Null
    $zipPath = Join-Path $tempRoot $assetName
    $sumPath = Join-Path $tempRoot $checksumName
    $version = '1.0.0'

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
    $normalizedInstall = $InstallDir.TrimEnd('\')
    Get-Process -Name 'VexoraExplorer' -ErrorAction SilentlyContinue | ForEach-Object {
        try {
            if ($_.Path -and $_.Path.StartsWith($normalizedInstall, [System.StringComparison]::OrdinalIgnoreCase)) {
                Stop-Process -Id $_.Id -Force -ErrorAction SilentlyContinue
            }
        } catch { }
    }
    Start-Sleep -Milliseconds 600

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
        $uninstallKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\VexoraExplorer'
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

    Write-Host ''
    Write-Ok "Vexora Explorer $version wurde erfolgreich installiert."
    Write-Host "  Starten Sie die App ueber die Verknuepfung oder direkt: $installedExe"

    if (-not $NoLaunch) {
        Start-Process -FilePath $installedExe -WorkingDirectory $destRoot | Out-Null
        $startedInstaller = $true
        Write-Ok 'Vexora Explorer wurde gestartet.'
    }
    Write-Host ''
    if (-not $Silent) {
        Read-Host 'Zum Beenden Eingabetaste druecken' | Out-Null
    }
    exit 0
} catch {
    Write-Host ''
    Write-Host ('Installation fehlgeschlagen: ' + $_.Exception.Message) -ForegroundColor Red
    Write-Host 'Bitte pruefen Sie die Internetverbindung und versuchen Sie es erneut.' -ForegroundColor Yellow
    if (-not $Silent) {
        Read-Host 'Zum Beenden Eingabetaste druecken' | Out-Null
    }
    exit 1
} finally {
    try { Remove-PathWithRetry $tempRoot 4 | Out-Null } catch { }
}
