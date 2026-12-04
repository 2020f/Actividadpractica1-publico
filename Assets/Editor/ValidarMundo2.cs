using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

// Revisa la escena guardada sin generar geometría ni modificar recursos.
public static class ValidarMundo2
{
    private const string Escena = "Assets/Scenes/NocheDeCenizas.unity";
    private const string Mundo1 = "Assets/Scenes/BosqueDelHambre.unity";
    [Serializable]
    private sealed class Resultado
    {
        public int checks;
        public int tiles;
        public int alimentos;
        public int enemigos;
        public bool passed;
        public string finishedUtc;
        public List<string> errors = new List<string>();
    }
    private static Resultado resultado;

    [MenuItem("Mundo 2/Validar Noche de Cenizas")]
    public static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Detén Play antes de validar el mundo 2.");
        resultado = new Resultado();
        Scene anterior = SceneManager.GetActiveScene();
        Scene noche = SceneManager.GetSceneByPath(Escena);
        bool abierta = !noche.isLoaded;
        try
        {
            if (abierta) noche = EditorSceneManager.OpenScene(Escena, OpenSceneMode.Additive);
            Revisar(noche);
            RevisarConexionMundo1();
        }
        catch (Exception error) { resultado.errors.Add("Revisión incompleta: " + error); }
        finally
        {
            if (abierta && noche.IsValid() && noche.isLoaded) EditorSceneManager.CloseScene(noche, true);
            if (anterior.IsValid() && anterior.isLoaded) SceneManager.SetActiveScene(anterior);
            resultado.passed = resultado.errors.Count == 0;
            resultado.finishedUtc = DateTime.UtcNow.ToString("o");
            string carpeta = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs"));
            Directory.CreateDirectory(carpeta);
            File.WriteAllText(Path.Combine(carpeta, "mundo2-config.json"), JsonUtility.ToJson(resultado, true));
        }
        foreach (string error in resultado.errors) Debug.LogError("MUNDO2 CONFIG FAIL: " + error);
        string resumen = $"MUNDO2 CONFIG {(resultado.passed ? "PASS" : "FAIL")}: {resultado.checks} comprobaciones, {resultado.errors.Count} errores.";
        if (!resultado.passed) throw new InvalidOperationException(resumen);
        Debug.Log(resumen);
    }

    private static void Revisar(Scene escena)
    {
        string[] orden = EditorBuildSettings.scenes.Where(item => item.enabled).Select(item => item.path).Take(3).ToArray();
        Check(orden.SequenceEqual(new[] { Mundo1, Escena, "Assets/Scenes/nivel1.unity" }), "Build conserva mundo 1, mundo 2 y nivel1, en ese orden.");
        Check(Componentes<Transform>(escena).All(item => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(item.gameObject) == 0), "No faltan scripts en la escena.");
        MovimientoJugador[] jugadores = Componentes<MovimientoJugador>(escena);
        SupervivenciaJugador[] reglas = Componentes<SupervivenciaJugador>(escena);
        Check(jugadores.Length == 1 && reglas.Length == 1 && jugadores[0].gameObject == reglas[0].gameObject, "Hay un jugador con movimiento y supervivencia.");
        if (jugadores.Length != 1 || reglas.Length != 1) return;
        var datos = new SerializedObject(reglas[0]);
        Check(new SerializedObject(jugadores[0]).FindProperty("totalColeccionables").intValue == 24, "El contador total es 24.");
        Check(Mathf.Approximately(datos.FindProperty("consumoPorSegundo").floatValue, 3f), "El hambre consume 3 de energía por segundo.");
        Check(Mathf.Approximately(datos.FindProperty("danoEnemigo").floatValue, 30f), "Los enemigos restan 30 de energía.");
        Check(reglas[0].AlimentosParaRefugio >= 12 && reglas[0].AlimentosParaRefugio <= 24, "La salida requiere al menos 12 alimentos alcanzables.");
        foreach (string campo in new[] { "barraEnergia", "textoEnergia", "textoComidas", "textoProgreso", "textoMensaje", "textoPausa", "textoMeta", "panelVictoria", "camaraSeguimiento" })
            Check(datos.FindProperty(campo) != null && datos.FindProperty(campo).objectReferenceValue != null, "Está asignada la interfaz: " + campo + ".");
        Check(Componentes<TMP_Text>(escena).Any(item => item.text.ToUpperInvariant().Contains("NOCHE") && item.text.ToUpperInvariant().Contains("CENIZAS")), "La interfaz identifica Noche de Cenizas.");

        Tilemap[] mapas = Componentes<Tilemap>(escena);
        Check(mapas.Count(item => item.GetComponent<TilemapCollider2D>() != null) >= 2, "El terreno y las plataformas tienen TilemapCollider2D.");
        foreach (Tilemap mapa in mapas)
        {
            if (mapa.GetComponent<TilemapCollider2D>() != null)
            {
                CompositeCollider2D geometria = mapa.GetComponent<CompositeCollider2D>();
                Check(geometria != null && geometria.pathCount > 0, mapa.name + " tiene geometría de colisión generada.");
            }
            bool spritesValidos = true;
            foreach (Vector3Int celda in mapa.cellBounds.allPositionsWithin)
            {
                if (!mapa.HasTile(celda)) continue;
                resultado.tiles++;
                spritesValidos &= mapa.GetTile(celda) is Tile && mapa.GetSprite(celda) != null;
            }
            Check(spritesValidos, mapa.name + " usa Tiles nativos y sprites válidos.");
        }
        Check(resultado.tiles >= 200, "El mundo contiene al menos 200 celdas de Tilemap.");

        AlimentoEnergia[] alimentos = Componentes<AlimentoEnergia>(escena);
        resultado.alimentos = alimentos.Length;
        Check(alimentos.Length == 24, "Hay 24 alimentos.");
        foreach (AlimentoEnergia alimento in alimentos)
        {
            BoxCollider2D caja = alimento.GetComponent<BoxCollider2D>();
            Check(alimento.CompareTag("Collectible") && alimento.gameObject.layer == 8 && caja != null && caja.isTrigger,
                alimento.name + " conserva la identificación y el trigger de alimento.");
            Check(alimento.GetComponentsInChildren<SpriteRenderer>(true).Any(item => item.sprite != null), alimento.name + " tiene sprite visible.");
        }
        SimpleEnemy[] simples = Componentes<SimpleEnemy>(escena);
        ComplexEnemy[] complejos = Componentes<ComplexEnemy>(escena);
        resultado.enemigos = simples.Length + complejos.Length;
        Check(simples.Length == 6 && complejos.Length == 6, "Hay seis enemigos simples y seis complejos.");
        foreach (MonoBehaviour enemigo in simples.Cast<MonoBehaviour>().Concat(complejos))
            Check(enemigo.CompareTag("Enemy") && enemigo.gameObject.layer == 9 && enemigo.GetComponent<Rigidbody2D>() != null &&
                enemigo.GetComponent<Collider2D>() != null && enemigo.GetComponent<Animator>()?.runtimeAnimatorController != null,
                enemigo.name + " tiene identificación, física y animación.");
        PuntoControl[] campamentos = Componentes<PuntoControl>(escena).OrderBy(item => item.Identificador).ToArray();
        Check(campamentos.Select(item => item.Identificador).SequenceEqual(new[] { 1, 2, 3, 4 }), "Hay cuatro campamentos distintos.");
        foreach (PuntoControl campamento in campamentos)
            Check(new SerializedObject(campamento).FindProperty("puntoReaparicion").objectReferenceValue != null && campamento.GetComponent<Collider2D>().isTrigger,
                campamento.name + " tiene detector y marcador de reaparición.");
        Check(Componentes<MetaRefugio>(escena).Length == 1, "Existe una salida final.");

        FuegoCiclico2D[] fuegos = Componentes<FuegoCiclico2D>(escena);
        PeligroTermico2D[] peligros = Componentes<PeligroTermico2D>(escena);
        Check(fuegos.Length == 7, "Hay siete trampas de fuego cíclico.");
        var peligrosCiclicos = new HashSet<PeligroTermico2D>();
        foreach (FuegoCiclico2D fuego in fuegos)
        {
            var fuegoDatos = new SerializedObject(fuego);
            var peligro = fuegoDatos.FindProperty("peligro").objectReferenceValue as PeligroTermico2D;
            var visual = fuegoDatos.FindProperty("visual").objectReferenceValue as FuegoVisual2D;
            Check(peligro != null && visual != null, fuego.name + " conecta peligro y fuego visual.");
            if (peligro != null) peligrosCiclicos.Add(peligro);
            Check(peligro != null && Mathf.Approximately(new SerializedObject(peligro).FindProperty("dano").floatValue, 30f),
                fuego.name + " configura 30 de daño térmico.");
            Check(fuegoDatos.FindProperty("duracionAdvertencia").floatValue > 0 && fuegoDatos.FindProperty("duracionEncendido").floatValue > 0 &&
                fuegoDatos.FindProperty("duracionApagado").floatValue > 0, fuego.name + " tiene advertencia, encendido y descanso.");
            Material material = visual != null ? new SerializedObject(visual).FindProperty("materialFuego").objectReferenceValue as Material : null;
            if (material == null && visual != null) material = visual.GetComponent<MeshRenderer>()?.sharedMaterial;
            Check(visual != null && visual.GetComponent<MeshFilter>() != null && material != null && material.shader != null,
                fuego.name + " dibuja el fuego mediante malla y material nativos.");
        }
        Check(peligros.Length - peligrosCiclicos.Count == 3, "Hay tres zonas de lava estática adicionales.");
        foreach (PeligroTermico2D peligro in peligros)
            Check(peligro.GetComponent<Collider2D>() != null && peligro.GetComponent<Collider2D>().isTrigger &&
                new SerializedObject(peligro).FindProperty("dano").floatValue > 0f, peligro.name + " tiene trigger y daño configurado.");
        PlataformaMovil2D[] plataformas = Componentes<PlataformaMovil2D>(escena);
        Check(plataformas.Length == 3, "Hay tres plataformas móviles.");
        foreach (PlataformaMovil2D plataforma in plataformas)
            Check(plataforma.GetComponent<Rigidbody2D>()?.bodyType == RigidbodyType2D.Kinematic &&
                plataforma.GetComponent<Collider2D>() != null && !plataforma.GetComponent<Collider2D>().isTrigger && plataforma.Rango.sqrMagnitude > 0,
                plataforma.name + " usa cuerpo cinemático y recorrido de movimiento.");

        Camera camara = Componentes<Camera>(escena).SingleOrDefault(item => item.CompareTag("MainCamera"));
        CamaraSeguimiento2D seguimiento = camara != null ? camara.GetComponent<CamaraSeguimiento2D>() : null;
        Check(camara != null && camara.orthographic && seguimiento != null, "La cámara es ortográfica y sigue al jugador.");
        if (seguimiento != null)
        {
            Check(new SerializedObject(seguimiento).FindProperty("limitesNivel").rectValue == new Rect(0, -4, 145, 24), "La cámara limita la vista al mundo 2.");
            Check(new SerializedObject(seguimiento).FindProperty("jugador").objectReferenceValue == jugadores[0].transform,
                "La cámara sigue al jugador del segundo mundo.");
        }
        Canvas canvas = Componentes<Canvas>(escena).FirstOrDefault(item => item.isRootCanvas);
        Check(canvas != null && camara != null && canvas.renderMode == RenderMode.ScreenSpaceCamera && canvas.worldCamera == camara &&
            canvas.planeDistance > camara.nearClipPlane && canvas.planeDistance < camara.farClipPlane, "El HUD queda dentro de la cámara y sus planos de recorte.");
        Check(Componentes<Parallax2D>(escena).Length == 3, "El mundo conserva tres capas de parallax.");
        ProgresionMundos[] conexiones = Componentes<ProgresionMundos>(escena);
        Check(conexiones.Length == 1 && NombreEscena(new SerializedObject(conexiones[0]).FindProperty("escenaAnterior").stringValue) == "BosqueDelHambre",
            "El mundo 2 conoce la escena anterior.");
        for (int a = 0; a < 32; a++)
            for (int b = a; b < 32; b++)
                Check(Physics2D.GetIgnoreLayerCollision(a, b) == (a == 9 && b == 9), "La matriz conserva " + a + "/" + b + ".");
    }

    private static void RevisarConexionMundo1()
    {
        Scene escena = SceneManager.GetSceneByPath(Mundo1);
        bool abierta = !escena.isLoaded;
        try
        {
            if (abierta) escena = EditorSceneManager.OpenScene(Mundo1, OpenSceneMode.Additive);
            ProgresionMundos[] conexiones = Componentes<ProgresionMundos>(escena);
            Check(conexiones.Length == 1 && NombreEscena(new SerializedObject(conexiones[0]).FindProperty("escenaSiguiente").stringValue) == "NocheDeCenizas",
                "El mundo 1 enlaza con el mundo 2.");
        }
        finally { if (abierta && escena.IsValid() && escena.isLoaded) EditorSceneManager.CloseScene(escena, true); }
    }
    private static string NombreEscena(string valor) => Path.GetFileNameWithoutExtension(valor);
    private static T[] Componentes<T>(Scene escena) where T : Component => escena.GetRootGameObjects().SelectMany(item => item.GetComponentsInChildren<T>(true)).ToArray();
    private static void Check(bool condicion, string descripcion) { resultado.checks++; if (!condicion) resultado.errors.Add(descripcion); }
}
