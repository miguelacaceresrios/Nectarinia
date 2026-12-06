<p align="center">
  <img src="docs/logo.png" width="96" alt="Logo de Nectarinia">
</p>

<h1 align="center">Nectarinia</h1>

<p align="center">
  Gestor ligero de logros e idle de horas para Steam, para Windows.<br>
  Inspirado en <a href="https://github.com/gibbed/SteamAchievementManager">Steam Achievement Manager</a>.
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
- [.NET 9 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/9.0)

## Instalación

Compila desde el código:

```powershell
git clone https://github.com/miguelacaceresrios/Nectarinia.git
cd Nectarinia
.\build.ps1
```

El programa queda en la carpeta `dist\`. Abre `dist\Nectarinia.exe`.
Si quieres un acceso directo en el escritorio, ejecuta `.\tools\crear-acceso-directo.ps1`.
Para regenerar el logo, ejecuta `.\tools\make-icon.ps1`.

Para compilar necesitas:

- el [SDK de .NET 9](https://dotnet.microsoft.com/download/dotnet/9.0)
- las [Build Tools de Visual Studio](https://visualstudio.microsoft.com/downloads/) con la carga de trabajo **Desarrollo para el escritorio con C++** (hace falta para compilar el worker con Native AOT)

## Uso

1. Abre Steam e inicia sesión.
2. Abre Nectarinia. Tus juegos aparecen solos.
3. Pulsa **Farmear** en un juego. También puedes marcar varios y farmearlos juntos.
4. Pulsa el trofeo de un juego para ver y editar sus logros.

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

Nectarinia guarda sus datos solo en tu PC, en `%LOCALAPPDATA%\Nectarinia`. No envía nada a ningún servidor.

Para desarrollar: `dotnet run --project src/Nectarinia`

## Aviso

- Modificar logros va contra el espíritu de Steam. Evítalo en juegos multijugador o con clasificaciones.
- Los logros **protegidos** solo los concede el servidor del juego, así que no se pueden editar.
- Úsalo bajo tu propia responsabilidad.
- Este proyecto no está afiliado a Valve ni a Steam.

## Contribuir

Puedes abrir issues y pull requests. Si se trata de un cambio grande, abre primero un issue para hablarlo.

## Licencia

[MIT](LICENSE)
