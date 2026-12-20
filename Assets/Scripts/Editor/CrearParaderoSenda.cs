using System.Linq;
using SendaVR;
using TMPro;
using UnityEditor;
using UnityEditor.Rendering.HighDefinition;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Senda.vr > Sendero > Crear paradero y micro de regreso.
/// Con la escena del sendero abierta, arma un paradero (techo de vidrio curvo, dos pilares,
/// panel informativo y banca de madera) junto a donde para la micro de la intro, más la
/// "micro de regreso": la ruta por donde vuelve y el punto donde se estaciona.
/// Todo queda en un solo objeto que puedes mover o ajustar después.
/// </summary>
public static class CrearParaderoSenda
{
    const string NombreRaiz = "Paradero y micro de regreso";
    const string CarpetaMateriales = "Assets/SendaVR/Paradero";

    [MenuItem("Senda.vr/Sendero/Crear paradero y micro de regreso", priority = 70)]
    static void Crear()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Senda.vr",
                "Primero detén el Play (botón ▶ de arriba). Lo que se crea con Play activado se borra al detenerlo.", "OK");
            return;
        }
        var intro = Object.FindAnyObjectByType<IntroMicro>();
        if (intro == null || intro.micro == null)
        {
            EditorUtility.DisplayDialog("Senda.vr",
                "Abre la escena del sendero (OutdoorsScene). Necesito la intro de la micro (IntroMicro) con su micro asignada.", "OK");
            return;
        }

        var anterior = Object.FindAnyObjectByType<MicroRegreso>();
        if (anterior != null)
        {
            if (!EditorUtility.DisplayDialog("Senda.vr",
                "Ya hay un paradero creado en esta escena. ¿Lo reemplazo por uno nuevo? (Si lo moviste a mano, perderás esa posición.)",
                "Reemplazar", "Cancelar")) return;
            Undo.DestroyObjectImmediate(anterior.gameObject);
        }

        Physics.SyncTransforms();
        Transform micro = intro.micro;
        var jugador = Object.FindAnyObjectByType<PlayerController>();

        // Lado de la puerta: donde parte el jugador dentro de la micro
        Vector3 puertaLocal = intro.puntoDentro != null ? micro.InverseTransformPoint(intro.puntoDentro.position) : Vector3.right;
        float signo = puertaLocal.x >= 0f ? 1f : -1f;
        if (Mathf.Abs(puertaLocal.x) < 0.2f && jugador != null)
            signo = micro.InverseTransformPoint(jugador.transform.position).x >= 0f ? 1f : -1f;

        Vector3 adelante = Plano(micro.forward);
        Vector3 lado = Plano(micro.right) * signo;
        float medioAncho = Mathf.Max(1.3f, Mathf.Abs(puertaLocal.x) + 0.4f);

        float sueloMicro = Suelo(micro.position, micro, jugador);
        float alturaMicro = micro.position.y - sueloMicro;

        // Paradero: justo donde te bajas. Quedas parado bajo el techo, frente a la banca, mirando al camino
        Vector3 pos;
        if (jugador != null)
        {
            Vector3 abajo = jugador.transform.position;
            // lado de la vereda: desde el centro de la micro hacia donde quedas al bajarte
            float lateral = Vector3.Dot(Plano(abajo - micro.position) * DistPlana(abajo, micro.position), Plano(micro.right));
            if (Mathf.Abs(lateral) > 0.3f) lado = Plano(micro.right) * Mathf.Sign(lateral);
            pos = SinAltura(abajo) + lado * 1.7f;
        }
        else
        {
            Vector3 puertaMundo = micro.TransformPoint(new Vector3(0f, 0f, puertaLocal.z));
            pos = SinAltura(puertaMundo) + lado * (medioAncho + 2.6f);
        }
        pos.y = micro.position.y;
        pos.y = Suelo(pos, micro, jugador);

        var raiz = new GameObject(NombreRaiz);
        Undo.RegisterCreatedObjectUndo(raiz, "Crear paradero");
        raiz.transform.position = pos;

        var paradero = ConstruirParadero(raiz.transform, pos, Quaternion.LookRotation(-lado, Vector3.up));

        // Donde se estaciona: exactamente donde la micro empieza la intro
        var estacionar = new GameObject("Estacionar (micro)").transform;
        estacionar.SetParent(raiz.transform, false);
        estacionar.SetPositionAndRotation(micro.position, Quaternion.LookRotation(adelante, Vector3.up));

        // Llega por detrás, siguiendo el mismo sentido del camino
        var ruta = new GameObject("Ruta de llegada").transform;
        ruta.SetParent(raiz.transform, false);
        float[] distancias = { 70f, 35f };
        var puntos = new Transform[distancias.Length];
        for (int i = 0; i < distancias.Length; i++)
        {
            Vector3 p = micro.position - adelante * distancias[i];
            p.y = Suelo(p, micro, jugador) + alturaMicro;
            var t = new GameObject("Llegada " + (i + 1)).transform;
            t.SetParent(ruta, false);
            t.position = p;
            puntos[i] = t;
        }

        var regreso = raiz.AddComponent<MicroRegreso>();
        regreso.intro = intro;
        regreso.paradero = paradero;
        regreso.rutaLlegada = puntos;
        regreso.puntoEstacionar = estacionar;

        Selection.activeGameObject = raiz;
        SceneView.lastActiveSceneView?.FrameSelected();
        EditorSceneManager.MarkSceneDirty(raiz.scene);
        EditorUtility.DisplayDialog("Senda.vr",
            "Listo: creé el paradero y la micro de regreso.\n\n" +
            "• Revisa en la vista Scene que el paradero quede en la vereda. Puedes mover el objeto 'Paradero'.\n" +
            "• Las esferas naranjas son por donde llega la micro: deben quedar sobre el camino, detrás de donde para.\n" +
            "• Guarda la escena con Ctrl + S.", "OK");
    }

    // ------------------------------------------------------------------ el paradero

    static Transform ConstruirParadero(Transform padre, Vector3 pos, Quaternion rot)
    {
        var metal = CrearMaterial("Paradero metal", new Color(0.23f, 0.24f, 0.25f), 0.8f, 0.55f);
        var vidrio = CrearMaterial("Paradero vidrio", new Color(0.78f, 0.88f, 0.92f, 0.28f), 0f, 0.95f, true);
        var madera = CrearMaterial("Paradero madera", new Color(0.6f, 0.36f, 0.2f), 0f, 0.35f);
        var panel = CrearMaterial("Paradero panel", new Color(0.95f, 0.95f, 0.94f), 0f, 0.3f);
        var naranja = CrearMaterial("Paradero naranja", SendaEstilo.Naranja, 0f, 0.35f);

        var p = new GameObject("Paradero").transform;
        p.SetParent(padre, false);
        p.SetPositionAndRotation(pos, rot);

        // Pilares (+z es el frente, hacia el camino)
        foreach (float x in new[] { -1.55f, 1.55f })
        {
            Pieza(PrimitiveType.Cylinder, p, "Pilar", new Vector3(x, 1.3f, -0.15f), new Vector3(0.1f, 1.3f, 0.1f), Vector3.zero, metal, true);
            Pieza(PrimitiveType.Cylinder, p, "Base pilar", new Vector3(x, 0.04f, -0.15f), new Vector3(0.2f, 0.04f, 0.2f), Vector3.zero, metal, false);
        }

        // Techo: vigas curvas (dos tramos) y vidrio
        foreach (float x in new[] { -1.55f, -0.52f, 0.52f, 1.55f })
        {
            Pieza(PrimitiveType.Cube, p, "Viga techo", new Vector3(x, 2.62f, 0.3f), new Vector3(0.06f, 0.06f, 1.1f), Vector3.zero, metal, false);
            Pieza(PrimitiveType.Cube, p, "Viga curva", new Vector3(x, 2.5f, 1.08f), new Vector3(0.06f, 0.06f, 0.6f), new Vector3(28f, 0f, 0f), metal, false);
            Pieza(PrimitiveType.Cube, p, "Tirante", new Vector3(x, 2.48f, 0.05f), new Vector3(0.04f, 0.04f, 0.45f), new Vector3(-30f, 0f, 0f), metal, false);
        }
        Pieza(PrimitiveType.Cube, p, "Vidrio techo", new Vector3(0f, 2.665f, 0.3f), new Vector3(3.3f, 0.02f, 1.1f), Vector3.zero, vidrio, false);
        Pieza(PrimitiveType.Cube, p, "Vidrio curvo", new Vector3(0f, 2.545f, 1.08f), new Vector3(3.3f, 0.02f, 0.6f), new Vector3(28f, 0f, 0f), vidrio, false);
        Pieza(PrimitiveType.Cube, p, "Borde trasero", new Vector3(0f, 2.66f, -0.25f), new Vector3(3.4f, 0.1f, 0.08f), Vector3.zero, metal, false);
        Pieza(PrimitiveType.Cube, p, "Borde delantero", new Vector3(0f, 2.36f, 1.34f), new Vector3(3.4f, 0.05f, 0.05f), Vector3.zero, metal, false);

        // Panel informativo
        Pieza(PrimitiveType.Cube, p, "Marco panel", new Vector3(0f, 1.72f, -0.15f), new Vector3(2.9f, 1.35f, 0.07f), Vector3.zero, metal, true);
        Pieza(PrimitiveType.Cube, p, "Panel", new Vector3(0f, 1.72f, -0.11f), new Vector3(2.76f, 1.21f, 0.012f), Vector3.zero, panel, false);
        Pieza(PrimitiveType.Cube, p, "Franja", new Vector3(0f, 2.21f, -0.1f), new Vector3(2.76f, 0.22f, 0.014f), Vector3.zero, naranja, false);

        var fuente = AssetDatabase.FindAssets("Nunito t:TMP_FontAsset").Select(AssetDatabase.GUIDToAssetPath)
                                  .Select(AssetDatabase.LoadAssetAtPath<TMP_FontAsset>).FirstOrDefault();
        Texto(p, "Texto franja", "PARADERO  ·  Micro de regreso", new Vector3(0f, 2.21f, -0.09f), new Vector2(2.6f, 0.17f), Color.white, FontStyles.Bold, fuente);
        Texto(p, "Texto parque", "Parque Natural Aguas de Ramón", new Vector3(0f, 1.97f, -0.1f), new Vector2(2.5f, 0.17f), SendaEstilo.TextoOscuro, FontStyles.Bold, fuente);
        Texto(p, "Texto aviso",
              "La micro de regreso pasa cada cierto rato.\nCuando quieras terminar tu recorrido, vuelve aquí y espérala: te llevará de vuelta a casa.",
              new Vector3(0f, 1.63f, -0.1f), new Vector2(2.4f, 0.42f), SendaEstilo.TextoOscuro, FontStyles.Normal, fuente);
        Texto(p, "Texto consejo", "Planifica tu regreso: sal del sendero con luz de día.",
              new Vector3(0f, 1.33f, -0.1f), new Vector2(2.4f, 0.12f), new Color(0.35f, 0.35f, 0.35f), FontStyles.Italic, fuente);
        Texto(p, "Texto marca", "Senda.vr  ·  Conectar para desconectar",
              new Vector3(0f, 1.18f, -0.1f), new Vector2(2.4f, 0.09f), SendaEstilo.Naranja, FontStyles.Bold, fuente);

        // Banca de madera
        foreach (float z in new[] { 0.36f, 0.47f, 0.58f })
            Pieza(PrimitiveType.Cube, p, "Tabla asiento", new Vector3(0f, 0.46f, z), new Vector3(1.9f, 0.035f, 0.09f), Vector3.zero, madera, false);
        foreach (float y in new[] { 0.64f, 0.77f })
            Pieza(PrimitiveType.Cube, p, "Tabla respaldo", new Vector3(0f, y, 0.29f), new Vector3(1.9f, 0.09f, 0.03f), new Vector3(-10f, 0f, 0f), madera, false);
        foreach (float x in new[] { -0.8f, 0.8f })
        {
            Pieza(PrimitiveType.Cube, p, "Pata", new Vector3(x, 0.22f, 0.36f), new Vector3(0.05f, 0.44f, 0.05f), Vector3.zero, metal, false);
            Pieza(PrimitiveType.Cube, p, "Pata", new Vector3(x, 0.22f, 0.58f), new Vector3(0.05f, 0.44f, 0.05f), Vector3.zero, metal, false);
            Pieza(PrimitiveType.Cube, p, "Soporte asiento", new Vector3(x, 0.43f, 0.47f), new Vector3(0.05f, 0.03f, 0.3f), Vector3.zero, metal, false);
            Pieza(PrimitiveType.Cube, p, "Soporte respaldo", new Vector3(x, 0.66f, 0.31f), new Vector3(0.04f, 0.42f, 0.04f), new Vector3(-10f, 0f, 0f), metal, false);
        }
        var choqueBanca = p.gameObject.AddComponent<BoxCollider>();
        choqueBanca.center = new Vector3(0f, 0.4f, 0.45f);
        choqueBanca.size = new Vector3(1.95f, 0.8f, 0.4f);

        foreach (var r in p.GetComponentsInChildren<MeshRenderer>()) GameObjectUtility.SetStaticEditorFlags(r.gameObject, StaticEditorFlags.BatchingStatic);
        return p;
    }

    static void Pieza(PrimitiveType tipo, Transform padre, string nombre, Vector3 pos, Vector3 escala, Vector3 giro, Material mat, bool choque)
    {
        var go = GameObject.CreatePrimitive(tipo);
        go.name = nombre;
        go.transform.SetParent(padre, false);
        go.transform.localPosition = pos;
        go.transform.localScale = escala;
        go.transform.localRotation = Quaternion.Euler(giro);
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        if (!choque) Object.DestroyImmediate(go.GetComponent<Collider>());
    }

    static void Texto(Transform padre, string nombre, string texto, Vector3 pos, Vector2 tam, Color color, FontStyles estilo, TMP_FontAsset fuente)
    {
        var go = new GameObject(nombre, typeof(RectTransform));
        go.transform.SetParent(padre, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f); // se lee desde el frente (+z)
        var t = go.AddComponent<TextMeshPro>();
        if (fuente != null) t.font = fuente;
        t.rectTransform.sizeDelta = tam;
        t.text = texto;
        t.color = color;
        t.fontStyle = estilo;
        t.alignment = TextAlignmentOptions.Center;
        t.enableAutoSizing = true;
        t.fontSizeMin = 0.05f;
        t.fontSizeMax = 3f;
        t.textWrappingMode = TextWrappingModes.Normal;
    }

    static Material CrearMaterial(string nombre, Color color, float metalico, float suavidad, bool transparente = false)
    {
        if (!AssetDatabase.IsValidFolder(CarpetaMateriales))
        {
            if (!AssetDatabase.IsValidFolder("Assets/SendaVR")) AssetDatabase.CreateFolder("Assets", "SendaVR");
            AssetDatabase.CreateFolder("Assets/SendaVR", "Paradero");
        }
        string ruta = CarpetaMateriales + "/" + nombre + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(ruta);
        if (mat == null)
        {
            mat = new Material(Shader.Find("HDRP/Lit")) { name = nombre };
            AssetDatabase.CreateAsset(mat, ruta);
        }
        mat.SetColor("_BaseColor", color);
        mat.SetFloat("_Metallic", metalico);
        mat.SetFloat("_Smoothness", suavidad);
        if (transparente)
        {
            mat.SetFloat("_SurfaceType", 1f);
            mat.SetFloat("_BlendMode", 0f);
            mat.SetFloat("_DoubleSidedEnable", 1f);
        }
        HDShaderUtils.ResetMaterialKeywords(mat);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // ------------------------------------------------------------------ utilidades

    static Vector3 Plano(Vector3 v) { v.y = 0f; return v.sqrMagnitude > 1e-6f ? v.normalized : Vector3.forward; }
    static Vector3 SinAltura(Vector3 p) { p.y = 0f; return p; }
    static float DistPlana(Vector3 a, Vector3 b) { a.y = b.y = 0f; return Vector3.Distance(a, b); }

    /// <summary>Altura del suelo bajo un punto (ignora la micro y el jugador).</summary>
    static float Suelo(Vector3 p, Transform micro, PlayerController jugador)
    {
        var golpes = Physics.RaycastAll(new Vector3(p.x, p.y + 30f, p.z), Vector3.down, 200f, ~0, QueryTriggerInteraction.Ignore)
                            .OrderBy(h => h.distance);
        foreach (var h in golpes)
        {
            if (h.transform.IsChildOf(micro)) continue;
            if (jugador != null && h.transform.IsChildOf(jugador.transform)) continue;
            return h.point.y;
        }
        return p.y;
    }
}
