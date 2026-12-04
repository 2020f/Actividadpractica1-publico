# Mundo 2 Noche de Cenizas

Sobrevive a un bosque nocturno de tonos rojos, reúne **al menos 12 de los 24 alimentos** y llega a la **cabaña del amanecer**. El recorrido combina enemigos, respiraderos de fuego, lava y plataformas móviles.

## Abrir la escena

1. En Unity, detén **Play** antes de cambiar de mundo.
2. Selecciona **Mundos → 2 - Noche de Cenizas** en el menú superior.
3. También puedes abrir `Assets/Scenes/NocheDeCenizas.unity` desde **Project**.
4. Pulsa **Play** y haz clic dentro de **Game** para usar el teclado.

El menú **Mundos → 1 - Bosque del Hambre** permite abrir el primer mundo con Play detenido.

## Pasar de un mundo a otro

- En **Bosque del Hambre**, reúne **al menos 8 alimentos** y entra en el refugio del **extremo derecho**. Aparece un aviso durante **1.25 segundos** y el juego carga automáticamente **Noche de Cenizas**, sin pulsar N ni otra tecla.
- En **Noche de Cenizas**, pulsa **Esc** y después **B** para regresar al bosque. B también está disponible después de ganar.
- B no cambia de mundo mientras juegas sin pausa. El cruce automático desde el bosque requiere cumplir su objetivo y llegar al refugio.
- Cada cambio carga la escena de destino desde el inicio; los alimentos y el campamento de un mundo no se transfieren al otro.

## Controles

| Tecla | Acción |
| --- | --- |
| **A / D** o **flechas izquierda / derecha** | Caminar. |
| **Espacio** | Saltar estando apoyado en el suelo o una plataforma. |
| **Shift** y una dirección | Correr si tienes más de **15 de energía**. |
| **R** durante la partida sin pausa | Volver al campamento conservando los alimentos recogidos. |
| **R** después de ganar | Reiniciar Noche de Cenizas desde cero. |
| **Esc** | Pausar o continuar. |
| **B** durante la pausa o después de ganar | Volver al Bosque del Hambre. |

## Energía y enemigos

- Empiezas con **100 de energía** y **3 segundos de gracia** antes del consumo de hambre.
- El hambre consume **3 puntos por segundo**. Corriendo mientras te desplazas consume **4.8 por segundo**, un multiplicador de **1.6**.
- Los alimentos recuperan entre **12 y 30 puntos**, según el alimento, sin superar 100.
- Hay **12 enemigos animados**: **6 simples** que patrullan y **6 complejos** que pueden perseguirte dentro de su rango.
- Cada golpe de enemigo resta **30 de energía** y empuja al personaje.
- Después de recibir daño tienes **1.2 segundos de invulnerabilidad**. Enemigos, fuego y lava comparten esa protección.
- Pausar o ganar detiene el consumo de hambre.

## Respiraderos y lava

Hay **7 respiraderos**. Cada uno repite este ciclo y tiene su propio desfase:

| Fase | Duración | Qué sucede |
| --- | --- | --- |
| **Advertencia** | **0.9 segundos** | Aparece un indicador naranja intermitente y una llama tenue. El respiradero todavía no causa daño. |
| **Encendido** | **1.7 segundos** | La llamarada está activa y puede restar **30 de energía**. |
| **Apagado** | **1.7 segundos** | El respiradero deja de causar daño y permite cruzar. |

Espera la fase apagada antes de pasar. Los ciclos conservan su fase durante la pausa.

Las **3 lagunas de lava** son peligros permanentes y causan **36 de daño**. Usa las plataformas para atravesarlas. Permanecer dentro de un peligro activo puede causar otro golpe al terminar la invulnerabilidad.

## Plataformas y campamentos

Las **3 plataformas móviles** completan su recorrido de ida y vuelta en **4.4**, **4.75** y **5.1 segundos**. Espera a que se acerquen y salta sobre ellas para cruzar las lagunas.

Hay **4 campamentos**. Toca una bandera nueva para guardar un punto más avanzado y recuperar al menos **85 de energía**, sin reducirla si ya tienes más.

Si caes, te quedas sin energía o pulsas R mientras juegas:

- Vuelves al campamento guardado; antes del primero vuelves al inicio.
- Reapareces con **75 de energía**, **3 segundos de gracia** y **1.2 segundos de invulnerabilidad**.
- Conservas los alimentos recogidos y su contador; los alimentos ya retirados no reaparecen.

## Llegar al amanecer

Reúne 12 alimentos o más y entra en la cabaña del final. La victoria detiene el hambre. Después puedes pulsar R para repetir el desafío o B para volver al bosque.

## Archivos y recursos visuales

| Archivo | Responsabilidad |
| --- | --- |
| `AbrirMundos.cs` / `ProgresionMundos.cs` | Menú del editor, cruce automático al segundo mundo y regreso con B. |
| `SupervivenciaJugador.cs` | Energía, golpes, invulnerabilidad, campamentos, pausa y victoria. |
| `FuegoCiclico2D.cs` / `PeligroTermico2D.cs` | Señales, ciclos y daño del fuego y la lava. |
| `PlataformaMovil2D.cs` | Movimiento de las plataformas y transporte del jugador. |
| `FuegoVisual2D.cs` / `NocheAmbiental2D.cs` | Llamas, halo rojo, brasas y estrellas mediante mallas reutilizadas. |
| `FuegoVertex.shader` | Shader local `Juego/FuegoVertex`, que dibuja los colores y la transparencia de esas mallas. |

La luna roja y los efectos de fuego se construyen con geometría local. Los tiles, árboles, alimentos y enemigos reutilizan los recursos de **Kenney**, con sus licencias **CC0** conservadas en `Assets/ArteBosque` y las carpetas de recursos correspondientes.

Créditos: [Platformer Art Complete Pack](https://opengameart.org/content/platformer-art-complete-pack-often-updated), [Background Elements](https://kenney.nl/assets/background-elements) y [More animations and enemies](https://opengameart.org/content/platformer-art-more-animations-and-enemies). Licencia: [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/).

## Verificación de esta actualización

- Pasaron 671 comprobaciones de configuración y 48 de juego del Mundo 2.
- Pasaron 42 comprobaciones del recorrido entre mundos. Con siete alimentos el refugio siguió cerrado. Con ocho, el contacto con la entrada cargó el Mundo 2 automáticamente. Al ganar en la noche, B permitió regresar al bosque.
- Otras 26 comprobaciones cubrieron el recorrido con regreso desde la pausa. Ambas pruebas registraron dos cargas de escena, una de ida y otra de vuelta.
- Pasaron las 55 comprobaciones de juego del Mundo 1.
- Se comprobó el apoyo y transporte sobre plataformas, el salto, el fuego encendido y apagado, la invulnerabilidad, la energía, la recolección y la victoria.
- Entorno: Unity 6000.6.4f1; física automática y teclado virtual. El verificador fija temporalmente 1/60 por cuadro y restaura los ajustes. Burst se desactiva solo en estas ejecuciones para evitar el fallo de su compilador observado anteriormente.
