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

// Unity -batchmode -executeMethod ValidarMundo2EnJuego.Run (sin -quit).
// Mueve el Rigidbody2D y espera contactos nativos; no llama a callbacks de juego.
public static class ValidarMundo2EnJuego
{
    private const string Prefijo = "ValidarMundo2EnJuego.";
    private const string ScenePath = "Assets/Scenes/NocheDeCenizas.unity";
    private const double TiempoGlobal = 120;
    private const double TiempoFase = 15;
    private enum Fase { Inicio, Hambre, Alimento, Campamento, EsperarEncendido, ImpactoFuego, Invulnerabilidad, EsperarApagado, ApagadoSeguro, ApoyarPlataforma, Transportar, SaltarPlataforma, Inanicion, Caida, Camara, MetaBloqueada, ComidasRestantes, Victoria, EnergiaFinal }
    [Serializable]
    private sealed class Resultado
    {
        public int checks;
        public int sceneReloads;
        public int foodsCollected;
        public int checkpointActivated;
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
    private static float alturaAntesSalto;
    private static int cantidadAntes;
    private static int totalInicial;
    private static AlimentoEnergia alimento;
    private static PuntoControl campamento;
    private static MetaRefugio meta;
    private static Keyboard tecladoPrueba;
    private static InputSettings ajustesEntradaOriginales;
    private static InputSettings ajustesEntradaPrueba;
    private static KeyboardState estadoTecladoPendiente;
    private static bool hayEstadoTecladoPendiente;
    private static int estadosTecladoAplicados;
    private static bool ultimoEstadoD;
    private static BoxCollider2D[] cajasAlimentos;
    private static FuegoCiclico2D fuegoPrueba;
    private static PeligroTermico2D peligroPrueba;
    private static Collider2D detectorFuego;
    private static PlataformaMovil2D plataformaPrueba;
    private static Collider2D detectorPlataforma;
    private static Rigidbody2D cuerpoPlataforma;
    private static Vector2 ultimaPosicionPlataforma;
    private static Vector2 offsetPlataformaAntes;
    private static float recorridoPlataforma;
    private static float mayorErrorTransporte;
    private static bool vioFuegoNoEncendido;
    private static bool huboContactoFuego;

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
            Debug.LogError("La prueba del mundo 2 requiere una instancia independiente con -batchmode.");
            return;
        }
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogError("Detén Play antes de iniciar la prueba del mundo 2.");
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
        if (!iniciado || !SessionState.GetBool(Prefijo + "pendiente", false) || SessionState.GetInt(Prefijo + "etapa", 0) != 1 || escena.path != ScenePath) return;
        AsegurarResultado();
        resultado.sceneReloads++;
        Fallar("La supervivencia recargó la escena durante una prueba que debía conservar al jugador.");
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
        Time.captureDeltaTime = 1f / 60f;
        jugador = Object.FindAnyObjectByType<MovimientoJugador>();
        supervivencia = Object.FindAnyObjectByType<SupervivenciaJugador>();
        campamento = Object.FindObjectsByType<PuntoControl>().OrderBy(item => item.Identificador).FirstOrDefault();
        meta = Object.FindAnyObjectByType<MetaRefugio>();
        camara = Camera.main;
        capas = Object.FindObjectsByType<Parallax2D>();
        fuegoPrueba = Object.FindObjectsByType<FuegoCiclico2D>().OrderBy(item => item.transform.position.x).FirstOrDefault();
        plataformaPrueba = Object.FindObjectsByType<PlataformaMovil2D>().OrderByDescending(item => Mathf.Abs(item.Rango.x)).FirstOrDefault();
        Comprobar(jugador != null && supervivencia != null && campamento != null && meta != null && camara != null &&
            fuegoPrueba != null && plataformaPrueba != null, "Existen jugador, salida, campamento, cámara, fuego y plataforma móvil.");
        if (resultado.errors.Count > 0) { TerminarPlay(); return; }
        cuerpo = jugador.GetComponent<Rigidbody2D>();
        cajaJugador = jugador.GetComponent<BoxCollider2D>();
        jugadorInicial = jugador;
        escenaInicial = jugador.gameObject.scene;
        peligroPrueba = new SerializedObject(fuegoPrueba).FindProperty("peligro").objectReferenceValue as PeligroTermico2D;
        detectorFuego = peligroPrueba != null ? peligroPrueba.GetComponent<Collider2D>() : null;
        detectorPlataforma = plataformaPrueba.GetComponent<Collider2D>();
        cuerpoPlataforma = plataformaPrueba.GetComponent<Rigidbody2D>();
        Comprobar(detectorFuego != null && detectorPlataforma != null && cuerpoPlataforma != null, "Los objetos de prueba tienen sus detectores físicos.");
        totalInicial = Object.FindObjectsByType<AlimentoEnergia>().Length;
        Comprobar(totalInicial == 24 && jugador.ObjetosRecogidos == 0 && jugador.TotalColeccionables == 24, "La noche empieza con 24 alimentos y contador cero.");
        Comprobar(Physics2D.simulationMode == SimulationMode2D.FixedUpdate && !EditorApplication.isPaused && Time.timeScale > 0, "La física nativa avanza automáticamente.");
        Comprobar(capas.Length == 3, "Hay tres capas de parallax.");
        PrepararEntrada();
        tecladoPrueba = InputSystem.AddDevice<Keyboard>("TecladoPruebaMundo2");
        tecladoPrueba.MakeCurrent();
        hayEstadoTecladoPendiente = false;
        estadosTecladoAplicados = 0;
        ultimoEstadoD = false;
        InputSystem.onBeforeUpdate -= InyectarEntradaDinamica;
        InputSystem.onBeforeUpdate += InyectarEntradaDinamica;
        InputSystem.onAfterUpdate -= ObservarEntradaDinamica;
        InputSystem.onAfterUpdate += ObservarEntradaDinamica;
        AislarEnemigos();
        AislarPeligros();
        cajasAlimentos = Object.FindObjectsByType<AlimentoEnergia>().Select(item => item.GetComponent<BoxCollider2D>()).ToArray();
        AlternarAlimentos(false);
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


    private static void CambiarFase(Fase siguiente)
    {
        fase = siguiente;
        inicioFase = EditorApplication.timeSinceStartup;
        fisicaFase = Time.fixedTimeAsDouble;
        tiempoJuegoFase = Time.timeAsDouble;
        cuadroFase = Time.frameCount;
        GuardarResultado();
        Debug.Log("MUNDO2 PLAY TRACE: " + siguiente);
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
                    if (!PasoFisica(0.4)) break;
                    var suelo = new ContactFilter2D { useTriggers = false };
                    suelo.SetNormalAngle(45f, 135f);
                    Comprobar(cuerpo.IsTouching(suelo) && Mathf.Abs(cuerpo.linearVelocity.y) < 0.15f, "El suelo de la noche sostiene al jugador con física real.");
                    if (resultado.errors.Count > 0) { TerminarPlay(); return; }
                    GuardarCaptura("mundo2-inicio.png");
                    CongelarJugador();
                    EscribirFloat("energiaActual", 90f);
                    EscribirFloat("graciaHasta", Time.time - 1f);
                    energiaAntes = supervivencia.Energia;
                    CambiarFase(Fase.Hambre);
                    break;
                case Fase.Hambre:
                    if (!PasoFisica(1.1)) break;
                    double tiempoHambre = Time.timeAsDouble - tiempoJuegoFase;
                    double consumoReal = (energiaAntes - supervivencia.Energia) / tiempoHambre;
                    Comprobar(Math.Abs(consumoReal - 3d) < 0.35d, "El hambre nocturna consume aproximadamente 3 de energía por segundo.");
                    AlternarAlimentos(true);
                    EscribirFloat("energiaActual", 60f);
                    PrepararComida();
                    CambiarFase(Fase.Alimento);
                    break;
                case Fase.Alimento:
                    if (!PasoFisica(0.14)) break;
                    Comprobar(alimento == null && jugador.ObjetosRecogidos == 1, "Un contacto nativo recoge y cuenta el primer alimento.");
                    Comprobar(supervivencia.Energia >= 60f + energiaComida - 1f, "Comer recupera la energía indicada en el alimento.");
                    AlternarAlimentos(false);
                    EntrarEn(campamento.GetComponent<BoxCollider2D>());
                    CambiarFase(Fase.Campamento);
                    break;
                case Fase.Campamento:
                    if (!PasoFisica(0.14)) break;
                    var marcador = new SerializedObject(campamento).FindProperty("puntoReaparicion").objectReferenceValue as Transform;
                    Comprobar(campamento.Activado && supervivencia.CheckpointActivo == campamento.Identificador && marcador != null &&
                        Vector2.Distance(supervivencia.PuntoReaparicion, marcador.position) < 0.05f, "El campamento se activa por trigger y guarda su marcador.");
                    resultado.checkpointActivated = supervivencia.CheckpointActivo;
                    cajaJugador.enabled = false;
                    Mover(supervivencia.PuntoReaparicion + Vector2.up * 3f);
                    vioFuegoNoEncendido = false;
                    CambiarFase(Fase.EsperarEncendido);
                    break;
                case Fase.EsperarEncendido:
                    if (fuegoPrueba.Actual != FuegoCiclico2D.FaseFuego.Encendido) vioFuegoNoEncendido = true;
                    if (!vioFuegoNoEncendido || fuegoPrueba.Actual != FuegoCiclico2D.FaseFuego.Encendido) break;
                    EscribirFloat("energiaActual", 90f);
                    EscribirFloat("graciaHasta", Time.time + 30f);
                    EscribirFloat("invulnerableHasta", Time.time - 1f);
                    EscribirFloat("controlBloqueadoHasta", Time.time - 1f);
                    detectorFuego.enabled = true;
                    EntrarEn(detectorFuego);
                    CambiarFase(Fase.ImpactoFuego);
                    break;
                case Fase.ImpactoFuego:
                    if (!PasoFisica(0.14)) break;
                    huboContactoFuego = Mathf.Abs(supervivencia.Energia - 60f) < 0.5f;
                    Comprobar(huboContactoFuego && peligroPrueba.Activo, "Entrar en la llama encendida resta 30 de energía mediante el trigger nativo.");
                    MismoJugador("El fuego no recarga la escena ni sustituye al jugador.");
                    FuegoVisual2D visual = new SerializedObject(fuegoPrueba).FindProperty("visual").objectReferenceValue as FuegoVisual2D;
                    Mesh mesh = visual != null ? visual.GetComponent<MeshFilter>().sharedMesh : null;
                    Comprobar(visual != null && visual.Intensidad > 0.5f && mesh != null && mesh.vertexCount > 0 &&
                        mesh.colors.Length == mesh.vertexCount, "La llama encendida muestra malla nativa con colores por vértice.");
                    GuardarCaptura("mundo2-fuego-encendido.png");
                    energiaAntes = supervivencia.Energia;
                    CambiarFase(Fase.Invulnerabilidad);
                    break;
                case Fase.Invulnerabilidad:
                    if (!PasoFisica(0.25)) break;
                    Comprobar(huboContactoFuego && Mathf.Abs(supervivencia.Energia - energiaAntes) < 0.1f,
                        "Permanecer sobre la llama no repite daño durante la invulnerabilidad.");
                    CambiarFase(Fase.EsperarApagado);
                    break;
                case Fase.EsperarApagado:
                    if (fuegoPrueba.Actual != FuegoCiclico2D.FaseFuego.Apagado) break;
                    Comprobar(!peligroPrueba.Activo, "La fase apagada desactiva el peligro térmico.");
                    EscribirFloat("invulnerableHasta", Time.time - 1f);
                    EscribirFloat("controlBloqueadoHasta", Time.time - 1f);
                    EscribirFloat("energiaActual", 80f);
                    energiaAntes = supervivencia.Energia;
                    CambiarFase(Fase.ApagadoSeguro);
                    break;
                case Fase.ApagadoSeguro:
                    if (!PasoFisica(0.35)) break;
                    Comprobar(!peligroPrueba.Activo && Mathf.Abs(supervivencia.Energia - energiaAntes) < 0.1f,
                        "La llama apagada no causa daño, incluso sin invulnerabilidad.");
                    AislarPeligros();
                    cajaJugador.enabled = false;
                    cuerpo.constraints = RigidbodyConstraints2D.FreezeRotation;
                    cuerpo.gravityScale = 2f;
                    EscribirFloat("graciaHasta", Time.time + 30f);
                    EscribirFloat("controlBloqueadoHasta", Time.time - 1f);
                    Bounds plataforma = detectorPlataforma.bounds;
                    float mitadJugador = cajaJugador.size.y * Mathf.Abs(jugador.transform.lossyScale.y) * 0.5f;
                    Mover(new Vector2(plataforma.center.x, plataforma.max.y + mitadJugador + 0.08f));
                    cajaJugador.enabled = true;
                    CambiarFase(Fase.ApoyarPlataforma);
                    break;
                case Fase.ApoyarPlataforma:
                    if (!PasoFisica(0.3) || !cajaJugador.IsTouching(detectorPlataforma)) break;
                    Comprobar(cajaJugador.bounds.min.y >= detectorPlataforma.bounds.max.y - 0.14f, "El jugador aterriza encima de la plataforma móvil.");
                    ultimaPosicionPlataforma = cuerpoPlataforma.position;
                    offsetPlataformaAntes = cuerpo.position - cuerpoPlataforma.position;
                    recorridoPlataforma = mayorErrorTransporte = 0f;
                    CambiarFase(Fase.Transportar);
                    break;
                case Fase.Transportar:
                    recorridoPlataforma += Vector2.Distance(cuerpoPlataforma.position, ultimaPosicionPlataforma);
                    ultimaPosicionPlataforma = cuerpoPlataforma.position;
                    mayorErrorTransporte = Mathf.Max(mayorErrorTransporte,
                        Vector2.Distance(cuerpo.position - cuerpoPlataforma.position, offsetPlataformaAntes));
                    if (!PasoFisica(0.8)) break;
                    Comprobar(recorridoPlataforma > 0.15f, "La plataforma cambia de posición mediante su Rigidbody2D cinemático.");
                    Comprobar(mayorErrorTransporte < 0.25f && cajaJugador.IsTouching(detectorPlataforma),
                        "La plataforma transporta al jugador apoyado sin exigir teclas de avance.");
                    alturaAntesSalto = cuerpo.position.y;
                    EnviarEstado(new KeyboardState(Key.Space));
                    CambiarFase(Fase.SaltarPlataforma);
                    break;
                case Fase.SaltarPlataforma:
                    if (!PasoFisica(0.14)) break;
                    Comprobar(cuerpo.linearVelocity.y > 0.5f && cuerpo.position.y > alturaAntesSalto + 0.3f &&
                        !cajaJugador.IsTouching(detectorPlataforma), "Espacio permite saltar y separarse de la plataforma móvil.");
                    EnviarEstado(new KeyboardState());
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
                        "El hambre devuelve al campamento con 75 de energía y conserva el alimento.");
                    MismoJugador("Reaparecer por hambre conserva la escena.");
                    Mover(new Vector2(supervivencia.PuntoReaparicion.x, LeerFloat("alturaDeCaida") - 2f));
                    CambiarFase(Fase.Caida);
                    break;
                case Fase.Caida:
                    if (!PasoFisica(0.14)) break;
                    Comprobar(Vector2.Distance(cuerpo.position, supervivencia.PuntoReaparicion) < 0.15f &&
                        Mathf.Abs(supervivencia.Energia - 75f) < 0.1f && jugador.ObjetosRecogidos == 1,
                        "Una caída devuelve al campamento y conserva los alimentos recogidos.");
                    MismoJugador("Reaparecer por caída conserva al jugador original.");
                    origenCamara = camara.transform.position.x;
                    origenCapas = capas.Select(item => item.transform.position.x).ToArray();
                    Mover(new Vector2(65f, 12f));
                    CambiarFase(Fase.Camara);
                    break;
                case Fase.Camara:
                    if (!PasoFisica(0.85)) break;
                    float cambio = camara.transform.position.x - origenCamara;
                    Comprobar(Mathf.Abs(cambio) > 5f && Mathf.Abs(camara.transform.position.x - 68f) < 0.5f, "La cámara sigue el avance por el mundo nocturno.");
                    for (int indice = 0; indice < capas.Length; indice++)
                    {
                        float factor = new SerializedObject(capas[indice]).FindProperty("factorDesplazamiento").floatValue;
                        Comprobar(Mathf.Abs((capas[indice].transform.position.x - origenCapas[indice]) - cambio * factor) < 0.15f,
                            capas[indice].name + " conserva su desplazamiento de parallax.");
                    }
                    EntrarEn(meta.GetComponent<BoxCollider2D>());
                    CambiarFase(Fase.MetaBloqueada);
                    break;
                case Fase.MetaBloqueada:
                    if (!PasoFisica(0.15)) break;
                    Comprobar(!supervivencia.Completado && !supervivencia.PuedeEntrarAlRefugio && jugador.ObjetosRecogidos == 1,
                        "La salida nocturna exige provisiones y no se abre con un solo alimento.");
                    AlternarAlimentos(true);
                    PrepararComida();
                    CambiarFase(Fase.ComidasRestantes);
                    break;
                case Fase.ComidasRestantes:
                    if (!PasoFisica(0.1) || alimento != null) break;
                    Comprobar(jugador.ObjetosRecogidos == cantidadAntes + 1, "Cada alimento se cuenta una sola vez mediante contacto nativo.");
                    if (jugador.ObjetosRecogidos < supervivencia.AlimentosParaRefugio)
                    {
                        PrepararComida();
                        CambiarFase(Fase.ComidasRestantes);
                    }
                    else
                    {
                        Comprobar(jugador.ObjetosRecogidos >= 12 && supervivencia.PuedeEntrarAlRefugio, "Al menos doce alimentos reales permiten terminar el mundo 2.");
                        EntrarEn(meta.GetComponent<BoxCollider2D>());
                        CambiarFase(Fase.Victoria);
                    }
                    break;
                case Fase.Victoria:
                    if (!PasoFisica(0.14) || !supervivencia.Completado) break;
                    Comprobar(supervivencia.Completado && !supervivencia.EnPausa, "El contacto con la salida completa el segundo mundo.");
                    MismoJugador("La victoria conserva la partida y sus alimentos.");
                    EscribirFloat("graciaHasta", Time.time - 1f);
                    energiaAntes = supervivencia.Energia;
                    CambiarFase(Fase.EnergiaFinal);
                    break;
                case Fase.EnergiaFinal:
                    // La espera real también supera el aviso de transición del bosque.
                    if (!PasoFisica(1.5) || !PasoTiempoReal(1.5)) break;
                    Comprobar(SceneManager.GetActiveScene().path == ScenePath && escenaInicial.isLoaded,
                        "Tras al menos 1.5 segundos reales, la escena nocturna sigue activa sin avanzar automáticamente.");
                    if (resultado.errors.Count > 0) { TerminarPlay(); return; }
                    Comprobar(Mathf.Abs(supervivencia.Energia - energiaAntes) < 0.001f, "La victoria detiene el hambre nocturna.");
                    var panel = new SerializedObject(supervivencia).FindProperty("panelVictoria").objectReferenceValue as CanvasGroup;
                    Comprobar(panel != null && panel.gameObject.activeInHierarchy && panel.alpha > 0.99f, "La interfaz muestra el resultado final.");
                    var progresionFinal = supervivencia.GetComponent<ProgresionMundos>();
                    Comprobar(progresionFinal != null && progresionFinal.PuedeVolver,
                        "Después de la espera final, B permite volver al bosque desde la victoria nocturna.");
                    Comprobar(Object.FindObjectsByType<AlimentoEnergia>().Length == totalInicial - jugador.ObjetosRecogidos, "Los alimentos recogidos permanecen retirados.");
                    resultado.foodsCollected = jugador.ObjetosRecogidos;
                    GuardarCaptura("mundo2-victoria.png");
                    TerminarPlay();
                    return;
            }
            if (resultado.errors.Count > 0) TerminarPlay();
        }
        catch (Exception error) { Fallar("Excepción durante la prueba nocturna: " + error); }
    }

    private static void AlternarAlimentos(bool activos)
    {
        foreach (BoxCollider2D caja in cajasAlimentos) if (caja != null) caja.enabled = activos;
    }

    private static void AislarPeligros()
    {
        foreach (PeligroTermico2D peligro in Object.FindObjectsByType<PeligroTermico2D>())
        {
            Collider2D detector = peligro.GetComponent<Collider2D>();
            if (detector != null) detector.enabled = false;
        }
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
        Debug.Log($"MUNDO2 INPUT DYNAMIC: fase={fase}, D={pulsada}, estadosAplicados={estadosTecladoAplicados}, frame={Time.frameCount}");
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
        ajustesEntradaPrueba.name = "AjustesEntradaPruebaMundo2";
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
            ? $"tecladoActualPrueba={ReferenceEquals(Keyboard.current, tecladoPrueba)}, tecladoEnabled={tecladoPrueba.enabled}, teclaD={tecladoPrueba.dKey.isPressed}, teclaSpace={tecladoPrueba.spaceKey.isPressed}"
            : "tecladoPrueba=null";
        string estadoMovimiento = "movimiento=null";
        if (jugador != null)
        {
            FieldInfo direccion = typeof(MovimientoJugador).GetField("direccionHorizontal", BindingFlags.Instance | BindingFlags.NonPublic);
            string valorDireccion = direccion != null ? Convert.ToSingle(direccion.GetValue(jugador)).ToString("F3") : "ausente";
            estadoMovimiento = $"movimientoEnabled={jugador.enabled}, direccionHorizontal={valorDireccion}, controlBloqueado={(supervivencia != null && supervivencia.ControlBloqueado)}";
        }
        string estadoNoche = $"fuego={(fuegoPrueba != null ? fuegoPrueba.Actual.ToString() : "null")}, peligroActivo={(peligroPrueba != null && peligroPrueba.Activo)}, plataforma={(cuerpoPlataforma != null ? cuerpoPlataforma.position.ToString() : "null")}, recorrido={recorridoPlataforma:F3}, errorTransporte={mayorErrorTransporte:F3}";
        return $"fase={fase}, frame={Time.frameCount}, time={Time.timeAsDouble:F3}, fixedTime={Time.fixedTimeAsDouble:F3}, captureDeltaTime={Time.captureDeltaTime:F6}, timeScale={Time.timeScale}, editorPausa={EditorApplication.isPaused}, focused={Application.isFocused}, inputMode={InputSystem.settings.updateMode}, inputUpdate={InputState.currentUpdateType}, estadosInput={estadosTecladoAplicados}, estadoPendiente={hayEstadoTecladoPendiente}, {estadoCuerpo}, {estadoSupervivencia}, {estadoEntrada}, {estadoMovimiento}, {estadoNoche}";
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
            File.WriteAllText(Path.Combine(carpeta, "mundo2-play.json"), JsonUtility.ToJson(resultado, true));
            foreach (string error in resultado.errors) Debug.LogError("MUNDO2 PLAY FAIL: " + error);
            string resumen = $"MUNDO2 PLAY {(resultado.passed ? "PASS" : "FAIL")}: {resultado.checks} comprobaciones, {resultado.errors.Count} errores.";
            if (resultado.passed) Debug.Log(resumen); else Debug.LogError(resumen);
            codigoSalida = resultado.passed ? 0 : 1;
        }
        catch (Exception error) { Debug.LogError("No se pudo guardar el resultado del mundo 2: " + error); }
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
