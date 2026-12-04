using UnityEngine;

// Una advertencia visible precede a cada encendido. Time.time respeta la pausa:
// el fuego y su indicador conservan la misma fase mientras Time.timeScale sea 0.
[DisallowMultipleComponent]
[RequireComponent(typeof(PeligroTermico2D))]
public class FuegoCiclico2D : MonoBehaviour
{
    public enum FaseFuego { Apagado, Advertencia, Encendido }

    [SerializeField, Min(0.1f)] private float duracionAdvertencia = 0.9f;
    [SerializeField, Min(0.1f)] private float duracionEncendido = 1.7f;
    [SerializeField, Min(0.1f)] private float duracionApagado = 1.7f;
    [SerializeField] private float phaseOffset;
    [SerializeField] private PeligroTermico2D peligro;
    [SerializeField] private FuegoVisual2D visual;
    [SerializeField] private SpriteRenderer indicadorAdvertencia;
    [SerializeField] private Color colorAdvertencia = new Color(1f, 0.64f, 0.14f, 0.9f);

    private float inicio;

    public FaseFuego Actual { get; private set; }

    private void Awake()
    {
        if (peligro == null) peligro = GetComponent<PeligroTermico2D>();
        if (visual == null) visual = GetComponentInChildren<FuegoVisual2D>();
        inicio = Time.time;
        ActualizarFase();
    }

    private void Update()
    {
        ActualizarFase();
    }

    private void ActualizarFase()
    {
        float ciclo = duracionAdvertencia + duracionEncendido + duracionApagado;
        float instante = Mathf.Repeat(Time.time - inicio + phaseOffset, ciclo);
        if (instante < duracionAdvertencia) Actual = FaseFuego.Advertencia;
        else if (instante < duracionAdvertencia + duracionEncendido) Actual = FaseFuego.Encendido;
        else Actual = FaseFuego.Apagado;

        if (peligro != null) peligro.SetActivo(Actual == FaseFuego.Encendido);
        if (visual != null)
            visual.Intensidad = Actual == FaseFuego.Encendido ? 1f : Actual == FaseFuego.Advertencia ? 0.18f : 0f;
        if (indicadorAdvertencia != null)
        {
            indicadorAdvertencia.enabled = Actual == FaseFuego.Advertencia;
            Color color = colorAdvertencia;
            color.a *= 0.65f + 0.35f * Mathf.Sin((Time.time - inicio) * 16f);
            indicadorAdvertencia.color = color;
        }
    }

    private void OnDisable()
    {
        if (peligro != null) peligro.SetActivo(false);
        if (visual != null) visual.Intensidad = 0f;
        if (indicadorAdvertencia != null) indicadorAdvertencia.enabled = false;
        Actual = FaseFuego.Apagado;
    }

    private void OnValidate()
    {
        duracionAdvertencia = Mathf.Max(0.1f, duracionAdvertencia);
        duracionEncendido = Mathf.Max(0.1f, duracionEncendido);
        duracionApagado = Mathf.Max(0.1f, duracionApagado);
    }
}
