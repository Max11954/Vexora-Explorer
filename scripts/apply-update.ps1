param(
    [Parameter(Mandatory = $true)][string]$InstallDir,
    [Parameter(Mandatory = $true)][string]$SourceDir,
    [string]$ExeName = 'VexoraExplorer.exe',
    [int]$WaitPid = 0
)

# Vexora Explorer – Update-Helfer.
# Wartet auf das Ende der laufenden App, kopiert die neuen Dateien und startet die App neu.
# Einstellungen und persoenliche Dateien liegen ausserhalb des Installationsordners und bleiben unberuehrt.
$ErrorActionPreference = 'Stop'
$logPath = Join-Path $env:TEMP 'VexoraExplorer-update.log'

function Write-UpdateLog([string]$message) {
    try {
        $line = '{0}  {1}' -f (Get-Date -Format 'yyyy-MM-dd HH:mm:ss'), $message
        Add-Content -LiteralPath $logPath -Value $line -Encoding UTF8
    } catch { }
}

try {
    Write-UpdateLog "Update gestartet. InstallDir=$InstallDir SourceDir=$SourceDir WaitPid=$WaitPid"

    if ($WaitPid -gt 0) {
        $deadline = (Get-Date).AddSeconds(45)
        while ((Get-Date) -lt $deadline) {
            $process = Get-Process -Id $WaitPid -ErrorAction SilentlyContinue
            if (-not $process) { break }
            Start-Sleep -Milliseconds 250
        }
        $process = Get-Process -Id $WaitPid -ErrorAction SilentlyContinue
        if ($process) {
            try { Stop-Process -Id $WaitPid -Force -ErrorAction SilentlyContinue } catch { }
        }
        Start-Sleep -Milliseconds 600
    }

    $source = (Resolve-Path -LiteralPath $SourceDir).Path.TrimEnd('\')
    if (-not (Test-Path -LiteralPath (Join-Path $source $ExeName))) {
        throw "Das Updatepaket ist unvollstaendig ($ExeName fehlt)."
    }
    if (-not (Test-Path -LiteralPath $InstallDir)) {
        throw "Der Installationsordner wurde nicht gefunden: $InstallDir"
    }
    $destination = (Resolve-Path -LiteralPath $InstallDir).Path.TrimEnd('\')

    # Weitere laufende Instanzen aus dem Installationsordner beenden, damit die Dateien
    # nicht gesperrt sind (z. B. wenn mehrere Fenster oder der Hintergrundstart aktiv sind).
    function Stop-VexoraInstances {
        Get-Process -Name 'VexoraExplorer' -ErrorAction SilentlyContinue | ForEach-Object {
            try {
                if ($_.Path -and $_.Path.StartsWith($destination, [System.StringComparison]::OrdinalIgnoreCase)) {
                    Stop-Process -Id $_.Id -Force -ErrorAction SilentlyContinue
                    Write-UpdateLog ('Weitere Instanz beendet: PID ' + $_.Id)
                }
            } catch { }
        }
    }
    Stop-VexoraInstances
    Start-Sleep -Milliseconds 800

    $copied = $false
    for ($attempt = 1; $attempt -le 24; $attempt++) {
        try {
            Get-ChildItem -LiteralPath $source -Recurse -File -Force | ForEach-Object {
                $relative = $_.FullName.Substring($source.Length).TrimStart('\')
                $target = Join-Path $destination $relative
                $targetDirectory = Split-Path -Parent $target
                if (-not (Test-Path -LiteralPath $targetDirectory)) {
                    New-Item -ItemType Directory -Path $targetDirectory -Force | Out-Null
                }
                Copy-Item -LiteralPath $_.FullName -Destination $target -Force
            }
            $copied = $true
            break
        } catch {
            Write-UpdateLog "Kopierversuch $attempt fehlgeschlagen: $($_.Exception.Message)"
            Stop-VexoraInstances
            Start-Sleep -Milliseconds 500
        }
    }

    if (-not $copied) {
        throw 'Die Updatedateien konnten nicht kopiert werden.'
    }

    Write-UpdateLog 'Dateien kopiert. Vexora Explorer wird neu gestartet.'
    Start-Process -FilePath (Join-Path $destination $ExeName) -WorkingDirectory $destination
    Write-UpdateLog 'Update erfolgreich abgeschlossen.'
} catch {
    Write-UpdateLog "Update fehlgeschlagen: $($_.Exception.Message)"
    try {
        Add-Type -AssemblyName PresentationFramework
        [System.Windows.MessageBox]::Show("Das Update konnte nicht installiert werden:`n`n$($_.Exception.Message)`n`nBitte installieren Sie Vexora Explorer erneut mit dem Installationsbefehl.", 'Vexora Explorer – Update', 'OK', 'Error') | Out-Null
    } catch { }
    exit 1
}
