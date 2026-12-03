# Crea (o actualiza) el acceso directo "Nectarinia" en el escritorio apuntando a dist\Nectarinia.exe
$ErrorActionPreference = 'Stop'
$exe = Resolve-Path (Join-Path $PSScriptRoot '..\dist\Nectarinia.exe')
$desktop = [Environment]::GetFolderPath('Desktop')
$lnkPath = Join-Path $desktop 'Nectarinia.lnk'

$shell = New-Object -ComObject WScript.Shell
$lnk = $shell.CreateShortcut($lnkPath)
$lnk.TargetPath = $exe.Path
$lnk.WorkingDirectory = Split-Path $exe.Path
$lnk.IconLocation = "$($exe.Path),0"
$lnk.Description = 'Nectarinia - logros e idle de Steam'
$lnk.Save()
Write-Host "Acceso directo creado: $lnkPath"
