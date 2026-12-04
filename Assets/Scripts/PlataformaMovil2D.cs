using System.Collections.Generic;
using UnityEngine;

// El desplazamiento se aplica antes de MovimientoJugador. Asi el jugador
// conserva su control y puede saltar sin heredar una velocidad de soporte.
[DefaultExecutionOrder(-50)]
[DisallowMultipleComponent]
[RequireComponent(typeof(Rigidbody2D), typeof(BoxCollider2D))]
public class PlataformaMovil2D : MonoBehaviour
{
    [SerializeField] private Vector2 rango = new Vector2(3f, 0f);
    [SerializeField, Min(2f)] private float periodo = 4f;
    [SerializeField, Range(0f, 1f)] private float fase;

    private Rigidbody2D cuerpo;
    private BoxCollider2D superficie;
    private Vector2 origen;
    private float inicio;
    private readonly HashSet<Rigidbody2D> pasajeros = new HashSet<Rigidbody2D>();
    private readonly List<Rigidbody2D> descartar = new List<Rigidbody2D>();

    public Vector2 Origen => origen;
    public Vector2 Rango => rango;
    public float Periodo => periodo;
    public Vector2 DesplazamientoActual { get; private set; }

    private void Awake()
    {
        cuerpo = GetComponent<Rigidbody2D>();
        superficie = GetComponent<BoxCollider2D>();
        cuerpo.bodyType = RigidbodyType2D.Kinematic;
        cuerpo.gravityScale = 0f;
        cuerpo.constraints = RigidbodyConstraints2D.FreezeRotation;
        cuerpo.interpolation = RigidbodyInterpolation2D.Interpolate;
        superficie.isTrigger = false;
        origen = cuerpo.position;
        inicio = Time.fixedTime;
        cuerpo.position = origen + rango * Mathf.Sin(fase * Mathf.PI * 2f);
    }

    private void FixedUpdate()
    {
        if (Time.timeScale <= 0f) return;
        float angulo = ((Time.fixedTime - inicio) / periodo + fase) * Mathf.PI * 2f;
        Vector2 destino = origen + rango * Mathf.Sin(angulo);
        DesplazamientoActual = destino - cuerpo.position;

        descartar.Clear();
        foreach (Rigidbody2D pasajero in pasajeros)
        {
            if (!SigueApoyado(pasajero))
            {
                descartar.Add(pasajero);
                continue;
            }
            // No se cambia el padre: el retorno a un campamento conserva sus
            // coordenadas y un salto deja de seguir la plataforma.
            pasajero.position += DesplazamientoActual;
            Vector2 velocidad = pasajero.linearVelocity;
            velocidad.y = 0f;
            pasajero.linearVelocity = velocidad;
        }
        foreach (Rigidbody2D pasajero in descartar) pasajeros.Remove(pasajero);
        cuerpo.MovePosition(destino);
    }

    private bool SigueApoyado(Rigidbody2D pasajero)
    {
        if (pasajero == null || !pasajero.simulated || !pasajero.gameObject.activeInHierarchy) return false;
        SupervivenciaJugador supervivencia = pasajero.GetComponent<SupervivenciaJugador>();
        if (supervivencia != null && supervivencia.ControlBloqueado) return false;
        Collider2D colliderJugador = pasajero.GetComponent<Collider2D>();
        if (colliderJugador == null || !colliderJugador.enabled || !colliderJugador.IsTouching(superficie)) return false;

        Bounds jugador = colliderJugador.bounds;
        Bounds plataforma = superficie.bounds;
        float distanciaPies = jugador.min.y - plataforma.max.y;
        bool encima = distanciaPies >= -0.12f && distanciaPies <= 0.16f;
        bool dentro = jugador.max.x > plataforma.min.x + 0.02f && jugador.min.x < plataforma.max.x - 0.02f;
        // Una plataforma descendente puede alejarse mas rapido que la gravedad
        // del primer paso. Eso no es un salto: exigir tambien subida del jugador.
        bool subiendoPorSalto = pasajero.linearVelocity.y > 0.35f &&
            pasajero.linearVelocity.y - cuerpo.linearVelocity.y > 0.35f;
        return encima && dentro && !subiendoPorSalto;
    }

    private void OnCollisionEnter2D(Collision2D colision)
    {
        RegistrarPasajero(colision);
    }

    private void OnCollisionStay2D(Collision2D colision)
    {
        RegistrarPasajero(colision);
    }

    private void RegistrarPasajero(Collision2D colision)
    {
        MovimientoJugador jugador = colision.gameObject.GetComponentInParent<MovimientoJugador>();
        if (jugador == null) return;
        Rigidbody2D pasajero = jugador.GetComponent<Rigidbody2D>();
        if (SigueApoyado(pasajero)) pasajeros.Add(pasajero);
        else pasajeros.Remove(pasajero);
    }

    private void OnCollisionExit2D(Collision2D colision)
    {
        MovimientoJugador jugador = colision.gameObject.GetComponentInParent<MovimientoJugador>();
        if (jugador != null) pasajeros.Remove(jugador.GetComponent<Rigidbody2D>());
    }

    private void OnDisable()
    {
        pasajeros.Clear();
        DesplazamientoActual = Vector2.zero;
    }

    private void OnValidate()
    {
        periodo = Mathf.Max(2f, periodo);
        fase = Mathf.Clamp01(fase);
    }
}
