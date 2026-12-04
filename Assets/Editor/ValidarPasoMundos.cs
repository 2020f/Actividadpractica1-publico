using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// Instancia aislada: -batchmode -executeMethod ValidarPasoMundos.Run, sin -quit.
// El refugio inicia el paso automático tras ocho contactos nativos. B prueba el regreso.
public static class ValidarPasoMundos
{
    private const string Prefijo = "ValidarPasoMundos.";
    private const string Bosque = "Assets/Scenes/BosqueDelHambre.unity";
    private const string Noche = "Assets/Scenes/NocheDeCenizas.unity";
    private enum Fase { Recoger, RefugioSiete, Refugio, EsperarAutomatico, RecogerNoche, RefugioNoche, FinalNoche, EsperarB, BosqueNuevo }
    [Serializable]
    private sealed class Resultado
    {
        public int checks;
        public int sceneLoads;
        public int foodsCollected;
        public int inputStatesApplied;
        public bool sevenBlocked;
        public bool nightCompleted;
        public bool returnFromPause;
        public float avisoBosqueSeconds;
        public bool passed;
        public string finishedUtc;
        public List<string> errors = new List<string>();
    }
    private static Resultado resultado;
    private static bool iniciado, informando, entradaPendiente;
    private static double inicio, inicioFase, fisicaFase;
    private static int cuadroFase;
    private static Fase fase;
    private static string escenaLlegada;
    private static MovimientoJugador jugador, primerJugador;
    private static SupervivenciaJugador supervivencia;
    private static Rigidbody2D cuerpo;
    private static BoxCollider2D caja;
    private static AlimentoEnergia alimento;
    private static int contadorAntes;
    private static Keyboard teclado;
    private static KeyboardState estadoPendiente;
    private static InputSettings entradaOriginal, entradaTemporal;
    private static bool avisoVisible;
    private static double entradaRefugioEn, finalNocheEn;
    private static float energiaFinal;

    [InitializeOnLoadMethod]
    private static void Registrar()
    {
        EditorApplication.playModeStateChanged -= EstadoPlay;
        EditorApplication.playModeStateChanged += EstadoPlay;
        SceneManager.sceneLoaded -= EscenaCargada;
        SceneManager.sceneLoaded += EscenaCargada;
        EditorApplication.update -= Tick;
        if (!SessionState.GetBool(Prefijo + "pendiente", false)) return;
        EditorApplication.update += Tick;
        if (SessionState.GetInt(Prefijo + "etapa", 0) == 2 && !EditorApplication.isPlayingOrWillChangePlaymode)
            EditorApplication.delayCall += Informar;
    }

    public static void Run()
    {
        Iniciar(false);
    }

    // Variante independiente: comprueba B desde la pausa, sin completar el mundo 2.
    public static void RunDesdePausa()
    {
        Iniciar(true);
    }

    private static void Iniciar(bool regresarDesdePausa)
    {
        if (!Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("La transición se prueba en una instancia batch con Play detenido.");
        resultado = new Resultado { returnFromPause = regresarDesdePausa };
        Guardar();
        iniciado = informando = false;
        SessionState.SetBool(Prefijo + "pendiente", true);
        SessionState.SetInt(Prefijo + "etapa", 0);
        SessionState.SetFloat(Prefijo + "transicion", (float)EditorApplication.timeSinceStartup);
        Registrar();
        try
        {
            SessionState.SetBool(Prefijo + "playGuardado", true);
            SessionState.SetBool(Prefijo + "playActivoAntes", EditorSettings.enterPlayModeOptionsEnabled);
            SessionState.SetInt(Prefijo + "playAntes", (int)EditorSettings.enterPlayModeOptions);
            EditorSettings.enterPlayModeOptionsEnabled = false;
            EditorSceneManager.OpenScene(Bosque, OpenSceneMode.Single);
            EditorApplication.EnterPlaymode();
        }
        catch (Exception error) { Fallar("No se pudo iniciar: " + error); }
    }

    private static void EstadoPlay(PlayModeStateChange estado)
    {
        if (!SessionState.GetBool(Prefijo + "pendiente", false)) return;
        try
        {
            if (estado == PlayModeStateChange.EnteredPlayMode) Empezar();
            else if (estado == PlayModeStateChange.EnteredEditMode) Informar();
            else if (estado == PlayModeStateChange.ExitingPlayMode && SessionState.GetInt(Prefijo + "etapa", 0) != 2)
                Fallar("Play terminó antes de completar las transiciones.");
        }
        catch (Exception error) { Fallar("Error de transición de Play: " + error); }
    }

    private static void Empezar()
    {
        if (iniciado) return;
        iniciado = true;
        Asegurar();
        SessionState.SetInt(Prefijo + "etapa", 1);
        inicio = EditorApplication.timeSinceStartup;
        SessionState.SetFloat(Prefijo + "pasoAntes", Time.captureDeltaTime);
        SessionState.SetBool(Prefijo + "pasoGuardado", true);
        Time.captureDeltaTime = 1f / 60f;
        PrepararEntrada();
        VincularJugador();
        primerJugador = jugador;
        Check(jugador != null && supervivencia != null && cuerpo != null && caja != null, "Existe el jugador inicial con supervivencia y física.");
        if (resultado.errors.Count > 0) { Terminar(); return; }
        Check(jugador.gameObject.scene.path == Bosque && jugador.ObjetosRecogidos == 0 && supervivencia.AlimentosParaRefugio == 8,
            "El recorrido comienza en el bosque con contador cero y objetivo de ocho alimentos.");
        Check(Physics2D.simulationMode == SimulationMode2D.FixedUpdate && Time.timeScale == 1f && !EditorApplication.isPaused,
            "Los contactos se procesan con física automática y sin pausa.");
        if (resultado.errors.Count > 0) { Terminar(); return; }
        AislarRecorrido();
        PrepararAlimento();
        Cambiar(Fase.Recoger);
    }

    private static void AislarRecorrido()
    {
        // Se aíslan los peligros para medir provisiones y transición, sin invocar callbacks.
        foreach (GameObject enemigo in GameObject.FindGameObjectsWithTag("Enemy"))
        {
            Rigidbody2D rb = enemigo.GetComponent<Rigidbody2D>();
            if (rb != null) { rb.gravityScale = 0f; rb.constraints = RigidbodyConstraints2D.FreezeAll; rb.linearVelocity = Vector2.zero; }
            foreach (Collider2D detector in enemigo.GetComponentsInChildren<Collider2D>()) detector.enabled = false;
        }
        foreach (PeligroTermico2D peligro in Object.FindObjectsByType<PeligroTermico2D>())
            foreach (Collider2D detector in peligro.GetComponents<Collider2D>()) detector.enabled = false;
        cuerpo.gravityScale = 0f;
        cuerpo.constraints = RigidbodyConstraints2D.FreezeAll;
        // El aviso usa tiempo real; el hambre de la prueba no debe acelerarse con captureDeltaTime.
        FieldInfo gracia = typeof(SupervivenciaJugador).GetField("graciaHasta", BindingFlags.Instance | BindingFlags.NonPublic);
        if (gracia == null) throw new MissingFieldException(typeof(SupervivenciaJugador).Name, "graciaHasta");
        gracia.SetValue(supervivencia, Time.time + 100000f);
    }

    private static void VincularJugador()
    {
        jugador = Object.FindAnyObjectByType<MovimientoJugador>();
        supervivencia = jugador != null ? jugador.GetComponent<SupervivenciaJugador>() : null;
        cuerpo = jugador != null ? jugador.GetComponent<Rigidbody2D>() : null;
        caja = jugador != null ? jugador.GetComponent<BoxCollider2D>() : null;
    }

    private static void EntrarEn(Collider2D detector)
    {
        caja.enabled = false;
        cuerpo.linearVelocity = Vector2.zero;
        cuerpo.position = (Vector2)detector.bounds.center - Vector2.Scale(caja.offset, jugador.transform.lossyScale);
        cuerpo.WakeUp();
        caja.enabled = true;
        Physics2D.SyncTransforms();
    }

    private static void PrepararAlimento()
    {
        alimento = Object.FindObjectsByType<AlimentoEnergia>().OrderBy(item => item.transform.position.x).FirstOrDefault();
        if (alimento == null) throw new InvalidOperationException("No quedan alimentos para terminar el bosque.");
        contadorAntes = jugador.ObjetosRecogidos;
        EntrarEn(alimento.GetComponent<BoxCollider2D>());
    }

    private static void EscenaCargada(Scene escena, LoadSceneMode modo)
    {
        if (!iniciado || !SessionState.GetBool(Prefijo + "pendiente", false) || SessionState.GetInt(Prefijo + "etapa", 0) != 1) return;
        bool esperada = (fase == Fase.EsperarAutomatico && escena.path == Noche && resultado.sceneLoads == 0) ||
            (fase == Fase.EsperarB && escena.path == Bosque && resultado.sceneLoads == 1);
        if (!esperada) { Fallar("Carga de escena no prevista: " + escena.path); return; }
        if (escena.path == Noche)
        {
            resultado.avisoBosqueSeconds = (float)(Time.realtimeSinceStartupAsDouble - entradaRefugioEn);
            Check(resultado.avisoBosqueSeconds >= 1.20f, "El aviso precede al paso automático 1.25 s, con tolerancia de 0.05 s.");
            Check(avisoVisible, "Antes de cambiar de mundo se presentó el aviso de bosque completado.");
        }
        resultado.sceneLoads++;
        escenaLlegada = escena.path;
        Guardar();
    }

    private static void Cambiar(Fase siguiente)
    {
        fase = siguiente;
        inicioFase = EditorApplication.timeSinceStartup;
        fisicaFase = Time.fixedTimeAsDouble;
        cuadroFase = Time.frameCount;
        Guardar();
        Debug.Log("PASO MUNDOS TRACE: " + siguiente);
    }
    private static bool Paso(double segundos) => Time.fixedTimeAsDouble - fisicaFase >= segundos && Time.frameCount > cuadroFase + 2;

    private static void Tick()
    {
        if (!SessionState.GetBool(Prefijo + "pendiente", false)) return;
        try
        {
            if (SessionState.GetInt(Prefijo + "etapa", 0) == 2) return;
            if (!iniciado)
            {
                if (EditorApplication.isPlaying) Empezar();
                else if (EditorApplication.timeSinceStartup - SessionState.GetFloat(Prefijo + "transicion", 0) > 120) Fallar("Timeout de entrada a Play.");
                return;
            }
            if (!EditorApplication.isPlaying) return;
            if (EditorApplication.timeSinceStartup - inicio > 120 || EditorApplication.timeSinceStartup - inicioFase > 15)
            { Fallar("Timeout en la fase " + fase); return; }
            switch (fase)
            {
                case Fase.Recoger:
                    if (!Paso(0.1) || alimento != null) break;
                    Check(jugador.ObjetosRecogidos == contadorAntes + 1, "Un trigger nativo suma exactamente un alimento.");
                    if (jugador.ObjetosRecogidos < 7) { PrepararAlimento(); Cambiar(Fase.Recoger); }
                    else if (jugador.ObjetosRecogidos == 7 && !resultado.sevenBlocked)
                    {
                        EntrarEn(Object.FindAnyObjectByType<MetaRefugio>().GetComponent<BoxCollider2D>());
                        Cambiar(Fase.RefugioSiete);
                    }
                    else
                    {
                        resultado.foodsCollected = jugador.ObjetosRecogidos;
                        Check(jugador.ObjetosRecogidos == 8 && supervivencia.PuedeEntrarAlRefugio && resultado.sceneLoads == 0,
                            "Ocho alimentos habilitan el refugio sin recargar el bosque.");
                        entradaRefugioEn = Time.realtimeSinceStartupAsDouble;
                        avisoVisible = false;
                        EntrarEn(Object.FindAnyObjectByType<MetaRefugio>().GetComponent<BoxCollider2D>());
                        Cambiar(Fase.Refugio);
                    }
                    break;
                case Fase.RefugioSiete:
                    if (!Paso(0.1) || EditorApplication.timeSinceStartup - inicioFase < 1.45) break;
                    resultado.sevenBlocked = jugador.ObjetosRecogidos == 7 && !supervivencia.Completado &&
                        !supervivencia.PuedeEntrarAlRefugio && resultado.sceneLoads == 0 && jugador.gameObject.scene.path == Bosque;
                    Check(resultado.sevenBlocked, "Con siete alimentos el trigger permanece bloqueado y no cambia de mundo tras más de 1.25 s.");
                    PrepararAlimento();
                    Cambiar(Fase.Recoger);
                    break;
                case Fase.Refugio:
                    if (!supervivencia.Completado) break;
                    Check(supervivencia.Completado && ReferenceEquals(jugador, primerJugador) && resultado.sceneLoads == 0,
                        "El refugio completa el bosque mediante contacto físico.");
                    Check(jugador.GetComponent<ProgresionMundos>()?.PuedeAvanzar == true, "El bosque completado tiene un destino válido para avanzar automáticamente.");
                    avisoVisible |= AvisoBosqueVisible();
                    escenaLlegada = null;
                    Cambiar(Fase.EsperarAutomatico);
                    break;
                case Fase.EsperarAutomatico:
                    if (escenaLlegada != Noche)
                    {
                        avisoVisible |= AvisoBosqueVisible();
                        break;
                    }
                    VincularJugador();
                    Check(jugador != null && supervivencia != null && jugador.gameObject.scene.path == Noche && resultado.sceneLoads == 1,
                        "El refugio cargó automáticamente Noche de Cenizas.");
                    if (jugador == null || supervivencia == null) { Terminar(); return; }
                    Check(resultado.inputStatesApplied == 0, "El paso al mundo 2 no requirió enviar ninguna tecla.");
                    Check(jugador.ObjetosRecogidos == 0 && supervivencia.AlimentosParaRefugio == 12 && !supervivencia.Completado,
                        "El segundo mundo empieza desde cero y exige doce alimentos.");
                    Check(Object.FindObjectsByType<FuegoCiclico2D>().Length == 7 && Object.FindObjectsByType<PlataformaMovil2D>().Length == 3,
                        "La escena cargada contiene sus siete fuegos y tres plataformas móviles.");
                    if (resultado.returnFromPause)
                    {
                        // La variante corta mantiene la prueba de B desde una pausa real.
                        supervivencia.AlternarPausa();
                        Check(supervivencia.EnPausa && Time.timeScale == 0f && jugador.GetComponent<ProgresionMundos>()?.PuedeVolver == true,
                            "La pausa ofrece el retorno al bosque.");
                        escenaLlegada = null;
                        Cambiar(Fase.EsperarB);
                        Enviar(new KeyboardState(Key.B));
                        break;
                    }
                    AislarRecorrido();
                    PrepararAlimento();
                    Cambiar(Fase.RecogerNoche);
                    break;
                case Fase.RecogerNoche:
                    if (!Paso(0.1) || alimento != null) break;
                    Check(jugador.ObjetosRecogidos == contadorAntes + 1, "Un contacto nativo recoge una provisión del mundo 2.");
                    if (jugador.ObjetosRecogidos < 12) { PrepararAlimento(); Cambiar(Fase.RecogerNoche); }
                    else
                    {
                        Check(jugador.ObjetosRecogidos == 12 && supervivencia.PuedeEntrarAlRefugio, "Doce alimentos permiten completar el mundo 2.");
                        EntrarEn(Object.FindAnyObjectByType<MetaRefugio>().GetComponent<BoxCollider2D>());
                        Cambiar(Fase.RefugioNoche);
                    }
                    break;
                case Fase.RefugioNoche:
                    if (!supervivencia.Completado) break;
                    resultado.nightCompleted = true;
                    Check(jugador.GetComponent<ProgresionMundos>()?.PuedeAvanzar == false &&
                        jugador.GetComponent<ProgresionMundos>()?.PuedeVolver == true, "El mundo 2 completado es final y ofrece el regreso con B.");
                    finalNocheEn = Time.realtimeSinceStartupAsDouble;
                    energiaFinal = supervivencia.Energia;
                    Cambiar(Fase.FinalNoche);
                    break;
                case Fase.FinalNoche:
                    if (Time.realtimeSinceStartupAsDouble - finalNocheEn < 1.5) break;
                    Check(supervivencia.Completado && jugador.gameObject.scene.path == Noche && resultado.sceneLoads == 1,
                        "El final del mundo 2 permanece visible después del intervalo de transición del bosque.");
                    Check(Mathf.Abs(supervivencia.Energia - energiaFinal) < 0.01f, "La energía deja de bajar al completar el último mundo.");
                    CanvasGroup panelFinal = new SerializedObject(supervivencia).FindProperty("panelVictoria").objectReferenceValue as CanvasGroup;
                    Check(panelFinal != null && panelFinal.gameObject.activeInHierarchy && panelFinal.alpha > 0.99f,
                        "El panel final del mundo 2 permanece visible antes de regresar con B.");
                    escenaLlegada = null;
                    Cambiar(Fase.EsperarB);
                    Enviar(new KeyboardState(Key.B));
                    break;
                case Fase.EsperarB:
                    if (escenaLlegada != Bosque) break;
                    VincularJugador();
                    Cambiar(Fase.BosqueNuevo);
                    break;
                case Fase.BosqueNuevo:
                    if (Time.frameCount <= cuadroFase + 2) break;
                    Check(jugador != null && supervivencia != null && jugador.gameObject.scene.path == Bosque && resultado.sceneLoads == 2,
                        "La tecla B cargó de nuevo la escena del bosque.");
                    if (jugador == null || supervivencia == null) { Terminar(); return; }
                    Check(!ReferenceEquals(jugador, primerJugador) && jugador.ObjetosRecogidos == 0 && supervivencia.CheckpointActivo == 0 && !supervivencia.Completado,
                        "El bosque retornado es una partida nueva, con alimentos y campamentos reiniciados.");
                    Check(Mathf.Abs(supervivencia.Energia - 100f) < 0.01f && Mathf.Approximately(Time.timeScale, 1f) && !supervivencia.EnPausa,
                        "Volver con B restablece energía completa y tiempo normal.");
                    Check(Object.FindObjectsByType<AlimentoEnergia>().Length == 18, "Los dieciocho alimentos del bosque reaparecieron.");
                    Terminar();
                    return;
            }
            if (resultado.errors.Count > 0) Terminar();
        }
        catch (Exception error) { Fallar("Error durante la prueba: " + error); }
    }

    private static bool AvisoBosqueVisible()
    {
        if (supervivencia == null) return false;
        CanvasGroup panel = new SerializedObject(supervivencia).FindProperty("panelVictoria").objectReferenceValue as CanvasGroup;
        if (panel == null || !panel.gameObject.activeInHierarchy || panel.alpha < 0.99f) return false;
        TMP_Text[] textos = panel.GetComponentsInChildren<TMP_Text>(true);
        return textos.Any(item => item.text.IndexOf("BOSQUE COMPLETADO", StringComparison.OrdinalIgnoreCase) >= 0) &&
            textos.Any(item => item.text.IndexOf("Noche de Cenizas", StringComparison.OrdinalIgnoreCase) >= 0);
    }

    private static void Enviar(KeyboardState estado) { estadoPendiente = estado; entradaPendiente = true; }
    private static void AplicarEntrada()
    {
        if (InputState.currentUpdateType != InputUpdateType.Dynamic || !entradaPendiente || teclado == null || !teclado.added) return;
        teclado.MakeCurrent();
        InputState.Change(teclado, estadoPendiente, InputUpdateType.Dynamic);
        entradaPendiente = false;
        resultado.inputStatesApplied++;
    }
    private static void PrepararEntrada()
    {
        entradaOriginal = InputSystem.settings;
        SessionState.SetString(Prefijo + "entradaRuta", AssetDatabase.GetAssetPath(entradaOriginal));
        SessionState.SetString(Prefijo + "entradaJson", JsonUtility.ToJson(entradaOriginal));
        SessionState.SetBool(Prefijo + "backgroundAntes", Application.runInBackground);
        SessionState.SetBool(Prefijo + "entradaGuardada", true);
        entradaTemporal = Object.Instantiate(entradaOriginal);
        entradaTemporal.hideFlags = HideFlags.HideAndDontSave;
        entradaTemporal.updateMode = InputSettings.UpdateMode.ProcessEventsInDynamicUpdate;
        entradaTemporal.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        entradaTemporal.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        InputSystem.settings = entradaTemporal;
        Application.runInBackground = true;
        teclado = InputSystem.AddDevice<Keyboard>("TecladoPasoMundos");
        teclado.MakeCurrent();
        InputSystem.onBeforeUpdate -= AplicarEntrada;
        InputSystem.onBeforeUpdate += AplicarEntrada;
    }

    private static void RestaurarEntorno(bool restaurarPlay = false)
    {
        InputSystem.onBeforeUpdate -= AplicarEntrada;
        entradaPendiente = false;
        if (teclado != null && teclado.added) InputSystem.RemoveDevice(teclado);
        if (SessionState.GetBool(Prefijo + "entradaGuardada", false))
        {
            InputSettings anterior = entradaOriginal;
            string ruta = SessionState.GetString(Prefijo + "entradaRuta", "");
            if (anterior == null && !string.IsNullOrEmpty(ruta)) anterior = AssetDatabase.LoadAssetAtPath<InputSettings>(ruta);
            if (anterior == null)
            {
                anterior = ScriptableObject.CreateInstance<InputSettings>();
                anterior.hideFlags = HideFlags.HideAndDontSave;
                JsonUtility.FromJsonOverwrite(SessionState.GetString(Prefijo + "entradaJson", "{}"), anterior);
            }
            InputSystem.settings = anterior;
            if (entradaTemporal != null && entradaTemporal != anterior) Object.DestroyImmediate(entradaTemporal);
            Application.runInBackground = SessionState.GetBool(Prefijo + "backgroundAntes", false);
            SessionState.EraseBool(Prefijo + "entradaGuardada");
            SessionState.EraseBool(Prefijo + "backgroundAntes");
            SessionState.EraseString(Prefijo + "entradaRuta");
            SessionState.EraseString(Prefijo + "entradaJson");
        }
        if (SessionState.GetBool(Prefijo + "pasoGuardado", false))
        {
            Time.captureDeltaTime = SessionState.GetFloat(Prefijo + "pasoAntes", 0f);
            SessionState.EraseBool(Prefijo + "pasoGuardado");
            SessionState.EraseFloat(Prefijo + "pasoAntes");
        }
        if (restaurarPlay && SessionState.GetBool(Prefijo + "playGuardado", false))
        {
            EditorSettings.enterPlayModeOptions = (EnterPlayModeOptions)SessionState.GetInt(Prefijo + "playAntes", 0);
            EditorSettings.enterPlayModeOptionsEnabled = SessionState.GetBool(Prefijo + "playActivoAntes", false);
            SessionState.EraseBool(Prefijo + "playGuardado");
            SessionState.EraseBool(Prefijo + "playActivoAntes");
            SessionState.EraseInt(Prefijo + "playAntes");
        }
    }

    private static void Check(bool condicion, string texto) { resultado.checks++; if (!condicion) resultado.errors.Add(texto + " | " + Estado()); }
    private static string Estado() => $"fase={fase}, escena={SceneManager.GetActiveScene().path}, cargas={resultado?.sceneLoads}, frame={Time.frameCount}, time={Time.time:F3}, fixed={Time.fixedTime:F3}, scale={Time.timeScale}, contador={(jugador != null ? jugador.ObjetosRecogidos : -1)}";
    private static void Asegurar() { if (resultado == null) resultado = JsonUtility.FromJson<Resultado>(SessionState.GetString(Prefijo + "resultado", "")) ?? new Resultado(); }
    private static void Guardar() => SessionState.SetString(Prefijo + "resultado", JsonUtility.ToJson(resultado));
    private static void Fallar(string texto) { Asegurar(); resultado.errors.Add(texto + " | " + Estado()); Terminar(); }
    private static void Terminar()
    {
        Guardar();
        SessionState.SetInt(Prefijo + "etapa", 2);
        EditorApplication.update -= Tick;
        Time.timeScale = 1f;
        RestaurarEntorno();
        if (EditorApplication.isPlayingOrWillChangePlaymode) EditorApplication.ExitPlaymode(); else Informar();
    }
    private static void Informar()
    {
        if (informando || !SessionState.GetBool(Prefijo + "pendiente", false)) return;
        informando = true;
        int salida = 1;
        try
        {
            Asegurar();
            resultado.passed = resultado.errors.Count == 0 && resultado.sceneLoads == 2 && resultado.sevenBlocked &&
                (resultado.returnFromPause || resultado.nightCompleted);
            resultado.finishedUtc = DateTime.UtcNow.ToString("o");
            string carpeta = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs"));
            Directory.CreateDirectory(carpeta);
            File.WriteAllText(Path.Combine(carpeta, "mundo2-transiciones.json"), JsonUtility.ToJson(resultado, true));
            foreach (string error in resultado.errors) Debug.LogError("PASO MUNDOS FAIL: " + error);
            string resumen = $"PASO MUNDOS {(resultado.passed ? "PASS" : "FAIL")}: {resultado.checks} comprobaciones, {resultado.errors.Count} errores y {resultado.sceneLoads} cargas.";
            if (resultado.passed) Debug.Log(resumen); else Debug.LogError(resumen);
            salida = resultado.passed ? 0 : 1;
        }
        catch (Exception error) { Debug.LogError("No se pudo guardar la prueba de transiciones: " + error); }
        finally
        {
            RestaurarEntorno(true);
            SessionState.SetBool(Prefijo + "pendiente", false);
            SessionState.EraseInt(Prefijo + "etapa");
            SessionState.EraseFloat(Prefijo + "transicion");
            SessionState.EraseString(Prefijo + "resultado");
            EditorApplication.update -= Tick;
            SceneManager.sceneLoaded -= EscenaCargada;
            if (Application.isBatchMode) EditorApplication.Exit(salida);
        }
    }
}
