# Genera la version final en .\dist, lista para usar sin instalar nada:
#   - Nectarinia.exe        interfaz, autocontenida en un solo archivo (lleva dentro el runtime de .NET)
#   - Nectarinia.Worker.exe idle/logros, nativo (Native AOT), sin dependencias
#   - libSkiaSharp.dll, libHarfBuzzSharp.dll, av_libglesv2.dll: librerias nativas de dibujo de Avalonia
# -Version (opcional) fija la version de los ejecutables; la usa el flujo de releases.
param([string]$Version)
$ErrorActionPreference = 'Stop'
$extra = @()
if ($Version) { $extra += "-p:Version=$Version" }
$root = $PSScriptRoot
$dist = Join-Path $root 'dist'

$running = Get-Process Nectarinia, Nectarinia.Worker -ErrorAction SilentlyContinue |
    Where-Object { $_.Path -and $_.Path.StartsWith($dist, [StringComparison]::OrdinalIgnoreCase) }
if ($running) { throw "Cierra Nectarinia y para los idles (boton 'Parar todo') antes de compilar: dist esta en uso." }

if (Test-Path $dist) { Remove-Item $dist -Recurse -Force }

# El enlazador de AOT necesita vswhere.exe en el PATH (no siempre lo esta con las Build Tools).
$vsInstaller = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer'
if ((Test-Path $vsInstaller) -and ($env:PATH -notlike "*$vsInstaller*")) { $env:PATH = "$vsInstaller;$env:PATH" }

# Interfaz: autocontenida y en un solo archivo. Las librerias nativas se quedan al lado del .exe
# (asi no hay que extraerlas a una carpeta temporal en cada arranque) y sin comprimir el bundle,
# que arranca mas rapido y gasta menos memoria; el .zip del release ya lo comprime.
dotnet publish "$root\src\Nectarinia\Nectarinia.csproj" -c Release -o $dist `
    --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=false -p:DebugType=none @extra
if ($LASTEXITCODE -ne 0) { throw 'Fallo la publicacion de la interfaz.' }

dotnet publish "$root\src\Nectarinia.Worker\Nectarinia.Worker.csproj" -c Release -o $dist -p:SelfContained=true -p:DebugType=none @extra
if ($LASTEXITCODE -ne 0) { throw 'Fallo la publicacion del worker (AOT).' }

# Simbolos de depuracion que no hacen falta para usar la app.
Get-ChildItem $dist -Filter *.pdb | Remove-Item

Write-Host "Listo: $dist" -ForegroundColor Green
Get-ChildItem $dist | ForEach-Object { '  {0,-32} {1,8:N1} MB' -f $_.Name, ($_.Length / 1MB) }
