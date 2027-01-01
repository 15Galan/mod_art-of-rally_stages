# Mod de *art of rally* para añadir tramos personalizados

Tramos propios en [*art of rally*](https://store.steampowered.com/app/550320/art_of_rally/), como
un plugin de [BepInEx 5](https://github.com/BepInEx/BepInEx).

> **En desarrollo.** El mod ya carga tramos, pero todavía no trae ninguno ni hay versiones
> publicadas.

## Añadir tramos

Cada tramo es una carpeta dentro de `BepInEx/stages`, en la carpeta del juego. Al arrancar, el mod
busca ahí y los añade a un país nuevo, el último de la lista, en contrarreloj y en rally
personalizado. Cada uno sale en los dos sentidos, y sus tiempos no se suben a las clasificaciones.

| Fichero | Qué es |
| --- | --- |
| `stage.json` | La ficha del tramo |
| `data.fun`, `MeshBlob.fun` | El tramo, en el formato del juego |
| `.png` o `.jpg` | Su imagen en los menús, si la ficha la indica |

La ficha:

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

- `length`: kilómetros entre la salida y la meta.
- `surface`: `gravel`, `dirt`, `snow`, `tarmac_dry` o `tarmac_wet`.
- `description`, `author` e `image` son opcionales.

Si un tramo no aparece, el motivo está en `BepInEx/LogOutput.log`.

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

## Licencia

El mod tiene [licencia MIT](LICENSE).

Este proyecto no está afiliado a Funselektor Labs. *art of rally* es de sus autores; el
repositorio no incluye código ni recursos del juego, y para usar el mod hace falta tenerlo.
