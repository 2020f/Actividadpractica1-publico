using UnityEngine;

// Detector termico. Activarlo no cambia el collider: el ciclo solo decide si
// un contacto puede solicitar dano. SupervivenciaJugador aplica la proteccion.
[DisallowMultipleComponent]
[RequireComponent(typeof(BoxCollider2D))]
public class PeligroTermico2D : MonoBehaviour
{
    [SerializeField, Min(0f)] private float dano = 30f;
    [SerializeField] private string motivo = "Cuidado con el fuego";
    [SerializeField] private bool activo = true;

    public bool Activo => activo;

    private void Awake()
    {
        GetComponent<BoxCollider2D>().isTrigger = true;
    }

    public void SetActivo(bool valor)
    {
        activo = valor;
    }

    private void OnTriggerEnter2D(Collider2D otro)
    {
        AplicarPeligro(otro);
    }

    // Quedarse dentro del fuego tambien es peligroso cuando termina la
    // invulnerabilidad o cuando se enciende una llama antes apagada.
    private void OnTriggerStay2D(Collider2D otro)
    {
        AplicarPeligro(otro);
    }

    private void AplicarPeligro(Collider2D otro)
    {
        if (!Application.isPlaying || !isActiveAndEnabled || !activo || otro == null) return;
        MovimientoJugador movimiento = otro.GetComponentInParent<MovimientoJugador>();
        if (movimiento == null) return;
        SupervivenciaJugador supervivencia = movimiento.GetComponent<SupervivenciaJugador>();
        if (supervivencia != null)
            supervivencia.RecibirPeligro(dano, transform.position, motivo);
    }

    private void Reset()
    {
        GetComponent<BoxCollider2D>().isTrigger = true;
    }

    private void OnValidate()
    {
        dano = Mathf.Max(0f, dano);
    }
}
