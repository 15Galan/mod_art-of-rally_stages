# Mod de *art of rally* para añadir tramos personalizados

Tramos propios en [*art of rally*](https://store.steampowered.com/app/550320/art_of_rally/), como
un plugin de [BepInEx 5](https://github.com/BepInEx/BepInEx).

> **En desarrollo.** De momento el mod solo se carga: todavía no añade ningún tramo y no hay
> versiones publicadas.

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
