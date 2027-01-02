# Cómo contribuir

Gracias por echar una mano. Este documento recoge cómo se trabaja en el repositorio: *issues*,
ramas, commits y cómo probar los cambios en el juego. Son las mismas normas que en el
[mod multijugador](https://github.com/15Galan/mod_art-of-rally_multiplayer).

## Flujo de trabajo (GitFlow)

- `master`: versiones publicadas, cada una con su etiqueta `vX.Y.Z` y su `.zip` en las versiones
  de GitHub.
- `dev`: integración del trabajo terminado y probado.
- `feat/<número>-<funcionalidad>` y `fix/<número>-<problema>`: salen de `dev` y vuelven a `dev`.
  - El número es el de su *issue* (ver [De la idea a `dev`](#de-la-idea-a-dev)).
  - También `chore/`, `docs/`, `build/` o `refactor/` cuando no es ni lo uno ni lo otro.

Nada se sube directamente a `dev` ni a `master`, salvo la base inicial del repositorio:

- todo entra uniendo una rama a `dev`, ya probada;
- mientras el dueño del repositorio trabaje solo, une sus ramas directamente, sin *pull request*;
- los cambios de otras personas entran por *pull request*, que revisa y aprueba el dueño;
- y siempre con un commit de *merge* (sin *squash* ni *rebase*), para que se vea qué commits trajo
  cada rama.

De `dev` a `master` solo se pasa al publicar una versión.

Una rama de un solo commit está bien si el cambio es trivial; si no, se divide en commits
atómicos (un cambio lógico por commit, y que cada uno compile). Antes de unirla, la rama se prueba
en el juego.

## Organización del trabajo

- [*Issues*](https://github.com/15Galan/mod_art-of-rally_stages/issues): cada error, propuesta o
  tarea, con su conversación.
- [*Milestones*](https://github.com/15Galan/mod_art-of-rally_stages/milestones): en qué versión del
  mod entra cada *issue*.
  - **v1: tramos propios**: cargar tramos por carpetas, generarlos a partir de un GPX y publicar el
    primero.
  - **v2: dibujar tramos y multijugador**: crear tramos dibujando el trazado y correrlos con el mod
    multijugador.
- [Tablero](https://github.com/users/15Galan/projects/17): el estado de cada *issue*, en su columna
  «Status».
  - 🔴 **Incompleto**: pendiente.
  - 🟡 **Completando**: en proceso o en prueba.
  - 🟢 **Completado**: terminado o descartado.

Las etiquetas solo dicen de qué tipo es un *issue*: `bug`, `enhancement` o `documentation`; y, si se
cierra sin hacer, `invalid`, `duplicate` o `wontfix`.

## De la idea a `dev`

1. **Todo empieza por un *issue***, con su plantilla: «error» o «propuesta».
2. **Se aprueba antes de programar**. Lo que propone el dueño del repositorio ya está aprobado. Si
   se descarta, se cierra como *not planned*, con el motivo.
3. **Asígnatelo antes de empezar**: así nadie trabaja dos veces en lo mismo.
4. **Una rama por *issue***, desde `dev`, con su número: `feat/2-cargar-tramos`.
   - Si ya existe, se trabaja en ella: no se crea otra.
   - Mientras no esté terminada, no se le une `dev`.
5. **Al terminarla, se une a `dev`** (`git merge --no-ff`) y se cierra su *issue*. Si es de otra
   persona, desde su *pull request*, con `Closes #N` en la descripción.
   Si antes tiene conflictos, se trae `dev` a la rama (`git merge dev`) y se resuelven ahí.

Antes de empezar, de crear una rama o de unirla, mira qué ha cambiado: `git fetch`,
`gh issue list` y `gh pr list`.

## Commits

- [Conventional Commits](https://www.conventionalcommits.org/es/v1.0.0/), en español:
  `feat(tramos): …`, `fix(menú): …`, `docs: …`.
- Sin el número del *issue* en el título: ya está en el nombre de la rama.
- El cuerpo explica el porqué, no solo el qué.
- Sin líneas `Co-Authored-By`.

## Idioma

- Nombres de ficheros, código y mensajes del registro (`Plugin.Log`): en inglés.
- Comentarios: en español.
- Textos que ven los jugadores: en español. Los botones, títulos y etiquetas van en minúsculas,
  como los del juego.

## Versiones

- [Versionado semántico](https://semver.org/lang/es/). La versión está solo en `<Version>` de
  `ArtOfRallyStages.csproj`; el código la recibe al compilar (`Plugin.Version`).
- **La sube la rama que trae los cambios**, en su propio commit (`chore: versión X.Y.Z`), si la
  versión de `dev` ya está publicada:
  - `fix/…`: sube el último número (`1.2.0` → `1.2.1`);
  - `feat/…`: sube el del medio (`1.2.0` → `1.3.0`);
  - si `dev` ya tiene una versión sin publicar, solo se sube si el cambio es de un nivel mayor.

Para publicar una versión:

1. Une `dev` a `master` (`git merge --no-ff dev`).
2. Etiqueta ese commit con la versión de `<Version>`: `git tag -a vX.Y.Z`.
3. Publica el `.zip` en una versión de GitHub con esa etiqueta. Los instaladores y el script que lo
   genera están pendientes: se harán antes de la primera versión.

## Compilar y probar

Hace falta el juego instalado (el proyecto enlaza sus DLL, que no están en el repositorio) con
BepInEx 5 y el SDK de .NET 8.

```sh
# Con Nix (Linux)
nix develop path:. -c dotnet build -c Release -p:Install=true

# Sin Nix (Windows u otra ruta del juego)
dotnet build -c Release -p:Install=true -p:GameDir="C:\Program Files (x86)\Steam\steamapps\common\artofrally"
```

`path:.` hace falta porque Nix no abre repositorios con objetos SHA-256 como este: sin él,
`nix develop` falla con «unknown object format 'sha256'».

`-p:Install=true` copia la DLL a `BepInEx/plugins/Stages` del juego. La compilación no debe dar
avisos. Con el juego abierto, hay que reiniciarlo para cargar la DLL nueva.

Registros:

- el del mod: `<juego>/BepInEx/LogOutput.log`;
- el de Unity en Linux: `~/.config/unity3d/Funselektor Labs/art of rally/Player.log`;
- el de Unity en Windows:
  `%USERPROFILE%\AppData\LocalLow\Funselektor Labs\art of rally\Player.log`.

## Crear los ficheros de un tramo

`tools/StageBuilder` convierte un GPX en la carpeta de un tramo, con las clases del propio juego: la
ficha (`stage.json`), los datos (`data.fun`), las mallas (`MeshBlob.fun`) y los colores del terreno
(`ground.png`) y del decorado (`scenery.png`).

```sh
nix develop path:. -c dotnet run --project tools/StageBuilder -- \
  gpx stages/malaga/ronda.gpx <carpeta del tramo> --surface tarmac_dry --author Galán
```

Sin argumentos explica todas las opciones: nombre, firme, ancho, usar solo un trozo del GPX…

- Abre las curvas de menos de 14 m de radio y rebaja las rampas de más del 18 %, los límites medidos en
  14 tramos del juego, y dice dónde. Conserva la forma del trazado, no sus coordenadas exactas.
- Si algo no tiene arreglo, explica qué y no escribe nada. No admite carreteras que se crucen consigo
  mismas, ni siquiera con un puente.
- El GPX tiene que traer alturas; si no, `--flat` hace la carretera llana.
- El terreno es inventado: lomas que pasan por la altura de la carretera, con desmontes y terraplenes
  donde no coinciden, y montañas a lo lejos. Depende del nombre del tramo: con el mismo, sale igual.
  `--relief` lo hace más o menos abrupto, y `--grass`, `--earth` y `--rock` cambian sus colores, de
  llano a escarpado. Con firme `snow` son blancos si no se indican.
- El decorado se reparte solo, también según el nombre del tramo, y nada asoma por encima de la calzada:
  - árboles, arbustos, matas y rocas, con `--trees`, `--bushes` y `--rocks` para la cantidad y `--species`
    para elegir los árboles;
  - casas en los sitios llanos, señales en las curvas cerradas y quitamiedos en las que, además, tienen
    caída por fuera. Se quitan con `--no-houses`, `--no-signs` y `--no-rails`.

  Los troncos, las rocas grandes, las casas y los quitamiedos son sólidos. Las señales salen despedidas, como
  los banderines del juego, y vuelven a su sitio al reiniciar. Lo demás se atraviesa.
- Las opciones del trazado, del terreno y del decorado no se guardan en la ficha: hay que repetirlas al regenerar.
- Si la carpeta ya tiene ficha, conserva lo que no se indique en la orden, también el ambiente y la
  imagen.

Los GPX de los tramos del mod están en `stages/<localización>/`. Para probar sin GPX hay un tramo suelto
y una localización, «dune», con el mismo trazado en tres ambientes; estas órdenes sí sobrescriben la
ficha:

```sh
nix develop path:. -c dotnet run --project tools/StageBuilder -- test <carpeta del tramo>
nix develop path:. -c dotnet run --project tools/StageBuilder -- dune <carpeta de la localización>
```

## Código y datos de otros

- **Del juego**: ni sus DLL ni su código descompilado entran en el repositorio. Para consultarlo,
  descompílalo en `decompiled/` (ignorada por git):

  ```sh
  nix shell nixpkgs#ilspycmd -c ilspycmd -p -o decompiled \
    ~/.local/share/Steam/steamapps/common/artofrally/artofrally_Data/Managed/Assembly-CSharp.dll
  ```

- **Del mod de SirJavs**: es la inspiración de este (ver los créditos del [README](README.md)),
  pero no tiene licencia. No se copian su código ni sus tramos sin su permiso.
- **Trazados, modelos e imágenes de terceros**: solo con una licencia que lo permita, y con su
  mención en el README.
