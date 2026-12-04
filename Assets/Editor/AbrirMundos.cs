using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Accesos visibles para seleccionar el mundo correcto sin buscar sus archivos.
public static class AbrirMundos
{
    [MenuItem("Mundos/1 - Bosque del Hambre")]
    public static void Bosque() { Abrir("Assets/Scenes/BosqueDelHambre.unity"); }
    [MenuItem("Mundos/2 - Noche de Cenizas")]
    public static void Noche() { Abrir("Assets/Scenes/NocheDeCenizas.unity"); }
    private static void Abrir(string escena)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.Log("Detén Play y vuelve a seleccionar el mundo en el menú Mundos.");
            return;
        }
        if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) EditorSceneManager.OpenScene(escena);
    }
}
