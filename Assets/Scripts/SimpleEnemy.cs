using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(Rigidbody2D), typeof(BoxCollider2D), typeof(SpriteRenderer))]
public class SimpleEnemy : MonoBehaviour
{
    [SerializeField, Min(0.01f)] private float velocidad = 1.5f;
    [SerializeField, Min(0.05f)] private float distanciaPatrulla = 1.5f;
    [SerializeField] private bool iniciarHaciaDerecha = true;
    [SerializeField] private bool spriteMiraDerecha = true;

    private Rigidbody2D cuerpo;
    private SpriteRenderer imagen;
    private float origenX;
    private bool haciaDerecha;

    public float LimiteIzquierdo => origenX - distanciaPatrulla;
    public float LimiteDerecho => origenX + distanciaPatrulla;

    // Preparar el cuerpo y guardar el centro del recorrido al iniciar.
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
    }

    // Caminar entre dos extremos, conservando la gravedad y la velocidad vertical.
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

        float destinoX = haciaDerecha ? LimiteDerecho : LimiteIzquierdo;
        float distanciaX = destinoX - posicion.x;

        // Reducir el último paso evita sobrepasar el extremo por ir muy rápido.
        float velocidadX = Mathf.Clamp(distanciaX / Time.fixedDeltaTime, -velocidad, velocidad);
        cuerpo.linearVelocity = new Vector2(velocidadX, cuerpo.linearVelocity.y);

        if (Mathf.Abs(velocidadX) > 0.001f)
        {
            imagen.flipX = spriteMiraDerecha ? velocidadX < 0f : velocidadX > 0f;
        }
    }

    private void OnValidate()
    {
        ValidarConfiguracion();
    }

    private void ValidarConfiguracion()
    {
        velocidad = Mathf.Max(0.01f, velocidad);
        distanciaPatrulla = Mathf.Max(0.05f, distanciaPatrulla);
    }
}
