using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

// Revisa la configuración guardada sin cambiar escenas ni recursos.
public static class ValidarBosque
{
    private const string ScenePath = "Assets/Scenes/BosqueDelHambre.unity";
    [Serializable]
    private sealed class Resultado
    {
        public int checks;
        public int tilesColocados;
        public int alimentos;
        public int enemigos;
        public bool passed;
        public string finishedUtc;
        public List<string> errors = new List<string>();
    }
    private static Resultado resultado;

    [MenuItem("Bosque del hambre/Validar configuración")]
    public static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Detén Play antes de validar el bosque.");
        resultado = new Resultado();
        Scene anterior = SceneManager.GetActiveScene();
        Scene escena = SceneManager.GetSceneByPath(ScenePath);
        bool abiertaParaValidar = !escena.isLoaded;
        try
        {
            if (abiertaParaValidar) escena = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            Revisar(escena);
        }
        catch (Exception error) { resultado.errors.Add("No se pudo completar la revisión: " + error); }
        finally
        {
            if (abiertaParaValidar && escena.IsValid() && escena.isLoaded) EditorSceneManager.CloseScene(escena, true);
            if (anterior.IsValid() && anterior.isLoaded) SceneManager.SetActiveScene(anterior);
            resultado.passed = resultado.errors.Count == 0;
            resultado.finishedUtc = DateTime.UtcNow.ToString("o");
            string carpeta = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs"));
            Directory.CreateDirectory(carpeta);
            File.WriteAllText(Path.Combine(carpeta, "bosque-hambre-config.json"), JsonUtility.ToJson(resultado, true));
        }
        foreach (string error in resultado.errors) Debug.LogError("BOSQUE CONFIG FAIL: " + error);
        string resumen = $"BOSQUE CONFIG {(resultado.passed ? "PASS" : "FAIL")}: {resultado.checks} comprobaciones, {resultado.errors.Count} errores.";
        if (!resultado.passed) throw new InvalidOperationException(resumen);
        Debug.Log(resumen);
    }

    private static void Revisar(Scene escena)
    {
        Comprobar(escena.IsValid() && escena.isLoaded, "La escena del bosque se puede abrir.");
        EditorBuildSettingsScene primera = EditorBuildSettings.scenes.FirstOrDefault(item => item.enabled);
        Comprobar(primera != null && primera.path == ScenePath, "El bosque es la primera escena habilitada de compilación.");
        Comprobar(AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/Scenes/nivel1.unity") != null, "La escena anterior nivel1 sigue disponible.");
        Comprobar(Componentes<Transform>(escena).All(item => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(item.gameObject) == 0),
            "No hay componentes con scripts ausentes.");
        MovimientoJugador[] jugadores = Componentes<MovimientoJugador>(escena);
        SupervivenciaJugador[] supervivencias = Componentes<SupervivenciaJugador>(escena);
        Comprobar(jugadores.Length == 1 && supervivencias.Length == 1 && jugadores[0].gameObject == supervivencias[0].gameObject,
            "Un jugador reúne movimiento y supervivencia.");
        if (jugadores.Length != 1 || supervivencias.Length != 1) return;
        MovimientoJugador jugador = jugadores[0];
        SupervivenciaJugador supervivencia = supervivencias[0];
        Comprobar(jugador.GetComponent<Rigidbody2D>() != null && jugador.GetComponent<BoxCollider2D>() != null, "El jugador tiene cuerpo y collider 2D.");
        Comprobar(new SerializedObject(jugador).FindProperty("totalColeccionables").intValue == 18, "El contador tiene un total de 18 alimentos.");
        var datos = new SerializedObject(supervivencia);
        foreach (string campo in new[] { "barraEnergia", "textoEnergia", "textoComidas", "textoProgreso", "textoMensaje", "textoPausa", "textoMeta", "panelVictoria", "camaraSeguimiento" })
            Comprobar(datos.FindProperty(campo) != null && datos.FindProperty(campo).objectReferenceValue != null, "La supervivencia tiene referencia de " + campo + ".");
        Comprobar(datos.FindProperty("consumoPorSegundo").floatValue > 0f, "El hambre consume energía.");
        Comprobar(supervivencia.AlimentosParaRefugio == 8, "El refugio requiere ocho alimentos.");

        Tilemap[] mapas = Componentes<Tilemap>(escena);
        Comprobar(mapas.Count(item => item.GetComponent<TilemapCollider2D>() != null) >= 2, "Dos Tilemaps forman superficies con collider.");
        Comprobar(mapas.Any(item => item.GetComponent<Collider2D>() == null), "Existe un Tilemap decorativo sin collider.");
        foreach (Tilemap mapaSolido in mapas.Where(item => item.GetComponent<TilemapCollider2D>() != null))
        {
            CompositeCollider2D compuesto = mapaSolido.GetComponent<CompositeCollider2D>();
            // Tener componentes no basta: el suelo debe contener caminos físicos ya generados.
            Comprobar(compuesto != null && compuesto.pathCount > 0,
                mapaSolido.name + " tiene geometría física generada en su CompositeCollider2D.");
        }
        bool todosNativos = true;
        bool todosConSprite = true;
        foreach (Tilemap mapa in mapas)
            foreach (Vector3Int celda in mapa.cellBounds.allPositionsWithin)
            {
                TileBase tile = mapa.GetTile(celda);
                if (tile == null) continue;
                resultado.tilesColocados++;
                todosNativos &= tile is Tile && !string.IsNullOrEmpty(AssetDatabase.GetAssetPath(tile));
                todosConSprite &= mapa.GetSprite(celda) != null;
            }
        Comprobar(resultado.tilesColocados >= 200, "Se colocaron al menos 200 celdas con Tile.");
        Comprobar(todosNativos, "Las celdas usan recursos Tile nativos guardados en el proyecto.");
        Comprobar(todosConSprite, "Cada Tile colocado tiene un sprite válido.");

        AlimentoEnergia[] alimentos = Componentes<AlimentoEnergia>(escena);
        resultado.alimentos = alimentos.Length;
        Comprobar(alimentos.Length == 18, "Hay 18 alimentos de energía.");
        foreach (AlimentoEnergia alimento in alimentos)
        {
            BoxCollider2D detector = alimento.GetComponent<BoxCollider2D>();
            Flotacion2D visual = alimento.GetComponentInChildren<Flotacion2D>();
            Comprobar(alimento.CompareTag("Collectible") && alimento.gameObject.layer == 8 && detector != null && detector.isTrigger,
                alimento.name + " conserva tag, capa y trigger de alimento.");
            Comprobar(visual != null && visual.transform != alimento.transform && visual.GetComponent<Collider2D>() == null &&
                visual.GetComponent<SpriteRenderer>() != null && visual.GetComponent<SpriteRenderer>().sprite != null,
                alimento.name + " anima solo un hijo visual con sprite.");
        }
        PuntoControl[] campamentos = Componentes<PuntoControl>(escena).OrderBy(item => item.Identificador).ToArray();
        Comprobar(campamentos.Select(item => item.Identificador).SequenceEqual(new[] { 1, 2, 3, 4 }), "Existen cuatro campamentos con identificadores 1 a 4.");
        foreach (PuntoControl campamento in campamentos)
            Comprobar(campamento.GetComponent<BoxCollider2D>().isTrigger &&
                new SerializedObject(campamento).FindProperty("puntoReaparicion").objectReferenceValue != null,
                campamento.name + " tiene trigger y punto de reaparición.");
        MetaRefugio[] metas = Componentes<MetaRefugio>(escena);
        Comprobar(metas.Length == 1 && metas[0].GetComponent<BoxCollider2D>().isTrigger, "El refugio tiene un detector de llegada.");

        SimpleEnemy[] simples = Componentes<SimpleEnemy>(escena);
        ComplexEnemy[] complejos = Componentes<ComplexEnemy>(escena);
        resultado.enemigos = simples.Length + complejos.Length;
        Comprobar(simples.Length == 4 && complejos.Length == 5, "Hay cuatro enemigos simples y cinco complejos.");
        foreach (MonoBehaviour enemigo in simples.Cast<MonoBehaviour>().Concat(complejos))
        {
            Rigidbody2D cuerpo = enemigo.GetComponent<Rigidbody2D>();
            BoxCollider2D caja = enemigo.GetComponent<BoxCollider2D>();
            Animator animador = enemigo.GetComponent<Animator>();
            SpriteRenderer imagen = enemigo.GetComponent<SpriteRenderer>();
            Comprobar(enemigo.CompareTag("Enemy") && enemigo.gameObject.layer == 9 && cuerpo != null &&
                cuerpo.bodyType == RigidbodyType2D.Dynamic && caja != null && !caja.isTrigger, enemigo.name + " conserva la identificación y física del enemigo.");
            Comprobar(animador != null && animador.runtimeAnimatorController != null && imagen != null && imagen.sprite != null, enemigo.name + " tiene sprite y animación.");
        }
        Camera camara = Componentes<Camera>(escena).SingleOrDefault(item => item.CompareTag("MainCamera"));
        CamaraSeguimiento2D seguimiento = camara != null ? camara.GetComponent<CamaraSeguimiento2D>() : null;
        Comprobar(camara != null && camara.orthographic && Mathf.Approximately(camara.orthographicSize, 4.8f) && seguimiento != null,
            "La cámara ortográfica de tamaño 4.8 tiene seguimiento.");
        Canvas interfaz = Componentes<Canvas>(escena).FirstOrDefault(item => item.isRootCanvas);
        Comprobar(interfaz != null && camara != null && interfaz.renderMode == RenderMode.ScreenSpaceCamera &&
            interfaz.worldCamera == camara && interfaz.planeDistance > camara.nearClipPlane && interfaz.planeDistance < camara.farClipPlane,
            "El Canvas usa la cámara principal y queda entre sus planos de recorte.");
        if (seguimiento != null)
        {
            var camaraDatos = new SerializedObject(seguimiento);
            Rect limites = camaraDatos.FindProperty("limitesNivel").rectValue;
            Comprobar(camaraDatos.FindProperty("jugador").objectReferenceValue == jugador.transform, "La cámara sigue al jugador correcto.");
            Comprobar(camaraDatos.FindProperty("limitarAlNivel").boolValue && limites == new Rect(0f, -3f, 119f, 21f), "La cámara respeta los límites del bosque.");
        }
        Parallax2D[] capas = Componentes<Parallax2D>(escena);
        float[] factores = capas.Select(item => new SerializedObject(item).FindProperty("factorDesplazamiento").floatValue).OrderBy(item => item).ToArray();
        Comprobar(factores.Length == 3 && Mathf.Approximately(factores[0], 0.35f) && Mathf.Approximately(factores[1], 0.65f) && Mathf.Approximately(factores[2], 0.85f),
            "Tres capas usan factores de desplazamiento 0.35, 0.65 y 0.85.");
        foreach (Parallax2D capa in capas)
            Comprobar(new SerializedObject(capa).FindProperty("camaraReferencia").objectReferenceValue == camara, capa.name + " usa la cámara principal para su parallax.");
        Comprobar(LayerMask.NameToLayer("Collectibles") == 8 && LayerMask.NameToLayer("Enemies") == 9, "Se conservan las capas de alimentos y enemigos.");
        for (int primeraCapa = 0; primeraCapa < 32; primeraCapa++)
            for (int segundaCapa = primeraCapa; segundaCapa < 32; segundaCapa++)
                Comprobar(Physics2D.GetIgnoreLayerCollision(primeraCapa, segundaCapa) == (primeraCapa == 9 && segundaCapa == 9),
                    "La matriz conserva la pareja " + primeraCapa + "/" + segundaCapa + ".");
    }

    private static T[] Componentes<T>(Scene escena) where T : Component
    {
        return escena.GetRootGameObjects().SelectMany(raiz => raiz.GetComponentsInChildren<T>(true)).ToArray();
    }
    private static void Comprobar(bool condicion, string descripcion)
    {
        resultado.checks++;
        if (!condicion) resultado.errors.Add(descripcion);
    }
}
