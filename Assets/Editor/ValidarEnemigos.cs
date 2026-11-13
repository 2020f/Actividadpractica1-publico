using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static class ValidarEnemigos
{
    private static int checks;
    private static readonly List<string> errors = new List<string>();

    [MenuItem("Práctica 4/Validar enemigos")]
    public static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Detén Play antes de validar enemigos.");
        checks = 0;
        errors.Clear();
        Scene previous = SceneManager.GetActiveScene();
        Scene scene = SceneManager.GetSceneByPath("Assets/Scenes/nivel1.unity");
        bool opened = !scene.isLoaded;
        try
        {
            if (opened) scene = EditorSceneManager.OpenScene("Assets/Scenes/nivel1.unity", OpenSceneMode.Additive);
            ValidateScene(scene);
        }
        finally
        {
            if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true);
            if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
        }
    }

    private static void ValidateScene(Scene scene)
    {
        GameObject[] objects = Components<Transform>(scene).Select(item => item.gameObject).ToArray();
        int layer = LayerMask.NameToLayer("Enemies");
        Check(layer == 9, "Enemies existe en la capa 9.");
        Check(UnityEditorInternal.InternalEditorUtility.tags.Contains("Enemy"), "Existe el tag Enemy.");
        Check(Components<SimpleEnemy>(scene).Length == 1, "Existe un SimpleEnemy.");
        Check(Components<ComplexEnemy>(scene).Length == 1, "Existe un ComplexEnemy.");
        foreach (string name in new[] { "EnemigoSimple", "EnemigoComplejo" })
        {
            GameObject enemy = objects.SingleOrDefault(item => item.name == name);
            Check(enemy != null, "Existe " + name);
            if (enemy == null) continue;
            Check(enemy.CompareTag("Enemy") && enemy.layer == layer, name + " tiene tag y capa.");
            Check(enemy.transform.parent != null && enemy.transform.parent.name == "Enemies", name + " está agrupado.");
            Rigidbody2D body = enemy.GetComponent<Rigidbody2D>();
            Check(body != null && body.bodyType == RigidbodyType2D.Dynamic && body.simulated, name + " tiene cuerpo dinámico.");
            Check(body != null && (body.constraints & RigidbodyConstraints2D.FreezeRotation) != 0, name + " no gira al caer.");
            BoxCollider2D box = enemy.GetComponent<BoxCollider2D>();
            Check(box != null && box.enabled && !box.isTrigger && box.size.x > 0 && box.size.y > 0, name + " tiene collider sólido.");
            SpriteRenderer renderer = enemy.GetComponent<SpriteRenderer>();
            Check(renderer != null && renderer.sprite != null, name + " tiene sprite.");
            Animator animator = enemy.GetComponent<Animator>();
            Check(animator != null && animator.runtimeAnimatorController != null && !animator.applyRootMotion, name + " tiene Animator.");
            if (animator == null || animator.runtimeAnimatorController == null) continue;
            AnimationClip[] clips = animator.runtimeAnimatorController.animationClips;
            Check(clips.Length == 1, name + " tiene una animación de caminar.");
            foreach (AnimationClip clip in clips)
            {
                Check(AnimationUtility.GetAnimationClipSettings(clip).loopTime, name + " repite su animación.");
                EditorCurveBinding[] bindings = AnimationUtility.GetObjectReferenceCurveBindings(clip);
                Check(bindings.Length == 1 && bindings[0].type == typeof(SpriteRenderer) && bindings[0].propertyName == "m_Sprite",
                    name + " anima la imagen sin mover el cuerpo.");
                if (bindings.Length != 1) continue;
                ObjectReferenceKeyframe[] frames = AnimationUtility.GetObjectReferenceCurve(clip, bindings[0]);
                Check(frames.Length == 2 && frames[0].value != null && frames[1].value != null && frames[0].value != frames[1].value,
                    name + " alterna dos sprites distintos.");
            }
        }
        for (int first = 0; first < 32; first++)
            for (int second = first; second < 32; second++)
                Check(Physics2D.GetIgnoreLayerCollision(first, second) == (first == layer && second == layer),
                    "La matriz conserva la pareja " + first + "/" + second);
        MovimientoJugador player = Components<MovimientoJugador>(scene).SingleOrDefault();
        Check(player != null && typeof(MovimientoJugador).GetMethod("OnCollisionEnter2D", BindingFlags.Instance | BindingFlags.NonPublic) != null,
            "El jugador detecta el contacto sólido con enemigos.");
        Check(objects.Count(item => item.CompareTag("Collectible")) == 5, "Se conservan los cinco alimentos.");
        TextMeshProUGUI counter = Components<TextMeshProUGUI>(scene).Single(item => item.name == "ContadorJuego");
        Check(counter.text == "Objetos: 0 / 5", "Se conserva el contador inicial.");
        foreach (string error in errors) Debug.LogError("ENEMIGOS FAIL: " + error);
        string summary = $"ENEMIGOS {(errors.Count == 0 ? "PASS" : "FAIL")}: {checks} comprobaciones, {errors.Count} errores.";
        if (errors.Count > 0) throw new InvalidOperationException(summary);
        Debug.Log(summary);
    }

    private static T[] Components<T>(Scene scene) where T : Component
    {
        return scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true)).ToArray();
    }

    private static void Check(bool condition, string description)
    {
        checks++;
        if (!condition) errors.Add(description);
    }
}
