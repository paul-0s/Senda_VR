using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SendaVR.EditorTools
{
    /// <summary>
    /// "Senda.vr > Crear app para Mac (.app)": arma Senda.vr para macOS en el Escritorio,
    /// carpeta "SendaVR_Mac" (la app, un .zip listo para copiar y un LEEME con los pasos en el Mac).
    /// Requiere el módulo "Mac Build Support (Mono)" de Unity Hub.
    /// </summary>
    public static partial class ConstructorMenuSenda
    {
        [MenuItem("Senda.vr/Crear app para Mac (.app)", priority = 61)]
        static void CrearAppMac()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("Senda.vr", "Detén el Play ▶ antes de crear la app.", "OK");
                return;
            }
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, BuildTarget.StandaloneOSX))
            {
                EditorUtility.DisplayDialog("Senda.vr",
                    "Falta el módulo para Mac.\n\n" +
                    "1. Cierra Unity.\n" +
                    "2. Abre Unity Hub > Installs.\n" +
                    "3. En tu versión de Unity: engranaje ⚙ > Add modules.\n" +
                    "4. Marca \"Mac Build Support (Mono)\" e instala.\n" +
                    "5. Abre el proyecto y vuelve a usar este botón.", "OK");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            AgregarABuild();
            var escenas = EditorBuildSettings.scenes.Where(s => s.enabled && File.Exists(s.path)).Select(s => s.path).ToArray();
            if (escenas.Length == 0 || (escenas[0] != EscenaMenu && escenas[0] != EscenaLogo360))
            {
                EditorUtility.DisplayDialog("Senda.vr", "La primera escena de la lista debe ser Logo360 o Menu.", "OK");
                return;
            }

            string carpeta = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "SendaVR_Mac");
            string app = Path.Combine(carpeta, "SendaVR.app");
            string zip = Path.Combine(carpeta, "SendaVR_Mac.zip");

            if (!EditorUtility.DisplayDialog("Senda.vr",
                    "Se creará la app para Mac en:\n" + carpeta + "\n\nEscenas incluidas:\n• " +
                    string.Join("\n• ", escenas.Select(Path.GetFileNameWithoutExtension)) +
                    "\n\nPuede tardar varios minutos. Unity quedará ocupado mientras tanto.",
                    "Crear", "Cancelar"))
                return;

            PlayerSettings.productName = "Senda.vr";
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.defaultIsNativeResolution = true;
            PlayerSettings.runInBackground = true;

            if (Directory.Exists(carpeta))
            {
                try { Directory.Delete(carpeta, true); }
                catch (Exception e) { Debug.LogWarning("[Senda.vr] No pude borrar la app anterior: " + e.Message); }
            }
            Directory.CreateDirectory(carpeta);

            // Cambiar a Mac para armar y después volver a Windows (así el editor queda como estaba)
            var objetivoAntes = EditorUserBuildSettings.activeBuildTarget;
            var grupoAntes = EditorUserBuildSettings.selectedBuildTargetGroup;

            var opciones = new BuildPlayerOptions
            {
                scenes = escenas,
                locationPathName = app,
                target = BuildTarget.StandaloneOSX,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.None
            };
            BuildReport reporte = BuildPipeline.BuildPlayer(opciones);
            var r = reporte.summary;

            if (objetivoAntes != BuildTarget.StandaloneOSX)
                EditorUserBuildSettings.SwitchActiveBuildTarget(grupoAntes, objetivoAntes);

            if (r.result != BuildResult.Succeeded)
            {
                var errores = reporte.steps.SelectMany(s => s.messages)
                    .Where(m => m.type == LogType.Error || m.type == LogType.Exception)
                    .Select(m => m.content).Take(5).ToList();
                EditorUtility.DisplayDialog("Senda.vr",
                    "No se pudo crear la app para Mac (" + r.result + ").\n\n" +
                    (errores.Count > 0 ? string.Join("\n\n", errores) : "Revisa los errores rojos en la Console."), "OK");
                return;
            }

            // Instrucciones para el Mac (al armar desde Windows, macOS no sabe que la app se puede ejecutar)
            File.WriteAllText(Path.Combine(carpeta, "LEEME_MAC.txt"),
                "Senda.vr para Mac\n" +
                "=================\n\n" +
                "1. Copia SendaVR_Mac.zip al Mac y descomprímelo (doble clic).\n" +
                "2. Abre la app Terminal y escribe estas dos líneas (cambia la ruta si la dejaste en otro lugar):\n\n" +
                "   chmod +x ~/Downloads/SendaVR.app/Contents/MacOS/*\n" +
                "   xattr -cr ~/Downloads/SendaVR.app\n\n" +
                "   (la primera le dice al Mac que el programa se puede ejecutar; la segunda quita el bloqueo\n" +
                "    de \"app descargada de internet\")\n\n" +
                "3. Abre SendaVR.app. Si igual aparece un aviso de seguridad: clic derecho en la app > Abrir > Abrir,\n" +
                "   o Ajustes del Sistema > Privacidad y seguridad > \"Abrir de todas formas\".\n\n" +
                "Para cerrar: Cmd + Q.\n");

            try
            {
                if (File.Exists(zip)) File.Delete(zip);
                ZipFile.CreateFromDirectory(app, zip, System.IO.Compression.CompressionLevel.Optimal, true);
            }
            catch (Exception e) { Debug.LogWarning("[Senda.vr] No pude crear el .zip: " + e.Message); }

            double mb = r.totalSize / (1024.0 * 1024.0);
            EditorUtility.DisplayDialog("Senda.vr",
                "¡App para Mac lista! (" + mb.ToString("0") + " MB, " + r.totalTime.TotalMinutes.ToString("0.0") + " min)\n\n" +
                "Está en el Escritorio, carpeta SendaVR_Mac:\n" +
                "• SendaVR_Mac.zip → esto es lo que copias al Mac.\n" +
                "• LEEME_MAC.txt → los pasos para abrirla en el Mac (hay que hacerlos una vez).\n\n" +
                "Ojo: el proyecto usa HDRP; en Mac sin buena tarjeta gráfica puede ir lento.", "Abrir carpeta");
            EditorUtility.RevealInFinder(zip);
        }
    }
}
