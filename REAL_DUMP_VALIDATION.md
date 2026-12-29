# Validación contra dumps reales

Última validación: 28 de diciembre de 2026.

## Condiciones de entrada

Cada juego debe estar extraído en una carpeta propia, con esta estructura mínima:

```text
X-extracted/
├── RomFS/
├── ExeFS/
│   └── .code.bin
└── exheader.bin
```

El workspace debe provenir de un dump completo y desencriptado. La aplicación detecta automáticamente el juego mediante `exheader.bin`; no se debe cambiar manualmente el `titleId`.

La herramienta de extracción también acepta un CIA desencriptado y completo. En ese caso toma el primer contenido NCCH y genera el mismo workspace; un CIA retail/encriptado no es una entrada válida para este flujo.

Para Gen. VI, `.code.bin` puede conservarse comprimido con BLZ dentro del workspace. Los módulos que lo necesitan lo normalizan en memoria y generan una copia descomprimida y alineada a `0x200` en la salida. El origen no se modifica.

## Procedimiento manual

1. Ejecutar la aplicación y abrir **Workspace**.
2. Seleccionar `~/Proyectos/3DS-dumps/X-extracted`, `~/Proyectos/3DS-dumps/OR-extracted` o `~/Proyectos/3DS-dumps/UM-extracted`.
3. Confirmar que la interfaz muestra `XY` u `ORAS` y que el workspace es válido.
4. Entrar a cada editor habilitado, abrir su tabla y comprobar que aparecen datos reales. En OWSE, cargar X/ORAS, abrir una zona con entidades y confirmar muebles, NPC, warps y triggers; verificar la grilla `mapGR` y la matriz `MM`, abrir también un script Gen. VI y comprobar sus instrucciones hexadecimales. En UM, abrir un grupo `ZS` o `ZI`, comprobar sus instrucciones, el mapa padre y las posiciones `EP`, todos los bloques `EM` interpretables, `EB` tipo 2/11, `ES` tipo 4, `EA` tipos 5/6 y `ET` tipos 7/9 de la zona. En la muestra europea, el mundo 000 tiene tres bloques `EM` y el segundo contiene registros tipo 3. Exportar una modificación conservando la cantidad de valores y probar **Exportar ED crudo** para generar el contenedor, sus bloques, subentradas y `manifest.json`.
5. Elegir una carpeta de salida nueva y exportar. No usar como salida la carpeta del dump.
6. Aplicar el ZIP generado como LayeredFS y conservar el workspace original como respaldo.

## Resultado esperado

Una exportación correcta genera un ZIP `*-LayeredFS.zip` y enumera los archivos modificados. Según el editor, los cambios esperados son:

| Editor | Archivos de salida esperados (bajo `luma/titles/<TITLE-ID>/`) |
| --- | --- |
| Type Chart | `romfs/DllBattle.cro`, `romfs/.crr/static.crr` (Gen. VI) o `code.bin` (Gen. VII) |
| Starters | `romfs/DllPoke3Select.cro`, `romfs/DllField.cro`, `romfs/.crr/static.crr` |
| Poké Mart Gen. VI | `code.bin` (`luma/titles/<TITLE-ID>/code.bin`) |
| TMs/HMs | `code.bin` (`luma/titles/<TITLE-ID>/code.bin`) |
| Shiny Rate Gen. VI/VII | `code.bin` (`luma/titles/<TITLE-ID>/code.bin`) |
| Static Encounters Gen. VI | `romfs/DllField.cro`, `romfs/.crr/static.crr` |
| Gift Pokémon Gen. VI | `romfs/DllField.cro`, `romfs/.crr/static.crr` |
| OWSE Gen. VI | GARC `encdata` (`ZO`) |
| OWSE mapa Gen. VI | GARCs `mapGR` y `mapMatrix` |
| OWSE script Gen. VI | GARC `encdata` (`ZO`) |
| OWSE script Gen. VII | GARC `encdata` (`ZS`/`ZI`) |
| OWSE metadatos de zona Gen. VII | GARC `zonedata` (mapa padre) |
| OWSE entidades Gen. VII | GARC `encdata` (`ED`, posiciones `EP`/`EM`/`EI`/`PR`/`EB`/`ES`/`EA`/`ET`) |
| OWSE ED crudo Gen. VII | Carpeta de diagnóstico con `ed.bin`, bloques/subentradas y `manifest.json`; no es un parche |
| Static Encounters Gen. VII | GARC `encounterstatic` |

## Prueba realizada

### Muestra retail de Ultra Sun (Europa)

La muestra NoCrypto aportada para este trabajo se inspeccionó en modo de solo lectura. Se leyó directamente desde el RomFS el GARC `a/0/8/2` (`encdata`) y se trabajó con una copia temporal, sin extraer ni modificar la ROM completa. El GARC contiene 3.696 archivos en 336 grupos de 11.

- `EM` tipo 3: 309 subentradas de 269 mundos y 678 registros declarados; las 309 pasaron la validación de rango del stride `0x58`, marcador `3` y puntero de payload. No hubo diagnósticos estructurales.
- `ES` tipo 0: 149 subentradas con 400 descriptores; las 149 tablas de segmentos pasaron validación de límites y orden.
- `ES` tipo 4: 311 subentradas y 1.427 registros; las 311 pasaron la validación de stride `0x38`, marcador `4` y rangos.
- Variantes ES restantes: 56 entradas de cuatro bytes con contador cero y 200 entradas vacías; no apareció otra variante corta.
- `PR` tipo 364: un caso, en el mundo 284, con una entrada de `0x21C` bytes, dos registros `0x34` marcados `364`/`365`, posiciones XYZ en `0x08` y `0x3C` y tres offsets internos ordenados por registro hacia una cola raw desde `0x6C`. El orden se reinicia en el segundo registro. El lector del editor devolvió las dos posiciones sin diagnósticos. La edición modifica solo los doce bytes XYZ de cada registro y conserva la cola; falta validar el comportamiento del cambio en juego.

Estos resultados permiten editar EM tipo 3 y PR tipo 364 bajo sus perfiles estructurales estrictos. La inspección confirma el formato de esta muestra retail, pero no prueba el efecto de cada cambio en una partida ni cubre todas las regiones/versiones.

Se consultaron los módulos de lectura de los tres workspaces reales y todos respondieron correctamente:

- `X-extracted`: detectado como `XY`, Title ID `0004000000055D00`.
- `OR-extracted`: detectado como `ORAS`, Title ID `000400000011C400`.
- `UM-extracted`: detectado como `USUM`; OWSE Gen. VII leyó grupos `ZS`/`ZI` y su editor de instrucciones quedó habilitado para exportar cambios con cantidad fija.
- La extracción retail de Ultra Sun Europa guarda el ejecutable ExeFS como `.code.bin`. La inspección del workspace ahora reconoce esa entrada oculta y detecta también `icon.bin` SMDH: la lectura del icono pasó y las funciones ExeFS dejaron de aparecer como ausentes.
- Type Chart Gen. VII sobre esa muestra: se leyó la matriz real, se cambió una celda y se generó un ZIP LayeredFS con `exefs/.code.bin` (5.914.624 bytes); al aplicar el archivo temporalmente al workspace extraído, la lectura confirmó la celda cambiada. El empaquetado/desempaquetado ExeFS también conservó el nombre `.code.bin` y su contenido byte a byte. El hash del `.code.bin` del workspace quedó igual tras ambas comprobaciones; salida en `/private/tmp/pk3ds-usum-dotcode-export/`.
- Los tres workspaces reales tenían un archivo de GARC menos que el conteo histórico: XY 270/271, ORAS 298/299 y USUM 332/333. Faltaban respectivamente los archivos `007`, `008` y `094`, que no son necesarios para los módulos validados. La detección conserva el conteo exacto como primera opción y acepta un archivo faltante cuando los GARCs distintivos de esa versión están presentes; una prueba sintética cubre este caso. Los workspaces originales ahora se detectan directamente, sin archivos de relleno ni `titleId` manual.
- Randomizador combinado contra dumps reales, ejecutado directamente sobre las rutas originales: X, ORAS y UM completaron en una sola exportación Personal Stats, Level Up Moves, Egg Moves, Move Stats, Evolutions, encuentros salvajes y equipos de entrenadores, con opciones avanzadas de cada generación. Cada ZIP contenía los ocho GARCs declarados como modificados y cada entrada difería byte a byte del GARC de origen. Las salidas de esta ejecución están en las subcarpetas `x`, `oras` y `um` de `/var/folders/8y/tmc6mprj66s_w9qhkq83d4zw0000gn/T/pk3ds-randomizer-validation-y8jlrqq3/direct/`.
- Durante esa ejecución, el encuentro salvaje ORAS reveló que las áreas están en las entradas comprimidas `0–535` de `encdata`; la tabla de nombres está en `536` y la copia de encuentros en `537`. Se corrigió la selección de entradas y se preserva la compresión LZSS al guardar. El catálogo real detectó 536 áreas, 150 con encuentros; el GARC del ZIP modificó esas 150 áreas y, al desempaquetarlo, las 150 tablas coincidieron con su copia empaquetada. Una prueba de regresión reproduce el layout comprimido y comprueba también la exportación de un área individual.
- Hashes de origen antes/después: coincidieron los 23 GARCs comparados directamente; el `encdata` UM usado por el export (`a/0/8/2`) conservó el SHA-256 ya registrado en esta validación, `863dc9d22132369e1f09c2bdd76996d625d11b38cf6c9a894cacd4c30af786d7`.
- Randomizador de equipos contra dumps reales: X y UM ejecutaron correctamente la capa de clases/composición, generando ZIPs LayeredFS nuevos con `trdata` + `trpoke` (`a/0/3/8` + `a/0/4/0` en X; `a/1/0/6` + `a/1/0/7` en UM). Las salidas de smoke test quedaron en `/private/tmp/pk3ds-real-smoke-x-0818/` y `/private/tmp/pk3ds-real-smoke-um-0818/`; no se escribió dentro de los workspaces originales.
- Randomizador de equipos contra dumps reales (IVs/evolución final): X y UM volvieron a generar correctamente una salida usando IVs máximos y evolución final desde nivel 1. Las salidas quedaron en `/private/tmp/pk3ds-real-smoke-x-0818-next/` y `/private/tmp/pk3ds-real-smoke-um-0818-next/`, con los dos GARCs de entrenadores modificados en cada juego; no se escribió dentro de los workspaces originales.
- Premios de entrenadores Gen. VI contra dump real: X generó correctamente un ZIP con `trdata` + `trpoke` usando una probabilidad de premio del 100%; la salida quedó en `/private/tmp/pk3ds-real-smoke-x-0818-prizes/` y el origen no se modificó.
- Equipos importantes Gen. VII contra dump real: UM generó correctamente un ZIP con `trdata` + `trpoke` activando el relleno de equipos importantes hasta seis Pokémon; la salida quedó en `/private/tmp/pk3ds-real-smoke-um-0818-important/` y el origen no se modificó.
- Ataques potentes contra dump real: UM generó correctamente un ZIP con `trdata` + `trpoke` usando la selección de movimientos de mayor potencia desde nivel 1; la salida quedó en `/private/tmp/pk3ds-real-smoke-um-0818-high-power/` y el origen no se modificó.
- Naturalezas y shiny contra dump real: UM generó correctamente un ZIP con `trdata` + `trpoke` usando naturaleza aleatoria y 100% de probabilidad shiny; la salida quedó en `/private/tmp/pk3ds-real-smoke-um-0818-nature-shiny/` y el origen no se modificó.
- Temas por tipo contra dumps reales: X y UM generaron correctamente un ZIP con `trdata` + `trpoke` usando especies compatibles con el tipo elegido por grupo en Gen. VI y por equipo en Gen. VII. Las salidas quedaron en `/private/tmp/pk3ds-real-smoke-x-0818-type-themes/` y `/private/tmp/pk3ds-real-smoke-um-0818-type-themes/`; los workspaces originales no se modificaron.
- Formas Mega opcionales contra dump real: X aceptó el nuevo campo de randomización y generó correctamente un ZIP con `trdata` + `trpoke` permitiendo formas Mega al asignar formas válidas. La salida quedó en `/private/tmp/pk3ds-real-smoke-x-0818-mega-forms/`; el workspace original no se modificó.
- Temas de gimnasios contra dump real: X aceptó el campo adicional de temas compartidos para entrenadores comunes de gimnasio y generó correctamente un ZIP con `trdata` + `trpoke`; la salida quedó en `/private/tmp/pk3ds-real-smoke-x-0818-gym-themes/` y el workspace original no se modificó.
- OWSE real: X detectó 718 grupos `ZO`, ORAS 1068 grupos y UM 672 grupos `ZS`/`ZI`.
- OWSE entidades Gen. VII: UM abrió la zona 000, expuso los 17 subbloques del contenedor `ED` (`EP`, `EM`, `EB`, `ES`, `EA`, `ET`, `EG`, `EI`, `FS` y `PR`) con sus tamaños y cantidades de entradas, además de las cabeceras estructurales de cada subentrada. El inventario real mostró EM tipo 3 (6+2+1 registros), EA tipo 6 (3+9+1), EI tipo 10 (4+6+3) y FS tipo 12 (4), mientras las variantes vacías también quedaron visibles sin habilitar edición. Leyó 17 posiciones `EP`, 20 posiciones del primer bloque `EM`, 24 posiciones `EB` tipo 2, 37 posiciones `ES` tipo 4, 13 posiciones `EA` tipo 5 y 11 posiciones `ET` tipo 7. La variante `EA` tipo 6 quedó confirmada como una tabla de descriptores con punteros a payloads de `0x30` bytes y posición en `payload + 0x08`; la exportación real del mundo 002 leyó 10 posiciones EA (8 tipo 5 y 2 tipo 6), modificó una coordenada tipo 6 y generó un parche LayeredFS, modificando solo `a/0/8/2`; el hash del origen permaneció `863dc9d22132369e1f09c2bdd76996d625d11b38cf6c9a894cacd4c30af786d7`. La variante `ET` tipo 9 quedó confirmada en lectura contra mundos reales; su tabla variable contiene descriptores absolutos y tablas de puntos XYZ. La muestra europea también confirmó que un mundo puede contener varios bloques `EM`: ahora se leen y exportan los perfiles admitidos de todos ellos, incluido el tipo 3.
- Perfil estructural ED real: UM mundo 000 mostró `EP` stride `0x3C`/offset `0x08`, `EM` tipo 1 stride `0x78`/offset `0x08`, `EB` tipo 2 stride `0x3C`/offset `0x08`, `ES` tipo 4 stride retail `0x38`/offset `0x08`, `EA` tipo 5 stride `0x3C`/offset `0x08`, `EA` tipo 6 con descriptores y payloads de `0x30`/offset `0x08`, `ET` tipo 7 stride `0x54`/offset `0x08`, `ET` tipo 9 con tablas variables de puntos XYZ, `EI` tipo 10 con stride `0x5C`/offset `0x08` y `PR` tipos 203/204 con un vector XYZ único en `0x08`. En la muestra europea se confirmaron además `EM` tipo 3 (`0x58`), `PR` tipo 364 (dos registros `0x34`) y las variantes ES cortas. EM tipo 3, EB tipo 11, EG tipo 8 y PR tipo 364 ya pasaron round-trip LayeredFS; queda validar su comportamiento en juego. La consulta estructural original fue sólo lectura y no modificó el dump.
- Round-trip real de `EI` tipo 10: UM mundo 002 expuso 5 posiciones (4 en una entrada de 372 bytes y 1 en una de 96 bytes). Se incrementó la coordenada X de la primera, la lectura del ZIP confirmó el nuevo valor, se modificó únicamente `a/0/8/2` y el hash SHA-256 del origen permaneció `863dc9d22132369e1f09c2bdd76996d625d11b38cf6c9a894cacd4c30af786d7`. La salida quedó en `/private/tmp/pk3ds-owse-real-ei-validation/pk3ds-mac-owse-gen7-entities-20260818-083921-LayeredFS.zip`.
- Auditoría de `ET` tipo 9 en UM: la lectura real terminó sin diagnósticos en mundos 002, 003, 030, 048, 056, 057, 066, 109, 128, 261 y 277, con 20, 44, 28, 24, 14, 3, 19, 12, 41, 31 y 35 puntos respectivamente. Además, el mundo 002 se exportó modificando una coordenada de una trayectoria; el ZIP `/private/tmp/pk3ds-owse-real-et9-validation/pk3ds-mac-owse-gen7-entities-20260818-075159-LayeredFS.zip` modificó únicamente `a/0/8/2`, la lectura de vuelta confirmó el nuevo valor y el SHA-256 del origen permaneció `863dc9d22132369e1f09c2bdd76996d625d11b38cf6c9a894cacd4c30af786d7`.
- Exportación ED cruda real: UM mundo 000 produjo sin diagnósticos `ed.bin` de 36.356 bytes, 17 bloques y 49 subentradas (67 archivos de diagnóstico contando el contenedor), con `manifest.json`; el origen no se modifica y la salida quedó fuera del workspace en `/private/tmp/pk3ds-owse-real-validation/`.
- Auditoría EM tipo 3 real: la muestra europea confirmó 309 subentradas de 269 mundos y 678 registros con stride fijo `0x58`, marcador `3` y un puntero de payload por registro. Las 309 subentradas pasaron la validación de rangos; la exportación cambia solo XYZ y conserva los campos restantes y los payloads. El mundo 000 tiene tres bloques `EM` separados; el segundo contiene las entradas tipo 3 (6+2+1 posiciones). La lectura y exportación ahora incluyen los bloques repetidos en la clave de cada registro.
- Auditoría de variantes ED restantes: UM contiene 21 entradas `FS` tipo 12; aunque su tamaño superficial coincide con `4 + count × 0x90` para cantidades de 1 a 6, cada grupo contiene subregistros internos variables y los triples XYZ no ocupan un offset único. Las 23 entradas `FS` tipo 13 también varían entre 228 y 880 bytes, y las 149 entradas `ES` tipo 0 varían entre 8 y 17.116 bytes. Se mantienen en diagnóstico/raw para evitar editar bytes anidados por una coincidencia superficial de tamaño.
- Perfil estructural EB tipo 11: el workspace extraído de Ultra Sun cuyo `encdata` coincide con el hash retail documentado contiene 12 subentradas en 12 mundos y 14 registros (once de cantidad 1 y una de cantidad 3). Todas miden exactamente `4 + count × 0x44`, repiten marcador 11 por registro y tienen XYZ finitos dentro de rango en `0x08 + index × 0x44`. El editor sólo modifica esos vectores; un round-trip real en el mundo 004 confirmó la coordenada exportada, que los demás bytes del registro quedaron idénticos y que el único archivo cambiado fue `a/0/8/2`. El hash del `encdata` restaurado quedó igual al original; falta validación en juego.
- Perfil estructural EG tipo 8: 24 subentradas de 22 mundos contienen 116 registros de `0x4C` bytes con marcador 8 y XYZ en `0x08 + index × 0x4C`. Las colas opacas observadas miden 96–1.100 bytes en 20 tamaños distintos. El perfil valida que la tabla completa quepa y que cada marcador/coordenada sea válido; modifica sólo XYZ y preserva la cola. Un round-trip real en el mundo 004 confirmó la coordenada, que el registro y la cola quedaron idénticos salvo el XYZ editado y que el único archivo cambiado fue `a/0/8/2`; el hash del `encdata` restaurado quedó igual al original. Falta validación en juego.
- Round-trip real de `PR`: UM contiene 7 entradas tipo 203 y 3 tipo 204, todas con un único vector XYZ en `0x08`; se modificó una coordenada en los mundos 026 (tipo 203) y 079 (tipo 204), la lectura de vuelta confirmó ambos valores, el payload posterior permaneció byte a byte igual, se modificó únicamente `a/0/8/2` y el hash SHA-256 del origen permaneció `863dc9d22132369e1f09c2bdd76996d625d11b38cf6c9a894cacd4c30af786d7`. La muestra europea contiene un `PR` tipo 364 con dos vectores y offsets anidados; el round-trip se completó en el mundo 284: la lectura confirmó las coordenadas exportadas, los registros y su cola quedaron idénticos salvo el campo XYZ editado, se modificó únicamente `a/0/8/2` y el hash del `encdata` restaurado quedó igual al original.
- Round-trip real de EM tipo 3: en el mundo 000 de Ultra Sun Europa se incrementó X del primer registro tipo 3. El ZIP LayeredFS cambió sólo `a/0/8/2`; al reabrirlo se leyó el nuevo valor y la comparación del registro confirmó que sólo cambió el campo XYZ, conservando marcador, puntero y payload. El hash SHA-256 del `encdata` del workspace de análisis, restaurado tras la comprobación, quedó `863dc9d22132369e1f09c2bdd76996d625d11b38cf6c9a894cacd4c30af786d7`.
- Passthrough real de ES corto: el mundo 284 contiene una entrada ES de cuatro bytes con contador cero y sin marcador. Permaneció idéntica durante la exportación PR tipo 364.
- GARC Shuffler real: X `RomFS/a/0/0/0` generó `/private/tmp/pk3ds-garc-real-shuffle.garc` con semilla `23`; detectó 6 entradas, cambió 4 referencias FATB y conservó el FIMB completo byte a byte. El origen mantuvo SHA-256 `2bec71b25beb14c75378d226ee0cc6575d44edb53a405c59bc07d07b65da21b4` y la copia quedó en `6198bed6b0d3c7bd4355147208c903c33a8ba70b85c8692be1214fae0257c5b8`.
- Desempaquetado automático real: X `RomFS/a/0/0/0` fue detectado como `GARC` sin usar su extensión, generó `/private/tmp/pk3ds-auto-real-validation-20260818` con 6 archivos y 49.716 bytes usando `skipDecompression=true`; el origen conservó SHA-256 `2bec71b25beb14c75378d226ee0cc6575d44edb53a405c59bc07d07b65da21b4`.
- Empaquetado automático real: las seis entradas anteriores se copiaron a la carpeta con sufijo `_g` `/private/tmp/pk3ds-auto-real-validation-20260818_g`; se detectó GARC, se generó `/private/tmp/pk3ds-auto-real-validation-20260818-repacked.garc` con 6 archivos y 49.920 bytes, y al desempaquetarlo de nuevo a `/private/tmp/pk3ds-auto-real-validation-20260818-roundtrip` las seis entradas coincidieron byte a byte con la extracción original.
- CRO/CRR real: X revisó 133 CRO de la raíz y `RomFS/.crr/static.crr`; los 133 hashes internos y las 133 entradas del CRR ya estaban correctos (`rehashedCros=0`, `crrChanged=false`). Generó correctamente el ZIP vacío `/private/tmp/pk3ds-crr-real-validation/pk3ds-mac-crr-20260818-035334-LayeredFS.zip` con el árbol LayeredFS, sin modificar el origen.
- OWSE script Gen. VII: UM abrió el grupo `ZS` del mundo 000 con 2443 instrucciones, exportó `/private/tmp/pk3ds-owse-real-gen7-script-validation-20260817/pk3DS-mac-owse-gen7-script-20260817-185750-LayeredFS.zip` y modificó solo `a/0/8/2`; el hash del origen permaneció `863dc9d22132369e1f09c2bdd76996d625d11b38cf6c9a894cacd4c30af786d7`, mientras el archivo del ZIP quedó con hash `c0076e583d094512c3c354b814ca53e284bd049cb45479e6bc34f359eb995c33`.
- OWSE metadatos Gen. VII: UM exportó el `ParentMap` de la zona 000 a `/private/tmp/pk3ds-owse-real-gen7-zone-validation-20260817/pk3ds-mac-owse-gen7-zone-20260817-190332-LayeredFS.zip`, modificando solo `a/0/7/7`; el hash del origen permaneció `66f9e6642adb34cf5f8ce512d035f843c899e843759fe470515a99ddfb31c279`, mientras el archivo del ZIP quedó con hash `eee17987ec78c7271635ce48a35c29fecaabc4935f50457d31baafa67a9872bd`.
- Static Encounters Gen. VII: UM abrió el encuentro fijo 000, expuso los campos avanzados y exportó cambios de shiny/mapa/aliados a `/private/tmp/pk3ds-static-real-validation-20260817/pk3ds-mac-static-20260817-191359-LayeredFS.zip`, modificando solo `a/1/5/9`; el hash del origen permaneció `1e9dbda36e2fee0fcc7cddacb6fa3f0ab69d713513915c81b00d503a06ef501a`, mientras el archivo del ZIP quedó con hash `c40c04acb77ca22b4845c8221da5b76f1f00f7341705908f198fcafe76ba36f4`.
- OWSE Gen. VI: la zona 001 de X se leyó con 5 muebles, 7 NPC, 1 warp y 4 triggers; se exportaron entidades y metadatos (matriz/clima) a parches reales en `/private/tmp` y el hash del `encdata` original permaneció igual.
- OWSE scripts Gen. VI: el script 001 de X se leyó con 76 instrucciones, se modificó una instrucción y se generó `/private/tmp/pk3ds-owse-real-script-validation/pk3DS-mac-owse-gen6-script-20260817-181859-LayeredFS.zip`; el archivo fuente `a/0/1/2` conservó el hash SHA-256 `dc0b7a0dd2764480eaebd4c1c057d1fa8e268ccdf8953945713bb091925190d2`.
- OWSE mapas Gen. VI: X y ORAS expusieron grillas `mapGR` de 40×40; X se exportó modificando una celda a `/private/tmp/pk3ds-owse-real-map-validation-20260817/pk3ds-mac-owse-gen6-map-20260817-183947-LayeredFS.zip`, con solo `a/0/4/1` modificado y hash fuente `ab5acd0599c1d31ef03f1fcdf2149127812272cc2c8f53497948ffa1fe513e8b` sin cambios. La matriz `MM` real de la zona 000 también quedó validada en ambos juegos: X leyó `mapMatrix` 009 y ORAS `mapMatrix` 000, ambas de 1×1; se modificó una entrada en cada una, se generaron `/private/tmp/pk3ds-real-map-roundtrip-x/pk3ds-mac-owse-gen6-map-20260818-081016-LayeredFS.zip` y `/private/tmp/pk3ds-real-map-roundtrip-oras/pk3ds-mac-owse-gen6-map-20260818-081017-LayeredFS.zip`, cada uno con un único archivo cambiado (`a/0/4/2` y `a/0/4/0`), el valor exportado volvió a leerse correctamente y el hash del origen permaneció igual.
- 21 catálogos/tablas por juego: lectura correcta.
- 6 exportaciones por juego: ZIP LayeredFS generado correctamente.
- Los hashes SHA-256 de `.code.bin`, `DllBattle.cro` y `DllPoke3Select.cro` del origen permanecieron iguales antes y después.
- Reconstrucción `.3ds` desde ambos workspaces: correcta; la cabecera `NCSD` apareció en `0x100`.
- Tamaños reconstruidos: X `1.801.068.544` bytes; ORAS `1.890.316.288` bytes.
- Conversión CIA desde ambos workspaces mediante el `makerom` arm64 incluido: HTTP 200 y archivos generados correctamente.
- Tamaños CIA generados: X `1.801.081.792` bytes; ORAS `1.890.329.536` bytes.
- Los CIA nuevos se generan sin cifrado de contenido (`EnableCrypt: false`) y la ROM intermedia marca el NCCH con `NoCrypto`; `makerom -ciatocci` volvió a leer correctamente el CIA de X.
- Validación del 27 de diciembre de 2026:
  - **Tutores Gen. VI (`TutorGen6Editor` / `WorkspaceInspector`)** contra `X-extracted` y `OR-extracted`: en Pokémon X la firma `VanillaSignature` produjo un falso positivo en el offset `0x45213f`, leyendo basura de memoria como Move IDs (riesgo de corrupción en `code.bin`). En Omega Ruby resolvió con exactitud en `0x4960f8` y el export generó un diff exacto de 2 bytes en `luma/titles/000400000011C400/exefs/.code.bin`. Con base en esto se restringió el editor exclusivamente a **OR/AS** (en paridad total con WinForms), se añadió validación de rango de Move IDs y se actualizó la UI web a `Move Tutors OR/AS`.
  - **Parche de redirección (`rom2:`)** contra `X-extracted`, `OR-extracted` y `UM-extracted`: la inspección binaria confirmó que los dumps base retail v1.0 no contienen `rom2:` (esa cadena solo está presente en el `.code.bin` de actualizaciones oficiales `update CIA v1.x`). `ProjectTools.CreateRedirectPatch` rechaza correctamente dumps base v1.0 e informa explícitamente este requisito.
  - **`RebuildCia` (trimmed) + round-trip `makerom -ciatocci`**: revalidado contra `X-extracted` manteniendo intactos todos los hashes SHA-256 del workspace de origen.

También se comprobó específicamente el caso que motivó esta validación: los `.code.bin` reales estaban comprimidos y no tenían tamaño múltiplo de `0x200`; Poké Mart y TMs/HMs exportaron correctamente su copia normalizada sin exigir una conversión manual.

### Comparación byte a byte Windows vs macOS (27 de diciembre de 2026)

Se ejecutó una comparación directa entre Windows 11 (`ctr-win2`, `.NET 10.0.405`, `pk3DS.slnx` + `pk3DS.WinForms` y `pk3DS.Core` en `net10.0-windows` compilados con 0 errores) y macOS (`net10.0` / `pk3DS.Editors`) sobre el dump real `X-extracted` usando la misma semilla (`Seed = 123456`). Durante la validación cruzada se corrigió además la normalización de separadores de ruta (`\` → `/`) en `OverworldEditor.cs` y se excluyeron los archivos sidecar AppleDouble (`._*.cro`) en `RebuildCrrIfPresent` / `ProjectTools.RebuildCrr`.

Resultado global: **17 / 17 artefactos 100% idénticos byte a byte** entre Windows y macOS.

#### Comparación A — Randomizador combinado (`Seed = 123456`, `X-extracted`, 8/8 GARCs idénticos)

| Archivo | Módulo | Tamaño (bytes) | SHA-256 (Windows = macOS) |
| --- | --- | ---: | --- |
| `romfs/a/0/1/2` | Wild | 865.160 | `664a570f955d58c2a1183047c43014b2a4a47dd387eb0f19d4a1030535877683` |
| `romfs/a/0/3/8` | Trainers (`trdata`) | 31.460 | `a5c622ee73393fae390bb5f58f1f6459a3df8cdc238b857bc5a21e06cb648b81` |
| `romfs/a/0/4/0` | Trainers (`trpoke`) | 56.772 | `00c15e9837a689ebc93cc5353c8430fd66d0d45947739b074687b37e8f53ccb3` |
| `romfs/a/2/1/2` | Moves | 34.672 | `68378812fac7a3688e22c4ca75af7d2ec272d16999df83f69856cb90bfb19267` |
| `romfs/a/2/1/3` | Egg Moves | 43.384 | `0693d0a9a6e73315e1d5ea9feb5f3d61099e47f46700c4d9ac818d8fa6a3b4a9` |
| `romfs/a/2/1/4` | Level-Up | 99.140 | `ae88ed8c4808ecab4328b7337f2891866b150156ce29a3bede845a9df0b19a13` |
| `romfs/a/2/1/5` | Evolutions | 54.396 | `7baa144b5f215fabde1e98b8b943b9afb68e4373467993724361a47ff0a667ca` |
| `romfs/a/2/1/8` | Personal | 118.336 | `afaa18c9bfbf7ecf8957a1f4fab85d55e78d0c2f4089845b86f14bbf31d1da43` |

#### Comparación B — Editores ExeFS y CRO (`X-extracted`, 6/6 archivos idénticos)

| Editor | Archivo | Tamaño (bytes) | SHA-256 (Windows = macOS) |
| --- | --- | ---: | --- |
| `TypeChart` | `romfs/DllBattle.cro` | 1.040.384 | `faba01020419b5fe735e29b065ef2005e63314bd97bb2991169cba1606546908` |
| `TypeChart` | `romfs/.crr/static.crr` | 8.192 | `62b67ac18a8968c94d56d4092b3c00a538c6ad9e6524a04d90929068a685925e` |
| `TmHm` | `exefs/.code.bin` | 5.156.864 | `0f65bbe00def20a368b4033874491076b40b08d840ea2ae11b2813e7622d8b36` |
| `Starters` | `romfs/DllPoke3Select.cro` | 40.960 | `d51abfed613a5cdaffc723a32a5292c757073572bf0f0005dcf0f4701366fedb` |
| `Starters` | `romfs/DllField.cro` | 1.302.528 | `ec06ef5d888030070954cd7298ec891e73c720c03ab10c45747e704f9e579b38` |
| `Starters` | `romfs/.crr/static.crr` | 8.192 | `b5bf888742882905da0797ce6d8731e583093a962ae32c79bab69095d6ffdb88` |

#### Comparación C — Motor `pk3DS.Core` (`net10.0-windows`, usado por `pk3DS.WinForms`) vs macOS (`net10.0` / `pk3DS.Editors`, 3/3 artefactos idénticos)

- `a/2/1/8` (`PersonalRandomizer`): 100% idéntico byte a byte.
- `a/2/1/4` (`LearnsetRandomizer`): 100% idéntico byte a byte.
- `moverandomizer_721x4.bin` (`MoveRandomizer` 721×4): 100% idéntico byte a byte (`02e9cd45159c0cc76f7935741e0385420c4d715fd3085ad0e5322336450d56c5`).

### Validación en consola Nintendo 3DS física (28 de diciembre de 2026, Luma3DS v13.4)

Se validó la carga real de parches LayeredFS en una consola **Nintendo 3DS física** con **Luma3DS v13.4** (`enable_game_patching = 1`) ejecutando **Pokémon X** (`0004000000055D00`).

#### Fixes críticos detectados y corregidos durante la prueba en hardware real

1. **Ruta Luma3DS de `code.bin` (`EditorSession.cs`)**: en Luma3DS real, el reemplazo de código ejecutable debe ubicarse directamente en `luma/titles/<TITLE-ID>/code.bin` (sin subcarpeta `exefs/` ni punto inicial `.code.bin`). Se corrigieron `EditorSession.ExportExeFs` y `CreateLayeredFsArchive` para emitir `luma/titles/<TITLE-ID>/code.bin` y `changedFiles: ["code.bin"]`.
2. **`encdata` LZSS e índices en X/Y (`WildGen6Editor.cs`)**: en Pokémon X (`a/0/1/2`), las 360 áreas (`0..359`) están comprimidas con LZSS y `zonedata` ocupa el último índice (`360`). `WildGen6Archive` abría X/Y con `GetGARCData` y asumía `zonedata` en `0`, detectando solo 1/360 áreas. Se unificó `WildGen6Archive` con `GetlzGARCData("encdata")`, `FirstMapFile = 0` y `ZoneDataFileIndex = FileCount - 1` en X/Y, pasando a detectar las **53/360 áreas reales** de Kalos (con nombres reales como `259 · Route 2`) y preservando la compresión LZSS al guardar. La suite de tests se amplió a **353/353 tests** (3 tests nuevos en `XyWildRandomizerTests.cs`).

#### Resultados confirmados en juego real

- **Pokémon X (`0004000000055D00`) — ExeFS (`luma/titles/0004000000055D00/code.bin` — Shiny Rate 100%)**: confirmado en juego real (Fennekin inicial y Staryu salvaje aparecieron Shiny).
- **Pokémon X (`0004000000055D00`) — CRO + CRR (`romfs/DllBattle.cro` + `romfs/.crr/static.crr` — Type Chart Gen. VI)**: confirmado en combate real con Luma3DS v13.4 (Arañazo tipo Normal marcó súper eficaz).
- **Pokémon X (`0004000000055D00`) — RomFS (`romfs/a/0/1/2` — Wild Encounters Randomizer con compresión LZSS)**: confirmado en juego real (Staryu salvaje en Ruta 2 tras el fix de `WildGen6Archive`).
- **Pokémon Ultra Luna (`00040000001B5100`) — RomFS Gen. VII (`romfs/a/0/1/7` — Personal Stats Randomizer)**: confirmado en juego real con Luma3DS v13.4 (tipos randomizados visibles en el resumen del equipo, p. ej. Aegislash Lucha/Hielo).

## Lo que todavía no está validado

La validación del 28 de diciembre de 2026 confirmó en consola Nintendo 3DS física (Luma3DS v13.4) la instalación de ZIPs LayeredFS y el funcionamiento real en juego de los tres tipos de parche en Gen. VI (Pokémon X: ExeFS `code.bin`, CRO + CRR `DllBattle.cro` + `.crr/static.crr`, y RomFS `a/0/1/2` con compresión LZSS) y de RomFS en Gen. VII (Pokémon Ultra Luna: `a/0/1/7` Personal Stats).

Queda como único pendiente menor en hardware real:

- instalación y arranque de un `.cia` reconstruido en una consola física compatible;
- flujo completo de parche de redirección (`rom2:` + `a0/`) con un dump de actualización oficial (`update CIA v1.x`).

> La instalación y apertura del CIA generado se validaron manualmente en Azahar. Esa prueba confirma el formato para el emulador, pero no reemplaza la validación en hardware ni mide el rendimiento de emulación.

> El 20 de octubre de 2026, la imagen retail europea de Ultra Sun (`.3ds`, 4 GiB) abrió en Azahar 2126.0 a 100% de velocidad y 30 FPS. Se tomó el `.code.bin` del ZIP LayeredFS generado por pk3DS y se montó como `load/mods/00040000001B5000/exefs/code.bin`, el reemplazo ExeFS que espera el cargador del emulador. El log confirmó `LoadOverrideExeFSSection` y el reemplazo del ExeFS integrado; el juego llegó a la pantalla inicial de selección de idioma con el mod activo. Se dejó ahí porque el juego avisa que el idioma no puede cambiarse después. Esto valida el montaje del parche y el arranque básico en Azahar, pero no el efecto del Type Chart en combate ni el comportamiento en consola real.

Ante un fallo de consola, conservar el ZIP, el workspace original y el `titleId` usado para poder reproducirlo.

## Conversión CIA con makerom incluido

La primera ejecución contra el workspace real de X confirmó que el binario incluido se detecta y se ejecuta, pero rechazó el `.3ds` reconstruido por las firmas retail del contenido (`AccessDesc Sigcheck Failed`). La conversión ahora usa `-ignoresign`, un RSF temporal con `EnableCrypt: false` y un NCCH marcado `NoCrypto`, porque el workspace contiene ExeFS/RomFS planos después de la extracción. La ejecución completa desde el endpoint terminó correctamente para X y ORAS, el CIA de X pasó una lectura de vuelta con `makerom` y su instalación/apertura se validó manualmente en Azahar. Antes de publicar un CIA nuevo, la aplicación valida su cabecera, los rangos del primer NCCH y la presencia de exheader, ExeFS y RomFS. El constructor también acepta una carpeta de parche de redirección y verifica su manifiesto v2 contra la versión, el Title ID, el `code.bin` y los archivos fuente antes de integrar `.code.bin` y `a0/` en un workspace temporal; como los dumps base retail v1.0 no contienen `rom2:`, el flujo combinado requiere validarse con un dump de actualización oficial (`update CIA v1.x`).

Los CIA generados antes de esta corrección pueden mostrar en Azahar `Blocked unauthorized encrypted CIA installation`; deben descartarse para esta prueba y regenerarse desde la aplicación actualizada.
