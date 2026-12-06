<p align="center">
  <img src="docs/banner.png" alt="Nectarinia">
</p>

<p align="center">
  Gestor ligero de logros e idle de horas para Steam, para Windows.<br>
  Inspirado en <a href="https://github.com/gibbed/SteamAchievementManager">Steam Achievement Manager</a>.
</p>

<p align="center">
  <a href="https://github.com/miguelacaceresrios/Nectarinia/releases/latest"><img src="https://img.shields.io/github/v/release/miguelacaceresrios/Nectarinia?label=descargar&color=34D399&style=flat-square" alt="Descargar"></a>
  <a href="LICENSE"><img src="https://img.shields.io/badge/licencia-MIT-F9A8D4?style=flat-square" alt="Licencia MIT"></a>
</p>

![Nectarinia](docs/captura.png)

![Ventana de logros](docs/logros.png)

![Panel de ajustes](docs/ajustes.png)

## Qué hace

- **Farmea horas** en hasta 32 juegos a la vez (el máximo que cuenta Steam).
- **Sigue en segundo plano** aunque cierres la ventana. Cada juego usa un proceso nativo muy pequeño (~19 MB de RAM, CPU casi nula).
- **Muestra y edita logros**, con su icono, descripción y fecha de desbloqueo.
- **Carga rápido** tu biblioteca y usa las imágenes que Steam ya tiene en caché.

## Requisitos

- Windows 10 u 11 de 64 bits
- [Steam](https://store.steampowered.com/about/) abierto y con sesión iniciada

No hace falta instalar nada más: la descarga ya incluye todo lo necesario.

## Descarga

1. Ve a la [última versión](https://github.com/miguelacaceresrios/Nectarinia/releases/latest) y descarga `Nectarinia-x.y.z-win-x64.zip`.
2. Descomprímelo en una carpeta, por ejemplo `Documentos\Nectarinia`.
3. Abre `Nectarinia.exe`.

Si Windows SmartScreen muestra "Windows protegió tu PC", pulsa **Más información → Ejecutar de todas formas**. Aparece porque el programa no está firmado digitalmente.

### Actualizar

Nectarinia te avisa en la barra lateral cuando hay una versión nueva. También puedes buscarla en **Ajustes → Buscar actualizaciones**.

Para instalarla, pulsa **Parar todo**, cierra Nectarinia, vacía su carpeta y descomprime ahí el nuevo `.zip`. Tus datos no se pierden, porque se guardan aparte, en `%LOCALAPPDATA%\Nectarinia`.

Los cambios de cada versión están en el [registro de cambios](CHANGELOG.md).

## Compilar desde el código

```powershell
git clone https://github.com/miguelacaceresrios/Nectarinia.git
cd Nectarinia
.\build.ps1
```

El programa queda en la carpeta `dist\`. Abre `dist\Nectarinia.exe`.
Si quieres un acceso directo en el escritorio, ejecuta `.\tools\crear-acceso-directo.ps1`.
Para regenerar el icono, ejecuta `.\tools\make-icon.ps1`, y para el banner, `.\tools\make-banner.ps1`.

Para compilar necesitas:

- el [SDK de .NET 9](https://dotnet.microsoft.com/download/dotnet/9.0)
- las [Build Tools de Visual Studio](https://visualstudio.microsoft.com/downloads/) con la carga de trabajo **Desarrollo para el escritorio con C++** (hace falta para compilar el worker con Native AOT)

## Uso

1. Abre Steam e inicia sesión.
2. Abre Nectarinia. Tus juegos aparecen solos: primero los que jugaste en las últimas 2 semanas y después los más jugados.
3. Pulsa **Farmear** en un juego. También puedes marcar varios y farmearlos juntos.
4. Pulsa el trofeo de un juego para ver y editar sus logros.

Para que un juego se pare solo, pulsa el **reloj** de la esquina de su portada y elige cuánto tiempo farmearlo: 1, 2, 5, 10 o 24 horas, o las horas que escribas. Se para a su hora aunque cierres Nectarinia. Si el juego ya está en idle, el reloj cambia cuándo se para o le quita el límite. Para los juegos marcados, usa el reloj que aparece junto a **Farmear marcados**.

¿Falta algún juego? Ve a **Ajustes → Añadir un juego** y escribe su AppID, que es el número de la URL de su página en la tienda.

El idle se detiene al pulsar **Parar** o **Parar todo**, y también al cerrar Steam.

### Atajos de teclado

| Atajo | Biblioteca | Logros |
| --- | --- | --- |
| `Ctrl+F` | Buscar | Buscar |
| `F5` | Recargar | Recargar |
| `Esc` | Cerrar ajustes o limpiar búsqueda | Limpiar búsqueda o cerrar |
| `Ctrl+,` | Abrir o cerrar ajustes | |
| `Ctrl+S` | | Guardar |
| `Ctrl+Z` | | Deshacer cambios |

## Cómo funciona

| Proyecto | Función |
| --- | --- |
| `src/Nectarinia.Core` | Se conecta a la `steamclient64.dll` que viene con Steam y lee el esquema de logros |
| `src/Nectarinia.Worker` | Un proceso por juego (Native AOT, ~1,4 MB). Mientras está abierto, Steam cuenta horas |
| `src/Nectarinia` | La interfaz, hecha con [Avalonia](https://avaloniaui.net/) |

Nectarinia guarda sus datos solo en tu PC, en `%LOCALAPPDATA%\Nectarinia`, y no envía tus datos a ningún servidor. Solo se conecta a Steam para descargar las imágenes que falten y a GitHub para saber si hay una versión nueva.

Para desarrollar: `dotnet run --project src/Nectarinia`

Para publicar una versión, añade sus cambios a `CHANGELOG.md`, sube la versión en `Directory.Build.props` y crea la etiqueta con `git tag v1.0.1` y `git push origin v1.0.1`. GitHub Actions compila y publica el release solo.

## Aviso

- Modificar logros va contra el espíritu de Steam. Evítalo en juegos multijugador o con clasificaciones.
- Los logros **protegidos** solo los concede el servidor del juego, así que no se pueden editar.
- Úsalo bajo tu propia responsabilidad.
- Este proyecto no está afiliado a Valve ni a Steam.

## Contribuir

Puedes abrir issues y pull requests. Si se trata de un cambio grande, abre primero un issue para hablarlo.

## Licencia

[MIT](LICENSE)
