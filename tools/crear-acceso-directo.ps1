# Crea (o actualiza) el acceso directo "Nectarinia" en el escritorio apuntando a dist\Nectarinia.exe
$ErrorActionPreference = 'Stop'
$exe = Resolve-Path (Join-Path $PSScriptRoot '..\dist\Nectarinia.exe')
$ico = Join-Path $PSScriptRoot '..\src\Nectarinia\Assets\nectarinia.ico'
$desktop = [Environment]::GetFolderPath('Desktop')
$lnkPath = Join-Path $desktop 'Nectarinia.lnk'

$shell = New-Object -ComObject WScript.Shell
$lnk = $shell.CreateShortcut($lnkPath)
$lnk.TargetPath = $exe.Path
$lnk.WorkingDirectory = Split-Path $exe.Path
# Windows guarda en cache los iconos por ruta: si se usara "dist\Nectarinia.exe,0" seguiria
# mostrando el icono antiguo tras cambiarlo. El .ico del proyecto se lee siempre fresco.
$lnk.IconLocation = if (Test-Path $ico) { "$((Resolve-Path $ico).Path),0" } else { "$($exe.Path),0" }
$lnk.Description = 'Nectarinia - logros e idle de Steam'
$lnk.Save()

# Pide al Explorador que vuelva a dibujar los iconos.
Add-Type -Namespace Win32 -Name Shell -MemberDefinition '[DllImport("shell32.dll")] public static extern void SHChangeNotify(int eventId, uint flags, IntPtr item1, IntPtr item2);'
[Win32.Shell]::SHChangeNotify(0x08000000, 0, [IntPtr]::Zero, [IntPtr]::Zero) # SHCNE_ASSOCCHANGED

Write-Host "Acceso directo creado: $lnkPath"
