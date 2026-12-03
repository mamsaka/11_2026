param(
    [Parameter(Mandatory = $true)][string]$Target,
    [string]$Desktop = [Environment]::GetFolderPath('Desktop')
)

$ErrorActionPreference = 'Stop'

$exe   = Join-Path $Target 'bin\Release\RepairRequestor.exe'
$dbBat = Join-Path $Target 'SQL\launch_db.bat'

if (-not (Test-Path $exe)) {
    throw "Не найден файл приложения: $exe"
}

$shell = New-Object -ComObject WScript.Shell

$items = @(
    @{ Target = $exe;   Name = 'RepairRequestor' },
    @{ Target = $dbBat; Name = 'RepairRequestor - База данных' }
)

foreach ($item in $items) {
    $linkPath = Join-Path $Desktop ($item.Name + '.lnk')
    $shortcut = $shell.CreateShortcut($linkPath)
    $shortcut.TargetPath = $item.Target
    $shortcut.WorkingDirectory = $Target
    $shortcut.IconLocation = $exe + ',0'
    $shortcut.Save()
    Write-Host "Ярлык создан: $linkPath"
}
