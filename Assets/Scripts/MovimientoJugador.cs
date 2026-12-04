using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(Rigidbody2D), typeof(BoxCollider2D))]
[RequireComponent(typeof(Animator), typeof(SpriteRenderer))]
public class MovimientoJugador : MonoBehaviour
{
    [SerializeField] private float velocidad = 5f;
    [SerializeField] private float velocidadSalto = 8.5f;
    [SerializeField] private TextMeshProUGUI contadorJuego;
    [SerializeField, Min(1)] private int totalColeccionables = 5;

    private int objetosRecogidos;
    private bool reiniciandoEscena;
    private SupervivenciaJugador supervivencia;

    public int ObjetosRecogidos => objetosRecogidos;
    public int TotalColeccionables => totalColeccionables;

    private static readonly int Caminando = Animator.StringToHash("Caminando");
    private static readonly int Saltando = Animator.StringToHash("Saltando");

    private Rigidbody2D cuerpo;
    private Animator animador;
    private SpriteRenderer imagenJugador;

    private float direccionHorizontal;
    private bool saltoSolicitado;

    private ContactFilter2D filtroSuelo;

    private void Awake()
    {
        cuerpo = GetComponent<Rigidbody2D>();
        animador = GetComponent<Animator>();
        imagenJugador = GetComponent<SpriteRenderer>();
        supervivencia = GetComponent<SupervivenciaJugador>();

        // detectar superficies que sostienen al jugador desde abajo.
        filtroSuelo = new ContactFilter2D();
        filtroSuelo.useTriggers = false;
        filtroSuelo.SetNormalAngle(45f, 135f);

        objetosRecogidos = 0;
        ActualizarContador();
    }

    private void Update()
    {
        direccionHorizontal = 0f;
        if (supervivencia != null && supervivencia.ControlBloqueado)
        {
            saltoSolicitado = false;
            return;
        }

        Keyboard teclado = Keyboard.current;

        if (teclado == null)
        {
            saltoSolicitado = false;
            return;
        }

        // Movimiento hacia la izquierda.
        if (teclado.aKey.isPressed || teclado.leftArrowKey.isPressed)
        {
            direccionHorizontal -= 1f;
        }

        // Movimiento hacia la derecha.
        if (teclado.dKey.isPressed || teclado.rightArrowKey.isPressed)
        {
            direccionHorizontal += 1f;
        }

        // Guardar la solicitud de salto.
        if (teclado.spaceKey.wasPressedThisFrame)
        {
            saltoSolicitado = true;
        }

        bool estaCaminando = direccionHorizontal != 0f;

        // Orientar la imagen sin girar el cuerpo fisico.
        // Asumimos que la imagen original mira hacia la derecha.
        if (estaCaminando)
        {
            imagenJugador.flipX = direccionHorizontal < 0f;
        }
    }

    private void FixedUpdate()
    {
        if (supervivencia != null && supervivencia.ControlBloqueado)
        {
            // Conserva el impulso del golpe; la victoria bloquea el cuerpo.
            saltoSolicitado = false;
            animador.SetBool(Caminando, false);
            animador.SetBool(Saltando, !cuerpo.IsTouching(filtroSuelo));
            return;
        }
        Vector2 velocidadActual = cuerpo.linearVelocity;

        // Movimiento horizontal por ahora si .
        float multiplicador = supervivencia != null ? supervivencia.MultiplicadorVelocidad : 1f;
        velocidadActual.x = direccionHorizontal * velocidad * multiplicador;

        // Comprobar si una superficie sostiene al personaje.
        bool enSuelo = cuerpo.IsTouching(filtroSuelo);

        // Saltar solamente estando apoyado  sin estar subiendo.
        if (saltoSolicitado && enSuelo && velocidadActual.y <= 0.1f)
        {
            velocidadActual.y = velocidadSalto;
            // Los contactos todavia corresponden al paso fisico anterior.
            enSuelo = false;
        }

        cuerpo.linearVelocity = velocidadActual;

        // Salto tiene prioridad al subir, caer o abandonar una plataforma.
        bool estaSaltando = !enSuelo || velocidadActual.y > 0.1f;
        animador.SetBool(Saltando, estaSaltando);
        animador.SetBool(Caminando, !estaSaltando && direccionHorizontal != 0f);

        // Cada pulsacion se procesa una sola vez y nitido .
        saltoSolicitado = false;
    }

    // Aplica daño en el bosque; en la práctica anterior reinicia la escena.
    private void OnCollisionEnter2D(Collision2D colision)
    {
        if (!Application.isPlaying || reiniciandoEscena || colision == null)
        {
            return;
        }

        GameObject otro = colision.gameObject;
        if (!otro.CompareTag("Enemy") ||
            otro.layer != LayerMask.NameToLayer("Enemies"))
        {
            return;
        }

        if (supervivencia != null)
        {
            // En el bosque un golpe consume energia; los campamentos conservan el progreso.
            supervivencia.RecibirImpacto(otro.transform.position);
            return;
        }

        // Evita solicitar dos recargas si llegan varios contactos en el mismo cuadro.
        reiniciandoEscena = true;
        SceneManager.LoadScene(gameObject.scene.name);
    }

    private void OnTriggerEnter2D(Collider2D otro)
    {
        if (otro == null || !otro.gameObject.activeInHierarchy ||
            !otro.CompareTag("Collectible") ||
            otro.gameObject.layer != LayerMask.NameToLayer("Collectibles"))
        {
            return;
        }

        if (supervivencia != null && supervivencia.Completado) return;
        AlimentoEnergia alimento = otro.GetComponent<AlimentoEnergia>();
        float energiaAlimento = alimento != null ? alimento.Energia : 22f;
        Vector3 posicionAlimento = otro.transform.position;

        // Desactivar de inmediato evita contar dos contactos del mismo objeto.
        otro.gameObject.SetActive(false);
        objetosRecogidos++;
        ActualizarContador();
        if (supervivencia != null) supervivencia.Comer(energiaAlimento, posicionAlimento);

        if (Application.isPlaying)
        {
            Destroy(otro.gameObject);
        }
    }

    private void ActualizarContador()
    {
        if (contadorJuego != null)
        {
            contadorJuego.text = supervivencia != null
                ? $"Alimentos {objetosRecogidos} / {totalColeccionables}"
                : $"Objetos: {objetosRecogidos} / {totalColeccionables}";
        }
    }
}
