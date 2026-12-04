# Bosque del Hambre

Recorre el bosque, reúne **al menos 8 de los 18 alimentos** y entra en la cabaña del refugio, en el **extremo derecho del nivel**, para continuar automáticamente al Mundo 2. Los alimentos recuperan energía y los campamentos guardan tu avance.

## Abrir y jugar

1. Abre el proyecto `Actividadpractica1` en Unity **6000.6.4f1**.
2. En **Project**, abre `Assets/Scenes/BosqueDelHambre.unity`.
3. Pulsa **Play** y haz clic dentro de **Game** para usar el teclado.
4. Avanza hacia la derecha, recoge provisiones y activa las banderas de los campamentos.
5. Con 8 alimentos o más, entra en el refugio del extremo derecho. Aparecerá un aviso durante **1.25 segundos** y se cargará automáticamente **Noche de Cenizas**, sin pulsar otra tecla.

## Controles

| Tecla | Acción |
| --- | --- |
| **A / D** o **flechas izquierda / derecha** | Caminar. |
| **Espacio** | Saltar estando apoyado en el suelo o una plataforma. |
| **Shift** y una dirección | Correr si tienes **más de 15 puntos de energía**. |
| **R** durante la partida | Volver al campamento mientras el juego está sin pausa. |
| **Esc** | Pausar o continuar. |

## Energía y enemigos

- Empiezas con **100 puntos de energía**.
- Hay **3 segundos de gracia** antes de comenzar a consumir energía, tanto al iniciar como al reaparecer.
- Después, el hambre consume **2 puntos por segundo**, incluso si te quedas quieto.
- Correr aumenta la velocidad **1.35 veces**. Mientras corres y te desplazas, el consumo aumenta **1.6 veces**, hasta **3.2 puntos por segundo**. Mantener Shift sin moverte no añade ese gasto.
- Los alimentos recuperan la energía configurada para cada uno, entre **12 y 30 puntos**, sin superar 100. También suman al contador de provisiones.
- Hay **9 enemigos animados**: cuatro patrullas simples y cinco enemigos complejos que pueden perseguirte dentro de su rango.
- Un golpe resta **25 puntos** y empuja al personaje. Después tienes **1.2 segundos de invulnerabilidad**, visibles mediante un destello.
- Si un golpe te deja sin energía, reapareces en el campamento. Los enemigos no colisionan entre ellos.
- La pausa y la victoria detienen el consumo de energía.

## Campamentos y reaparición

Hay **cuatro campamentos**. Toca una bandera nueva para guardar un punto más avanzado; su indicador muestra que está activo.

- Activar un campamento nuevo eleva la energía a **85** si estaba por debajo. Si ya tenías más, la conserva.
- Volver a una bandera anterior no vuelve a rellenar la energía ni retrasa el punto guardado.
- Si caes fuera del camino, llegas a energía cero o pulsas R durante la partida, vuelves al campamento guardado. Antes de activar el primero, vuelves al punto inicial.
- Reapareces con **75 puntos**, 3 segundos de gracia y 1.2 segundos de invulnerabilidad.
- **Conservas los alimentos recogidos y su contador**. Los alimentos ya recogidos siguen retirados del escenario.
- Al entrar en el refugio con al menos 8 alimentos, el hambre se detiene y aparece un breve aviso. Tras **1.25 segundos** pasas automáticamente al Mundo 2.

## Escenario y cámara

El terreno se construye con **Tilemaps** de césped, tierra, piedra y puentes. Los árboles, arbustos, señales y la cabaña decoran el recorrido.

La cámara sigue suavemente al personaje y se limita al tamaño del nivel. **Tres capas de parallax** desplazan los fondos a ritmos distintos para dar profundidad al bosque.

## Archivos responsables

Las rutas de los scripts parten de `Assets/Scripts/`.

| Archivo | Responsabilidad |
| --- | --- |
| `MovimientoJugador.cs` | Teclado, movimiento, salto, animaciones y conteo de alimentos. |
| `SupervivenciaJugador.cs` | Hambre, carrera, golpes, invulnerabilidad, campamentos, pausa e interfaz. |
| `AlimentoEnergia.cs` | Cantidad de energía que devuelve cada alimento. |
| `PuntoControl.cs` | Activación de la bandera y punto de reaparición. |
| `MetaRefugio.cs` | Detecta la llegada a la cabaña y solicita completar el nivel. |
| `ProgresionMundos.cs` | Cruce automático al Mundo 2 tras completar el bosque; regreso con B desde el segundo mundo. |
| `SimpleEnemy.cs` / `ComplexEnemy.cs` | Patrulla y persecución de los enemigos. |
| `CamaraSeguimiento2D.cs` | Seguimiento y límites de la cámara. |
| `Parallax2D.cs` | Desplazamiento de las tres capas de fondo. |
| `Flotacion2D.cs` | Movimiento visual suave de los alimentos. |

## Créditos de los recursos

Recursos gráficos de **Kenney Vleugels / Kenney**, publicados bajo **Creative Commons Zero CC0 1.0**. Se conservaron las imágenes originales y sus licencias.

- [Platformer Art Complete Pack](https://opengameart.org/content/platformer-art-complete-pack-often-updated): terreno y piezas del escenario.
- [Background Elements](https://kenney.nl/assets/background-elements): fondos, árboles y casa.
- [More animations and enemies](https://opengameart.org/content/platformer-art-more-animations-and-enemies): cuadros adicionales de enemigos.
- [Licencia CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/).

## Comprobaciones realizadas

- **624 comprobaciones de configuración**: 416 celdas de Tilemap, colliders con geometría, alimentos, campamentos, enemigos, cámara, parallax e interfaz.
- Pasaron **55 comprobaciones en Play Mode** que cubren movimiento, supervivencia, campamentos, cámara y refugio. Al llegar con ocho alimentos, apareció el aviso de victoria y el juego cargó una sola vez Noche de Cenizas.
- **144 comprobaciones de la práctica anterior y 83 de coleccionables**, sin errores. La suite anterior se ejecutó con `nivel1` como escena inicial de su práctica; después se restauró y verificó `BosqueDelHambre` como inicio de la nueva aventura.
- Entorno de prueba: Unity 6000.6.4f1. Las pruebas de Play utilizan un teclado virtual y física automática; fijan temporalmente el tiempo de cuadro en 1/60 y restauran los ajustes al terminar.
- La validación utilizó compilación C# con Burst desactivado mediante la [opción documentada de Unity](https://docs.unity.com/en-us/engine/6000.6/manual/programming-environment/script-compilation/burst/getting-started), porque el compilador Burst del editor presentó un fallo de enlace nativo. Las mecánicas del juego están escritas como `MonoBehaviour` y no dependen de trabajos Burst.
- **41 comprobaciones de enemigos en Play Mode de la práctica anterior**, sin errores y con dos recargas nativas de escena al tocar sus enemigos.
