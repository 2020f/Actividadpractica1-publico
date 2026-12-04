using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// Las conexiones entre mundos se asignan por escena: el bosque tiene siguiente
// y el segundo mundo tiene anterior. No se muestran accesos sin destino valido.
[DisallowMultipleComponent]
[RequireComponent(typeof(SupervivenciaJugador))]
public class ProgresionMundos : MonoBehaviour
{
    [SerializeField] private string escenaSiguiente = "";
    [SerializeField] private string escenaAnterior = "";
    [SerializeField] private TMP_Text textoTransicion;

    private const float SegundosAviso = 1.25f;
    private SupervivenciaJugador supervivencia;
    private bool cargando;

    public string EscenaSiguiente => escenaSiguiente;
    public string EscenaAnterior => escenaAnterior;
    public bool TieneSiguiente { get; private set; }
    public bool PuedeAvanzar => !cargando && supervivencia != null && supervivencia.Completado && TieneSiguiente;
    public bool PuedeVolver => !cargando && supervivencia != null &&
        (supervivencia.EnPausa || supervivencia.Completado) && Disponible(escenaAnterior);

    private void Awake()
    {
        supervivencia = GetComponent<SupervivenciaJugador>();
        TieneSiguiente = Disponible(escenaSiguiente);
    }

    private void Update()
    {
        Keyboard teclado = Keyboard.current;
        if (teclado != null && teclado.bKey.wasPressedThisFrame) VolverAlBosque();
        if (textoTransicion == null) return;
        string anterior = PuedeVolver ? "B · Volver al bosque" : "";
        if (textoTransicion.text != anterior) textoTransicion.text = anterior;
    }

    // El refugio inicia esta espera una sola vez, al aceptar las provisiones.
    public void IniciarPasoAutomatico()
    {
        if (PuedeAvanzar) StartCoroutine(EsperarYCambiarDeMundo());
    }

    private IEnumerator EsperarYCambiarDeMundo()
    {
        yield return new WaitForSecondsRealtime(SegundosAviso);
        AvanzarMundo();
    }

    public bool AvanzarMundo()
    {
        return PuedeAvanzar && Cargar(escenaSiguiente);
    }

    public bool VolverAlBosque()
    {
        return PuedeVolver && Cargar(escenaAnterior);
    }

    private bool Disponible(string escena)
    {
        return !string.IsNullOrWhiteSpace(escena) && escena != gameObject.scene.name &&
            Application.CanStreamedLevelBeLoaded(escena);
    }

    private bool Cargar(string escena)
    {
        if (!Disponible(escena)) return false;
        cargando = true;
        Time.timeScale = 1f;
        SceneManager.LoadScene(escena);
        return true;
    }
}
