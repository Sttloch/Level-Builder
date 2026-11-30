# Changelog

## [1.0.0]

Primera versión estable. Resume los planes 1 a 5. Renombrado a Snap Forge.

### Añadido
- **Edificios paramétricos**: dibujo de paredes sobre rejilla con imán a nodos y paredes, partir y quitar paredes, tirador de altura, balcones y pasarelas, varias plantas con nodos enlazados, suelos y techos generados, Undo en todo.
- **Aberturas**: puertas (batiente y corredera), ventanas y huecos con jambas y dintel, validación y manipuladores; puertas en runtime con modos Proximity, Interact y Script, `Building.FindDoor`, eventos y soporte del Input System.
- **Escaleras**: rectas, en L, en U y curvas, con descansillos, barandillas, rampa de colisión, hueco ajustable, validación y "Arreglar automáticamente".
- **Materiales**: biblioteca y Paleta, herramienta Pintar por cara o por pieza con cuentagotas, texturas por sufijo, escala real, adaptación a URP/HDRP.
- **Acabado**: horneado de mallas a assets con Deshornear, conversión de planta a ProBuilder (opcional), escena de ejemplo con un edificio de dos plantas, documentación y paquete .tgz.

### Corregido
- La adaptación de materiales omite los materiales de paquetes no editables, ignora escenas no cargadas y activa `_NORMALMAP` en HDRP.
- `BuildingRenderer` ya no lee el nombre del material por defecto en cada cara.

### Limitaciones conocidas
Ver la sección correspondiente del README.
