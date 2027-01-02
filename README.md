# Mod de *art of rally* para añadir tramos personalizados

Tramos propios en [*art of rally*](https://store.steampowered.com/app/550320/art_of_rally/), como
un plugin de [BepInEx 5](https://github.com/BepInEx/BepInEx).

> **En desarrollo.** El mod ya carga tramos, pero todavía no trae ninguno ni hay versiones
> publicadas.

## Añadir localizaciones y tramos

Los tramos se agrupan en localizaciones, que salen en los menús como países, detrás de los del
juego, en contrarreloj y en rally personalizado. Cada localización es una carpeta dentro de
`BepInEx/stages`, en la carpeta del juego, y cada tramo, una carpeta dentro de la suya:

```
BepInEx/stages/
├── malaga/
│   ├── location.json
│   ├── montes-de-malaga/
│   │   ├── stage.json
│   │   ├── data.fun
│   │   └── MeshBlob.fun
│   └── ronda/
└── dune/
    ├── location.json
    └── arrakis/
```

Los nombres de las carpetas dan igual, salvo por el orden: es el alfabético. Cada tramo sale en los
dos sentidos, y sus tiempos no se suben a las clasificaciones.

### La ficha de la localización: `location.json`

```json
{
  "name": "Dune",
  "weathers": ["morning", "afternoon", "sunset", "night"]
}
```

- `name`: los menús lo muestran en minúsculas, como los países del juego.
- `weathers` (opcional): los climas que admite, entre `morning`, `afternoon`, `sunset`, `rain`,
  `night` y `fog`. Sin ella, todos.

### La ficha del tramo: `stage.json`

```json
{
  "name": "tramo de prueba",
  "description": "Carretera sin decorado para probar el mod.",
  "author": "Galán",
  "length": 1.0,
  "surface": "gravel",
  "image": "card.jpg"
}
```

- `name`: no se puede repetir, ni siquiera en otra localización.
- `length`: kilómetros entre la salida y la meta.
- `surface`: `gravel`, `dirt`, `snow`, `tarmac_dry` o `tarmac_wet`.
- `description`, `author` e `image` (un `.png` o `.jpg` de la misma carpeta) son opcionales.

`data.fun` y `MeshBlob.fun` son el tramo, en el formato del juego; puede llevar también texturas `.png`.

### El ambiente: `ambience`

Cualquiera de las dos fichas puede cambiar la luz. Solo hay que indicar lo que cambia; el resto se
queda como en el clima del juego:

```json
"ambience": {
  "sky": "#E0A060",
  "horizon": "#F2CE94",
  "clouds": "#F0C890",
  "sun": "#FFC880",
  "sunIntensity": 2.0,
  "ambient": "#A87850",
  "fog": "#E2B070",
  "fogDensity": 0.004,
  "filter": "#FFEBCF",
  "saturation": 1.0
},
"ambienceByWeather": {
  "night": { "sky": "#140F28", "horizon": "#3A2640", "sunIntensity": 0.5 }
}
```

- `sky`, `horizon`, `clouds`: el cielo, de arriba abajo, y sus nubes.
- `sun` y `sunIntensity` (de 0 a 8; en el juego, entre 0,35 de noche y 2 al atardecer).
- `ambient`: la luz de las zonas en sombra.
- `fog` y `fogDensity` (de 0 a 0,1; en el juego, entre 0,001 y 0,01).
- `filter`: tiñe toda la imagen, como un filtro de cámara.
- `saturation` (de 0 a 2): 0 es blanco y negro; 1, lo normal.

`ambience` vale para todos los climas, y `ambienceByWeather` retoca uno en concreto. Primero se
aplica la ficha de la localización y encima la del tramo, cada una con sus dos claves.

Para ajustar los colores no hace falta cerrar el juego: las fichas se vuelven a leer al reiniciar el
tramo.

Una clave mal escrita es un error. Si algo no aparece o no cambia, el motivo está en
`BepInEx/LogOutput.log`.

## Compilar desde el código

Hace falta el juego instalado con BepInEx 5 y el [SDK de .NET 8](https://dotnet.microsoft.com/download):

```sh
dotnet build -c Release -p:Install=true                    # ruta de Steam por defecto
dotnet build -c Release -p:Install=true -p:GameDir="<ruta del juego>"
```

Con [Nix](https://nixos.org/), `nix develop path:.` prepara el entorno. Los detalles, en
[CONTRIBUTING.md](CONTRIBUTING.md).

## Contribuir

Las ramas, los commits y cómo probar en el juego están en [CONTRIBUTING.md](CONTRIBUTING.md). Si
usas [Claude Code](https://claude.com/claude-code), [CLAUDE.md](CLAUDE.md) le explica cómo trabajar
en el repositorio.

## Créditos

A [**SirJavs**](https://github.com/SirJavs), por abrir el camino: su mod «Andalucía»
([SirJavs/Art-of-Rally](https://github.com/SirJavs/Art-of-Rally/tree/feat/andalucia/mods/Andalucia))
demostró que el juego conserva un cargador de tramos propios y cómo aprovecharlo para añadir
tramos nuevos. Este mod parte de lo aprendido con el suyo.

Los recorridos de `stages/malaga` salen de datos abiertos:

- el trazado, de [OpenStreetMap](https://www.openstreetmap.org/copyright), © sus colaboradores, con
  licencia [ODbL](https://opendatacommons.org/licenses/odbl/1-0/);
- las alturas, del modelo EU-DEM v1.1, producido con financiación de la Unión Europea (programa
  Copernicus), a través de [Open Topo Data](https://www.opentopodata.org/).

## Licencia

El mod tiene [licencia MIT](LICENSE); los recorridos de `stages`, la ODbL.

Este proyecto no está afiliado a Funselektor Labs. *art of rally* es de sus autores; el
repositorio no incluye código ni recursos del juego, y para usar el mod hace falta tenerlo.
