using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Menú "Senda > Viento > Poner viento en la vegetación Polytope".
///
/// Cambia los materiales de árboles, arbustos y pasto de Polytope Studio al shader
/// "Senda/VegetacionViento" (Assets/Scripts/Shaders/VegetacionViento.shadergraph), que es igual
/// a HDRP/Lit pero mueve los vértices con el viento. Conserva textura, color, recorte y doble cara.
/// "Quitar viento" los devuelve a HDRP/Lit.
///
/// Importante: el tronco y las hojas de un mismo árbol usan los mismos valores de viento
/// (Fuerza, Velocidad, Dirección, Altura) para que las hojas no se separen de las ramas.
/// Solo cambia el "Temblor" (las hojas tiemblan, el tronco no).
/// </summary>
public static class VientoVegetacionPolytope
{
    const string Carpeta = "Assets/Polytope Studio";
    const string NombreShader = "Senda/VegetacionViento";

    enum Tipo { Ninguno, Madera, Hojas, Pasto }

    // Valores para árboles y arbustos (todos iguales, para que ramas y hojas vayan juntas)
    const float ArbolFuerza = 0.22f, ArbolVelocidad = 0.9f, ArbolAltura = 6f, HojasTemblor = 0.025f;
    // Pasto y flores
    const float PastoFuerza = 0.1f, PastoVelocidad = 1.6f, PastoAltura = 0.6f, PastoTemblor = 0.015f;
    static readonly Vector4 Direccion = new Vector4(1f, 0.35f, 0f, 0f);

    [MenuItem("Senda/Viento/Poner viento en la vegetación Polytope")]
    static void PonerViento()
    {
        Shader viento = Shader.Find(NombreShader);
        if (viento == null)
        {
            EditorUtility.DisplayDialog("Viento",
                $"No encontré el shader \"{NombreShader}\".\n\nRevisa que exista Assets/Scripts/Shaders/VegetacionViento.shadergraph " +
                "y que no tenga errores (ábrelo con doble clic).", "OK");
            return;
        }

        var lista = new List<(Material mat, Tipo tipo)>();
        foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { Carpeta }))
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
            if (mat == null || mat.parent != null || mat.shader == viento) continue; // las variantes heredan del padre
            Tipo tipo = Clasificar(mat);
            if (tipo != Tipo.Ninguno) lista.Add((mat, tipo));
        }

        if (lista.Count == 0)
        {
            EditorUtility.DisplayDialog("Viento", "No hay vegetación de Polytope sin viento. ¡Ya está todo listo!", "OK");
            return;
        }

        string nombres = string.Join("\n", lista.ConvertAll(x => $"• {x.mat.name}  ({Descripcion(x.tipo)})"));
        if (!EditorUtility.DisplayDialog("Poner viento",
                $"Voy a ponerle viento a {lista.Count} materiales:\n\n{nombres}\n\nSe puede deshacer con Ctrl+Z o con \"Quitar viento\".",
                "Poner viento", "Cancelar"))
            return;

        Undo.RecordObjects(lista.ConvertAll(x => (UnityEngine.Object)x.mat).ToArray(), "Poner viento");
        foreach (var (mat, tipo) in lista)
        {
            // Leer lo que tenía con HDRP/Lit
            Texture tex = Leer(mat, "_BaseColorMap");
            Vector2 escala = mat.HasProperty("_BaseColorMap") ? mat.GetTextureScale("_BaseColorMap") : Vector2.one;
            Vector2 desfase = mat.HasProperty("_BaseColorMap") ? mat.GetTextureOffset("_BaseColorMap") : Vector2.zero;
            Color color = mat.HasProperty("_BaseColor") ? mat.GetColor("_BaseColor") : Color.white;
            float recorteOn = LeerFloat(mat, "_AlphaCutoffEnable", tipo == Tipo.Madera ? 0f : 1f);
            float recorte = LeerFloat(mat, "_AlphaCutoff", 0.5f);
            float brillo = LeerFloat(mat, "_Smoothness", 0.2f);
            float dobleCara = LeerFloat(mat, "_DoubleSidedEnable", tipo == Tipo.Madera ? 0f : 1f);

            mat.shader = viento;
            mat.SetTexture("_BaseColorMap", tex);
            mat.SetTextureScale("_BaseColorMap", escala);
            mat.SetTextureOffset("_BaseColorMap", desfase);
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Recorte", recorte);
            mat.SetFloat("_Brillo", brillo);
            mat.SetFloat("_AlphaCutoffEnable", recorteOn);
            mat.SetFloat("_DoubleSidedEnable", dobleCara);

            bool pasto = tipo == Tipo.Pasto;
            mat.SetFloat("_VientoFuerza", pasto ? PastoFuerza : ArbolFuerza);
            mat.SetFloat("_VientoVelocidad", pasto ? PastoVelocidad : ArbolVelocidad);
            mat.SetFloat("_VientoAltura", pasto ? PastoAltura : ArbolAltura);
            mat.SetFloat("_VientoTemblor", pasto ? PastoTemblor : tipo == Tipo.Hojas ? HojasTemblor : 0f);
            mat.SetVector("_VientoDireccion", Direccion);

            Validar(mat);
            EditorUtility.SetDirty(mat);
        }
        ValidarVariantes();
        AssetDatabase.SaveAssets();
        EditorUtility.DisplayDialog("Viento", $"Listo: {lista.Count} materiales con viento.", "OK");
    }

    [MenuItem("Senda/Viento/Quitar viento de la vegetación Polytope")]
    static void QuitarViento()
    {
        Shader lit = Shader.Find("HDRP/Lit");
        Shader viento = Shader.Find(NombreShader);
        if (lit == null || viento == null) return;

        var lista = new List<Material>();
        foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { Carpeta }))
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
            if (mat != null && mat.parent == null && mat.shader == viento) lista.Add(mat);
        }
        if (lista.Count == 0) { EditorUtility.DisplayDialog("Viento", "No hay materiales con viento.", "OK"); return; }
        if (!EditorUtility.DisplayDialog("Quitar viento", $"Voy a volver {lista.Count} materiales a HDRP/Lit (sin viento).", "Quitar", "Cancelar"))
            return;

        Undo.RecordObjects(lista.ToArray(), "Quitar viento");
        foreach (var mat in lista)
        {
            float recorte = LeerFloat(mat, "_Recorte", 0.5f);
            float brillo = LeerFloat(mat, "_Brillo", 0.2f);
            mat.shader = lit;
            mat.SetFloat("_AlphaCutoff", recorte);
            mat.SetFloat("_Smoothness", brillo);
            Validar(mat);
            EditorUtility.SetDirty(mat);
        }
        ValidarVariantes();
        AssetDatabase.SaveAssets();
        EditorUtility.DisplayDialog("Viento", $"Listo: {lista.Count} materiales sin viento.", "OK");
    }

    // ------------------------------------------------------------------ Utilidades

    static Tipo Clasificar(Material m)
    {
        string n = m.name.ToLowerInvariant();
        string[] noVegetacion = { "rock", "water", "terrain", "mushroom", "building", "skybox", "plane", "fence", "bridge" };
        foreach (string p in noVegetacion) if (n.Contains(p)) return Tipo.Ninguno;

        if (n.Contains("grass") || n.Contains("poppy") || n.Contains("flower") || n.Contains("plant")) return Tipo.Pasto;
        if (n.Contains("leaf") || n.Contains("leaves") || n.Contains("foliage")) return Tipo.Hojas;
        if (n.Contains("trunk") || n.Contains("tree") || n.Contains("shrub")) return Tipo.Madera;
        return Tipo.Ninguno;
    }

    static string Descripcion(Tipo t) => t == Tipo.Pasto ? "pasto/flores" : t == Tipo.Hojas ? "hojas" : "tronco/ramas";

    static Texture Leer(Material m, string prop) => m.HasProperty(prop) ? m.GetTexture(prop) : null;
    static float LeerFloat(Material m, string prop, float porDefecto) => m.HasProperty(prop) ? m.GetFloat(prop) : porDefecto;

    // Las variantes de material (por ejemplo "PT_Grass_Mat 1") heredan el shader del material padre:
    // solo hay que actualizarles los keywords.
    static void ValidarVariantes()
    {
        foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { Carpeta }))
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
            if (mat == null || mat.parent == null) continue;
            Validar(mat);
            EditorUtility.SetDirty(mat);
        }
    }

    static void Validar(Material mat)
    {
        Type hdMaterial = Type.GetType("UnityEngine.Rendering.HighDefinition.HDMaterial, Unity.RenderPipelines.HighDefinition.Runtime");
        MethodInfo validar = hdMaterial?.GetMethod("ValidateMaterial", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(Material) }, null);
        if (validar != null) validar.Invoke(null, new object[] { mat });
    }
}
