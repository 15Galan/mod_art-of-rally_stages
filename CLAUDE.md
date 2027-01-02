# CLAUDE.md

Mod de BepInEx 5 (Unity 2019.4, net472) para añadir tramos personalizados a *art of rally*. Las
normas del repositorio están en [CONTRIBUTING.md](CONTRIBUTING.md): léelas antes de cambiar nada.
Aquí va lo que necesitas saber para trabajar como lo hacemos.

## Cómo trabajamos

- Habla en español con nosotros.
- Antes de empezar, consulta GitHub (`git fetch`, `gh issue list`, `gh pr list`) y cuenta qué ha
  cambiado y cómo afecta a lo que vas a hacer.
- Se trabaja en *issues* aprobados; lo que pide el dueño del repositorio (15Galan) ya lo está. Si no
  hay *issue*, propón abrirlo.
- Antes de programar algo que no sea trivial:
  - investiga el juego;
  - **propón el diseño**: qué se verá, cómo se comporta y qué tiene que decidir el usuario;
  - programa cuando lo aprueben.
- Cada cambio va en su rama desde `dev`, con el número de su *issue* (`feat/2-cargar-tramos`):
  - con commits atómicos;
  - en Conventional Commits, en español, sin el número del *issue* en el título;
  - **sin `Co-Authored-By`**.
- Al empezar un *issue*, asígnaselo a quien te lo pide y pásalo a 🟡 Completando en el tablero.
- Si ya existe una rama para el *issue*, trabaja en ella. No unas `dev` a una rama sin terminar.
- **Nunca** subas nada a GitHub (ramas, etiquetas, versiones, *issues*) sin preguntar antes, ni
  hagas *push* a `dev` o `master`, ni unas ramas por tu cuenta: cuando 15Galan dé una por buena, únela
  a `dev` sin *pull request* (solo hacen falta para los cambios de otras personas).
- Solo se reescribe el historial (`rebase`, `--amend`) de ramas que no se han subido.
- Al terminar un cambio: compila sin avisos, instala (`-p:Install=true`) y pide que lo prueben en
  el juego.
- Al responder, di qué está probado en el juego y qué solo compila.
- Las preferencias de cada uno (rutas, cómo reiniciar el juego…) van en `CLAUDE.local.md`, que
  no se sube.

## Reglas del mod

- Nombres, código y registro en inglés; comentarios y textos de la interfaz en español.
- Nunca añadas al repositorio código descompilado del juego ni sus DLL.
- No copies código ni tramos del mod de SirJavs: no tiene licencia. Sirve para entender cómo
  funciona el juego.

## Cómo funciona el juego por dentro

Leído en su código descompilado; compruébalo en `decompiled/`
antes de fiarte.

- **Registro de tramos**: el juego ya no busca tramos en el disco (`CustomWorldSerializer.CollectMods`
  está vacío), pero sigue usando la lista `CustomWorldSerializer._availableMods`.
  - Cada tramo es una `SerializationHelper.ModMetadata`: nombre, carpeta (`_path`), longitud,
    firme, huella (`_hash`)…
  - `AreaManager.InitCustomArea` crea con ellas la zona `Areas.CUSTOM`. También se ejecuta al crear
    las zonas, así que hay que rellenar la lista antes o volver a llamarlo.
  - `_mapType`: 1 es solo conducción libre; con cualquier otro valor añade el tramo en los dos
    sentidos (el inverso acaba en « - r»). Con menos de 2 sale también en conducción libre.
  - `_isUsingLeaderboards = false` marca los tramos que no usan clasificaciones
    (`StageTimerManager`).
- **Carga**: todos usan la escena 60 (`Scenes.CUSTOMSTAGE`).
  - `CustomWorldSerializer.LoadWorldBlob` lee `data.fun` (`CustomStageData`: carretera, terreno,
    waypoints, salidas, puertas, decorado) y `MeshBlob.fun` (las mallas), con `BinaryFormatter`.
  - Las texturas propias son `.png` de la misma carpeta. En el terreno, solo
    se ven si el material no lleva color (`_color` nulo).
- **Decorado**: el cargador ignora los `_props` con `propID` distinto de 0 (las piezas del juego). Lo que se
  repite va en `_vegetationObjects`: agrupa las copias por malla, distancias (`lodInfo`) y material. El
  material necesita `_color`, y los choques van en posiciones del mundo. Solo se dibuja lo que ve la cámara
  principal.
- **Piezas sueltas** (señales): van en `_props` con `recursive` y `rigidbodyData`; el juego les pone
  `ModPropPhysics`, que las devuelve a su sitio al reiniciar. `LoosePropPatches` las duerme y les pone la
  etiqueta que evita los daños. Tras mover un cuerpo, hace falta `Physics.SyncTransforms()` antes de dormirlo.
- **Luz**: `SceneryManager.InitWeather` activa un objeto por clima, con su sol, su niebla, su cielo y
  un `PostProcessVolume`. Al cargar un tramo propio se ejecuta dos veces; al reiniciar, ninguna.
  - El modo foto escribe en la saturación, el contraste, la exposición y la temperatura de ese
    volumen. El mezclador de canales no lo usa nadie más que el mod.
- **JSON**: `JsonUtility` no rellena las clases anidadas de un plugin; usa el `Newtonsoft.Json` del
  juego.
- **Menús**: llaman a la zona «custom» (`CustomButtonEvents`, `CustomButtonEvents_TimeChaser`) y
  eligen la zona por su posición en la lista (`RallyData.SetArea`). Si falta el país de un DLC, la
  posición deja de coincidir con `Areas.CUSTOM`.
- **Rally guardado**: `Stage.ResetStageInfo` busca los tramos por número de escena y sentido. Como
  todos los propios comparten la 60, siempre encuentra el primero.
- **Fuera de pista**: `OutOfBoundsManager` multiplica su distancia límite por el `range` de cada
  waypoint en los tramos propios (1 = la normal).
