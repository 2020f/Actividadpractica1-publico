using UnityEngine;

// Entrar en el refugio completa el nivel y detiene el hambre.
[DisallowMultipleComponent]
[RequireComponent(typeof(BoxCollider2D))]
public class MetaRefugio : MonoBehaviour
{
    private void Awake()
    {
        GetComponent<BoxCollider2D>().isTrigger = true;
    }

    private void OnTriggerEnter2D(Collider2D otro)
    {
        MovimientoJugador movimiento = otro.GetComponentInParent<MovimientoJugador>();
        if (movimiento == null) return;
        SupervivenciaJugador supervivencia = movimiento.GetComponent<SupervivenciaJugador>();
        if (supervivencia != null) supervivencia.CompletarNivel();
    }

    private void Reset()
    {
        GetComponent<BoxCollider2D>().isTrigger = true;
    }
}
