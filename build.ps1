# Genera la version final en .\dist
#   - Nectarinia.exe        interfaz (requiere el runtime de .NET 9)
#   - Nectarinia.Worker.exe idle/logros, nativo (Native AOT), sin dependencias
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

dotnet publish "$root\src\Nectarinia\Nectarinia.csproj" -c Release -o $dist @extra
if ($LASTEXITCODE -ne 0) { throw 'Fallo la publicacion de la interfaz.' }

# El worker AOT sobrescribe la version JIT que copio la interfaz.
dotnet publish "$root\src\Nectarinia.Worker\Nectarinia.Worker.csproj" -c Release -o $dist -p:SelfContained=true @extra
if ($LASTEXITCODE -ne 0) { throw 'Fallo la publicacion del worker (AOT).' }

# Restos de la version JIT del worker que ya no hacen falta.
'Nectarinia.Worker.dll', 'Nectarinia.Worker.deps.json', 'Nectarinia.Worker.runtimeconfig.json', 'Nectarinia.Worker.pdb' |
    ForEach-Object { Remove-Item (Join-Path $dist $_) -ErrorAction SilentlyContinue }

Write-Host "Listo: $dist" -ForegroundColor Green
