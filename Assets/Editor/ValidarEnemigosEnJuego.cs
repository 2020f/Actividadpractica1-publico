using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// Ejecutar en una copia aislada: Unity -batchmode -projectPath ...
// -executeMethod ValidarEnemigosEnJuego.Run -logFile ... (sin -quit).
// El recorrido usa FixedUpdate y contactos nativos; no invoca callbacks de dano.
public static class ValidarEnemigosEnJuego
{
    private const string Prefix = "ValidarEnemigosEnJuego.";
    private const string ScenePath = "Assets/Scenes/nivel1.unity";
    private const double OverallTimeout = 60;
    private static readonly string[] FoodNames = { "Cake", "Coffee", "Cookie", "Burger", "Candy" };
    private enum Phase { InitialWait, Patrol, ChaseRight, ChaseLeft, LimitRight, LimitLeft, Away, CollectSimple, ReloadSimple, CollectComplex, ReloadComplex, FinalWait }

    [Serializable]
    private sealed class Result
    {
        public int checks;
        public int sceneReloads;
        public bool passed;
        public string finishedUtc;
        public List<string> errors = new List<string>();
    }

    private static Result result;
    private static bool initialized;
    private static bool reporting;
    private static bool reloadObserved;
    private static Phase phase;
    private static double startedAt;
    private static double phaseStartedAt;
    private static double phaseFixedTime;
    private static int phaseFrame;
    private static MovimientoJugador previousPlayer;
    private static Vector2 initialPlayerPosition;
    private static Vector2 initialSimplePosition;
    private static Vector2 initialComplexPosition;
    private static MovimientoJugador player;
    private static Rigidbody2D playerBody;
    private static BoxCollider2D playerCollider;
    private static TextMeshProUGUI counter;
    private static SimpleEnemy simple;
    private static ComplexEnemy complex;
    private static Rigidbody2D simpleBody;
    private static Rigidbody2D complexBody;
    private static BoxCollider2D simpleCollider;
    private static BoxCollider2D complexCollider;
    private static readonly HashSet<Sprite> simpleSprites = new HashSet<Sprite>();
    private static readonly HashSet<Sprite> complexSprites = new HashSet<Sprite>();
    private static bool sawSimpleLeft;
    private static bool sawSimpleRight;
    private static bool sawPositiveMotion;
    private static bool sawNegativeMotion;
    private static float previousSimpleX;
    private static float chaseStartX;

    [InitializeOnLoadMethod]
    private static void Register()
    {
        EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
        EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        EditorApplication.update -= Tick;
        if (!SessionState.GetBool(Prefix + "pending", false)) return;
        EditorApplication.update += Tick;
        if (SessionState.GetInt(Prefix + "stage", 0) == 2 && !EditorApplication.isPlayingOrWillChangePlaymode)
            EditorApplication.delayCall += Report;
    }

    public static void Run()
    {
        if (!Application.isBatchMode)
        {
            Debug.LogError("La prueba de enemigos requiere una instancia independiente con -batchmode.");
            return;
        }
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogError("Deten Play antes de iniciar la prueba de enemigos.");
            EditorApplication.Exit(1);
            return;
        }
        result = new Result();
        SaveResult();
        SessionState.SetBool(Prefix + "pending", true);
        SessionState.SetInt(Prefix + "stage", 0);
        SessionState.SetFloat(Prefix + "transitionStartedAt", (float)EditorApplication.timeSinceStartup);
        initialized = false;
        reporting = false;
        Register();
        try
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            EditorApplication.EnterPlaymode();
        }
        catch (Exception ex) { Fail("No se pudo iniciar la prueba: " + ex); }
    }

    private static void OnPlayModeStateChanged(PlayModeStateChange state)
    {
        if (!SessionState.GetBool(Prefix + "pending", false)) return;
        try
        {
            if (state == PlayModeStateChange.EnteredPlayMode) BeginPlay();
            else if (state == PlayModeStateChange.ExitingPlayMode && SessionState.GetInt(Prefix + "stage", 0) != 2)
                Fail("Play termino antes de completar la prueba.");
            else if (state == PlayModeStateChange.EnteredEditMode) Report();
        }
        catch (Exception ex) { Fail("Error durante la transicion de Play: " + ex); }
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (!initialized || !SessionState.GetBool(Prefix + "pending", false) ||
            SessionState.GetInt(Prefix + "stage", 0) != 1 || scene.path != ScenePath) return;
        if (phase != Phase.ReloadSimple && phase != Phase.ReloadComplex)
        {
            Fail("El nivel se recargo sin un contacto de prueba previsto: " + phase);
            return;
        }
        EnsureResult();
        result.sceneReloads++;
        reloadObserved = true;
        SaveResult();
    }

    private static bool BindSceneObjects()
    {
        var players = Object.FindObjectsByType<MovimientoJugador>();
        var counters = Object.FindObjectsByType<TextMeshProUGUI>()
            .Where(text => text.name == "ContadorJuego").ToArray();
        var simples = Object.FindObjectsByType<SimpleEnemy>();
        var complexes = Object.FindObjectsByType<ComplexEnemy>();
        Check(players.Length == 1 && counters.Length == 1 && simples.Length == 1 && complexes.Length == 1,
            "Existe un jugador, un contador TMP y un enemigo de cada tipo activos.");
        if (players.Length != 1 || counters.Length != 1 || simples.Length != 1 || complexes.Length != 1) return false;
        player = players[0];
        playerBody = player.GetComponent<Rigidbody2D>();
        playerCollider = player.GetComponent<BoxCollider2D>();
        counter = counters[0];
        simple = simples[0];
        complex = complexes[0];
        simpleBody = simple.GetComponent<Rigidbody2D>();
        complexBody = complex.GetComponent<Rigidbody2D>();
        simpleCollider = simple.GetComponent<BoxCollider2D>();
        complexCollider = complex.GetComponent<BoxCollider2D>();
        Check(playerBody != null && playerCollider != null && simpleBody != null && complexBody != null &&
            simpleCollider != null && complexCollider != null, "Los tres personajes conservan Rigidbody2D y BoxCollider2D.");
        return playerBody != null && playerCollider != null && simpleBody != null && complexBody != null &&
            simpleCollider != null && complexCollider != null;
    }

    private static void BeginPlay()
    {
        if (initialized) return;
        initialized = true;
        EnsureResult();
        SessionState.SetInt(Prefix + "stage", 1);
        startedAt = EditorApplication.timeSinceStartup;
        if (!BindSceneObjects()) { StopPlay(); return; }
        initialPlayerPosition = playerBody.position;
        initialSimplePosition = simpleBody.position;
        initialComplexPosition = complexBody.position;
        previousSimpleX = simpleBody.position.x;
        simpleSprites.Clear();
        complexSprites.Clear();
        sawSimpleLeft = sawSimpleRight = sawPositiveMotion = sawNegativeMotion = false;
        Check(Physics2D.simulationMode == SimulationMode2D.FixedUpdate && Time.timeScale > 0 && !EditorApplication.isPaused,
            "La fisica automatica de Play avanza sin pausa.");
        Check(simple.name == "EnemigoSimple" && complex.name == "EnemigoComplejo" &&
            simple.transform.parent != null && simple.transform.parent.name == "Enemies" &&
            complex.transform.parent == simple.transform.parent, "Los enemigos esperados pertenecen al contenedor Enemies.");
        int layer = LayerMask.NameToLayer("Enemies");
        Check(layer >= 8 && simple.gameObject.layer == layer && complex.gameObject.layer == layer &&
            simple.CompareTag("Enemy") && complex.CompareTag("Enemy"), "Ambos enemigos tienen tag Enemy y layer Enemies.");
        Check(simpleBody.simulated && complexBody.simulated && simpleBody.bodyType == RigidbodyType2D.Dynamic &&
            complexBody.bodyType == RigidbodyType2D.Dynamic && !simpleCollider.isTrigger && !complexCollider.isTrigger,
            "Los enemigos participan en colisiones solidas con cuerpos dinamicos.");
        if (layer >= 8)
        {
            Check(Physics2D.GetIgnoreLayerCollision(layer, layer), "Enemies ignora las colisiones con su propia capa.");
            Check(Enumerable.Range(0, 32).Where(other => other != layer).All(other => !Physics2D.GetIgnoreLayerCollision(layer, other)),
                "Enemies conserva las colisiones con todas las demas capas.");
        }
        Check(FoodsRestored() && counter.text == "Objetos: 0 / 5", "El nivel empieza con cinco alimentos y contador cero.");
        Check(HasAnimator(simple.gameObject) && HasAnimator(complex.gameObject), "Cada enemigo tiene Animator activo y controller asignado.");
        if (result.errors.Count > 0) { StopPlay(); return; }
        FreezePlayerForAI();
        SetPhase(Phase.InitialWait);
    }

    private static bool HasAnimator(GameObject actor)
    {
        Animator animator = actor.GetComponent<Animator>();
        return animator != null && animator.enabled && animator.runtimeAnimatorController != null;
    }

    private static void FreezePlayerForAI()
    {
        // ComplexEnemy necesita MovimientoJugador activo para detectar su objetivo.
        player.enabled = true;
        playerBody.gravityScale = 0;
        playerBody.constraints = RigidbodyConstraints2D.FreezeAll;
        playerCollider.enabled = false;
        MovePlayer(initialPlayerPosition);
    }

    private static void MovePlayer(Vector2 position)
    {
        playerBody.linearVelocity = Vector2.zero;
        playerBody.angularVelocity = 0;
        playerBody.position = position;
        playerBody.WakeUp();
        Physics2D.SyncTransforms();
    }

    private static void SetPhase(Phase next)
    {
        phase = next;
        phaseStartedAt = EditorApplication.timeSinceStartup;
        phaseFixedTime = Time.fixedTimeAsDouble;
        phaseFrame = Time.frameCount;
        SessionState.SetInt(Prefix + "phase", (int)next);
        SaveResult();
        Debug.Log("ENEMIGOS PLAY TRACE: " + next);
    }

    private static bool PhysicsElapsed(double seconds)
    {
        return Time.fixedTimeAsDouble - phaseFixedTime >= seconds && Time.frameCount > phaseFrame;
    }

    private static void ObserveAI()
    {
        const float tolerance = 0.06f;
        if (simpleBody.position.x < simple.LimiteIzquierdo - tolerance || simpleBody.position.x > simple.LimiteDerecho + tolerance ||
            complexBody.position.x < complex.LimiteIzquierdo - tolerance || complexBody.position.x > complex.LimiteDerecho + tolerance)
            throw new InvalidOperationException("Un enemigo salio de sus limites de patrulla.");
        Sprite simpleSprite = simple.GetComponent<SpriteRenderer>().sprite;
        Sprite complexSprite = complex.GetComponent<SpriteRenderer>().sprite;
        if (simpleSprite != null) simpleSprites.Add(simpleSprite);
        if (complexSprite != null) complexSprites.Add(complexSprite);
        float delta = simpleBody.position.x - previousSimpleX;
        sawPositiveMotion |= delta > 0.001f;
        sawNegativeMotion |= delta < -0.001f;
        previousSimpleX = simpleBody.position.x;
        sawSimpleLeft |= simpleBody.position.x <= simple.LimiteIzquierdo + 0.08f;
        sawSimpleRight |= simpleBody.position.x >= simple.LimiteDerecho - 0.08f;
    }

    private static void PrepareComplex(float enemyX, float targetX, float targetYOffset, Phase next)
    {
        complexBody.position = new Vector2(enemyX, complexBody.position.y);
        complexBody.linearVelocity = Vector2.zero;
        chaseStartX = enemyX;
        MovePlayer(new Vector2(targetX, complexBody.position.y + targetYOffset));
        SetPhase(next);
    }

    private static void BeginCollection(Phase next)
    {
        player.enabled = true;
        playerBody.gravityScale = 0;
        playerBody.constraints = RigidbodyConstraints2D.FreezeAll;
        playerCollider.enabled = true;
        GameObject cake = GameObject.Find("Cake");
        if (cake == null) throw new InvalidOperationException("No existe Cake para comprobar la recogida previa a morir.");
        MovePlayer(cake.GetComponent<BoxCollider2D>().bounds.center);
        SetPhase(next);
    }

    private static void BeginContact(BoxCollider2D enemy, Phase next)
    {
        previousPlayer = player;
        reloadObserved = false;
        SetPhase(next);
        playerBody.constraints = RigidbodyConstraints2D.FreezeRotation;
        playerCollider.enabled = true;
        // El sprite enemigo usa pivote inferior: situar el centro del jugador
        // dentro del collider, por encima del suelo, para provocar contacto real.
        MovePlayer((Vector2)enemy.bounds.center + Vector2.up * 0.25f);
    }

    private static bool VerifyReload(int expected)
    {
        if (!reloadObserved) return false;
        if (!BindSceneObjects()) { StopPlay(); return false; }
        Check(result.sceneReloads == expected && !ReferenceEquals(player, previousPlayer),
            "El contacto provoca exactamente una recarga y crea un jugador nuevo.");
        Check(counter.text == "Objetos: 0 / 5" && FoodsRestored(), "La recarga restaura los cinco alimentos y el contador cero.");
        Check(Vector2.Distance(playerBody.position, initialPlayerPosition) < 0.25f,
            "El jugador reaparece en su punto inicial.");
        if (result.errors.Count > 0) { StopPlay(); return false; }
        return true;
    }

    private static bool FoodsRestored()
    {
        return FoodNames.All(name => { GameObject food = GameObject.Find(name); return food != null && food.activeInHierarchy && food.CompareTag("Collectible"); }) &&
            GameObject.FindGameObjectsWithTag("Collectible").Length == FoodNames.Length;
    }

    private static void Tick()
    {
        if (!SessionState.GetBool(Prefix + "pending", false) || SessionState.GetInt(Prefix + "stage", 0) == 2) return;
        // Una primera importacion puede recompilar las herramientas despues de
        // entrar en Play. Esperar a que el Editor termine antes de continuar.
        if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        try
        {
            double now = EditorApplication.timeSinceStartup;
            if (!initialized)
            {
                // La recarga de ensamblados borra los campos estaticos, mientras
                // SessionState conserva la prueba pendiente. Volver a localizar
                // los objetos y preparar las condiciones iniciales en Play.
                if (EditorApplication.isPlaying && SessionState.GetInt(Prefix + "stage", 0) == 1)
                    BeginPlay();
                else if (now - SessionState.GetFloat(Prefix + "transitionStartedAt", 0) > OverallTimeout)
                    Fail("Timeout al entrar en Play.");
                return;
            }
            if (!EditorApplication.isPlaying) return;
            if (now - startedAt > OverallTimeout) { Fail("Timeout global de 60 segundos."); return; }
            if (now - phaseStartedAt > 12) { Fail("Timeout de la fase " + phase + "."); return; }
            if ((int)phase <= (int)Phase.Away) ObserveAI();
            float middle = complex != null ? (complex.LimiteIzquierdo + complex.LimiteDerecho) * 0.5f : 0;
            switch (phase)
            {
                case Phase.InitialWait:
                    if (!PhysicsElapsed(0.3)) break;
                    EnemigosCaptura.Guardar("enemigos-inicio.png");
                    SetPhase(Phase.Patrol);
                    break;
                case Phase.Patrol:
                    if (!(sawSimpleLeft && sawSimpleRight && sawPositiveMotion && sawNegativeMotion) || !PhysicsElapsed(0.5)) break;
                    Check(true, "El enemigo simple llega a ambos extremos, invierte direccion y conserva sus limites.");
                    Check(Mathf.Abs(simpleBody.position.y - initialSimplePosition.y) < 0.25f &&
                        Mathf.Abs(complexBody.position.y - initialComplexPosition.y) < 0.25f, "Los dos enemigos permanecen sobre sus superficies.");
                    Check(simpleSprites.Count >= 2 && complexSprites.Count >= 2, "Ambos enemigos muestran al menos dos sprites distintos durante Play.");
                    if (result.errors.Count > 0) { StopPlay(); return; }
                    PrepareComplex(middle, middle + 1.4f, 0.5f, Phase.ChaseRight);
                    break;
                case Phase.ChaseRight:
                    if (!PhysicsElapsed(0.35)) break;
                    Check(complex.Persiguiendo && complexBody.position.x > chaseStartX + 0.15f,
                        "El enemigo complejo persigue a un jugador cercano situado a su derecha.");
                    PrepareComplex(middle, middle - 1.4f, 0.5f, Phase.ChaseLeft);
                    break;
                case Phase.ChaseLeft:
                    if (!PhysicsElapsed(0.35)) break;
                    Check(complex.Persiguiendo && complexBody.position.x < chaseStartX - 0.15f,
                        "El enemigo complejo persigue a un jugador cercano situado a su izquierda.");
                    PrepareComplex(complex.LimiteDerecho - 0.15f, complex.LimiteDerecho + 0.7f, 0.5f, Phase.LimitRight);
                    break;
                case Phase.LimitRight:
                    if (!PhysicsElapsed(0.35)) break;
                    Check(complex.Persiguiendo && Mathf.Abs(complexBody.position.x - complex.LimiteDerecho) < 0.06f,
                        "La persecucion se detiene en el limite derecho aunque el objetivo este fuera.");
                    PrepareComplex(complex.LimiteIzquierdo + 0.15f, complex.LimiteIzquierdo - 0.7f, 0.5f, Phase.LimitLeft);
                    break;
                case Phase.LimitLeft:
                    if (!PhysicsElapsed(0.35)) break;
                    Check(complex.Persiguiendo && Mathf.Abs(complexBody.position.x - complex.LimiteIzquierdo) < 0.06f,
                        "La persecucion se detiene en el limite izquierdo aunque el objetivo este fuera.");
                    PrepareComplex(middle, middle, 3f, Phase.Away);
                    break;
                case Phase.Away:
                    if (!PhysicsElapsed(0.35)) break;
                    Check(!complex.Persiguiendo && Mathf.Abs(complexBody.position.x - chaseStartX) > 0.1f,
                        "Al alejarse verticalmente el jugador, el enemigo complejo deja de perseguir y patrulla.");
                    if (result.errors.Count > 0) { StopPlay(); return; }
                    BeginCollection(Phase.CollectSimple);
                    break;
                case Phase.CollectSimple:
                case Phase.CollectComplex:
                    if (!PhysicsElapsed(0.12) || GameObject.Find("Cake") != null) break;
                    Check(counter.text == "Objetos: 1 / 5", "El contacto fisico con Cake destruye el alimento y suma antes de morir.");
                    if (result.errors.Count > 0) { StopPlay(); return; }
                    if (phase == Phase.CollectSimple) BeginContact(simpleCollider, Phase.ReloadSimple);
                    else BeginContact(complexCollider, Phase.ReloadComplex);
                    break;
                case Phase.ReloadSimple:
                    if (VerifyReload(1)) BeginCollection(Phase.CollectComplex);
                    break;
                case Phase.ReloadComplex:
                    if (!VerifyReload(2)) break;
                    SetPhase(Phase.FinalWait);
                    break;
                case Phase.FinalWait:
                    if (!PhysicsElapsed(0.3)) break;
                    Check(result.sceneReloads == 2 && counter.text == "Objetos: 0 / 5" && FoodsRestored(),
                        "Tras ambos contactos, el nivel restaurado permanece estable y sin recargas repetidas.");
                    StopPlay();
                    break;
            }
        }
        catch (Exception ex) { Fail("Excepcion durante la prueba nativa: " + ex); }
    }

    private static void Check(bool passed, string description)
    {
        result.checks++;
        if (!passed) result.errors.Add(description);
    }

    private static void EnsureResult()
    {
        if (result == null) result = JsonUtility.FromJson<Result>(SessionState.GetString(Prefix + "result", "")) ?? new Result();
    }

    private static void SaveResult()
    {
        SessionState.SetString(Prefix + "result", JsonUtility.ToJson(result));
    }

    private static void Fail(string message)
    {
        EnsureResult();
        result.errors.Add(message);
        StopPlay();
    }

    private static void StopPlay()
    {
        SaveResult();
        SessionState.SetInt(Prefix + "stage", 2);
        EditorApplication.update -= Tick;
        if (EditorApplication.isPlayingOrWillChangePlaymode) EditorApplication.ExitPlaymode();
        else Report();
    }

    private static void Report()
    {
        if (reporting || !SessionState.GetBool(Prefix + "pending", false)) return;
        reporting = true;
        EnsureResult();
        result.passed = result.errors.Count == 0;
        result.finishedUtc = DateTime.UtcNow.ToString("o");
        string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs"));
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "enemigos-play.json"), JsonUtility.ToJson(result, true));
        foreach (string error in result.errors) Debug.LogError("ENEMIGOS PLAY FAIL: " + error);
        string summary = $"ENEMIGOS PLAY {(result.passed ? "PASS" : "FAIL")}: {result.checks} comprobaciones, {result.errors.Count} errores, {result.sceneReloads} recargas nativas.";
        if (result.passed) Debug.Log(summary);
        else Debug.LogError(summary);
        SessionState.SetBool(Prefix + "pending", false);
        SessionState.EraseInt(Prefix + "stage");
        SessionState.EraseInt(Prefix + "phase");
        SessionState.EraseString(Prefix + "result");
        SessionState.EraseFloat(Prefix + "transitionStartedAt");
        EditorApplication.update -= Tick;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (Application.isBatchMode) EditorApplication.Exit(result.passed ? 0 : 1);
    }
}
