# Práctica 4 enemigos

Proyecto Unity 6000.6.4f1. Escena del juego: `Assets/Scenes/nivel1.unity`.

## Jugar

Abre `nivel1` y pulsa **Play**. Usa **A/D** o las **flechas** para caminar y
**Espacio** para saltar. Recoge los cinco alimentos y evita tocar los enemigos.
El contacto con cualquiera de ellos vuelve a cargar el nivel: reaparecen los
alimentos y el contador regresa a `Objetos: 0 / 5`.

## Los dos enemigos

La consigna solicita un enemigo simple y otro complejo sin fijar sus movimientos.
En esta implementación se distinguen así:

| Objeto en Hierarchy | Comportamiento | Configuración inicial |
| --- | --- | --- |
| `Enemies/EnemigoSimple` | Slime verde que patrulla de un lado a otro sobre el suelo. | Velocidad 1.5; distancia de patrulla 2.2 a cada lado del punto inicial. |
| `Enemies/EnemigoComplejo` | Mariquita que patrulla la tercera plataforma y persigue al jugador cercano a una altura similar. Al perderlo, continúa su patrulla. | Velocidad 1.2; persecución 2.4; distancia de patrulla 2.3; detección horizontal 4.5 y tolerancia vertical 0.9. |

Ambos respetan sus límites de recorrido incluso al perseguir. La velocidad y las
distancias se pueden cambiar en **Inspector**, en el script del enemigo. Las
distancias de patrulla deben mantenerse dentro de la superficie que los sostiene.
El complejo usa la referencia **Jugador** y **Sprite Mira Derecha** desactivado,
porque el dibujo original de la mariquita mira a la izquierda.

Los objetos se crearon mediante **GameObject → 2D Object → Sprites → Square** y
después recibieron sus sprites. Ambos tienen **Rigidbody2D Dynamic**, gravedad 2,
rotación bloqueada y **BoxCollider2D** sólido, con **Is Trigger** desactivado.

## Etiqueta capa y colisiones

- **Tag:** `Enemy`.
- **Layer:** `Enemies`, en el índice 9.
- En **Edit → Project Settings → Physics 2D → Layer Collision Matrix**,
  únicamente está desactivada la pareja **Enemies × Enemies**.
- Los enemigos mantienen sus contactos con el jugador, el suelo y las plataformas.
- Los alimentos conservan su tag `Collectible`, capa `Collectibles` y triggers.

## Código y animaciones

| Archivo | Funciones principales |
| --- | --- |
| `Assets/Scripts/SimpleEnemy.cs` | `Awake` prepara el recorrido; `FixedUpdate` patrulla y orienta el sprite. |
| `Assets/Scripts/ComplexEnemy.cs` | `Awake` prepara el recorrido y el objetivo; `JugadorDentroDelRango` comprueba distancia y altura; `FixedUpdate` elige patrulla o persecución. |
| `Assets/Scripts/MovimientoJugador.cs` | `OnCollisionEnter2D` reconoce tag y capa del enemigo y recarga la escena. `OnTriggerEnter2D` conserva la recolección de alimentos. |

Los cuatro sprites están en `Assets/Sprites/Enemigos`. Cada enemigo alterna dos
cuadros mediante un clip con **Loop Time** activado, guardado junto a su controlador
en `Assets/Animaciones/Enemigos`.

Para verlos: selecciona un enemigo en **Hierarchy**, abre
**Window → Animation → Animation** para sus cuadros y
**Window → Animation → Animator** para su controlador. La animación cambia el
dibujo; el Rigidbody2D realiza el desplazamiento.

## Comprobaciones

Con Play detenido, **Práctica 4 → Validar enemigos** comprueba la configuración,
los clips de dos cuadros y la matriz de colisiones. La herramienta conserva las
escenas que ya estaban abiertas.

`Assets/Editor/ValidarEnemigosEnJuego.cs` ejecuta una prueba en una instancia
independiente con `-batchmode -executeMethod ValidarEnemigosEnJuego.Run`, sin
`-quit`. Comprueba patrulla, persecución, límites y dos recargas reales después de
recoger un alimento. El resultado queda en `Logs/enemigos-play.json`.

Los validadores de movimiento y coleccionables anteriores se conservan para
comprobar que esa base sigue funcionando.

Validación local del 13 de noviembre de 2026 con Unity 6000.6.4f1:

| Comprobación | Resultado |
| --- | --- |
| Configuración de enemigos y matriz de colisiones | 559 comprobaciones sin errores. |
| Movimiento animaciones y física del jugador | 144 comprobaciones sin errores. |
| Configuración y lógica de coleccionables sobre copias | 83 comprobaciones sin errores. |
| Recolección de los cinco alimentos con física real y enemigos activos | 28 comprobaciones sin errores. |
| Enemigos en Play y restauración del nivel | 41 comprobaciones sin errores y dos recargas reales. |

Se revisaron las capturas de cámara `Logs/enemigos-inicio.png` y
`Logs/enemigos-coleccionables-inicio.png`. La herramienta de captura desactiva el SRP Batcher
solo mientras dibuja su imagen y restaura el valor al terminar; no cambia la
configuración gráfica del proyecto.

## Sprites y licencia

Las imágenes proceden de **Platformer Art more enemies and animations**, publicado
por Kenney Vleugels bajo **CC0**:

https://opengameart.org/content/platformer-art-more-animations-and-enemies

La licencia original y la correspondencia de nombres se conservan en
`Assets/Sprites/Enemigos/Kenney-License.txt` y `FUENTE-Y-LICENCIA.txt`.
