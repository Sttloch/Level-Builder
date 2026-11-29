# Level Builder

Constructor paramétrico de edificios y niveles para el editor de Unity. Dibujas paredes sobre una rejilla, añades plantas, puertas, ventanas y escaleras, pintas materiales por cara y, cuando quieras, horneas el resultado a mallas normales o lo conviertes a ProBuilder.

- Unity 2022.3 o superior (probado en Unity 6000.0; compila en 6.4+/6000.6; el mínimo 2022.3 no se ha ejecutado).
- Render pipelines: Built-in, URP y HDRP (sin dependencias de sus paquetes).
- Sin dependencias obligatorias. ProBuilder e Input System son opcionales.
- Interfaz en español.

## Instalación

Elige una de estas tres vías.

1. **Git URL** (requiere tener Git instalado). En `Window > Package Manager > + > Install package from git URL...`:

   ```
   https://github.com/Sttloch/Level-Builder.git?path=/Packages/com.levelbuilder.core
   ```

2. **Archivo .tgz**. Descarga `com.levelbuilder.core-1.0.0.tgz` (o genéralo con `tools/pack.sh`) y usa `Window > Package Manager > + > Install package from tarball...`.

3. **Carpeta**. Copia la carpeta `com.levelbuilder.core` dentro de la carpeta `Packages/` de tu proyecto.

Para importar la escena de ejemplo: `Package Manager > Level Builder > Samples > Edificio de ejemplo > Import`.

## Primeros pasos

1. `GameObject > Level Builder > Building` crea un edificio. Al seleccionarlo aparece el overlay de Level Builder en la vista de escena (y un Inspector con las plantas y los ajustes).
2. **Paredes**: pulsa "Dibujar paredes" y haz clic para colocar puntos. Cierra el contorno haciendo clic en el primer punto; los suelos y techos se generan solos. Esc, Enter o doble clic terminan la cadena.
3. **Plantas**: "+ Planta" añade una planta encima (copia el contorno exterior). "- Planta" quita la última. Con una planta activa, las superiores se ocultan mientras editas.
4. **Aberturas**: los botones Puerta, Ventana y Hueco activan la herramienta Aberturas. Pasa el ratón sobre una pared (verde: cabe; rojo: no cabe) y haz clic para colocar.
5. **Escaleras**: el botón Escalera activa la herramienta Escaleras. Haz clic en los puntos de la ruta y pulsa Enter. Hace falta una planta encima.
6. **Pintar**: abre `Window > Level Builder > Paleta`, crea la biblioteca por defecto, elige un material y usa la herramienta Pintar.

Todo se puede deshacer con Ctrl+Z.

## Referencia de herramientas

### Paredes

| Acción | Efecto |
| --- | --- |
| Clic | Añade un punto (se engancha a nodos y paredes cercanos). |
| Clic en el primer punto | Cierra el contorno. |
| Esc / Enter / doble clic | Termina la cadena. |
| Retroceso mientras dibujas | Quita el último punto. |
| Ctrl (Cmd en Mac) | Sin rejilla ni imán a paredes. |
| Shift mientras dibujas | Ángulos de 15 grados. |
| Doble clic en una pared | La parte en dos (unión en T). |
| Shift+clic en una pared | La selecciona (grosor, altura, tirador de altura). |
| Supr o "Quitar pared" | Quita la pared seleccionada y une las habitaciones. |
| Arrastrar un nodo | Lo mueve (en esquinas enlazadas, en todas las plantas). Sobre otro nodo los fusiona. |

Altura 0 en un tramo = borde sin pared (pasarela o balcón sin antepecho). Un contorno exterior con tramos bajos crea un balcón: tiene suelo, pero no techo. "Desenlazar nodo" permite que una planta tenga una esquina propia (voladizo).

### Aberturas

- Clic en una pared coloca la abertura (centro ajustado a 0.1 m; Ctrl sin ajuste).
- Clic en una abertura la selecciona; arrástrala a lo largo de la pared o a otra pared.
- Puntos amarillos: ancho, alto y alféizar (las puertas no tienen alféizar). Mínimo 0.3 m.
- Supr o Retroceso borra la abertura seleccionada; Esc la deselecciona.
- Si la pared se acorta y la abertura no cabe, se dibuja en rojo con el motivo y vuelve a ser válida al alargarla.

### Escaleras

- Clic en los puntos de la ruta y Enter (o doble clic) para terminar. Shift+clic en un punto intermedio crea un tramo curvo (escalones en abanico).
- Una esquina de 90 grados genera un descansillo; dos esquinas, dos descansillos.
- Retroceso quita el último punto, Esc cancela y Ctrl desactiva la rejilla.
- Una escalera seleccionada muestra su ruta, ancho, contrahuella, huella, barandillas, rampa de colisión y los ajustes del hueco.

### Pintar

| Acción | Efecto |
| --- | --- |
| Clic | Pinta la cara bajo el ratón. |
| Shift+clic | Pinta toda la pieza (pared completa, suelo con su techo y cantos, escalera...). |
| Alt+clic | Cuentagotas: toma el material de la cara. Alt+arrastrar sigue orbitando. |
| Esc | Sale de la herramienta. |

Cada clic es un único paso de Ctrl+Z.

## Puertas en runtime

Cada puerta tiene un modo de activación:

- **Proximity**: se abre al acercarse un objeto con el tag configurado (por defecto `Player`) y se cierra al alejarse. "Cualquier objeto" admite cualquier collider.
- **Interact**: se abre con una tecla (por defecto E), desde ambos lados si "Abre a ambos lados" está activo. Funciona con el Input Manager clásico y con el Input System; con el Input System, el botón oeste del mando (X / Cuadrado) también activa la interacción.
- **Script**: solo se abre desde código.

Desde código, busca la puerta por el id de su abertura (el Inspector de la puerta tiene "Copiar id"):

```csharp
var door = building.FindDoor("<id>");   // null si no existe o no está generada
door.Open();   // Close(), Toggle(), Unlock()
door.Locked = true;
```

Las puertas se regeneran cuando cambia el edificio: vuelve a llamar a `FindDoor` en lugar de guardar la referencia. Eventos: `onOpened` y `onClosed` (en el Inspector o por código en `Door`). Se puede usar un prefab propio como hoja y se escala al hueco.

## Escaleras: validación y personaje

Una escalera inválida se dibuja en rojo con el motivo en el Inspector: ruta no válida (giros demasiado cerrados), llegada o salida bloqueadas, escalones que chocan con paredes, puertas u otras escaleras, o hueco que cruza una pared.

- **Arreglar automáticamente** busca una ruta cercana válida.
- **Hueco**: "Altura libre" (1.5-4 m, indica "Personaje de hasta X m") y "Margen del hueco" (0-1 m, con tirador en la escena) controlan el agujero del forjado.
- **Rampa de colisión**: los escalones no tienen collider en la huella; el suelo que se pisa es una rampa invisible. Con un `CharacterController` por defecto (radio 0.5, altura 2) funciona con la rampa activada y un ancho de 1.2 m o más.
- Con plantas de 2.7 m el hueco se alarga por delante de la escalera y hay que dejar la rampa activada para poder subir.

## Materiales

- **Biblioteca** (`MaterialLibrary`): crea una por defecto desde la Paleta (`Assets/LevelBuilder/Materiales`) y asígnala en el campo "Biblioteca" del edificio.
- **Texturas por sufijo**: arrastra varias texturas a la Paleta y se crea un único material. Se reconocen sufijos como `_BaseColor`, `_Albedo`, `_Diffuse`, `_Normal`, `_Rough`, `_Metallic`, `_AO`, `_Height` (con `_` o `-`).
- **Escala real**: cada material tiene un tamaño real en metros; las texturas se repiten, no se estiran.
- **Rugosidad vs suavidad**: Unity usa suavidad (smoothness), no rugosidad. Un mapa `_Rough` no equivale a uno de suavidad; si el resultado se ve demasiado brillante o mate, invierte el mapa o ajusta el material a mano.
- **Render pipeline**: `Tools > Level Builder > Adaptar materiales al render pipeline` convierte los materiales de la biblioteca al shader Lit de URP o HDRP (color, textura con tiling y mapa de normales). Los materiales dentro de `Packages/` que no se pueden editar se omiten; copia la biblioteca a `Assets/` primero. La biblioteca también puede adaptarse sola al abrir una escena si tiene activada la opción `adaptToPipeline`.
- **Cristal**: el material del cristal se crea en ejecución. Para un resultado fiable en builds y HDRP, asigna tu propio material transparente en `glassMaterial` del `BuildingRenderer`.

## Hornear y ProBuilder

- **Hornear mallas** (Inspector del edificio): guarda las mallas generadas como assets en `Assets/LevelBuilder/Horneado/{nombre del edificio}` y deja de regenerar. "Deshornear" vuelve al modo paramétrico (puedes conservar o borrar los assets). Pide confirmación y se puede deshacer.
- **Convertir planta activa a ProBuilder**: `GameObject > Level Builder > Convertir planta activa a ProBuilder`. Solo aparece si el paquete ProBuilder está instalado. La planta pasa a ser editable con ProBuilder y deja de generarse desde los datos. Pide confirmación y se puede deshacer.

Sin ProBuilder todo lo demás funciona igual.

## Limitaciones conocidas

- El cristal generado en runtime puede verse opaco en builds o en HDRP: asigna tu propio material en `glassMaterial`.
- No se pueden apilar núcleos de escalera idénticos (escalera 0 a 1 y 1 a 2 en el mismo sitio): la segunda se marca inválida.
- Un voladizo parcial puede mostrar un agujero visto desde abajo.
- Con plantas de 2.7 m hay que activar la rampa de colisión para subir con el `CharacterController` por defecto.
- La adaptación de los materiales de la biblioteca y del ejemplo a URP/HDRP no está probada en CI; usa el menú de adaptación y revisa el resultado.
- Los mapas de rugosidad no equivalen a suavidad (ver Materiales).
- Las plantas convertidas a ProBuilder no se ocultan con la visibilidad por planta, ya no siguen los cambios posteriores de los datos, y "− Planta" no borra su objeto convertido.
- Deshacer un horneado o volver a hornear deja assets de malla huérfanos o duplicados en la carpeta de horneado.
- Un edificio horneado duplicado comparte los assets con el original: "Deshornear" borrando assets en uno rompe el otro.
- Convertir u hornear no copia los scripts propios de los prefabs de hoja de puerta/ventana.
- Si tu proyecto no tiene Input System, Unity puede avisar de la referencia que falta en el ensamblado de la muestra; es inofensivo.

## Compatibilidad

| | |
| --- | --- |
| Unity | Mínimo 2022.3 (no ejecutado); probado en 6000.0; compila en 6.4+/6000.6. |
| Pipelines | Built-in, URP, HDRP (shaders buscados por nombre). |
| Input System | Opcional; se detecta solo. |
| ProBuilder | Opcional; habilita la conversión. |

## Más información

Repositorio: https://github.com/Sttloch/Level-Builder. Cambios: [CHANGELOG.md](CHANGELOG.md).
