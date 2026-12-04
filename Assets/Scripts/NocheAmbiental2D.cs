using UnityEngine;
using UnityEngine.Rendering;

// Brasas lentas y estrellas opcionales en una sola malla, sin ParticleSystem.
[DisallowMultipleComponent]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class NocheAmbiental2D : MonoBehaviour
{
    [SerializeField] private Material materialFuego;
    [SerializeField] private string sortingLayerName = "Default";
    [SerializeField] private int sortingOrder = 6;
    [SerializeField] private Rect area = new Rect(0f, -1f, 145f, 12f);
    [SerializeField, Range(0, 160)] private int cantidadBrasas = 40;
    [SerializeField, Range(0, 160)] private int cantidadEstrellas = 40;
    [SerializeField] private Vector2 velocidadVertical = new Vector2(0.1f, 0.32f);
    [SerializeField, Range(0f, 1.2f)] private float intensidad = 0.8f;

    private Mesh mesh;
    private MeshRenderer rendererAmbiental;
    private Material materialPropio;
    private Vector3[] vertices;
    private Color[] colores;
    private int brasasPreparadas = -1;
    private int estrellasPreparadas = -1;
    private float tiempo;
    private bool actualizar = true;

    public float Intensidad
    {
        get => intensidad;
        set
        {
            intensidad = Mathf.Clamp(value, 0f, 1.2f);
            actualizar = true;
            AplicarVisibilidad();
        }
    }

    private void Awake()
    {
        if (materialFuego == null)
        {
            Shader shader = Shader.Find("Juego/FuegoVertex");
            if (shader == null)
            {
                Debug.LogWarning("NocheAmbiental2D necesita el shader Juego/FuegoVertex.", this);
                enabled = false;
                return;
            }
            materialPropio = new Material(shader) { name = "BrasasTemporales", hideFlags = HideFlags.DontSave };
            materialFuego = materialPropio;
        }
        mesh = new Mesh { name = "BrasasYEstrellas", hideFlags = HideFlags.DontSave };
        mesh.MarkDynamic();
        GetComponent<MeshFilter>().sharedMesh = mesh;
        rendererAmbiental = GetComponent<MeshRenderer>();
        ConfigurarRenderer();
        PrepararDatos();
        Dibujar();
        AplicarVisibilidad();
    }

    private void OnEnable()
    {
        actualizar = true;
        AplicarVisibilidad();
    }

    private void Update()
    {
        if (mesh == null || intensidad < 0.05f) return;
        if (Time.deltaTime <= 0f && !actualizar) return;
        tiempo += Time.deltaTime;
        PrepararDatos();
        Dibujar();
    }

    private void PrepararDatos()
    {
        if (cantidadBrasas == brasasPreparadas && cantidadEstrellas == estrellasPreparadas) return;
        brasasPreparadas = cantidadBrasas;
        estrellasPreparadas = cantidadEstrellas;
        int cantidad = cantidadBrasas + cantidadEstrellas;
        vertices = new Vector3[cantidad * 4];
        colores = new Color[cantidad * 4];
        var indices = new int[cantidad * 6];
        for (int i = 0; i < cantidad; i++)
        {
            int v = i * 4;
            int t = i * 6;
            indices[t] = v; indices[t + 1] = v + 1; indices[t + 2] = v + 2;
            indices[t + 3] = v; indices[t + 4] = v + 2; indices[t + 5] = v + 3;
        }
        mesh.Clear();
        mesh.vertices = vertices;
        mesh.triangles = indices;
    }

    private void Dibujar()
    {
        float fuerza = Mathf.Clamp01(intensidad);
        for (int i = 0; i < cantidadBrasas; i++)
        {
            float velocidad = Mathf.Lerp(velocidadVertical.x, velocidadVertical.y, Fraccion(i + 31));
            float recorrido = Fraccion(i + 7) + tiempo * velocidad / area.height;
            float progreso = Mathf.Repeat(recorrido, 1f);
            float x = area.xMin + Mathf.Repeat(Fraccion(i + 13) * area.width + tiempo * 0.045f +
                Mathf.Sin(tiempo * 0.3f + i) * 0.3f, area.width);
            float y = area.yMin + progreso * area.height;
            Color color = Color.Lerp(new Color(1f, 0.25f, 0.035f), new Color(1f, 0.65f, 0.13f), Fraccion(i + 1));
            color.a = Mathf.Sin(progreso * Mathf.PI) * (0.3f + 0.3f * Fraccion(i + 9)) * fuerza;
            EscribirRombo(i, new Vector3(x, y, 0f), Mathf.Lerp(0.018f, 0.045f, Fraccion(i + 19)), color);
        }
        for (int i = 0; i < cantidadEstrellas; i++)
        {
            float x = area.xMin + area.width * Fraccion(i + 203);
            float y = area.yMin + area.height * Mathf.Lerp(0.55f, 0.98f, Fraccion(i + 307));
            float brillo = 0.3f + 0.2f * Mathf.Sin(tiempo * 0.65f + i * 1.7f);
            Color color = new Color(0.78f, 0.87f, 1f, brillo * fuerza);
            EscribirRombo(cantidadBrasas + i, new Vector3(x, y, 0f),
                Mathf.Lerp(0.012f, 0.035f, Fraccion(i + 401)), color);
        }
        mesh.vertices = vertices;
        mesh.colors = colores;
        mesh.bounds = new Bounds(new Vector3(area.center.x, area.center.y, 0f),
            new Vector3(area.width + 0.2f, area.height + 0.2f, 0.1f));
        actualizar = false;
    }

    private void EscribirRombo(int indice, Vector3 centro, float radio, Color color)
    {
        int v = indice * 4;
        vertices[v] = centro + Vector3.up * radio;
        vertices[v + 1] = centro + Vector3.right * radio;
        vertices[v + 2] = centro + Vector3.down * radio;
        vertices[v + 3] = centro + Vector3.left * radio;
        for (int i = 0; i < 4; i++) colores[v + i] = color;
    }

    // Semillas locales: no altera UnityEngine.Random ni el comportamiento del juego.
    private static float Fraccion(int semilla)
    {
        float valor = Mathf.Sin(semilla * 12.9898f) * 43758.5453f;
        return valor - Mathf.Floor(valor);
    }

    private void ConfigurarRenderer()
    {
        rendererAmbiental.sharedMaterial = materialFuego;
        rendererAmbiental.sortingLayerName = string.IsNullOrEmpty(sortingLayerName) ? "Default" : sortingLayerName;
        rendererAmbiental.sortingOrder = sortingOrder;
        rendererAmbiental.shadowCastingMode = ShadowCastingMode.Off;
        rendererAmbiental.receiveShadows = false;
        rendererAmbiental.lightProbeUsage = LightProbeUsage.Off;
        rendererAmbiental.reflectionProbeUsage = ReflectionProbeUsage.Off;
    }

    private void AplicarVisibilidad()
    {
        if (rendererAmbiental != null)
            rendererAmbiental.enabled = isActiveAndEnabled && intensidad >= 0.05f;
    }

    private void OnDisable()
    {
        AplicarVisibilidad();
    }

    private void OnDestroy()
    {
        if (mesh != null)
        {
            if (Application.isPlaying) Destroy(mesh);
            else DestroyImmediate(mesh);
        }
        // El material asignado por el builder pertenece al proyecto y se conserva.
        if (materialPropio != null)
        {
            if (Application.isPlaying) Destroy(materialPropio);
            else DestroyImmediate(materialPropio);
        }
    }

    private void OnValidate()
    {
        area.width = Mathf.Max(0.1f, area.width);
        area.height = Mathf.Max(0.1f, area.height);
        cantidadBrasas = Mathf.Clamp(cantidadBrasas, 0, 160);
        cantidadEstrellas = Mathf.Clamp(cantidadEstrellas, 0, 160);
        velocidadVertical.x = Mathf.Max(0.01f, velocidadVertical.x);
        velocidadVertical.y = Mathf.Max(velocidadVertical.x, velocidadVertical.y);
        intensidad = Mathf.Clamp(intensidad, 0f, 1.2f);
        actualizar = true;
        if (rendererAmbiental != null)
        {
            ConfigurarRenderer();
            AplicarVisibilidad();
        }
    }
}
