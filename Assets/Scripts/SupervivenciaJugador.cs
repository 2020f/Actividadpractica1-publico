using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Reglas de la nueva escena: hambre, impactos, campamentos, pausa y refugio.
// MovimientoJugador conserva la responsabilidad de mover y contar alimentos.
[DisallowMultipleComponent]
[RequireComponent(typeof(MovimientoJugador), typeof(Rigidbody2D), typeof(SpriteRenderer))]
public class SupervivenciaJugador : MonoBehaviour
{
    [Header("Energia y hambre")]
    [SerializeField, Min(1f)] private float energiaMaxima = 100f;
    [SerializeField, Min(0f)] private float consumoPorSegundo = 2f;
    [SerializeField, Min(0f)] private float segundosGracia = 3f;
    [SerializeField, Min(1f)] private float energiaAlReaparecer = 75f;
    [SerializeField, Min(1f)] private float energiaPuntoControl = 85f;
    [SerializeField] private float alturaDeCaida = -8f;
    [SerializeField, Min(1f)] private float multiplicadorCarrera = 1.35f;
    [SerializeField, Min(1f)] private float multiplicadorConsumoCarrera = 1.6f;

    [Header("Provisiones para el refugio")]
    [SerializeField, Min(1)] private int alimentosParaRefugio = 8;

    [Header("Mensajes del nivel")]
    [SerializeField, TextArea] private string mensajeInicial = "Come para recuperar energía. Busca los campamentos y llega al refugio.";
    [SerializeField, TextArea] private string mensajeVictoria = "Llegaste al refugio. El bosque ya no te quitará energía.";

    [Header("Impactos de enemigos")]
    [SerializeField, Min(0f)] private float danoEnemigo = 25f;
    [SerializeField, Min(0f)] private float segundosInvulnerabilidad = 1.2f;
    [SerializeField, Min(0f)] private float segundosControlBloqueado = 0.25f;
    [SerializeField, Min(0f)] private float impulsoHorizontal = 5.5f;
    [SerializeField, Min(0f)] private float impulsoVertical = 4f;

    [Header("Interfaz")]
    [SerializeField] private Image barraEnergia;
    [SerializeField] private TMP_Text textoEnergia;
    [SerializeField] private TMP_Text textoComidas;
    [SerializeField] private TMP_Text textoProgreso;
    [SerializeField] private TMP_Text textoMensaje;
    [SerializeField] private TMP_Text textoPausa;
    [SerializeField] private TMP_Text textoMeta;
    [SerializeField] private CanvasGroup panelVictoria;
    [SerializeField] private Color colorEnergiaAlta = new Color(0.32f, 0.82f, 0.46f);
    [SerializeField] private Color colorEnergiaMedia = new Color(1f, 0.73f, 0.22f);
    [SerializeField] private Color colorEnergiaBaja = new Color(0.95f, 0.28f, 0.25f);

    [Header("Camara opcional")]
    [SerializeField] private CamaraSeguimiento2D camaraSeguimiento;

    private MovimientoJugador movimiento;
    private ProgresionMundos progresion;
    private Rigidbody2D cuerpo;
    private SpriteRenderer imagen;
    private Color colorOriginal;
    private float energiaActual;
    private float graciaHasta;
    private float invulnerableHasta;
    private float controlBloqueadoHasta;
    private string mensajeActual;
    private float mensajeHasta;

    public float Energia => energiaActual;
    public int CheckpointActivo { get; private set; }
    public Vector2 PuntoReaparicion { get; private set; }
    public bool Completado { get; private set; }
    public bool EnPausa { get; private set; }
    public int AlimentosParaRefugio => alimentosParaRefugio;
    public bool PuedeEntrarAlRefugio => movimiento != null && movimiento.ObjetosRecogidos >= alimentosParaRefugio;
    private bool HayMundoSiguiente => progresion != null && progresion.TieneSiguiente;

    // Durante un impacto, MovimientoJugador debe conservar la velocidad aplicada.
    public bool ControlBloqueado => EnPausa || Completado || Time.time < controlBloqueadoHasta;

    public bool CarreraActiva
    {
        get
        {
            if (ControlBloqueado || energiaActual <= 15f) return false;
            Keyboard teclado = Keyboard.current;
            return teclado != null && (teclado.leftShiftKey.isPressed || teclado.rightShiftKey.isPressed);
        }
    }

    public float MultiplicadorVelocidad => CarreraActiva ? multiplicadorCarrera : 1f;

    // Guarda el punto inicial y presenta la energia completa al empezar.
    private void Awake()
    {
        movimiento = GetComponent<MovimientoJugador>();
        progresion = GetComponent<ProgresionMundos>();
        cuerpo = GetComponent<Rigidbody2D>();
        imagen = GetComponent<SpriteRenderer>();
        colorOriginal = imagen.color;
        energiaActual = energiaMaxima;
        PuntoReaparicion = cuerpo.position;
        graciaHasta = Time.time + segundosGracia;
        if (camaraSeguimiento == null)
            camaraSeguimiento = FindAnyObjectByType<CamaraSeguimiento2D>();
        MostrarVictoria(false);
        MostrarMensaje(mensajeInicial, 6f);
        ActualizarHUD();
    }

    // El hambre solo avanza mientras se juega; la pausa y la victoria la detienen.
    private void Update()
    {
        if (ProcesarEntrada()) return;
        if (!EnPausa && !Completado)
        {
            if (Time.time >= graciaHasta)
            {
                // Mantener Shift estando quieto no aumenta el hambre.
                float consumo = consumoPorSegundo;
                if (CarreraActiva && Mathf.Abs(cuerpo.linearVelocity.x) > 0.1f)
                    consumo *= multiplicadorConsumoCarrera;
                energiaActual = Mathf.Max(0f, energiaActual - consumo * Time.deltaTime);
            }

            if (cuerpo.position.y < alturaDeCaida)
                Reaparecer("Caíste del camino. Vuelves al último campamento.");
            else if (energiaActual <= 0f)
                Reaparecer("Te quedaste sin energía. Vuelves al último campamento.");
        }
        ActualizarColorDelJugador();
        ActualizarHUD();
    }

    // R vuelve al campamento durante el recorrido y permite repetir el último mundo al ganar.
    private bool ProcesarEntrada()
    {
        Keyboard teclado = Keyboard.current;
        if (teclado == null) return false;
        if (teclado.escapeKey.wasPressedThisFrame && !Completado)
            AlternarPausa();
        if (!teclado.rKey.wasPressedThisFrame) return false;
        if (Completado)
        {
            if (!HayMundoSiguiente) ReiniciarPartida();
            return true;
        }
        if (!EnPausa) VolverAlPuntoControl();
        return false;
    }

    // Solo recupera energia. MovimientoJugador ya conto y retiro el alimento.
    public void Comer(float energia, Vector3 posicion)
    {
        if (EnPausa || Completado) return;
        float recuperada = Mathf.Min(Mathf.Max(0f, energia), energiaMaxima - energiaActual);
        energiaActual = Mathf.Clamp(energiaActual + recuperada, 0f, energiaMaxima);
        MostrarMensaje(recuperada > 0.1f
            ? "Alimento recogido: +" + Mathf.CeilToInt(recuperada) + " de energía."
            : "Alimento recogido. Tienes la energía completa.", 2.5f);
        ActualizarHUD();
    }

    // Un contacto resta energia y separa al jugador del enemigo. El intervalo
    // de invulnerabilidad impide perder energia en cada paso del mismo roce.
    public void RecibirImpacto(Vector2 posicionEnemigo)
    {
        RecibirPeligro(danoEnemigo, posicionEnemigo, "Cuidado con los enemigos");
    }

    // Enemigos y peligros comparten el mismo intervalo: solaparlos no produce
    // dos golpes simultaneos ni elimina la proteccion al volver al campamento.
    public void RecibirPeligro(float dano, Vector2 origen, string motivo)
    {
        if (EnPausa || Completado || Time.time < invulnerableHasta) return;
        if (float.IsNaN(dano) || float.IsInfinity(dano) || dano < 0f) return;
        energiaActual = Mathf.Max(0f, energiaActual - dano);
        invulnerableHasta = Time.time + segundosInvulnerabilidad;
        controlBloqueadoHasta = Time.time + segundosControlBloqueado;
        if (energiaActual <= 0f)
        {
            Reaparecer("El golpe te dejó sin energía. Vuelves al último campamento.");
            return;
        }
        float direccion = cuerpo.position.x >= origen.x ? 1f : -1f;
        cuerpo.linearVelocity = new Vector2(direccion * impulsoHorizontal, impulsoVertical);
        cuerpo.WakeUp();
        string aviso = string.IsNullOrWhiteSpace(motivo) ? "Peligro" : motivo.Trim();
        MostrarMensaje(aviso + ": -" + Mathf.CeilToInt(dano) + " de energía.", 2.5f);
        ActualizarHUD();
    }

    // Solo acepta un campamento posterior. El relleno ocurre una sola vez y
    // nunca reduce la energia si el jugador ya tiene mas de 85.
    public bool ActivarPuntoControl(int id, Vector2 posicion)
    {
        if (EnPausa || Completado || id <= CheckpointActivo) return false;
        CheckpointActivo = id;
        PuntoReaparicion = posicion;
        energiaActual = Mathf.Clamp(Mathf.Max(energiaActual, energiaPuntoControl), 0f, energiaMaxima);
        MostrarMensaje("Campamento " + id + " activado. Aquí volverás si caes o te quedas sin energía.", 4f);
        ActualizarHUD();
        return true;
    }

    public void VolverAlPuntoControl()
    {
        if (Completado) return;
        if (EnPausa) AlternarPausa();
        Reaparecer("Volviste al campamento. Conservas los alimentos recogidos.");
    }

    // Teletransporta al mismo jugador: no recarga la escena ni reinicia el
    // contador. Los alimentos recogidos siguen retirados del escenario.
    private void Reaparecer(string mensaje)
    {
        cuerpo.linearVelocity = Vector2.zero;
        cuerpo.angularVelocity = 0f;
        cuerpo.position = PuntoReaparicion;
        cuerpo.WakeUp();
        Physics2D.SyncTransforms();
        energiaActual = Mathf.Clamp(energiaAlReaparecer, 0f, energiaMaxima);
        graciaHasta = Time.time + segundosGracia;
        invulnerableHasta = Time.time + segundosInvulnerabilidad;
        controlBloqueadoHasta = Time.time + segundosControlBloqueado;
        imagen.color = colorOriginal;
        if (camaraSeguimiento == null)
            camaraSeguimiento = FindAnyObjectByType<CamaraSeguimiento2D>();
        if (camaraSeguimiento != null) camaraSeguimiento.CentrarAhora();
        MostrarMensaje(mensaje, 4f);
        ActualizarHUD();
    }

    // Alcanzar el refugio termina la partida y detiene el hambre.
    public void CompletarNivel()
    {
        if (Completado) return;
        if (!PuedeEntrarAlRefugio)
        {
            int recogidos = movimiento != null ? movimiento.ObjetosRecogidos : 0;
            int faltan = Mathf.Max(0, alimentosParaRefugio - recogidos);
            MostrarMensaje(faltan == 1 ? "Te falta 1 alimento para entrar al refugio." :
                "Te faltan " + faltan + " alimentos para entrar al refugio.", 4f);
            ActualizarHUD();
            return;
        }
        Completado = true;
        EnPausa = false;
        Time.timeScale = 1f;
        cuerpo.linearVelocity = Vector2.zero;
        cuerpo.angularVelocity = 0f;
        cuerpo.constraints |= RigidbodyConstraints2D.FreezePosition;
        imagen.color = colorOriginal;
        MostrarVictoria(true);
        MostrarMensaje(mensajeVictoria, 8f);
        ActualizarHUD();
        if (HayMundoSiguiente) progresion.IniciarPasoAutomatico();
    }

    public void AlternarPausa()
    {
        if (Completado) return;
        EnPausa = !EnPausa;
        Time.timeScale = EnPausa ? 0f : 1f;
        ActualizarHUD();
    }

    // Este reinicio completo se ofrece despues de ganar; R durante la partida
    // usa VolverAlPuntoControl y conserva los alimentos recogidos.
    public void ReiniciarPartida()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(gameObject.scene.name);
    }

    private void MostrarMensaje(string mensaje, float duracion)
    {
        mensajeActual = mensaje;
        mensajeHasta = Time.time + duracion;
    }

    private void ActualizarColorDelJugador()
    {
        if (Completado || Time.time >= invulnerableHasta)
        {
            imagen.color = colorOriginal;
            return;
        }
        bool destello = Mathf.Repeat(Time.time * 8f, 1f) < 0.5f;
        imagen.color = destello ? new Color(1f, 0.45f, 0.4f, colorOriginal.a) : colorOriginal;
    }

    private void MostrarVictoria(bool visible)
    {
        if (panelVictoria == null) return;
        if (visible) panelVictoria.gameObject.SetActive(true);
        panelVictoria.alpha = visible ? 1f : 0f;
        panelVictoria.interactable = visible;
        panelVictoria.blocksRaycasts = visible;
    }

    // Todos los campos de interfaz son opcionales; la mecanica tambien sirve
    // sin Canvas durante una comprobacion automatizada.
    private void ActualizarHUD()
    {
        float proporcion = energiaMaxima > 0f ? energiaActual / energiaMaxima : 0f;
        if (barraEnergia != null)
        {
            barraEnergia.fillAmount = proporcion;
            barraEnergia.color = proporcion <= 0.25f ? colorEnergiaBaja :
                proporcion <= 0.5f ? colorEnergiaMedia : colorEnergiaAlta;
        }
        Escribir(textoEnergia, "Energía " + Mathf.CeilToInt(energiaActual) + " / " + Mathf.CeilToInt(energiaMaxima));
        if (movimiento != null)
            Escribir(textoComidas, "Alimentos " + movimiento.ObjetosRecogidos + " / " + movimiento.TotalColeccionables);
        Escribir(textoProgreso, CheckpointActivo == 0 ? "Campamento: inicio" : "Campamento activo: " + CheckpointActivo);
        Escribir(textoMeta, ObjetivoDelRefugio());
        string mensaje = Time.time < mensajeHasta ? mensajeActual :
            (!Completado && proporcion <= 0.25f ? "Tienes hambre. Busca un alimento para recuperar energía." : "");
        Escribir(textoMensaje, mensaje);
        if (textoMensaje != null) textoMensaje.color = proporcion <= 0.25f && !Completado ? colorEnergiaBaja : Color.white;
        if (textoPausa != null)
        {
            Escribir(textoPausa, "PAUSA\nEsc para continuar");
            if (textoPausa.gameObject.activeSelf != EnPausa) textoPausa.gameObject.SetActive(EnPausa);
        }
    }

    private string ObjetivoDelRefugio()
    {
        if (HayMundoSiguiente)
        {
            if (Completado) return "Refugio alcanzado.";
            if (PuedeEntrarAlRefugio) return "Entra en la cabaña de la derecha.";
            return "Salida al Mundo 2: " + movimiento.ObjetosRecogidos + "/" + alimentosParaRefugio + " alimentos";
        }
        if (Completado) return "Refugio alcanzado. R para una nueva partida.";
        return PuedeEntrarAlRefugio ? "Provisiones listas. Llega al refugio." :
            "Refugio: necesitas " + alimentosParaRefugio + " alimentos.";
    }

    private static void Escribir(TMP_Text texto, string valor)
    {
        if (texto != null && texto.text != valor) texto.text = valor;
    }

    private void OnDisable()
    {
        if (EnPausa)
        {
            EnPausa = false;
            Time.timeScale = 1f;
        }
        if (imagen != null) imagen.color = colorOriginal;
    }

    private void OnValidate()
    {
        energiaMaxima = Mathf.Max(1f, energiaMaxima);
        consumoPorSegundo = Mathf.Max(0f, consumoPorSegundo);
        segundosGracia = Mathf.Max(0f, segundosGracia);
        energiaAlReaparecer = Mathf.Clamp(energiaAlReaparecer, 1f, energiaMaxima);
        energiaPuntoControl = Mathf.Clamp(energiaPuntoControl, 1f, energiaMaxima);
        multiplicadorCarrera = Mathf.Max(1f, multiplicadorCarrera);
        multiplicadorConsumoCarrera = Mathf.Max(1f, multiplicadorConsumoCarrera);
        alimentosParaRefugio = Mathf.Max(1, alimentosParaRefugio);
        danoEnemigo = Mathf.Max(0f, danoEnemigo);
        segundosInvulnerabilidad = Mathf.Max(0f, segundosInvulnerabilidad);
        segundosControlBloqueado = Mathf.Max(0f, segundosControlBloqueado);
        impulsoHorizontal = Mathf.Max(0f, impulsoHorizontal);
        impulsoVertical = Mathf.Max(0f, impulsoVertical);
    }
}
