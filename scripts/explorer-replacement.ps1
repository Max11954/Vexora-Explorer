# Vexora Explorer - Windows-Explorer-Ersetzung
# Schreibt nur in die Benutzer-Registry (HKCU\Software\Classes). Keine Administratorrechte noetig.
# Ordner, Laufwerke, "Dieser PC" und Windows+E oeffnen Vexora Explorer statt dem Windows Explorer.
# Vor dem ersten Eingriff wird der bisherige Zustand gesichert. Restore-VexoraExplorerReplacement
# stellt genau diesen Zustand wieder her (der normale Windows Explorer ist danach wieder aktiv).

$script:VexoraClasses = 'Software\Classes'
$script:VexoraReplacementBackupPath = Join-Path $env:LOCALAPPDATA 'Vexora\Explorer\explorer-replacement-backup.json'
$script:VexoraExeName = 'VexoraExplorer.exe'
$script:VexoraWinEClsid = 'CLSID\{52205fd8-5dfb-447d-801a-d0b52f2e83e1}'
$script:VexoraThisPcClsid = 'CLSID\{20D04FE0-3AEA-1069-A2D8-08002B30309D}'
$script:VexoraReplacementCommands = @(
    @{ Name = 'FolderOpen';    Path = 'Folder\shell\open\command' },
    @{ Name = 'FolderExplore'; Path = 'Folder\shell\explore\command' },
    @{ Name = 'DirectoryOpen'; Path = 'Directory\shell\open\command' },
    @{ Name = 'DriveOpen';     Path = 'Drive\shell\open\command' },
    @{ Name = 'WinE';          Path = ($script:VexoraWinEClsid + '\shell\opennewwindow\command') },
    @{ Name = 'ThisPc';        Path = ($script:VexoraThisPcClsid + '\shell\open\command') }
)
$script:VexoraReplacementShells = @(
    @{ Name = 'DirectoryShellDefault'; Path = 'Directory\shell' },
    @{ Name = 'DriveShellDefault';     Path = 'Drive\shell' }
)

function Get-VexoraRegKey {
    param([string]$Path, [switch]$Writable)
    $full = $script:VexoraClasses + '\' + $Path
    if ($Writable) { return [Microsoft.Win32.Registry]::CurrentUser.CreateSubKey($full) }
    return [Microsoft.Win32.Registry]::CurrentUser.OpenSubKey($full)
}

function Get-VexoraValue {
    param([string]$Path, [string]$Name)
    $key = Get-VexoraRegKey -Path $Path
    if (-not $key) { return $null }
    try {
        $value = $key.GetValue($Name, $null, [Microsoft.Win32.RegistryValueOptions]::DoNotExpandEnvironmentNames)
        if ($null -eq $value) { return $null }
        return [string]$value
    } finally {
        $key.Close()
    }
}

function Set-VexoraValue {
    param([string]$Path, [string]$Name, [string]$Value)
    $key = Get-VexoraRegKey -Path $Path -Writable
    try {
        $key.SetValue($Name, $Value, [Microsoft.Win32.RegistryValueKind]::String)
    } finally {
        $key.Close()
    }
}

function Remove-VexoraValue {
    param([string]$Path, [string]$Name)
    $key = Get-VexoraRegKey -Path $Path
    if (-not $key) { return }
    try {
        $names = @($key.GetValueNames())
        if ($names -notcontains $Name) { return }
        $key.Close()
        $key = Get-VexoraRegKey -Path $Path -Writable
        $key.DeleteValue($Name, $false)
    } finally {
        $key.Close()
    }
}

function Remove-VexoraRegTree {
    param([string]$Path)
    $full = $script:VexoraClasses + '\' + $Path
    [Microsoft.Win32.Registry]::CurrentUser.DeleteSubKeyTree($full, $false)
}

function Remove-VexoraEmptyParents {
    param([string]$Path)
    # Leere Zwischenschluessel entfernen, die beim Anlegen der Befehle entstanden sind
    # (z. B. Directory\shell ohne Werte und ohne Unterschluessel).
    $current = $Path
    while ($current.Contains('\')) {
        $current = $current.Substring(0, $current.LastIndexOf('\'))
        if ($current -eq 'CLSID' -or $current -eq 'Folder' -or $current -eq 'Directory' -or $current -eq 'Drive') { break }
        $key = Get-VexoraRegKey -Path $current
        if (-not $key) { continue }
        $empty = ($key.SubKeyCount -eq 0) -and ($key.ValueCount -eq 0)
        $key.Close()
        if (-not $empty) { break }
        Remove-VexoraRegTree -Path $current
    }
}

function Test-VexoraKeyExists {
    param([string]$Path)
    $key = Get-VexoraRegKey -Path $Path
    if ($key) { $key.Close(); return $true }
    return $false
}

function Test-VexoraOwnCommand {
    param([string]$Value)
    if (-not $Value) { return $false }
    return $Value.ToLowerInvariant().Contains($script:VexoraExeName.ToLowerInvariant())
}

function Get-VexoraReplacementCommand {
    param([string]$Name, [string]$ExePath)
    $quoted = '"' + $ExePath + '"'
    switch ($Name) {
        'WinE'   { return $quoted }
        'ThisPc' { return $quoted + ' "Dieser PC"' }
        default  { return $quoted + ' "%1"' }
    }
}

function Invoke-VexoraShellRefresh {
    try {
        if (-not ('VexoraShellNotify' -as [type])) {
            Add-Type -Namespace '' -Name 'VexoraShellNotify' -MemberDefinition @'
[DllImport("shell32.dll")] public static extern void SHChangeNotify(int wEventId, uint uFlags, IntPtr dwItem1, IntPtr dwItem2);
'@
        }
        # SHCNE_ASSOCCHANGED: Explorer liest die Dateizuordnungen sofort neu ein.
        [VexoraShellNotify]::SHChangeNotify(0x08000000, 0, [IntPtr]::Zero, [IntPtr]::Zero)
    } catch { }
}

function Enable-VexoraExplorerReplacement {
    param([Parameter(Mandatory = $true)][string]$ExePath)
    if (-not (Test-Path -LiteralPath $ExePath)) {
        throw "Die Programmdatei wurde nicht gefunden: $ExePath"
    }
    $exe = (Resolve-Path -LiteralPath $ExePath).Path

    # Originalzustand nur einmal sichern (ein vorhandenes Backup nie mit Vexora-Werten ueberschreiben).
    if (-not (Test-Path -LiteralPath $script:VexoraReplacementBackupPath)) {
        $commands = @()
        foreach ($entry in $script:VexoraReplacementCommands) {
            $default = Get-VexoraValue -Path $entry.Path -Name ''
            if (Test-VexoraOwnCommand $default) { $default = $null }
            $commands += [ordered]@{
                Name            = $entry.Name
                Path            = $entry.Path
                Existed         = (Test-VexoraKeyExists -Path $entry.Path)
                Default         = $default
                DelegateExecute = (Get-VexoraValue -Path $entry.Path -Name 'DelegateExecute')
            }
        }
        $shells = @()
        foreach ($entry in $script:VexoraReplacementShells) {
            $shells += [ordered]@{
                Name    = $entry.Name
                Path    = $entry.Path
                Existed = (Test-VexoraKeyExists -Path $entry.Path)
                Default = (Get-VexoraValue -Path $entry.Path -Name '')
            }
        }
        $backup = [ordered]@{
            Version   = 1
            CreatedAt = (Get-Date).ToString('o')
            ExePath   = $exe
            Commands  = $commands
            Shells    = $shells
        }
        $backupDir = Split-Path -Parent $script:VexoraReplacementBackupPath
        if (-not (Test-Path -LiteralPath $backupDir)) { New-Item -ItemType Directory -Path $backupDir -Force | Out-Null }
        Set-Content -LiteralPath $script:VexoraReplacementBackupPath -Value ($backup | ConvertTo-Json -Depth 6) -Encoding UTF8
    }

    foreach ($entry in $script:VexoraReplacementCommands) {
        $command = Get-VexoraReplacementCommand -Name $entry.Name -ExePath $exe
        Set-VexoraValue -Path $entry.Path -Name '' -Value $command
        Set-VexoraValue -Path $entry.Path -Name 'DelegateExecute' -Value ''
    }
    foreach ($entry in $script:VexoraReplacementShells) {
        Set-VexoraValue -Path $entry.Path -Name '' -Value 'open'
    }
    Invoke-VexoraShellRefresh
}

function Restore-VexoraExplorerReplacement {
    $backup = $null
    if (Test-Path -LiteralPath $script:VexoraReplacementBackupPath) {
        try {
            $backup = Get-Content -LiteralPath $script:VexoraReplacementBackupPath -Raw -Encoding UTF8 | ConvertFrom-Json
        } catch {
            $backup = $null
        }
    }

    if ($backup) {
        foreach ($entry in @($backup.Commands)) {
            $path = [string]$entry.Path
            if (-not $path) { continue }
            if ([bool]$entry.Existed) {
                if ($null -ne $entry.Default) { Set-VexoraValue -Path $path -Name '' -Value ([string]$entry.Default) }
                else { Remove-VexoraValue -Path $path -Name '' }
                if ($null -ne $entry.DelegateExecute) { Set-VexoraValue -Path $path -Name 'DelegateExecute' -Value ([string]$entry.DelegateExecute) }
                else { Remove-VexoraValue -Path $path -Name 'DelegateExecute' }
            } else {
                Remove-VexoraRegTree -Path $path
                Remove-VexoraEmptyParents -Path $path
            }
        }
        foreach ($entry in @($backup.Shells)) {
            $path = [string]$entry.Path
            if (-not $path) { continue }
            if ([bool]$entry.Existed) {
                if ($null -ne $entry.Default) { Set-VexoraValue -Path $path -Name '' -Value ([string]$entry.Default) }
                else { Remove-VexoraValue -Path $path -Name '' }
            } else {
                $current = Get-VexoraValue -Path $path -Name ''
                if ($current -eq 'open') { Remove-VexoraValue -Path $path -Name '' }
                Remove-VexoraEmptyParents -Path ($path + '\x')
            }
        }
        try { Remove-Item -LiteralPath $script:VexoraReplacementBackupPath -Force -ErrorAction SilentlyContinue } catch { }
    } else {
        # Kein Backup vorhanden: nur Eintraege entfernen, die nachweislich auf Vexora zeigen.
        foreach ($entry in $script:VexoraReplacementCommands) {
            $current = Get-VexoraValue -Path $entry.Path -Name ''
            if (Test-VexoraOwnCommand $current) {
                Remove-VexoraRegTree -Path $entry.Path
                Remove-VexoraEmptyParents -Path $entry.Path
            }
        }
        foreach ($entry in $script:VexoraReplacementShells) {
            $openCommand = Get-VexoraValue -Path ($entry.Path + '\open\command') -Name ''
            if (Test-VexoraOwnCommand $openCommand) {
                Remove-VexoraRegTree -Path ($entry.Path + '\open')
                $default = Get-VexoraValue -Path $entry.Path -Name ''
                if ($default -eq 'open') { Remove-VexoraValue -Path $entry.Path -Name '' }
                Remove-VexoraEmptyParents -Path ($entry.Path + '\x')
            }
        }
    }
    Invoke-VexoraShellRefresh
}

function Test-VexoraExplorerReplacement {
    foreach ($entry in $script:VexoraReplacementCommands) {
        $current = Get-VexoraValue -Path $entry.Path -Name ''
        if (Test-VexoraOwnCommand $current) { return $true }
    }
    return $false
}
