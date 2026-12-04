using UnityEngine;
using UnityEngine.Rendering;

// Tres llamas, un halo y unas brasas dibujados con mallas sin texturas.
[DisallowMultipleComponent]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class FuegoVisual2D : MonoBehaviour
{
    [SerializeField] private Material materialFuego;
    [SerializeField] private string sortingLayerName = "Default";
    [SerializeField] private int sortingOrder = 8;
    [SerializeField, Min(0.1f)] private float altura = 2.2f;
    [SerializeField, Min(0.1f)] private float anchoBase = 0.9f;
    [SerializeField, Range(0f, 1.2f)] private float intensidad = 1f;

    private const int Filas = 12;
    private const int Columnas = 5;
    private const int Lenguas = 3;
    private const int SegmentosHalo = 24;
    private const int CantidadBrasas = 8;

    private Mesh llamas;
    private Mesh halo;
    private Mesh brasas;
    private MeshRenderer rendererLlamas;
    private MeshRenderer rendererHalo;
    private MeshRenderer rendererBrasas;
    private GameObject objetoHalo;
    private GameObject objetoBrasas;
    private Material materialPropio;
    private Vector3[] verticesLlamas;
    private Color[] coloresLlamas;
    private Vector3[] verticesHalo;
    private Color[] coloresHalo;
    private Vector3[] verticesBrasas;
    private Color[] coloresBrasas;
    private float tiempo;
    private bool preparado;
    private bool actualizar = true;

    public float Intensidad
    {
        get => intensidad;
        set
        {
            float valor = Mathf.Clamp(value, 0f, 1.2f);
            if (Mathf.Approximately(intensidad, valor)) return;
            intensidad = valor;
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
                Debug.LogWarning("FuegoVisual2D necesita el shader Juego/FuegoVertex.", this);
                enabled = false;
                return;
            }
            materialPropio = new Material(shader) { name = "FuegoTemporal", hideFlags = HideFlags.DontSave };
            materialFuego = materialPropio;
        }

        rendererLlamas = GetComponent<MeshRenderer>();
        llamas = CrearMesh("Llamas");
        GetComponent<MeshFilter>().sharedMesh = llamas;
        halo = CrearHijo("HaloDeFuego", out objetoHalo, out rendererHalo);
        brasas = CrearHijo("BrasasDeFuego", out objetoBrasas, out rendererBrasas);

        verticesLlamas = new Vector3[Lenguas * Filas * Columnas];
        coloresLlamas = new Color[verticesLlamas.Length];
        verticesHalo = new Vector3[1 + SegmentosHalo * 2];
        coloresHalo = new Color[verticesHalo.Length];
        verticesBrasas = new Vector3[CantidadBrasas * 4];
        coloresBrasas = new Color[verticesBrasas.Length];
        llamas.vertices = verticesLlamas;
        halo.vertices = verticesHalo;
        brasas.vertices = verticesBrasas;
        llamas.triangles = IndicesDeLenguas();
        halo.triangles = IndicesDeHalo();
        brasas.triangles = IndicesDeRombos(CantidadBrasas);

        preparado = true;
        ActualizarRenderers();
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
        if (!preparado || intensidad < 0.05f) return;
        // El tiempo escalado deja quieto el fuego cuando el juego está en pausa.
        float paso = Time.deltaTime;
        if (paso <= 0f && !actualizar) return;
        tiempo += paso;
        Dibujar();
    }

    private void Dibujar()
    {
        float fuerza = Mathf.Clamp01(intensidad);
        float crecimiento = Mathf.Lerp(0.45f, 1f, fuerza);
        for (int lengua = 0; lengua < Lenguas; lengua++)
        {
            float escalaAltura = lengua == 0 ? 1f : lengua == 1 ? 0.79f : 0.58f;
            float escalaAncho = lengua == 0 ? 1f : lengua == 1 ? 0.7f : 0.37f;
            float desplazamiento = lengua == 1 ? anchoBase * 0.075f : lengua == 2 ? -anchoBase * 0.05f : 0f;
            Color color = lengua == 0 ? new Color(1f, 0.08f, 0.012f) :
                lengua == 1 ? new Color(1f, 0.36f, 0.025f) : new Color(1f, 0.88f, 0.18f);
            float fase = lengua * 1.7f;
            float alto = altura * escalaAltura * crecimiento * (0.94f + Mathf.Sin(tiempo * 3.4f + fase) * 0.06f);
            for (int fila = 0; fila < Filas; fila++)
            {
                float t = (float)fila / (Filas - 1);
                float centro = desplazamiento + Mathf.Sin(tiempo * 2.8f + t * 3.8f + fase) * anchoBase * 0.12f * t;
                float medioAncho = anchoBase * 0.5f * escalaAncho * Mathf.Pow(1f - t, 0.7f) *
                    (1f + 0.19f * Mathf.Sin(t * Mathf.PI));
                for (int columna = 0; columna < Columnas; columna++)
                {
                    int indice = lengua * Filas * Columnas + fila * Columnas + columna;
                    float lado = (float)columna / (Columnas - 1) * 2f - 1f;
                    verticesLlamas[indice] = new Vector3(centro + lado * medioAncho, t * alto, 0f);
                    Color tono = color;
                    float borde = columna == 0 || columna == Columnas - 1 ? 0f : 1f;
                    tono.a = fuerza * borde * Mathf.Lerp(0.94f, 0.55f, t);
                    coloresLlamas[indice] = tono;
                }
            }
        }

        Vector3 centroHalo = new Vector3(0f, altura * 0.42f * crecimiento, 0f);
        verticesHalo[0] = centroHalo;
        coloresHalo[0] = new Color(1f, 0.035f, 0.005f, 0.22f * fuerza);
        float pulso = 0.96f + 0.04f * Mathf.Sin(tiempo * 2f);
        for (int anillo = 0; anillo < 2; anillo++)
        {
            float radio = anillo == 0 ? 0.45f : 1f;
            for (int segmento = 0; segmento < SegmentosHalo; segmento++)
            {
                int indice = 1 + anillo * SegmentosHalo + segmento;
                float angulo = segmento * Mathf.PI * 2f / SegmentosHalo;
                verticesHalo[indice] = centroHalo + new Vector3(Mathf.Cos(angulo) * anchoBase * 1.1f * radio,
                    Mathf.Sin(angulo) * altura * 0.7f * crecimiento * radio, 0f) * pulso;
                coloresHalo[indice] = new Color(1f, 0.035f, 0.005f, anillo == 0 ? 0.1f * fuerza : 0f);
            }
        }

        for (int brasa = 0; brasa < CantidadBrasas; brasa++)
        {
            float progreso = Mathf.Repeat(brasa * 0.173f + tiempo * (0.24f + brasa * 0.017f), 1f);
            float x = Mathf.Sin(brasa * 2.3f + tiempo * 1.2f + progreso * 2f) * anchoBase * (0.2f + progreso * 0.2f);
            Vector3 posicion = new Vector3(x, altura * crecimiento * (0.15f + progreso * 1.25f), 0f);
            float radio = 0.018f + (brasa % 3) * 0.009f;
            Color color = Color.Lerp(new Color(1f, 0.7f, 0.08f), new Color(1f, 0.12f, 0.01f), progreso);
            color.a = Mathf.Sin(progreso * Mathf.PI) * 0.82f * fuerza;
            EscribirRombo(verticesBrasas, coloresBrasas, brasa, posicion, radio, color);
        }

        SubirDatos(llamas, verticesLlamas, coloresLlamas,
            new Bounds(new Vector3(0f, altura * 0.6f, 0f), new Vector3(anchoBase * 2f, altura * 1.6f, 0.1f)));
        SubirDatos(halo, verticesHalo, coloresHalo,
            new Bounds(centroHalo, new Vector3(anchoBase * 2.4f, altura * 1.6f, 0.1f)));
        SubirDatos(brasas, verticesBrasas, coloresBrasas,
            new Bounds(new Vector3(0f, altura * 0.7f, 0f), new Vector3(anchoBase * 1.5f, altura * 1.6f, 0.1f)));
        actualizar = false;
    }

    private void ActualizarRenderers()
    {
        ConfigurarRenderer(rendererLlamas, sortingOrder);
        ConfigurarRenderer(rendererHalo, sortingOrder - 1);
        ConfigurarRenderer(rendererBrasas, sortingOrder + 1);
    }

    private void ConfigurarRenderer(MeshRenderer renderer, int orden)
    {
        renderer.sharedMaterial = materialFuego;
        renderer.sortingLayerName = string.IsNullOrEmpty(sortingLayerName) ? "Default" : sortingLayerName;
        renderer.sortingOrder = orden;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.lightProbeUsage = LightProbeUsage.Off;
        renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
    }

    private void AplicarVisibilidad()
    {
        if (!preparado) return;
        bool visible = isActiveAndEnabled && intensidad >= 0.05f;
        rendererLlamas.enabled = visible;
        rendererHalo.enabled = visible;
        rendererBrasas.enabled = visible;
    }

    private Mesh CrearHijo(string nombre, out GameObject objeto, out MeshRenderer renderer)
    {
        objeto = new GameObject(nombre) { hideFlags = HideFlags.DontSave, layer = gameObject.layer };
        objeto.transform.SetParent(transform, false);
        Mesh mesh = CrearMesh(nombre);
        objeto.AddComponent<MeshFilter>().sharedMesh = mesh;
        renderer = objeto.AddComponent<MeshRenderer>();
        return mesh;
    }

    private static Mesh CrearMesh(string nombre)
    {
        var mesh = new Mesh { name = nombre, hideFlags = HideFlags.DontSave };
        mesh.MarkDynamic();
        return mesh;
    }

    private static void SubirDatos(Mesh mesh, Vector3[] vertices, Color[] colores, Bounds limites)
    {
        mesh.vertices = vertices;
        mesh.colors = colores;
        mesh.bounds = limites;
    }

    private static int[] IndicesDeLenguas()
    {
        var indices = new int[Lenguas * (Filas - 1) * (Columnas - 1) * 6];
        int cursor = 0;
        for (int lengua = 0; lengua < Lenguas; lengua++)
            for (int fila = 0; fila < Filas - 1; fila++)
                for (int columna = 0; columna < Columnas - 1; columna++)
                {
                    int a = lengua * Filas * Columnas + fila * Columnas + columna;
                    indices[cursor++] = a;
                    indices[cursor++] = a + Columnas;
                    indices[cursor++] = a + 1;
                    indices[cursor++] = a + 1;
                    indices[cursor++] = a + Columnas;
                    indices[cursor++] = a + Columnas + 1;
                }
        return indices;
    }

    private static int[] IndicesDeHalo()
    {
        var indices = new int[SegmentosHalo * 9];
        int cursor = 0;
        for (int s = 0; s < SegmentosHalo; s++)
        {
            int a = 1 + s;
            int b = 1 + (s + 1) % SegmentosHalo;
            int c = a + SegmentosHalo;
            int d = b + SegmentosHalo;
            indices[cursor++] = 0; indices[cursor++] = a; indices[cursor++] = b;
            indices[cursor++] = a; indices[cursor++] = c; indices[cursor++] = b;
            indices[cursor++] = b; indices[cursor++] = c; indices[cursor++] = d;
        }
        return indices;
    }

    private static int[] IndicesDeRombos(int cantidad)
    {
        var indices = new int[cantidad * 6];
        for (int i = 0; i < cantidad; i++)
        {
            int v = i * 4;
            int t = i * 6;
            indices[t] = v; indices[t + 1] = v + 1; indices[t + 2] = v + 2;
            indices[t + 3] = v; indices[t + 4] = v + 2; indices[t + 5] = v + 3;
        }
        return indices;
    }

    private static void EscribirRombo(Vector3[] vertices, Color[] colores, int indice, Vector3 centro, float radio, Color color)
    {
        int v = indice * 4;
        vertices[v] = centro + Vector3.up * radio;
        vertices[v + 1] = centro + Vector3.right * radio;
        vertices[v + 2] = centro + Vector3.down * radio;
        vertices[v + 3] = centro + Vector3.left * radio;
        for (int i = 0; i < 4; i++) colores[v + i] = color;
    }

    private void OnDisable()
    {
        AplicarVisibilidad();
    }

    private void OnDestroy()
    {
        Liberar(llamas);
        Liberar(halo);
        Liberar(brasas);
        Liberar(materialPropio);
        Liberar(objetoHalo);
        Liberar(objetoBrasas);
    }

    private static void Liberar(Object objeto)
    {
        if (objeto == null) return;
        if (Application.isPlaying) Destroy(objeto);
        else DestroyImmediate(objeto);
    }

    private void OnValidate()
    {
        altura = Mathf.Max(0.1f, altura);
        anchoBase = Mathf.Max(0.1f, anchoBase);
        intensidad = Mathf.Clamp(intensidad, 0f, 1.2f);
        actualizar = true;
        if (preparado)
        {
            ActualizarRenderers();
            AplicarVisibilidad();
        }
    }
}
