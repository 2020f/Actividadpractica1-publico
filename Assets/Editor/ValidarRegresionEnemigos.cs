using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;

// Ejecuta los cuerpos de las dos suites anteriores sin sus cierres individuales
// de batch. No cambia sus comprobaciones ni sus archivos originales.
public static class ValidarRegresionEnemigos
{
    [Serializable]
    private sealed class Suite
    {
        public string name;
        public int checks;
        public List<string> errors;
    }

    [Serializable]
    private sealed class Report
    {
        public bool passed;
        public List<Suite> suites = new List<Suite>();
    }

    public static void Run()
    {
        if (!Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("La regresión requiere batch y Play detenido.");
        var report = new Report();
        report.suites.Add(RunSuite(typeof(ValidarPractica3), "ValidateAssets", "ValidateSceneAndPhysics"));
        report.suites.Add(RunSuite(typeof(ValidarColeccionables), "ValidateScene"));
        report.passed = report.suites.TrueForAll(item => item.errors.Count == 0);
        string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs"));
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "enemigos-regresion.json"), JsonUtility.ToJson(report, true));
        if (!report.passed) throw new InvalidOperationException("La base de movimiento o coleccionables no superó la regresión.");
        Debug.Log("ENEMIGOS REGRESION PASS: movimiento, animaciones y coleccionables conservados.");
    }

    private static Suite RunSuite(Type type, params string[] methods)
    {
        const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Static;
        FieldInfo count = type.GetField("checks", flags);
        var errors = (List<string>)type.GetField("errors", flags).GetValue(null);
        count.SetValue(null, 0);
        errors.Clear();
        try
        {
            foreach (string method in methods) type.GetMethod(method, flags).Invoke(null, null);
        }
        catch (TargetInvocationException exception)
        {
            errors.Add((exception.InnerException ?? exception).ToString());
        }
        var result = new Suite { name = type.Name, checks = (int)count.GetValue(null), errors = new List<string>(errors) };
        foreach (string error in errors) Debug.LogError(type.Name + " FAIL: " + error);
        Debug.Log($"{type.Name} {(errors.Count == 0 ? "PASS" : "FAIL")}: {result.checks} comprobaciones, {errors.Count} errores.");
        return result;
    }
}
