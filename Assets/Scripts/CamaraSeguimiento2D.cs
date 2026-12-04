using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(Camera))]
[DefaultExecutionOrder(-100)]
public class CamaraSeguimiento2D : MonoBehaviour
{
    [SerializeField] private Transform jugador;
    [SerializeField] private Vector3 desplazamiento = new Vector3(3f, 1f, -10f);
    [SerializeField, Min(0.01f)] private float tiempoSuavizado = 0.18f;
    [SerializeField] private bool limitarAlNivel = true;
    // Rect guarda X, Y, ancho y alto: estos valores abarcan X 0..118 e Y -3..18.
    [SerializeField] private Rect limitesNivel = new Rect(0f, -3f, 118f, 21f);

    private Camera camara;
    private Vector3 velocidadSuavizado;

    private void Awake()
    {
        camara = GetComponent<Camera>();
        camara.orthographic = true;
    }

    private void Start()
    {
        CentrarAhora();
    }

    // Seguir después del movimiento del jugador evita que la cámara se adelante al cuerpo.
    private void LateUpdate()
    {
        if (jugador == null || Time.deltaTime <= 0f)
        {
            return;
        }

        Vector3 destino = Limitar(jugador.position + desplazamiento);
        Vector3 posicion = Vector3.SmoothDamp(transform.position, destino,
            ref velocidadSuavizado, tiempoSuavizado, Mathf.Infinity, Time.deltaTime);
        transform.position = Limitar(posicion);
    }

    // Colocar la cámara sin transición al iniciar o al devolver al jugador al comienzo.
    public void CentrarAhora()
    {
        if (jugador == null)
        {
            return;
        }

        if (camara == null)
        {
            camara = GetComponent<Camera>();
        }

        velocidadSuavizado = Vector3.zero;
        transform.position = Limitar(jugador.position + desplazamiento);
    }

    private Vector3 Limitar(Vector3 posicion)
    {
        if (!limitarAlNivel || camara == null)
        {
            return posicion;
        }

        // También se cuenta el tamaño de la vista para no mostrar fuera del nivel.
        float mitadAlto = camara.orthographicSize;
        float mitadAncho = mitadAlto * camara.aspect;
        float minimoX = limitesNivel.xMin + mitadAncho;
        float maximoX = limitesNivel.xMax - mitadAncho;
        float minimoY = limitesNivel.yMin + mitadAlto;
        float maximoY = limitesNivel.yMax - mitadAlto;

        posicion.x = minimoX <= maximoX
            ? Mathf.Clamp(posicion.x, minimoX, maximoX)
            : limitesNivel.center.x;
        posicion.y = minimoY <= maximoY
            ? Mathf.Clamp(posicion.y, minimoY, maximoY)
            : limitesNivel.center.y;
        return posicion;
    }

    private void OnValidate()
    {
        tiempoSuavizado = Mathf.Max(0.01f, tiempoSuavizado);
        limitesNivel.width = Mathf.Max(1f, limitesNivel.width);
        limitesNivel.height = Mathf.Max(1f, limitesNivel.height);
    }
}
