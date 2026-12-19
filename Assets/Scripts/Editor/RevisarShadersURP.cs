using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Rendering.HighDefinition;
using UnityEngine;
using UnityEngine.Rendering;

namespace SendaVR.EditorTools
{
    /// <summary>
    /// "Senda.vr > Revisar shaders URP (antes de exportar)".
    ///
    /// El proyecto usa HDRP, pero algunos assets traen materiales con shaders de URP
    /// ("Universal Render Pipeline/Lit", "Simple Lit"...). Al exportar, Unity intenta
    /// compilar esos shaders para el ejecutable: el de URP/Lit tiene miles de millones de
    /// combinaciones y Unity se queda sin memoria y se cierra (crash).
    ///
    /// Esta herramienta busca los materiales de la carpeta Assets que usan shaders de URP
    /// y los cambia a HDRP/Lit (o HDRP/Unlit), conservando textura, color y normal map.
    /// También quita los shaders de URP de "Always Included Shaders".
    /// "Crear ejecutable" la ejecuta sola antes de exportar.
    /// </summary>
    public static class RevisarShadersURP
    {
        const string PrefijoURP = "Universal Render Pipeline/";

        [MenuItem("Senda.vr/Revisar shaders URP (antes de exportar)", priority = 59)]
        static void DesdeMenu()
        {
            string informe;
            int cambios = Revisar(true, out informe);
            EditorUtility.DisplayDialog("Senda.vr", cambios == 0 && informe.Length == 0
                ? "Todo bien: ningún material usa shaders de URP."
                : informe, "OK");
        }

        /// <summary>Devuelve cuántos materiales se convirtieron. En informe queda el detalle (vacío si no había nada).</summary>
        public static int Revisar(bool convertir, out string informe)
        {
            var sb = new StringBuilder();
            Shader lit = Shader.Find("HDRP/Lit");
            Shader unlit = Shader.Find("HDRP/Unlit");
            if (lit == null)
            {
                informe = "No encontré el shader HDRP/Lit. ¿Está instalado HDRP?";
                return 0;
            }

            // 1) Materiales de Assets/ con shaders de URP
            var convertidos = new List<string>();
            foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets" }))
            {
                string ruta = AssetDatabase.GUIDToAssetPath(guid);
                if (!ruta.EndsWith(".mat")) continue;
                var mat = AssetDatabase.LoadAssetAtPath<Material>(ruta);
                if (mat == null || mat.shader == null || !mat.shader.name.StartsWith(PrefijoURP)) continue;
                if (convertir)
                {
                    string antes = mat.shader.name;
                    bool esUnlit = antes.Contains("Unlit") || antes.Contains("Particles");
                    Convertir(mat, esUnlit && unlit != null ? unlit : lit);
                    convertidos.Add(ruta + "  (" + antes.Substring(PrefijoURP.Length) + ")");
                }
                else convertidos.Add(ruta);
            }

            // 2) "Always Included Shaders" con shaders de URP
            var quitados = QuitarDeIncluidosSiempre(convertir);

            if (convertir && convertidos.Count > 0) AssetDatabase.SaveAssets();

            // 3) ¿Queda algún shader de URP que usen las escenas del ejecutable?
            var escenas = EditorBuildSettings.scenes.Where(s => s.enabled && File.Exists(s.path)).Select(s => s.path).ToArray();
            var restantes = AssetDatabase.GetDependencies(escenas, true)
                .Where(p => p.EndsWith(".shader") || p.EndsWith(".shadergraph"))
                .Select(p => AssetDatabase.LoadAssetAtPath<Shader>(p))
                .Where(s => s != null && s.name.StartsWith(PrefijoURP))
                .Select(s => s.name).Distinct().ToList();

            if (convertidos.Count > 0)
            {
                sb.Append(convertir ? "Convertí " + convertidos.Count + " material(es) de URP a HDRP:\n" : "Materiales con URP:\n");
                foreach (var c in convertidos.Take(15)) sb.Append("• ").Append(c).Append('\n');
                if (convertidos.Count > 15) sb.Append("• … y ").Append(convertidos.Count - 15).Append(" más (ver Console)\n");
                Debug.Log("[Senda.vr] Materiales URP → HDRP:\n" + string.Join("\n", convertidos));
            }
            // 4) ¿Algún nivel de calidad usa un asset de URP? (eso también mete los shaders de URP)
            var urpCalidad = new List<string>();
            for (int i = 0; i < QualitySettings.count; i++)
            {
                var rp = QualitySettings.GetRenderPipelineAssetAt(i);
                if (rp != null && rp.GetType().Name.Contains("Universal")) urpCalidad.Add(QualitySettings.names[i]);
            }
            if (GraphicsSettings.defaultRenderPipeline != null && GraphicsSettings.defaultRenderPipeline.GetType().Name.Contains("Universal"))
                urpCalidad.Add("Graphics > Default Render Pipeline");
            if (urpCalidad.Count > 0)
            {
                sb.Append("\nOJO: estos ajustes usan URP en vez de HDRP: ").Append(string.Join(", ", urpCalidad))
                  .Append(". Cámbialos a HDRP en Project Settings > Quality / Graphics.\n");
                Debug.LogWarning("[Senda.vr] Ajustes con URP: " + string.Join(", ", urpCalidad));
            }
            if (quitados.Count > 0)
                sb.Append("\nQuité de 'Always Included Shaders': ").Append(string.Join(", ", quitados)).Append('\n');
            if (restantes.Count > 0)
            {
                sb.Append("\nOJO: las escenas todavía usan estos shaders de URP (vienen de un modelo o paquete, no de un material editable): ")
                  .Append(string.Join(", ", restantes)).Append('\n');
                Debug.LogWarning("[Senda.vr] Shaders URP que siguen en las escenas: " + string.Join(", ", restantes));
            }
            informe = sb.ToString();
            return convertidos.Count;
        }

        /// <summary>True si las escenas del ejecutable todavía arrastran algún shader de URP.</summary>
        public static bool QuedanShadersURP(out string cuales)
        {
            var escenas = EditorBuildSettings.scenes.Where(s => s.enabled && File.Exists(s.path)).Select(s => s.path).ToArray();
            var lista = AssetDatabase.GetDependencies(escenas, true)
                .Where(p => p.EndsWith(".shader") || p.EndsWith(".shadergraph"))
                .Select(p => AssetDatabase.LoadAssetAtPath<Shader>(p))
                .Where(s => s != null && s.name.StartsWith(PrefijoURP))
                .Select(s => s.name).Distinct().ToList();
            cuales = string.Join(", ", lista);
            return lista.Count > 0;
        }

        static void Convertir(Material mat, Shader destino)
        {
            Undo.RecordObject(mat, "Convertir a HDRP");
            Texture baseTex = Tex(mat, "_BaseMap", "_MainTex");
            Color color = mat.HasProperty("_BaseColor") ? mat.GetColor("_BaseColor")
                        : mat.HasProperty("_Color") ? mat.GetColor("_Color") : Color.white;
            Vector2 escala = mat.HasProperty("_BaseMap") ? mat.GetTextureScale("_BaseMap") : Vector2.one;
            Vector2 desfase = mat.HasProperty("_BaseMap") ? mat.GetTextureOffset("_BaseMap") : Vector2.zero;
            Texture normal = Tex(mat, "_BumpMap", "_NormalMap");
            float metal = mat.HasProperty("_Metallic") ? mat.GetFloat("_Metallic") : 0f;
            float suave = mat.HasProperty("_Smoothness") ? mat.GetFloat("_Smoothness") : 0.5f;
            bool recorte = (mat.HasProperty("_AlphaClip") && mat.GetFloat("_AlphaClip") > 0.5f) || mat.IsKeywordEnabled("_ALPHATEST_ON");
            float corte = mat.HasProperty("_Cutoff") ? mat.GetFloat("_Cutoff") : 0.5f;
            bool transparente = mat.HasProperty("_Surface") && mat.GetFloat("_Surface") > 0.5f;
            bool dobleCara = mat.HasProperty("_Cull") && mat.GetFloat("_Cull") < 0.5f;

            mat.shader = destino;
            if (baseTex != null)
            {
                mat.SetTexture(mat.HasProperty("_BaseColorMap") ? "_BaseColorMap" : "_UnlitColorMap", baseTex);
                if (mat.HasProperty("_BaseColorMap")) { mat.SetTextureScale("_BaseColorMap", escala); mat.SetTextureOffset("_BaseColorMap", desfase); }
            }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_UnlitColor")) mat.SetColor("_UnlitColor", color);
            if (normal != null && mat.HasProperty("_NormalMap")) mat.SetTexture("_NormalMap", normal);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metal);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", suave);
            if (mat.HasProperty("_AlphaCutoffEnable")) mat.SetFloat("_AlphaCutoffEnable", recorte ? 1f : 0f);
            if (mat.HasProperty("_AlphaCutoff")) mat.SetFloat("_AlphaCutoff", corte);
            if (mat.HasProperty("_SurfaceType")) mat.SetFloat("_SurfaceType", transparente ? 1f : 0f);
            if (mat.HasProperty("_DoubleSidedEnable")) mat.SetFloat("_DoubleSidedEnable", dobleCara || recorte ? 1f : 0f);

            HDShaderUtils.ResetMaterialKeywords(mat);
            EditorUtility.SetDirty(mat);
        }

        static Texture Tex(Material m, params string[] nombres)
        {
            foreach (var n in nombres)
                if (m.HasProperty(n) && m.GetTexture(n) != null) return m.GetTexture(n);
            return null;
        }

        static List<string> QuitarDeIncluidosSiempre(bool aplicar)
        {
            var quitados = new List<string>();
            var ajustes = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset").FirstOrDefault();
            if (ajustes == null) return quitados;
            var so = new SerializedObject(ajustes);
            var lista = so.FindProperty("m_AlwaysIncludedShaders");
            if (lista == null) return quitados;
            for (int i = lista.arraySize - 1; i >= 0; i--)
            {
                var s = lista.GetArrayElementAtIndex(i).objectReferenceValue as Shader;
                if (s == null || !s.name.StartsWith(PrefijoURP)) continue;
                quitados.Add(s.name);
                if (aplicar) lista.DeleteArrayElementAtIndex(i);
            }
            if (aplicar && quitados.Count > 0) so.ApplyModifiedProperties();
            return quitados;
        }
    }
}
