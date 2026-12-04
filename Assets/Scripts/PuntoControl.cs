using TMPro;
using UnityEngine;

// Un detector de campamento. No necesita que el jugador tenga una etiqueta.
[DisallowMultipleComponent]
[RequireComponent(typeof(BoxCollider2D))]
public class PuntoControl : MonoBehaviour
{
    [SerializeField, Min(1)] private int identificador = 1;
    [SerializeField] private Transform puntoReaparicion;
    [SerializeField] private SpriteRenderer indicador;
    [SerializeField] private TMP_Text textoEtiqueta;
    [SerializeField] private Color colorActivado = new Color(0.45f, 1f, 0.55f);

    public int Identificador => identificador;
    public bool Activado { get; private set; }

    private void Awake()
    {
        GetComponent<BoxCollider2D>().isTrigger = true;
        if (indicador == null) indicador = GetComponent<SpriteRenderer>();
    }

    private void OnTriggerEnter2D(Collider2D otro)
    {
        MovimientoJugador movimiento = otro.GetComponentInParent<MovimientoJugador>();
        if (movimiento == null) return;
        SupervivenciaJugador supervivencia = movimiento.GetComponent<SupervivenciaJugador>();
        if (supervivencia == null) return;
        Vector2 posicion = puntoReaparicion != null ? puntoReaparicion.position : transform.position;
        if (!supervivencia.ActivarPuntoControl(identificador, posicion)) return;
        Activado = true;
        if (indicador != null) indicador.color = colorActivado;
        if (textoEtiqueta != null)
        {
            textoEtiqueta.text = "Campamento " + identificador + "\nActivo";
            textoEtiqueta.color = colorActivado;
        }
    }

    private void Reset()
    {
        GetComponent<BoxCollider2D>().isTrigger = true;
    }

    private void OnValidate()
    {
        identificador = Mathf.Max(1, identificador);
    }
}
