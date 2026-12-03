param(
    [Parameter(Mandatory = $true)][string]$Target,
    [string]$Desktop = [Environment]::GetFolderPath('Desktop')
)

$ErrorActionPreference = 'Stop'

$logFile = Join-Path $env:TEMP 'repair_requestor_install.log'
function Write-Log([string]$Message) {
    Add-Content -Path $logFile -Value ("[{0}] {1}" -f (Get-Date -Format 'HH:mm:ss'), $Message) -Encoding UTF8
}

Set-Content -Path $logFile -Value ("[{0}] start" -f (Get-Date -Format 'HH:mm:ss')) -Encoding UTF8
Write-Log "target=$Target"
Write-Log "desktop=$Desktop"

try {
    $exe   = Join-Path $Target 'bin\Release\RepairRequestor.exe'
    $dbBat = Join-Path $Target 'SQL\launch_db.bat'

    if (-not (Test-Path $exe)) {
        throw "Не найден файл приложения: $exe"
    }

    Write-Log "creating COM object"
    $shell = New-Object -ComObject WScript.Shell
    Write-Log "COM object created"

    $items = @(
        @{ Target = $exe;   Name = 'RepairRequestor' },
        @{ Target = $dbBat; Name = 'RepairRequestor - База данных' }
    )

    foreach ($item in $items) {
        $linkPath = Join-Path $Desktop ($item.Name + '.lnk')
        Write-Log "shortcut: $linkPath"
        $shortcut = $shell.CreateShortcut($linkPath)
        $shortcut.TargetPath = $item.Target
        $shortcut.WorkingDirectory = $Target
        $shortcut.IconLocation = $exe + ',0'
        $shortcut.Save()
        Write-Host "Ярлык создан: $linkPath"
    }

    # Инструкции пользователя копируются на рабочий стол рядом с ярлыками.
    $instructions = Join-Path $Target 'Instructions'
    Write-Log "instructions: $instructions exists=$(Test-Path $instructions)"
    if (Test-Path $instructions) {
        Get-ChildItem $instructions -Filter '*.docx' -File | ForEach-Object {
            $destination = Join-Path $Desktop $_.Name
            Write-Log "copy: $destination"
            Copy-Item $_.FullName $destination -Force
            Write-Host "Инструкция скопирована: $destination"
        }
    }

    Write-Log "done"
}
catch {
    Write-Log ("ERROR: " + $_.Exception.Message)
    throw
}
finally {
    if ($null -ne $shell) {
        [System.Runtime.InteropServices.Marshal]::ReleaseComObject($shell) | Out-Null
    }
    $shell = $null
}
