using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

// Herramienta de Editor: captura la cámara y su Canvas durante una prueba en Play.
public static class EnemigosCaptura
{
    // Devuelve la ruta del PNG verificado; sin dispositivo gráfico devuelve null.
    public static string Guardar(string filename)
    {
        if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
        {
            Debug.Log("ENEMIGOS CAPTURA: sin dispositivo grafico; se omite la captura opcional.");
            return null;
        }

        if (!Application.isPlaying)
            throw new InvalidOperationException("La captura de enemigos requiere Play Mode.");
        if (string.IsNullOrWhiteSpace(filename) || Path.GetFileName(filename) != filename ||
            !string.Equals(Path.GetExtension(filename), ".png", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Indica solamente un nombre de archivo PNG, sin carpetas.", nameof(filename));

        Camera camera = Camera.main;
        if (camera == null)
            throw new InvalidOperationException("No existe Main Camera para capturar el nivel.");

        const int width = 1280;
        const int height = 720;
        string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs"));
        string path = Path.Combine(folder, filename);
        Directory.CreateDirectory(folder);

        RenderTexture previousTarget = camera.targetTexture;
        RenderTexture previousActive = RenderTexture.active;
        float previousAspect = camera.aspect;
        bool previousBatching = GraphicsSettings.useScriptableRenderPipelineBatching;
        var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
        {
            name = "CapturaEnemigos_Validacion",
            antiAliasing = 1,
            useMipMap = false,
            autoGenerateMips = false
        };
        var image = new Texture2D(width, height, TextureFormat.RGBA32, false, false);

        try
        {
            if (!target.Create())
                throw new InvalidOperationException("No se pudo crear el destino de la captura.");

            camera.targetTexture = target;
            camera.aspect = (float)width / height;
            Canvas.ForceUpdateCanvases();
            foreach (TextMeshProUGUI text in Object.FindObjectsByType<TextMeshProUGUI>())
                text.ForceMeshUpdate(true, true);
            Canvas.ForceUpdateCanvases();

            // La captura aislada evita depender de la caché SRP tras una recarga.
            // Se restaura el ajuste global en finally y no se modifica el asset URP.
            GraphicsSettings.useScriptableRenderPipelineBatching = false;
            // URP 17.6 procesa StandardRequest de forma síncrona, también en batch.
            var request = new RenderPipeline.StandardRequest { destination = target };
            RenderPipeline.SubmitRenderRequest(camera, request);
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
            image.Apply(false, false);

            // Un fondo uniforme o vacío no acredita que se haya capturado el nivel.
            var colors = new HashSet<uint>();
            Color32[] pixels = image.GetPixels32();
            for (int index = 0; index < pixels.Length && colors.Count < 16; index += 97)
            {
                Color32 color = pixels[index];
                colors.Add(((uint)color.r << 24) | ((uint)color.g << 16) | ((uint)color.b << 8) | color.a);
            }
            if (colors.Count <= 2)
                throw new InvalidOperationException("La captura del nivel es vacia o practicamente uniforme.");

            byte[] png = image.EncodeToPNG();
            if (png == null || png.Length <= 1024 ||
                png[0] != 137 || png[1] != 80 || png[2] != 78 || png[3] != 71 ||
                png[4] != 13 || png[5] != 10 || png[6] != 26 || png[7] != 10 ||
                ReadBigEndian32(png, 16) != width || ReadBigEndian32(png, 20) != height)
                throw new InvalidOperationException("La captura no produjo un PNG valido de 1280 por 720.");

            File.WriteAllBytes(path, png);
            if (new FileInfo(path).Length != png.Length)
                throw new IOException("El archivo PNG no se guardo completo.");

            Debug.Log($"ENEMIGOS CAPTURA: {path}; {width} x {height}, {png.Length} bytes, muestra={colors.Count} colores.");
            return path;
        }
        finally
        {
            camera.targetTexture = previousTarget;
            camera.aspect = previousAspect;
            RenderTexture.active = previousActive;
            GraphicsSettings.useScriptableRenderPipelineBatching = previousBatching;
            target.Release();
            Object.DestroyImmediate(target);
            Object.DestroyImmediate(image);
            Canvas.ForceUpdateCanvases();
        }
    }

    private static int ReadBigEndian32(byte[] bytes, int offset)
    {
        return (bytes[offset] << 24) | (bytes[offset + 1] << 16) |
               (bytes[offset + 2] << 8) | bytes[offset + 3];
    }
}
