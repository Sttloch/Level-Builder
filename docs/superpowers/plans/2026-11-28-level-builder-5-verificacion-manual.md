# Level Builder 5 – Acabado: verificación manual

Estas pruebas se hacen a mano en Unity, porque el editor y el Package Manager no se pueden automatizar desde los tests del paquete.

1. **Sin ProBuilder**: con el paquete instalado y ProBuilder ausente, el proyecto compila sin errores. En el menú GameObject > Level Builder no aparece "Convertir a ProBuilder" y en el Inspector del edificio no hay botón de conversión.

2. **Con ProBuilder**: instálalo desde el Package Manager y vuelve a comprobar el menú.
   - GameObject > Level Builder > "Convertir planta activa a ProBuilder" convierte la planta seleccionada. El botón equivalente del Inspector hace lo mismo.
   - La planta convertida queda como "Planta N (ProBuilder)" y conserva sus materiales.
   - Abre el juego en Play y comprueba que las puertas siguen abriéndose.
   - Pulsa "Volver a generar". Repite tras renombrar el objeto del edificio: la planta debe regenerarse sin duplicados.

3. **Hornear**
   - Pulsa el botón "Hornear mallas" del Inspector. Los assets aparecen en `Assets/LevelBuilder/Horneado/<nombre>`.
   - Las herramientas y el panel muestran "Edificio horneado: deshornea para editar" y el edificio queda bloqueado para edición.
   - En Play, las puertas y las escaleras funcionan.
   - Arrastra el prefab del edificio horneado a otra escena: se ve correctamente y conserva su comportamiento.
   - Haz una build con el edificio horneado y comprueba que se ejecuta igual que en el editor.
   - Pulsa "Deshornear" una vez sin borrar los assets y otra borrándolos. En ambos casos el edificio vuelve a ser editable; si se borraron, los assets desaparecen de la carpeta.
   - Hornea y después pulsa Ctrl+Z: el horneado se deshace.

4. **Muestra**
   - En el Package Manager, selecciona Level Builder > Samples > "Edificio de ejemplo" y pulsa Import.
   - Abre la escena importada.
   - En Play, comprueba: WASD y ratón para moverte, Esc libera el cursor y un clic lo vuelve a capturar.
   - Sube y baja la escalera, abre las puertas y sal al balcón.
   - Solo en URP o HDRP: al abrir la escena los materiales se adaptan solos. Si no lo hacen, ejecuta Tools > Level Builder > Adaptar materiales al render pipeline y comprueba que quedan bien.

5. **Instalar el .tgz**
   - Genera el paquete con `tools/pack.sh`. Debe salir `dist/com.levelbuilder.core-1.0.0.tgz`.
   - En un proyecto nuevo, usa Install package from tarball y elige ese archivo.
   - Comprueba que el paquete compila y que el paquete no incluye los tests.
   - Abre la documentación (README) desde el Package Manager.

6. **Versiones de Unity**: repite los pasos básicos (compilar, crear un edificio, hornear y jugar) en Unity 2022.3 y en una versión 6.4 o posterior.
