using UnityEngine;

[DisallowMultipleComponent]
[DefaultExecutionOrder(100)]
public class Parallax2D : MonoBehaviour
{
    [SerializeField] private Camera camaraReferencia;
    // 0: fijo en el mundo. 1: acompaña por completo a la cámara.
    [SerializeField, Range(0f, 1f)] private float factorDesplazamiento = 0.85f;
    [SerializeField] private bool aplicarEnY = false;

    private Vector3 origenCapa;
    private Vector3 origenCamara;
    private bool preparado;

    private void OnEnable()
    {
        preparado = false;
    }

    private void Start()
    {
        ReiniciarOrigen();
    }

    // Se ejecuta después del seguimiento de cámara y no acumula errores de posición.
    private void LateUpdate()
    {
        if (!preparado || camaraReferencia == null)
        {
            ReiniciarOrigen();
            if (!preparado)
            {
                return;
            }
        }

        Vector3 movimientoCamara = camaraReferencia.transform.position - origenCamara;
        Vector3 posicion = origenCapa;
        posicion.x += movimientoCamara.x * factorDesplazamiento;
        if (aplicarEnY)
        {
            posicion.y += movimientoCamara.y * factorDesplazamiento;
        }
        transform.position = posicion;
    }

    // Guardar posiciones iniciales después de que la cámara haya centrado al jugador.
    public void ReiniciarOrigen()
    {
        if (camaraReferencia == null)
        {
            camaraReferencia = Camera.main;
        }

        preparado = camaraReferencia != null;
        if (!preparado)
        {
            return;
        }

        origenCapa = transform.position;
        origenCamara = camaraReferencia.transform.position;
    }

    private void OnValidate()
    {
        factorDesplazamiento = Mathf.Clamp01(factorDesplazamiento);
    }
}
