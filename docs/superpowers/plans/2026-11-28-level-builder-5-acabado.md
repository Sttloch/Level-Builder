# Level Builder — Plan 5: Convertir a ProBuilder, hornear mallas, muestra y documentación Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Cerrar la v1 del paquete: convertir una planta o el edificio a ProBuilder (si está instalado) como salida de emergencia, hornear las mallas generadas a assets para no regenerar al cargar, una escena de ejemplo instalable desde el Package Manager, documentación, y un `.tgz` versionado para instalar sin Git.

**Architecture:** La conversión vive en un ensamblado Editor aparte (`LevelBuilder.Editor.ProBuilder`) con `defineConstraints` y `versionDefines` de `com.unity.probuilder`, así el paquete compila sin ProBuilder. El horneado guarda cada malla generada como `.asset` en una carpeta, sustituye los objetos `DontSave` por objetos normales que referencian esos assets y marca el edificio como horneado (`BuildingRenderer` deja de regenerar). La muestra va en `Samples~` y se declara en `package.json`. La documentación en `Documentation~` y un `README.md`.

**Tech Stack:** igual que planes anteriores. **RUN_TESTS** igual.

**Spec:** `docs/superpowers/specs/2026-11-14-level-builder-design.md` §3 (ProBuilder opcional por `versionDefines`, distribución UPM / `.unitypackage`), §6.2 (Hornear mallas), §6.7 (Convertir a ProBuilder), §7 (estructura: `Editor/ProBuilder`, `Samples~`, `Documentation~`).

## Global Constraints

- Todas las de planes anteriores (2022.3, Built-in/URP/HDRP, Runtime sin `UnityEditor`, `DontSave`, Undo, UI en español, nunca `GetInstanceID()` directo).
- **Sin ProBuilder instalado, todo compila y funciona**; el menú/botón de conversión no aparece.
- Convertir y hornear piden confirmación (diálogo) porque la pieza sale del control paramétrico; ambos con Undo.
- Carpeta de horneado por defecto: `Assets/LevelBuilder/Horneado/{nombre del edificio}`.
- Versión del paquete tras este plan: **1.0.0**.

## Review Focus

1. **Hornear y luego editar** → un edificio horneado no regenera ni pierde sus mallas al recargar la escena ni en build; "Deshornear" vuelve a paramétrico y borra (con confirmación) los assets horneados. (Task 2.)
2. **Proyecto sin ProBuilder** → compila sin errores ni avisos y no muestra la conversión. (Task 1.)
3. **Convertir una planta** → conserva materiales por submalla y UV; la planta convertida deja de regenerarse y no se duplica al regenerar el resto. (Task 1.)
4. **Prefab de un edificio horneado** → las mallas viven en assets, el prefab las referencia y funciona en otra escena. (Task 2.)
5. **Importar la muestra** en un proyecto nuevo → se abre la escena y el edificio aparece (Built-in; en URP/HDRP con el material por defecto del pipeline). (Task 3.)

---

### Task 1: Convertir a ProBuilder (ensamblado opcional)

**Files:**
- Create: `Editor/ProBuilder/LevelBuilder.Editor.ProBuilder.asmdef` (refs: `LevelBuilder.Runtime`, `LevelBuilder.Editor`, `Unity.ProBuilder`, `Unity.ProBuilder.Editor`; `defineConstraints: ["LEVELBUILDER_PROBUILDER"]`; `versionDefines: [{ name: "com.unity.probuilder", expression: "5.0.0", define: "LEVELBUILDER_PROBUILDER" }]`; plataforma Editor), `Editor/ProBuilder/ProBuilderConverter.cs`
- Modify: `Runtime/BuildingRenderer.cs` (planta excluida de la regeneración), `Runtime/Building.cs` (lista de plantas convertidas)
- Test: `Tests/Editor/ConvertedFloorTests.cs` (solo la parte Runtime, sin ProBuilder)

**Interfaces:**
- Produces:
  - `Building.convertedFloors : List<string>` (ids de planta); `BuildingRenderer` no genera ni destruye esas plantas.
  - `static class ProBuilderConverter { GameObject ConvertFloor(Building b, int floorIndex); GameObject ConvertAll(Building b); }` — crea un hijo normal (guardado) "Planta N (ProBuilder)" con un `ProBuilderMesh` por cada objeto de malla generado (Walls/Floor/Ceiling/Steps/Rails) usando sus vértices, UV, submallas → caras con su material; copia los objetos de puertas/ventanas como objetos normales; añade el id a `convertedFloors`; Undo y diálogo de confirmación. Menú `GameObject > Level Builder > Convertir planta activa a ProBuilder` y botón en el Inspector, solo bajo `#if LEVELBUILDER_PROBUILDER`.
- Verificación de compilación con ProBuilder: igual que se hizo con Input System, en una copia del proyecto en el scratchpad con `com.unity.probuilder` añadido al manifest (el implementador lo ejecuta y lo documenta en el informe).

- [ ] **Step 1: Write the failing tests:** `ConvertedFloor_IsNotRegenerated` (añadir id a `convertedFloors` + `Regenerate()` → no existe "Floor N" generado para esa planta; las demás sí), `ConvertedFloor_UserObjectsUntouched`, `UnconvertingRestoresGeneration`.
- [ ] **Step 2: Run** → FAIL. **Step 3: Implement** (Runtime + conversor). **Step 4: Run** RUN_TESTS → PASS; compilar la copia con ProBuilder → 0 errores y la conversión de una planta crea `ProBuilderMesh` con el mismo número de submallas/materiales (test EditMode condicionado a `LEVELBUILDER_PROBUILDER` en un asmdef de tests aparte opcional, o comprobación manual documentada).
- [ ] **Step 5: Commit** `feat: optional convert-to-ProBuilder`

---

### Task 2: Hornear mallas

**Files:**
- Create: `Editor/MeshBaker.cs`, `Tests/Editor/MeshBakerTests.cs`
- Modify: `Runtime/Building.cs` (`baked`), `Runtime/BuildingRenderer.cs`, `Editor/BuildingInspector.cs`

**Interfaces:**
- Produces:
  - `Building.baked : bool`, `Building.bakedFolder : string`. Con `baked`, `BuildingRenderer` no regenera, no destruye y no crea objetos `DontSave`; las herramientas de edición (paredes, aberturas, escaleras, pintar) muestran "Edificio horneado: deshornea para editar" y no editan.
  - `static class MeshBaker { void Bake(Building b, string folder = null); void Unbake(Building b, bool deleteAssets); }` — Bake: por cada objeto generado, guarda su malla como `.asset` (nombre `Planta{N}_{Pieza}.asset`) en la carpeta, crea una copia normal (sin `DontSave`, sin `HideInHierarchy`) con MeshFilter/MeshRenderer/MeshCollider apuntando al asset y los mismos materiales; las puertas conservan su componente `Door` (con los eventos reenviados por id, ver plan 2) y las ventanas su cristal (si el cristal es el generado en ejecución, se guarda también como `.mat`); después destruye los generados y marca `baked`. Unbake: borra las copias horneadas (y los assets si se pide, con confirmación), `baked = false`, regenera. Undo en ambos (registrar creación/destrucción de objetos).

- [ ] **Step 1: Write the failing tests:** `Bake_CreatesAssetsAndPersistentObjects` (carpeta temporal; objetos sin `DontSave`, mallas son assets persistentes), `Baked_IsNotRegenerated` (`Regenerate()` no cambia nada), `Baked_DoorsStillHaveDoorComponent`, `Unbake_RestoresParametricAndDeletesAssets`, `BakedPrefab_ReferencesAssets` (guardar prefab en temp, instanciar, mallas no nulas).
- [ ] **Step 2: Run** → FAIL. **Step 3: Implement.** **Step 4: Run** RUN_TESTS → PASS.
- [ ] **Step 5: Commit** `feat: bake generated meshes to assets`

---

### Task 3: Escena de ejemplo (Samples~)

**Files:**
- Create: `Samples~/EdificioDeEjemplo/` (escena `EdificioDeEjemplo.unity`, biblioteca y materiales greybox propios de la muestra, un jugador simple con `CharacterController` + script de movimiento WASD/ratón compatible con Input Manager e Input System por `#if`, en su propio asmdef de muestra), `Editor/SampleBuilder.cs` (generador usado para crear la escena de forma reproducible), `Tests/Editor/SampleBuilderTests.cs`
- Modify: `package.json` (`"samples": [{ "displayName": "Edificio de ejemplo", "description": "Dos plantas con puertas, ventanas, escalera, balcón y materiales.", "path": "Samples~/EdificioDeEjemplo" }]`)

**Interfaces:**
- Produces: `static class SampleBuilder { Building Build(Transform parent) }` — crea por código el edificio de ejemplo: planta 0 de 10×8 con tabique interior, puerta exterior y una interior, dos ventanas; planta 1 con balcón (antepecho 1 m) y ventana; escalera en L de 0 a 1; pintura con la biblioteca de muestra. La escena de `Samples~` se genera con él (paso documentado) y se guarda; `Samples~` no lo importa Unity en el proyecto de desarrollo, así que el test valida `SampleBuilder.Build`.

- [ ] **Step 1: Write the failing tests:** `SampleBuilding_IsValid` (todas las escaleras sin issues, todas las aberturas válidas, 2 plantas, regiones cerradas esperadas, el balcón es región abierta), `SampleBuilding_DefaultCharacterControllerCanReachUpperFloor` (reutiliza el patrón de `StairWalkTests`).
- [ ] **Step 2: Run** → FAIL. **Step 3: Implement** `SampleBuilder`, genera y guarda la escena y assets de la muestra en `Samples~` (copiando desde una carpeta temporal de Assets), y el jugador de ejemplo.
- [ ] **Step 4: Run** RUN_TESTS → PASS. Comprobar que `package.json` es JSON válido y que la ruta existe.
- [ ] **Step 5: Commit** `feat: sample scene with a two-floor building`

---

### Task 4: Documentación, versión 1.0.0 y paquete .tgz

**Files:**
- Create: `Packages/com.levelbuilder.core/README.md`, `Packages/com.levelbuilder.core/CHANGELOG.md`, `Packages/com.levelbuilder.core/Documentation~/LevelBuilder.md`, `README.md` (raíz del repo, breve, enlaza al del paquete), `tools/pack.sh`
- Modify: `Packages/com.levelbuilder.core/package.json` (`version: "1.0.0"`, `documentationUrl`, `changelogUrl`, `keywords`, `author` genérico sin datos personales), `.gitignore` (`/dist/`)

**Interfaces:**
- Produces:
  - Documentación en español: instalación (Git URL con `?path=`, `.tgz`, carpeta en `Packages/`), primeros pasos (crear edificio, paredes, plantas, aberturas, escaleras, pintar), referencia de herramientas y atajos, puertas en runtime (activación, `FindDoor`, eventos, Input System), escaleras (validación, arreglo, hueco, rampa, tamaño de personaje), materiales (biblioteca, texturas por sufijo, escala real, rugosidad vs suavidad), hornear y ProBuilder, limitaciones conocidas (cristal en builds/HDRP, núcleos de escalera apilados, voladizo parcial visto desde abajo, plantas de 2.7 m sin rampa), compatibilidad (2022.3+, pipelines).
  - `CHANGELOG.md` con 1.0.0 resumiendo los planes 1–5.
  - `tools/pack.sh`: crea `dist/com.levelbuilder.core-<version>.tgz` con la carpeta del paquete bajo el prefijo `package/` (formato npm que acepta "Install package from tarball"), excluyendo `Tests/` y archivos `.meta` de `Tests`; lee la versión de `package.json`.

- [ ] **Step 1: Write** la documentación y el changelog.
- [ ] **Step 2: Write** `tools/pack.sh` y ejecutarlo; verificar con `tar -tzf` que contiene `package/package.json`, `package/Runtime/`, `package/Samples~/` y no `package/Tests/`.
- [ ] **Step 3: Verify** instalando el `.tgz` en una copia nueva del proyecto en el scratchpad (manifest con `"com.levelbuilder.core": "file:<ruta>.tgz"`) y compilando en batchmode → 0 errores.
- [ ] **Step 4: Run** RUN_TESTS → PASS (sin cambios de código).
- [ ] **Step 5: Commit** `docs: package documentation, changelog, v1.0.0 and tgz packaging`

---

### Task 5: Verificación manual

- [ ] **Step 1: Write** `docs/superpowers/plans/2026-11-28-level-builder-5-verificacion-manual.md`: convertir planta a ProBuilder (con y sin ProBuilder instalado), hornear / deshornear, prefab horneado en otra escena, build con edificio horneado, importar la muestra desde el Package Manager y jugarla subiendo y bajando, instalar el `.tgz` en un proyecto nuevo, leer la documentación desde el Package Manager.
- [ ] **Step 2: Commit** `docs: manual verification for plan 5`

## Decisiones tomadas en este plan (para revisar)

- Convertir a ProBuilder es por planta (o todo el edificio); la planta convertida queda como objeto normal y el edificio deja de regenerarla. Para volver a paramétrico se borra el objeto convertido y se quita la planta de la lista (botón "Volver a generar").
- Hornear deja el edificio bloqueado para edición hasta deshornear, para no tener mallas horneadas desincronizadas de los datos.
- La muestra incluye un jugador simple para probar puertas y escaleras al instante.
- El `.tgz` no incluye los tests del paquete (más ligero para quien lo instala).
