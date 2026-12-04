using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// Unity -batchmode -executeMethod ValidarBosqueEnJuego.Run (sin -quit).
// Mueve el Rigidbody2D y espera contactos nativos; no llama a callbacks de juego.
public static class ValidarBosqueEnJuego
{
    private const string Prefijo = "ValidarBosqueEnJuego.";
    private const string ScenePath = "Assets/Scenes/BosqueDelHambre.unity";
    private const string SiguienteScenePath = "Assets/Scenes/NocheDeCenizas.unity";
    private const double AvisoVictoriaSinEscalar = 1.25;
    private const double TiempoGlobal = 120;
    private const double TiempoFase = 15;
    private enum Fase { Inicio, CaminarDerecha, CaminarIzquierda, SoltarMovimiento, Salto, Aterrizar, Carrera, CarreraQuieto, Hambre, Alimento, Campamento, Impacto, SepararImpacto, Reimpacto, Inanicion, Caida, RegresoConR, PedirPausa, Pausa, SoltarEscape, Continuar, Camara, MetaBloqueada, ComidasRestantes, Victoria, EnergiaFinal, PasoMundo }
    [Serializable]
    private sealed class Resultado
    {
        public int checks;
        public int sceneReloads;
        public int foodsCollected;
        public int checkpointActivated;
        public int worldTransitions;
        public double victorySeconds;
        public bool unscaledTransition;
        public bool passed;
        public string finishedUtc;
        public List<string> errors = new List<string>();
    }
    private static Resultado resultado;
    private static bool iniciado;
    private static bool informando;
    private static Fase fase;
    private static double inicio;
    private static double inicioFase;
    private static double fisicaFase;
    private static double tiempoJuegoFase;
    private static int cuadroFase;
    private static Object jugadorInicial;
    private static Scene escenaInicial;
    private static MovimientoJugador jugador;
    private static SupervivenciaJugador supervivencia;
    private static Rigidbody2D cuerpo;
    private static BoxCollider2D cajaJugador;
    private static Camera camara;
    private static Parallax2D[] capas;
    private static float[] origenCapas;
    private static float origenCamara;
    private static float energiaAntes;
    private static float energiaComida;
    private static Vector2 posicionAntes;
    private static float alturaAntesSalto;
    private static int cantidadAntes;
    private static int totalInicial;
    private static AlimentoEnergia alimento;
    private static PuntoControl campamento;
    private static MetaRefugio meta;
    private static BoxCollider2D cajaEnemigo;
    private static Keyboard tecladoPrueba;
    private static InputSettings ajustesEntradaOriginales;
    private static InputSettings ajustesEntradaPrueba;
    private static KeyboardState estadoTecladoPendiente;
    private static bool hayEstadoTecladoPendiente;
    private static int estadosTecladoAplicados;
    private static bool ultimoEstadoD;
    private static BoxCollider2D[] cajasAlimentos;
    private static double entradaRefugioReal;
    private static bool energiaFinalVerificada;

    [InitializeOnLoadMethod]
    private static void Registrar()
    {
        EditorApplication.playModeStateChanged -= CambiarEstadoPlay;
        EditorApplication.playModeStateChanged += CambiarEstadoPlay;
        SceneManager.sceneLoaded -= EscenaCargada;
        SceneManager.sceneLoaded += EscenaCargada;
        EditorApplication.update -= Actualizar;
        if (!SessionState.GetBool(Prefijo + "pendiente", false)) return;
        EditorApplication.update += Actualizar;
        if (SessionState.GetInt(Prefijo + "etapa", 0) == 2 && !EditorApplication.isPlayingOrWillChangePlaymode)
            EditorApplication.delayCall += Informar;
    }

    public static void Run()
    {
        if (!Application.isBatchMode)
        {
            Debug.LogError("La prueba del bosque requiere una instancia independiente con -batchmode.");
            return;
        }
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogError("Detén Play antes de iniciar la prueba del bosque.");
            EditorApplication.Exit(1);
            return;
        }
        resultado = new Resultado();
        GuardarResultado();
        SessionState.SetBool(Prefijo + "pendiente", true);
        SessionState.SetInt(Prefijo + "etapa", 0);
        SessionState.SetFloat(Prefijo + "transicion", (float)EditorApplication.timeSinceStartup);
        iniciado = informando = false;
        Registrar();
        try
        {
            // La prueba siempre usa Awake y una recarga de dominio normales.
            SessionState.SetBool(Prefijo + "opcionesGuardadas", true);
            SessionState.SetBool(Prefijo + "opcionesActivadasAntes", EditorSettings.enterPlayModeOptionsEnabled);
            SessionState.SetInt(Prefijo + "opcionesAntes", (int)EditorSettings.enterPlayModeOptions);
            EditorSettings.enterPlayModeOptionsEnabled = false;
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            EditorApplication.EnterPlaymode();
        }
        catch (Exception error) { Fallar("No se pudo entrar en Play: " + error); }
    }

    private static void CambiarEstadoPlay(PlayModeStateChange estado)
    {
        if (!SessionState.GetBool(Prefijo + "pendiente", false)) return;
        try
        {
            if (estado == PlayModeStateChange.EnteredPlayMode) Empezar();
            else if (estado == PlayModeStateChange.ExitingPlayMode && SessionState.GetInt(Prefijo + "etapa", 0) != 2)
                Fallar("Play terminó antes de completar las comprobaciones.");
            else if (estado == PlayModeStateChange.EnteredEditMode) Informar();
        }
        catch (Exception error) { Fallar("Falló la transición de Play: " + error); }
    }

    private static void EscenaCargada(Scene escena, LoadSceneMode modo)
    {
        if (!iniciado || !SessionState.GetBool(Prefijo + "pendiente", false) || SessionState.GetInt(Prefijo + "etapa", 0) != 1) return;
        AsegurarResultado();
        if (escena.path == ScenePath)
        {
            resultado.sceneReloads++;
            Fallar("La supervivencia recargó el bosque durante una prueba que debía conservar al jugador.");
            return;
        }
        if (escena.path != SiguienteScenePath) return;
        resultado.worldTransitions++;
        resultado.victorySeconds = Time.realtimeSinceStartupAsDouble - entradaRefugioReal;
        Comprobar(fase == Fase.EnergiaFinal && energiaFinalVerificada && resultado.worldTransitions == 1,
            "El refugio produce un único paso automático a NocheDeCenizas después de comprobar la victoria.");
        Comprobar(resultado.victorySeconds >= AvisoVictoriaSinEscalar - 0.01,
            "El aviso de victoria permanece antes del cambio durante al menos 1.25 segundos sin escalar.");
        Comprobar(resultado.unscaledTransition && Mathf.Approximately(Time.timeScale, 1f),
            "El paso automático ocurre incluso con el reloj escalado detenido y reanuda el siguiente mundo.");
        if (resultado.errors.Count > 0) { TerminarPlay(); return; }
        CambiarFase(Fase.PasoMundo);
    }

    private static void Empezar()
    {
        if (iniciado) return;
        iniciado = true;
        AsegurarResultado();
        SessionState.SetInt(Prefijo + "etapa", 1);
        inicio = EditorApplication.timeSinceStartup;
        if (!SessionState.GetBool(Prefijo + "tiempoGuardado", false))
        {
            SessionState.SetFloat(Prefijo + "captureDeltaTimeAntes", Time.captureDeltaTime);
            SessionState.SetBool(Prefijo + "tiempoGuardado", true);
        }
        // Una captura lenta no debe convertir el siguiente cuadro en un salto de tiempo.
        Time.captureDeltaTime = 1f / 60f;
        jugador = Object.FindAnyObjectByType<MovimientoJugador>();
        supervivencia = Object.FindAnyObjectByType<SupervivenciaJugador>();
        campamento = Object.FindObjectsByType<PuntoControl>().OrderBy(item => item.Identificador).FirstOrDefault();
        meta = Object.FindAnyObjectByType<MetaRefugio>();
        camara = Camera.main;
        capas = Object.FindObjectsByType<Parallax2D>();
        Comprobar(jugador != null && supervivencia != null && campamento != null && meta != null && camara != null, "Existen jugador, supervivencia, campamento, refugio y cámara.");
        if (resultado.errors.Count > 0) { TerminarPlay(); return; }
        cuerpo = jugador.GetComponent<Rigidbody2D>();
        cajaJugador = jugador.GetComponent<BoxCollider2D>();
        jugadorInicial = jugador;
        escenaInicial = jugador.gameObject.scene;
        totalInicial = Object.FindObjectsByType<AlimentoEnergia>().Length;
        Comprobar(totalInicial == 18 && jugador.ObjetosRecogidos == 0 && jugador.TotalColeccionables == 18, "La partida empieza con 18 alimentos y contador cero.");
        Comprobar(Physics2D.simulationMode == SimulationMode2D.FixedUpdate && !EditorApplication.isPaused && Time.timeScale > 0, "La física automática avanza durante Play.");
        Comprobar(capas.Length == 3, "Hay tres capas de parallax activas.");
        PrepararEntrada();
        tecladoPrueba = InputSystem.AddDevice<Keyboard>("TecladoPruebaBosque");
        tecladoPrueba.MakeCurrent();
        hayEstadoTecladoPendiente = false;
        estadosTecladoAplicados = 0;
        ultimoEstadoD = false;
        entradaRefugioReal = 0;
        energiaFinalVerificada = false;
        InputSystem.onBeforeUpdate -= InyectarEntradaDinamica;
        InputSystem.onBeforeUpdate += InyectarEntradaDinamica;
        InputSystem.onAfterUpdate -= ObservarEntradaDinamica;
        InputSystem.onAfterUpdate += ObservarEntradaDinamica;
        AislarEnemigos();
        // Durante las pruebas de teclas, rozar una comida no debe alterar el contador.
        cajasAlimentos = Object.FindObjectsByType<AlimentoEnergia>()
            .Select(item => item.GetComponent<BoxCollider2D>()).ToArray();
        foreach (BoxCollider2D caja in cajasAlimentos) caja.enabled = false;
        // Al principio el jugador conserva gravedad y collider para probar el suelo real.
        CambiarFase(Fase.Inicio);
    }

    private static void AislarEnemigos()
    {
        // Al retirar sus colliders también se congelan sus cuerpos: no deben caer del nivel.
        foreach (GameObject enemigo in GameObject.FindGameObjectsWithTag("Enemy"))
        {
            Rigidbody2D cuerpoEnemigo = enemigo.GetComponent<Rigidbody2D>();
            if (cuerpoEnemigo != null)
            {
                cuerpoEnemigo.gravityScale = 0f;
                cuerpoEnemigo.constraints = RigidbodyConstraints2D.FreezeAll;
                cuerpoEnemigo.linearVelocity = Vector2.zero;
            }
            foreach (Collider2D caja in enemigo.GetComponentsInChildren<Collider2D>()) caja.enabled = false;
        }
    }

    private static void CongelarJugador()
    {
        jugador.enabled = true;
        cuerpo.gravityScale = 0f;
        cuerpo.constraints = RigidbodyConstraints2D.FreezeAll;
        cajaJugador.enabled = false;
        cuerpo.linearVelocity = Vector2.zero;
    }

    private static void Mover(Vector2 posicion)
    {
        cuerpo.linearVelocity = Vector2.zero;
        cuerpo.angularVelocity = 0f;
        cuerpo.position = posicion;
        cuerpo.WakeUp();
        Physics2D.SyncTransforms();
    }

    private static void EntrarEn(Collider2D detector)
    {
        cajaJugador.enabled = false;
        Vector2 centro = detector.bounds.center;
        Vector2 offset = Vector2.Scale(cajaJugador.offset, jugador.transform.lossyScale);
        Mover(centro - offset);
        cajaJugador.enabled = true;
        Physics2D.SyncTransforms();
    }

    private static void PrepararComida()
    {
        alimento = Object.FindObjectsByType<AlimentoEnergia>().OrderBy(item => item.transform.position.x).FirstOrDefault();
        if (alimento == null) throw new InvalidOperationException("No quedan alimentos para completar la prueba.");
        cantidadAntes = jugador.ObjetosRecogidos;
        energiaComida = alimento.Energia;
        EntrarEn(alimento.GetComponent<BoxCollider2D>());
    }

    private static void PrepararImpacto()
    {
        SimpleEnemy enemigo = Object.FindObjectsByType<SimpleEnemy>().OrderBy(item => item.transform.position.x).First();
        enemigo.enabled = false;
        cajaEnemigo = enemigo.GetComponent<BoxCollider2D>();
        cajaEnemigo.enabled = true;
        EscribirFloat("energiaActual", 90f);
        EscribirFloat("graciaHasta", Time.time + 10f);
        EscribirFloat("invulnerableHasta", Time.time - 1f);
        EscribirFloat("controlBloqueadoHasta", Time.time - 1f);
        ContactarEnemigo();
    }

    private static void ContactarEnemigo()
    {
        cuerpo.constraints = RigidbodyConstraints2D.FreezeRotation;
        cajaJugador.enabled = false;
        Bounds limites = cajaEnemigo.bounds;
        float mitadJugador = cajaJugador.size.x * Mathf.Abs(jugador.transform.lossyScale.x) * 0.5f;
        Mover((Vector2)limites.center + Vector2.right * (limites.extents.x + mitadJugador - 0.08f));
        cajaJugador.enabled = true;
        Physics2D.SyncTransforms();
    }

    private static void CambiarFase(Fase siguiente)
    {
        fase = siguiente;
        inicioFase = EditorApplication.timeSinceStartup;
        fisicaFase = Time.fixedTimeAsDouble;
        tiempoJuegoFase = Time.timeAsDouble;
        cuadroFase = Time.frameCount;
        GuardarResultado();
        Debug.Log("BOSQUE PLAY TRACE: " + siguiente);
    }
    private static bool PasoFisica(double segundos) => Time.fixedTimeAsDouble - fisicaFase >= segundos && Time.frameCount > cuadroFase + 2;
    private static bool PasoTiempoReal(double segundos) => EditorApplication.timeSinceStartup - inicioFase >= segundos && Time.frameCount > cuadroFase;
    private static void MismoJugador(string descripcion)
    {
        Comprobar(jugador != null && ReferenceEquals(jugador, jugadorInicial) && jugador.gameObject.scene == escenaInicial && resultado.sceneReloads == 0, descripcion);
    }

    private static void Actualizar()
    {
        if (!SessionState.GetBool(Prefijo + "pendiente", false)) return;
        try
        {
            if (SessionState.GetInt(Prefijo + "etapa", 0) == 2) return;
            if (!iniciado)
            {
                if (EditorApplication.isPlaying) Empezar();
                else if (EditorApplication.timeSinceStartup - SessionState.GetFloat(Prefijo + "transicion", 0) > TiempoGlobal)
                    Fallar("Se agotó el tiempo para entrar en Play.");
                return;
            }
            if (!EditorApplication.isPlaying) return;
            if (EditorApplication.timeSinceStartup - inicio > TiempoGlobal) { Fallar("Tiempo global superior a 120 segundos."); return; }
            if (EditorApplication.timeSinceStartup - inicioFase > TiempoFase) { Fallar("La fase no terminó: " + fase); return; }
            switch (fase)
            {
                case Fase.Inicio:
                    // Comprobar el apoyo antes de esperar hambre: una caída repetida renovaría la gracia.
                    if (!PasoFisica(0.35)) break;
                    var filtroSuelo = new ContactFilter2D { useTriggers = false };
                    filtroSuelo.SetNormalAngle(45f, 135f);
                    Comprobar(cuerpo.IsTouching(filtroSuelo) && Mathf.Abs(cuerpo.linearVelocity.y) < 0.15f,
                        "El Tilemap sostiene realmente al jugador después de caer sobre el suelo.");
                    if (resultado.errors.Count > 0) { TerminarPlay(); return; }
                    GuardarCaptura("bosque-hambre-inicio.png");
                    posicionAntes = cuerpo.position;
                    EnviarEstado(new KeyboardState(Key.D));
                    CambiarFase(Fase.CaminarDerecha);
                    break;
                case Fase.CaminarDerecha:
                    if (!PasoFisica(0.28)) break;
                    Comprobar(cuerpo.position.x > posicionAntes.x + 0.8f && Mathf.Abs(cuerpo.linearVelocity.x - 5f) < 0.25f,
                        "La tecla D mueve realmente al jugador a la derecha a velocidad 5.");
                    Comprobar(!jugador.GetComponent<SpriteRenderer>().flipX, "Caminar a la derecha orienta la imagen hacia la derecha.");
                    posicionAntes = cuerpo.position;
                    EnviarEstado(new KeyboardState(Key.A));
                    CambiarFase(Fase.CaminarIzquierda);
                    break;
                case Fase.CaminarIzquierda:
                    if (!PasoFisica(0.28)) break;
                    Comprobar(cuerpo.position.x < posicionAntes.x - 0.8f && Mathf.Abs(cuerpo.linearVelocity.x + 5f) < 0.25f,
                        "La tecla A mueve realmente al jugador a la izquierda a velocidad 5.");
                    Comprobar(jugador.GetComponent<SpriteRenderer>().flipX, "Caminar a la izquierda refleja la imagen del jugador.");
                    EnviarEstado(new KeyboardState());
                    CambiarFase(Fase.SoltarMovimiento);
                    break;
                case Fase.SoltarMovimiento:
                    if (!PasoFisica(0.12)) break;
                    Comprobar(Mathf.Abs(cuerpo.linearVelocity.x) < 0.15f, "Soltar las teclas detiene el avance horizontal.");
                    alturaAntesSalto = cuerpo.position.y;
                    EnviarEstado(new KeyboardState(Key.Space));
                    CambiarFase(Fase.Salto);
                    break;
                case Fase.Salto:
                    if (!PasoFisica(0.14)) break;
                    Comprobar(cuerpo.position.y > alturaAntesSalto + 0.3f && cuerpo.linearVelocity.y > 0f,
                        "Espacio produce un salto real desde el Tilemap.");
                    EnviarEstado(new KeyboardState());
                    CambiarFase(Fase.Aterrizar);
                    break;
                case Fase.Aterrizar:
                    if (!PasoFisica(0.6)) break;
                    var apoyoSalto = new ContactFilter2D { useTriggers = false };
                    apoyoSalto.SetNormalAngle(45f, 135f);
                    if (!cuerpo.IsTouching(apoyoSalto) || Mathf.Abs(cuerpo.linearVelocity.y) > 0.15f) break;
                    Comprobar(Mathf.Abs(cuerpo.position.y - alturaAntesSalto) < 0.15f, "Después del salto el jugador aterriza en la misma superficie.");
                    EscribirFloat("energiaActual", 90f);
                    EscribirFloat("graciaHasta", Time.time - 1f);
                    energiaAntes = supervivencia.Energia;
                    posicionAntes = cuerpo.position;
                    EnviarEstado(new KeyboardState(Key.D, Key.LeftShift));
                    CambiarFase(Fase.Carrera);
                    break;
                case Fase.Carrera:
                    if (!PasoFisica(0.36)) break;
                    Comprobar(cuerpo.position.x > posicionAntes.x + 1.5f && Mathf.Abs(cuerpo.linearVelocity.x - 6.75f) < 0.3f,
                        "D y Shift elevan la velocidad de 5 a 6.75, multiplicador 1.35.");
                    double consumoBaseCorriendo = LeerFloat("consumoPorSegundo") * (Time.timeAsDouble - tiempoJuegoFase);
                    float consumidoCorriendo = energiaAntes - supervivencia.Energia;
                    Comprobar(consumidoCorriendo > consumoBaseCorriendo * 1.2 && consumidoCorriendo < consumoBaseCorriendo * 1.9,
                        "Correr desplazándose consume más energía que caminar durante el mismo tiempo.");
                    energiaAntes = supervivencia.Energia;
                    EnviarEstado(new KeyboardState(Key.LeftShift));
                    CambiarFase(Fase.CarreraQuieto);
                    break;
                case Fase.CarreraQuieto:
                    if (!PasoFisica(0.4)) break;
                    double consumoBaseQuieto = LeerFloat("consumoPorSegundo") * (Time.timeAsDouble - tiempoJuegoFase);
                    float consumidoQuieto = energiaAntes - supervivencia.Energia;
                    Comprobar(Mathf.Abs(cuerpo.linearVelocity.x) < 0.15f && consumidoQuieto >= consumoBaseQuieto * 0.75 &&
                        consumidoQuieto <= consumoBaseQuieto * 1.25 + 0.05,
                        "Mantener Shift sin desplazarse mantiene el consumo normal de hambre.");
                    EnviarEstado(new KeyboardState());
                    CongelarJugador();
                    energiaAntes = supervivencia.Energia;
                    CambiarFase(Fase.Hambre);
                    break;
                case Fase.Hambre:
                    if (!PasoFisica(1.05)) break;
                    Comprobar(supervivencia.Energia < energiaAntes - 0.5f && supervivencia.Energia > 0f,
                        "El hambre reduce la energía después de transcurrir tiempo de juego.");
                    foreach (BoxCollider2D caja in cajasAlimentos) if (caja != null) caja.enabled = true;
                    EscribirFloat("energiaActual", 60f);
                    PrepararComida();
                    CambiarFase(Fase.Alimento);
                    break;
                case Fase.Alimento:
                    if (!PasoFisica(0.14)) break;
                    Comprobar(alimento == null && jugador.ObjetosRecogidos == cantidadAntes + 1,
                        "Un trigger nativo recoge, cuenta y destruye el alimento.");
                    Comprobar(supervivencia.Energia >= 60f + energiaComida - 1f, "El alimento recogido recupera su energía configurada.");
                    EntrarEn(campamento.GetComponent<BoxCollider2D>());
                    CambiarFase(Fase.Campamento);
                    break;
                case Fase.Campamento:
                    if (!PasoFisica(0.14)) break;
                    Transform marcador = new SerializedObject(campamento).FindProperty("puntoReaparicion").objectReferenceValue as Transform;
                    Comprobar(campamento.Activado && supervivencia.CheckpointActivo == campamento.Identificador && marcador != null &&
                        Vector2.Distance(supervivencia.PuntoReaparicion, marcador.position) < 0.05f,
                        "El contacto nativo activa el campamento y guarda su marcador.");
                    Comprobar(supervivencia.Energia >= 84f, "El campamento repone hasta 85, salvo el pequeño consumo posterior.");
                    resultado.checkpointActivated = supervivencia.CheckpointActivo;
                    PrepararImpacto();
                    CambiarFase(Fase.Impacto);
                    break;
                case Fase.Impacto:
                    if (supervivencia.Energia >= 89f) break;
                    Comprobar(Mathf.Abs(supervivencia.Energia - 65f) < 0.5f, "El contacto sólido de enemigo resta 25 de energía.");
                    MismoJugador("Un impacto conserva al mismo jugador y no recarga la escena.");
                    energiaAntes = supervivencia.Energia;
                    cajaJugador.enabled = false;
                    Mover((Vector2)cajaEnemigo.bounds.center + Vector2.up * 4f);
                    CambiarFase(Fase.SepararImpacto);
                    break;
                case Fase.SepararImpacto:
                    if (!PasoFisica(0.08)) break;
                    ContactarEnemigo();
                    CambiarFase(Fase.Reimpacto);
                    break;
                case Fase.Reimpacto:
                    if (!PasoFisica(0.18)) break;
                    Comprobar(Mathf.Abs(supervivencia.Energia - energiaAntes) < 0.1f, "Otro contacto durante la invulnerabilidad no repite el daño.");
                    AislarEnemigos();
                    CongelarJugador();
                    Mover(supervivencia.PuntoReaparicion + Vector2.up * 3f);
                    EscribirFloat("energiaActual", 0.001f);
                    EscribirFloat("graciaHasta", Time.time - 1f);
                    CambiarFase(Fase.Inanicion);
                    break;
                case Fase.Inanicion:
                    if (!PasoFisica(0.14)) break;
                    Comprobar(Vector2.Distance(cuerpo.position, supervivencia.PuntoReaparicion) < 0.15f &&
                        Mathf.Abs(supervivencia.Energia - 75f) < 0.1f && jugador.ObjetosRecogidos == 1,
                        "Quedarse sin energía devuelve al campamento con 75 y conserva el alimento contado.");
                    MismoJugador("La reaparición por hambre no recarga la escena.");
                    Mover(new Vector2(supervivencia.PuntoReaparicion.x, -9f));
                    CambiarFase(Fase.Caida);
                    break;
                case Fase.Caida:
                    if (!PasoFisica(0.14)) break;
                    Comprobar(Vector2.Distance(cuerpo.position, supervivencia.PuntoReaparicion) < 0.15f &&
                        Mathf.Abs(supervivencia.Energia - 75f) < 0.1f && jugador.ObjetosRecogidos == 1,
                        "Caer bajo el límite devuelve al campamento sin perder el contador.");
                    MismoJugador("La reaparición por caída mantiene el jugador original.");
                    Mover(supervivencia.PuntoReaparicion + new Vector2(3f, 3f));
                    EscribirFloat("energiaActual", 50f);
                    EnviarEstado(new KeyboardState(Key.R));
                    CambiarFase(Fase.RegresoConR);
                    break;
                case Fase.RegresoConR:
                    if (!PasoFisica(0.14)) break;
                    Comprobar(Vector2.Distance(cuerpo.position, supervivencia.PuntoReaparicion) < 0.15f &&
                        Mathf.Abs(supervivencia.Energia - 75f) < 0.1f && jugador.ObjetosRecogidos == 1,
                        "La tecla R devuelve al campamento con 75 de energía y conserva el alimento contado.");
                    MismoJugador("Volver mediante R conserva el jugador y no recarga la escena.");
                    EnviarEstado(new KeyboardState());
                    // La pausa se comprueba con hambre activa, sin el período de gracia.
                    EscribirFloat("graciaHasta", Time.time - 1f);
                    EnviarEstado(new KeyboardState(Key.Escape));
                    CambiarFase(Fase.PedirPausa);
                    break;
                case Fase.PedirPausa:
                    if (!supervivencia.EnPausa) break;
                    Comprobar(Mathf.Approximately(Time.timeScale, 0f), "Escape recibido por Input System pausa el juego.");
                    energiaAntes = supervivencia.Energia;
                    CambiarFase(Fase.Pausa);
                    break;
                case Fase.Pausa:
                    if (!PasoTiempoReal(0.35)) break;
                    Comprobar(Mathf.Abs(supervivencia.Energia - energiaAntes) < 0.001f, "La energía queda congelada mientras está en pausa.");
                    EnviarEstado(new KeyboardState());
                    CambiarFase(Fase.SoltarEscape);
                    break;
                case Fase.SoltarEscape:
                    if (Time.frameCount <= cuadroFase + 1) break;
                    EnviarEstado(new KeyboardState(Key.Escape));
                    CambiarFase(Fase.Continuar);
                    break;
                case Fase.Continuar:
                    if (supervivencia.EnPausa) break;
                    Comprobar(Mathf.Approximately(Time.timeScale, 1f), "Otra pulsación real de Escape reanuda la partida.");
                    EnviarEstado(new KeyboardState());
                    origenCamara = camara.transform.position.x;
                    origenCapas = capas.Select(item => item.transform.position.x).ToArray();
                    Mover(new Vector2(40f, 12f));
                    CambiarFase(Fase.Camara);
                    break;
                case Fase.Camara:
                    if (!PasoFisica(0.8)) break;
                    float desplazamiento = camara.transform.position.x - origenCamara;
                    Comprobar(desplazamiento > 5f && Mathf.Abs(camara.transform.position.x - 43f) < 0.5f, "La cámara sigue suavemente al jugador desplazado.");
                    for (int indice = 0; indice < capas.Length; indice++)
                    {
                        float factor = new SerializedObject(capas[indice]).FindProperty("factorDesplazamiento").floatValue;
                        Comprobar(Mathf.Abs((capas[indice].transform.position.x - origenCapas[indice]) - desplazamiento * factor) < 0.15f,
                            capas[indice].name + " acompaña la cámara con su factor de parallax.");
                    }
                    EntrarEn(meta.GetComponent<BoxCollider2D>());
                    CambiarFase(Fase.MetaBloqueada);
                    break;
                case Fase.MetaBloqueada:
                    if (!PasoFisica(0.15)) break;
                    Comprobar(!supervivencia.Completado && !supervivencia.PuedeEntrarAlRefugio && jugador.ObjetosRecogidos == 1,
                        "El refugio permanece cerrado con un solo alimento.");
                    PrepararComida();
                    CambiarFase(Fase.ComidasRestantes);
                    break;
                case Fase.ComidasRestantes:
                    if (!PasoFisica(0.1) || alimento != null) break;
                    Comprobar(jugador.ObjetosRecogidos == cantidadAntes + 1, "Otro contacto nativo incrementa una sola vez el contador.");
                    if (jugador.ObjetosRecogidos < supervivencia.AlimentosParaRefugio)
                    {
                        PrepararComida();
                        CambiarFase(Fase.ComidasRestantes);
                    }
                    else
                    {
                        Comprobar(jugador.ObjetosRecogidos == 8 && supervivencia.PuedeEntrarAlRefugio, "Ocho alimentos reales habilitan la entrada al refugio.");
                        EnviarEstado(new KeyboardState());
                        entradaRefugioReal = Time.realtimeSinceStartupAsDouble;
                        EntrarEn(meta.GetComponent<BoxCollider2D>());
                        CambiarFase(Fase.Victoria);
                    }
                    break;
                case Fase.Victoria:
                    // Observar enseguida: el aviso termina según tiempo real,
                    // no según los pasos físicos limitados por captureDeltaTime.
                    if (!supervivencia.Completado) break;
                    Comprobar(supervivencia.Completado && !supervivencia.EnPausa && Mathf.Approximately(Time.timeScale, 1f),
                        "El contacto con el refugio completa la partida con suficientes alimentos.");
                    MismoJugador("Durante el aviso de victoria se conservan el jugador, la escena y el contador.");
                    EscribirFloat("graciaHasta", Time.time - 1f);
                    energiaAntes = supervivencia.Energia;
                    CambiarFase(Fase.EnergiaFinal);
                    break;
                case Fase.EnergiaFinal:
                    if (energiaFinalVerificada) break;
                    // Basta un cuadro de juego posterior a ganar para comprobar
                    // el hambre; esperar 0.8 s simulados perdería el panel real.
                    if (Time.frameCount <= cuadroFase || Time.timeAsDouble <= tiempoJuegoFase) break;
                    Comprobar(Mathf.Abs(supervivencia.Energia - energiaAntes) < 0.001f, "Después de ganar se detiene el consumo de energía.");
                    var panel = new SerializedObject(supervivencia).FindProperty("panelVictoria").objectReferenceValue as CanvasGroup;
                    Comprobar(panel != null && panel.gameObject.activeInHierarchy && panel.alpha > 0.99f, "La interfaz presenta el panel de victoria.");
                    Comprobar(Object.FindObjectsByType<AlimentoEnergia>().Length == totalInicial - 8,
                        "Los ocho alimentos recogidos permanecen retirados del mundo.");
                    resultado.foodsCollected = jugador.ObjetosRecogidos;
                    energiaFinalVerificada = true;
                    // La carga debe continuar con tiempo escalado en cero. No
                    // se llama a AvanzarMundo ni se simula la entrada al refugio.
                    Time.timeScale = 0f;
                    resultado.unscaledTransition = true;
                    GuardarCaptura("bosque-hambre-refugio.png");
                    GuardarResultado();
                    break;
                case Fase.PasoMundo:
                    if (!PasoTiempoReal(0.25)) break;
                    MovimientoJugador jugadorNoche = Object.FindAnyObjectByType<MovimientoJugador>();
                    SupervivenciaJugador supervivenciaNoche = Object.FindAnyObjectByType<SupervivenciaJugador>();
                    Comprobar(SceneManager.GetActiveScene().path == SiguienteScenePath && resultado.worldTransitions == 1 && resultado.sceneReloads == 0,
                        "El segundo mundo queda activo sin recargar el bosque ni repetir la transición.");
                    Comprobar(jugadorNoche != null && !ReferenceEquals(jugadorNoche, jugadorInicial) && jugadorNoche.ObjetosRecogidos == 0 &&
                        supervivenciaNoche != null && !supervivenciaNoche.Completado && !supervivenciaNoche.EnPausa && Mathf.Approximately(Time.timeScale, 1f),
                        "NocheDeCenizas inicia una partida nueva, con controles activos y contador cero.");
                    TerminarPlay();
                    return;
            }
            if (resultado.errors.Count > 0) TerminarPlay();
        }
        catch (Exception error) { Fallar("Excepción durante la prueba: " + error); }
    }

    private static void EnviarEstado(KeyboardState estado)
    {
        // EditorApplication.update prepara el estado; se aplica dentro del ciclo del juego.
        estadoTecladoPendiente = estado;
        hayEstadoTecladoPendiente = true;
    }

    private static void InyectarEntradaDinamica()
    {
        if (InputState.currentUpdateType != InputUpdateType.Dynamic || !hayEstadoTecladoPendiente ||
            tecladoPrueba == null || !tecladoPrueba.added) return;
        tecladoPrueba.MakeCurrent();
        InputState.Change(tecladoPrueba, estadoTecladoPendiente, InputUpdateType.Dynamic);
        hayEstadoTecladoPendiente = false;
        estadosTecladoAplicados++;
    }

    private static void ObservarEntradaDinamica()
    {
        if (InputState.currentUpdateType != InputUpdateType.Dynamic || tecladoPrueba == null || !tecladoPrueba.added) return;
        bool pulsada = tecladoPrueba.dKey.isPressed;
        if (pulsada == ultimoEstadoD) return;
        ultimoEstadoD = pulsada;
        Debug.Log($"BOSQUE INPUT DYNAMIC: fase={fase}, D={pulsada}, estadosAplicados={estadosTecladoAplicados}, frame={Time.frameCount}");
    }

    private static void PrepararEntrada()
    {
        if (SessionState.GetBool(Prefijo + "entradaGuardada", false)) RestaurarEntrada();
        ajustesEntradaOriginales = InputSystem.settings;
        SessionState.SetString(Prefijo + "entradaRuta", AssetDatabase.GetAssetPath(ajustesEntradaOriginales));
        SessionState.SetString(Prefijo + "entradaJson", JsonUtility.ToJson(ajustesEntradaOriginales));
        SessionState.SetBool(Prefijo + "segundoPlanoAntes", Application.runInBackground);
        SessionState.SetBool(Prefijo + "entradaGuardada", true);

        // Solo esta copia de memoria acepta el teclado virtual aunque no exista GameView enfocada.
        ajustesEntradaPrueba = Object.Instantiate(ajustesEntradaOriginales);
        ajustesEntradaPrueba.name = "AjustesEntradaPruebaBosque";
        ajustesEntradaPrueba.hideFlags = HideFlags.HideAndDontSave;
        ajustesEntradaPrueba.updateMode = InputSettings.UpdateMode.ProcessEventsInDynamicUpdate;
        ajustesEntradaPrueba.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        ajustesEntradaPrueba.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        InputSystem.settings = ajustesEntradaPrueba;
        Application.runInBackground = true;
    }

    private static void RestaurarEntrada()
    {
        InputSystem.onBeforeUpdate -= InyectarEntradaDinamica;
        InputSystem.onAfterUpdate -= ObservarEntradaDinamica;
        hayEstadoTecladoPendiente = false;
        if (!SessionState.GetBool(Prefijo + "entradaGuardada", false)) return;
        InputSettings anteriores = ajustesEntradaOriginales;
        string ruta = SessionState.GetString(Prefijo + "entradaRuta", "");
        if (anteriores == null && !string.IsNullOrEmpty(ruta))
            anteriores = AssetDatabase.LoadAssetAtPath<InputSettings>(ruta);
        if (anteriores == null)
        {
            // El JSON recupera ajustes no guardados como asset si hubo recarga de dominio.
            anteriores = ScriptableObject.CreateInstance<InputSettings>();
            anteriores.hideFlags = HideFlags.HideAndDontSave;
            JsonUtility.FromJsonOverwrite(SessionState.GetString(Prefijo + "entradaJson", "{}"), anteriores);
        }
        InputSettings temporales = ajustesEntradaPrueba;
        InputSystem.settings = anteriores;
        Application.runInBackground = SessionState.GetBool(Prefijo + "segundoPlanoAntes", false);
        if (temporales != null && temporales != anteriores) Object.DestroyImmediate(temporales);
        ajustesEntradaOriginales = ajustesEntradaPrueba = null;
        SessionState.EraseBool(Prefijo + "entradaGuardada");
        SessionState.EraseBool(Prefijo + "segundoPlanoAntes");
        SessionState.EraseString(Prefijo + "entradaRuta");
        SessionState.EraseString(Prefijo + "entradaJson");
    }

    private static void GuardarCaptura(string archivo)
    {
        float aspectoAnterior = camara.aspect;
        Vector3 posicionAnterior = camara.transform.position;
        try
        {
            // El encuadre y sus límites se calculan para el mismo formato que el PNG.
            camara.aspect = 16f / 9f;
            CamaraSeguimiento2D seguimiento = camara.GetComponent<CamaraSeguimiento2D>();
            if (seguimiento != null) seguimiento.CentrarAhora();
            EnemigosCaptura.Guardar(archivo);
        }
        finally
        {
            camara.aspect = aspectoAnterior;
            camara.transform.position = posicionAnterior;
        }
    }

    private static float LeerFloat(string nombre)
    {
        FieldInfo campo = typeof(SupervivenciaJugador).GetField(nombre, BindingFlags.Instance | BindingFlags.NonPublic);
        if (campo == null) throw new MissingFieldException(typeof(SupervivenciaJugador).Name, nombre);
        return (float)campo.GetValue(supervivencia);
    }
    private static void EscribirFloat(string nombre, float valor)
    {
        FieldInfo campo = typeof(SupervivenciaJugador).GetField(nombre, BindingFlags.Instance | BindingFlags.NonPublic);
        if (campo == null) throw new MissingFieldException(typeof(SupervivenciaJugador).Name, nombre);
        campo.SetValue(supervivencia, valor);
    }
    private static void Comprobar(bool condicion, string descripcion)
    {
        resultado.checks++;
        if (!condicion) resultado.errors.Add(descripcion + " | " + Diagnostico());
    }
    private static string Diagnostico()
    {
        string estadoCuerpo = cuerpo != null
            ? $"pos={cuerpo.position}, velocidad={cuerpo.linearVelocity}, gravedad={cuerpo.gravityScale}, constraints={cuerpo.constraints}, simulated={cuerpo.simulated}"
            : "cuerpo=null";
        string estadoSupervivencia = supervivencia != null
            ? $"energia={supervivencia.Energia:F3}, graciaHasta={LeerFloat("graciaHasta"):F3}, checkpoint={supervivencia.CheckpointActivo}, pausa={supervivencia.EnPausa}"
            : "supervivencia=null";
        string estadoEntrada = tecladoPrueba != null
            ? $"tecladoActualPrueba={ReferenceEquals(Keyboard.current, tecladoPrueba)}, tecladoEnabled={tecladoPrueba.enabled}, teclaD={tecladoPrueba.dKey.isPressed}"
            : "tecladoPrueba=null";
        string estadoMovimiento = "movimiento=null";
        if (jugador != null)
        {
            FieldInfo direccion = typeof(MovimientoJugador).GetField("direccionHorizontal", BindingFlags.Instance | BindingFlags.NonPublic);
            string valorDireccion = direccion != null ? Convert.ToSingle(direccion.GetValue(jugador)).ToString("F3") : "ausente";
            estadoMovimiento = $"movimientoEnabled={jugador.enabled}, direccionHorizontal={valorDireccion}, controlBloqueado={(supervivencia != null && supervivencia.ControlBloqueado)}";
        }
        return $"fase={fase}, frame={Time.frameCount}, time={Time.timeAsDouble:F3}, fixedTime={Time.fixedTimeAsDouble:F3}, captureDeltaTime={Time.captureDeltaTime:F6}, timeScale={Time.timeScale}, editorPausa={EditorApplication.isPaused}, focused={Application.isFocused}, inputMode={InputSystem.settings.updateMode}, inputUpdate={InputState.currentUpdateType}, estadosInput={estadosTecladoAplicados}, estadoPendiente={hayEstadoTecladoPendiente}, {estadoCuerpo}, {estadoSupervivencia}, {estadoEntrada}, {estadoMovimiento}";
    }
    private static void AsegurarResultado()
    {
        if (resultado == null) resultado = JsonUtility.FromJson<Resultado>(SessionState.GetString(Prefijo + "resultado", "")) ?? new Resultado();
    }
    private static void GuardarResultado()
    {
        SessionState.SetString(Prefijo + "resultado", JsonUtility.ToJson(resultado));
    }
    private static void Fallar(string mensaje)
    {
        AsegurarResultado();
        resultado.errors.Add(mensaje + " | " + Diagnostico());
        TerminarPlay();
    }
    private static void TerminarPlay()
    {
        GuardarResultado();
        SessionState.SetInt(Prefijo + "etapa", 2);
        EditorApplication.update -= Actualizar;
        Time.timeScale = 1f;
        RestaurarTiempo();
        InputSystem.onBeforeUpdate -= InyectarEntradaDinamica;
        InputSystem.onAfterUpdate -= ObservarEntradaDinamica;
        if (tecladoPrueba != null && tecladoPrueba.added) InputSystem.RemoveDevice(tecladoPrueba);
        RestaurarEntrada();
        if (EditorApplication.isPlayingOrWillChangePlaymode) EditorApplication.ExitPlaymode();
        else Informar();
    }
    private static void Informar()
    {
        if (informando || !SessionState.GetBool(Prefijo + "pendiente", false)) return;
        informando = true;
        int codigoSalida = 1;
        try
        {
            AsegurarResultado();
            resultado.passed = resultado.errors.Count == 0;
            resultado.finishedUtc = DateTime.UtcNow.ToString("o");
            string carpeta = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs"));
            Directory.CreateDirectory(carpeta);
            File.WriteAllText(Path.Combine(carpeta, "bosque-hambre-play.json"), JsonUtility.ToJson(resultado, true));
            foreach (string error in resultado.errors) Debug.LogError("BOSQUE PLAY FAIL: " + error);
            string resumen = $"BOSQUE PLAY {(resultado.passed ? "PASS" : "FAIL")}: {resultado.checks} comprobaciones, {resultado.errors.Count} errores.";
            if (resultado.passed) Debug.Log(resumen); else Debug.LogError(resumen);
            codigoSalida = resultado.passed ? 0 : 1;
        }
        catch (Exception error) { Debug.LogError("No se pudo guardar el resultado del bosque: " + error); }
        finally
        {
            // También se restauran las opciones si falló la entrada a Play o la escritura del JSON.
            RestaurarTiempo();
            RestaurarEntrada();
            RestaurarOpcionesPlay();
            SessionState.SetBool(Prefijo + "pendiente", false);
            SessionState.EraseInt(Prefijo + "etapa");
            SessionState.EraseFloat(Prefijo + "transicion");
            SessionState.EraseString(Prefijo + "resultado");
            EditorApplication.update -= Actualizar;
            SceneManager.sceneLoaded -= EscenaCargada;
            if (Application.isBatchMode) EditorApplication.Exit(codigoSalida);
        }
    }

    private static void RestaurarTiempo()
    {
        if (!SessionState.GetBool(Prefijo + "tiempoGuardado", false)) return;
        Time.captureDeltaTime = SessionState.GetFloat(Prefijo + "captureDeltaTimeAntes", 0f);
        SessionState.EraseBool(Prefijo + "tiempoGuardado");
        SessionState.EraseFloat(Prefijo + "captureDeltaTimeAntes");
    }

    private static void RestaurarOpcionesPlay()
    {
        if (!SessionState.GetBool(Prefijo + "opcionesGuardadas", false)) return;
        EditorSettings.enterPlayModeOptions = (EnterPlayModeOptions)SessionState.GetInt(Prefijo + "opcionesAntes", 0);
        EditorSettings.enterPlayModeOptionsEnabled = SessionState.GetBool(Prefijo + "opcionesActivadasAntes", false);
        SessionState.EraseBool(Prefijo + "opcionesGuardadas");
        SessionState.EraseBool(Prefijo + "opcionesActivadasAntes");
        SessionState.EraseInt(Prefijo + "opcionesAntes");
    }
}
