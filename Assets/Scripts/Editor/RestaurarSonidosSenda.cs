using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SendaVR.EditorTools
{
    /// <summary>
    /// "Senda.vr > Restaurar sonidos y menú del computador":
    /// vuelve a poner los sonidos (clics, ambientes, música) y el menú del computador en las escenas
    /// SIN reconstruirlas, para no perder lo agregado para VR (rig, manos, movimiento, etc.).
    /// Solo agrega o actualiza componentes de audio; no borra nada.
    /// </summary>
    public static partial class ConstructorMenuSenda
    {
        [MenuItem("Senda.vr/Restaurar sonidos y menú del computador (sin tocar VR)", priority = 5)]
        static void RestaurarSonidos()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("Senda.vr", "Detén el Play ▶ antes de usar esto.", "OK");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            string escenaAntes = SceneManager.GetActiveScene().path;
            var informe = new System.Text.StringBuilder();

            // ---------------------------------------------------------------- Logo360
            if (File.Exists(EscenaLogo360))
            {
                EditorSceneManager.OpenScene(EscenaLogo360, OpenSceneMode.Single);
                var b = Object.FindAnyObjectByType<Bienvenida360>();
                bool ok = b != null && (b.sonido != null || AsegurarSonidoLogo(b));
                Guardar();
                informe.AppendLine("• Logo360: " + (ok ? "viento ✔" : "no encontré el control del logo"));
            }

            // ---------------------------------------------------------------- Inicio360
            if (File.Exists(EscenaInicio360))
            {
                EditorSceneManager.OpenScene(EscenaInicio360, OpenSceneMode.Single);
                var nav = Object.FindAnyObjectByType<NavegadorPantallas>();
                if (nav != null)
                {
                    var sb = nav.GetComponent<SonidoBotones>();
                    if (sb == null) sb = Undo.AddComponent<SonidoBotones>(nav.gameObject);
                    sb.clic = AssetDatabase.LoadAssetAtPath<AudioClip>(Raiz + "/Audio/clic_boton.wav");
                    sb.clicImportante = AssetDatabase.LoadAssetAtPath<AudioClip>(Raiz + "/Audio/clic_importante.wav");
                    sb.error = AssetDatabase.LoadAssetAtPath<AudioClip>(Raiz + "/Audio/error_login.wav");
                    EditorUtility.SetDirty(sb);
                }

                var fondos = Object.FindAnyObjectByType<FondoSegunPantalla>();
                int reglas = 0;
                if (fondos != null && fondos.reglas != null)
                {
                    var terminos = CargarSonidoBucle("terminos_ambiente.wav");
                    var bosque = CargarSonidoBucle("bosque_ambiente.wav");
                    var entrada = AssetDatabase.LoadAssetAtPath<AudioClip>(Raiz + "/Audio/entrada_sonido.wav");
                    foreach (var r in fondos.reglas)
                    {
                        if (r == null || r.pantalla == null) continue;
                        if (r.pantalla is PantallaTerminos)
                        {
                            r.sonido = terminos; r.volumenSonido = 0.5f;
                        }
                        else
                        {
                            r.sonido = bosque; r.volumenSonido = 0.45f;
                            if (r.videoEntrada != null) { r.sonidoEntrada = entrada; r.sonidoBucleDesde = 1.5f; }
                            r.brillo = 1f;   // los videos del bosque ya vienen más claros
                        }
                        reglas++;
                    }
                    EditorUtility.SetDirty(fondos);
                }
                Guardar();
                informe.AppendLine("• Inicio360: " + (nav != null ? "clics y error ✔" : "no encontré el menú") +
                                   (reglas > 0 ? ", ambientes y entrada al bosque ✔" : ", no encontré el fondo 360"));
            }

            // ---------------------------------------------------------------- Bienvenida360
            if (File.Exists(EscenaBienvenida360))
            {
                EditorSceneManager.OpenScene(EscenaBienvenida360, OpenSceneMode.Single);
                var b = Object.FindAnyObjectByType<Bienvenida360>();
                bool ok = b != null && AsegurarAmbienteBienvenida(b);
                Guardar();
                informe.AppendLine("• Bienvenida360: " + (ok ? "entrada, música y ambiente ✔" : "no encontré el control de la bienvenida"));
            }

            // ---------------------------------------------------------------- Cuarto (menú del computador)
            if (File.Exists(EscenaCuarto))
            {
                EditorSceneManager.OpenScene(EscenaCuarto, OpenSceneMode.Single);
                bool habia = GameObject.Find(NombreMenuComputador) != null;
                menuComputadorSilencioso = true;
                try { AgregarMenuComputador(); }
                finally { menuComputadorSilencioso = false; }
                bool hay = GameObject.Find(NombreMenuComputador) != null;
                informe.AppendLine("• Cuarto: " + (hay ? (habia ? "menú del computador actualizado ✔" : "menú del computador agregado ✔")
                                                       : "no pude agregar el menú (¿está marcado el computador?)"));
            }

            if (!string.IsNullOrEmpty(escenaAntes) && File.Exists(escenaAntes))
                EditorSceneManager.OpenScene(escenaAntes, OpenSceneMode.Single);

            EditorUtility.DisplayDialog("Senda.vr",
                "Sonidos restaurados (no se borró nada de VR):\n\n" + informe +
                "\nPrueba con F5.", "OK");
        }

        static void Guardar()
        {
            var escena = SceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(escena);
            EditorSceneManager.SaveScene(escena);
        }
    }
}
