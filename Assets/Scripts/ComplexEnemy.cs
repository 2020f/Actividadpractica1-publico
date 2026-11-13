using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(Rigidbody2D), typeof(BoxCollider2D), typeof(SpriteRenderer))]
public class ComplexEnemy : MonoBehaviour
{
    [SerializeField, Min(0.01f)] private float velocidad = 1.2f;
    [SerializeField, Min(0.01f)] private float velocidadPersecucion = 2.4f;
    [SerializeField, Min(0.05f)] private float distanciaPatrulla = 2f;
    [SerializeField] private bool iniciarHaciaDerecha = true;
    // Ladybug mira a la izquierda en su imagen original.
    [SerializeField] private bool spriteMiraDerecha = false;
    [SerializeField, Min(0.01f)] private float rangoDeteccion = 4f;
    [SerializeField, Min(0.01f)] private float toleranciaVertical = 0.8f;
    [SerializeField, Min(0.01f)] private float distanciaParaDetenerse = 0.05f;
    [SerializeField] private MovimientoJugador jugador;

    private Rigidbody2D cuerpo;
    private SpriteRenderer imagen;
    private float origenX;
    private bool haciaDerecha;

    public bool Persiguiendo { get; private set; }
    public float LimiteIzquierdo => origenX - distanciaPatrulla;
    public float LimiteDerecho => origenX + distanciaPatrulla;

    // Guardar el recorrido y buscar al jugador si no se asignó desde Inspector.
    private void Awake()
    {
        ValidarConfiguracion();
        cuerpo = GetComponent<Rigidbody2D>();
        imagen = GetComponent<SpriteRenderer>();
        origenX = cuerpo.position.x;
        haciaDerecha = iniciarHaciaDerecha;

        cuerpo.bodyType = RigidbodyType2D.Dynamic;
        cuerpo.constraints |= RigidbodyConstraints2D.FreezeRotation;
        GetComponent<BoxCollider2D>().isTrigger = false;

        if (jugador == null)
        {
            jugador = FindAnyObjectByType<MovimientoJugador>();
        }
    }

    // Perseguir al jugador cercano; cuando se aleja, continuar la patrulla.
    private void FixedUpdate()
    {
        Vector2 posicion = cuerpo.position;
        posicion.x = Mathf.Clamp(posicion.x, LimiteIzquierdo, LimiteDerecho);
        if (posicion.x != cuerpo.position.x)
        {
            cuerpo.position = posicion;
        }

        if (posicion.x >= LimiteDerecho - 0.001f)
        {
            haciaDerecha = false;
        }
        else if (posicion.x <= LimiteIzquierdo + 0.001f)
        {
            haciaDerecha = true;
        }

        if (jugador == null)
        {
            jugador = FindAnyObjectByType<MovimientoJugador>();
        }

        Persiguiendo = JugadorDentroDelRango(posicion);
        float destinoX = haciaDerecha ? LimiteDerecho : LimiteIzquierdo;
        float velocidadActual = velocidad;

        if (Persiguiendo)
        {
            // Aunque el jugador salga de la plataforma, el enemigo respeta sus límites.
            destinoX = Mathf.Clamp(jugador.transform.position.x, LimiteIzquierdo, LimiteDerecho);
            velocidadActual = velocidadPersecucion;
        }

        float distanciaX = destinoX - posicion.x;
        float velocidadX = 0f;
        if (!Persiguiendo || Mathf.Abs(distanciaX) > distanciaParaDetenerse)
        {
            // No avanzar más de la distancia que falta durante este paso físico.
            velocidadX = Mathf.Clamp(distanciaX / Time.fixedDeltaTime, -velocidadActual, velocidadActual);
        }

        cuerpo.linearVelocity = new Vector2(velocidadX, cuerpo.linearVelocity.y);
        if (Mathf.Abs(velocidadX) > 0.001f)
        {
            // Reflejar según la orientación original para mirar hacia el movimiento.
            imagen.flipX = spriteMiraDerecha ? velocidadX < 0f : velocidadX > 0f;
        }
    }

    // El rango se mide horizontalmente y también se compara la altura.
    private bool JugadorDentroDelRango(Vector2 posicion)
    {
        if (jugador == null || !jugador.isActiveAndEnabled)
        {
            return false;
        }

        Vector2 posicionJugador = jugador.transform.position;
        return Mathf.Abs(posicionJugador.x - posicion.x) <= rangoDeteccion &&
               Mathf.Abs(posicionJugador.y - posicion.y) <= toleranciaVertical;
    }

    private void OnValidate()
    {
        ValidarConfiguracion();
    }

    private void ValidarConfiguracion()
    {
        velocidad = Mathf.Max(0.01f, velocidad);
        velocidadPersecucion = Mathf.Max(0.01f, velocidadPersecucion);
        distanciaPatrulla = Mathf.Max(0.05f, distanciaPatrulla);
        rangoDeteccion = Mathf.Max(0.01f, rangoDeteccion);
        toleranciaVertical = Mathf.Max(0.01f, toleranciaVertical);
        distanciaParaDetenerse = Mathf.Max(0.01f, distanciaParaDetenerse);
    }
}
