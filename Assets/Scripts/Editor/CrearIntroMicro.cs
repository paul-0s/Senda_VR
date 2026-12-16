using SendaVR;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Menú "Senda > Intro > Crear intro de la micro (cubo)".
/// Usa la posición del Jugador como el lugar donde queda al bajarse, pone una micro de prueba (un cubo largo)
/// a su izquierda, el punto de partida dentro de la micro, y una ruta hacia adelante por donde se va.
/// Después mueve la micro y los puntos de "Ruta Micro" a tu camino.
///
/// "Senda > Intro > Poner modelo de la micro": pone Assets/MESH/Micro/Modelo_Unity.fbx dentro de la micro,
/// girado, escalado a 11 m de largo y con las ruedas en el suelo, y esconde el cubo de prueba.
/// </summary>
public static class CrearIntroMicro
{
    [MenuItem("Senda/Intro/Crear intro de la micro (cubo)")]
    static void Crear()
    {
        var jugador = Object.FindAnyObjectByType<PlayerController>();
        if (jugador == null)
        {
            EditorUtility.DisplayDialog("Intro de la micro", "No encontré al Jugador (PlayerController) en esta escena.", "OK");
            return;
        }
        if (Object.FindAnyObjectByType<IntroMicro>() != null &&
            !EditorUtility.DisplayDialog("Intro de la micro", "Ya hay una intro en esta escena. ¿Crear otra?", "Crear otra", "Cancelar"))
            return;

        Vector3 p = jugador.transform.position;
        Vector3 adelante = jugador.transform.forward; adelante.y = 0f; adelante.Normalize();
        Vector3 derecha = Vector3.Cross(Vector3.up, adelante);

        // Micro a la izquierda del jugador, mirando hacia adelante (la puerta queda hacia el jugador)
        var micro = new GameObject("Micro (intro)");
        Undo.RegisterCreatedObjectUndo(micro, "Crear intro de la micro");
        micro.transform.position = Suelo(p - derecha * 3.2f, p.y);
        micro.transform.rotation = Quaternion.LookRotation(adelante, Vector3.up);

        var carroceria = GameObject.CreatePrimitive(PrimitiveType.Cube);
        carroceria.name = "Carroceria (cámbiala por tu modelo)";
        Object.DestroyImmediate(carroceria.GetComponent<Collider>());   // sin collider: así no empuja a nadie al irse
        carroceria.transform.SetParent(micro.transform, false);
        carroceria.transform.localPosition = new Vector3(0f, 1.65f, 0f);
        carroceria.transform.localScale = new Vector3(2.5f, 2.9f, 11f);

        var dentro = new GameObject("Punto Dentro (pies del jugador al empezar)");
        dentro.transform.SetParent(micro.transform, false);
        dentro.transform.localPosition = new Vector3(0.75f, 0.45f, 2.5f);

        var ruta = new GameObject("Ruta Micro");
        Undo.RegisterCreatedObjectUndo(ruta, "Crear intro de la micro");
        float[] distancias = { 18f, 55f, 120f };
        var puntos = new Transform[distancias.Length];
        for (int i = 0; i < distancias.Length; i++)
        {
            var t = new GameObject("Punto " + (i + 1)).transform;
            t.SetParent(ruta.transform, false);
            t.position = Suelo(micro.transform.position + adelante * distancias[i], micro.transform.position.y);
            puntos[i] = t;
        }

        var intro = new GameObject("Intro Micro");
        Undo.RegisterCreatedObjectUndo(intro, "Crear intro de la micro");
        var c = intro.AddComponent<IntroMicro>();
        c.micro = micro.transform;
        c.puntoDentro = dentro.transform;
        c.ruta = puntos;

        Selection.activeGameObject = intro;
        EditorGUIUtility.PingObject(intro);
    }

    // ------------------------------------------------------------------ poner el modelo de verdad

    const string RutaModelo = "Assets/MESH/Micro/Modelo_Unity.fbx";
    const float LargoMicro = 11f;   // metros, como una micro de verdad

    [MenuItem("Senda/Intro/Poner modelo de la micro")]
    static void PonerModelo()
    {
        var intro = Object.FindAnyObjectByType<IntroMicro>();
        if (intro == null || intro.micro == null)
        {
            EditorUtility.DisplayDialog("Modelo de la micro", "No encontré la intro de la micro en esta escena. Créala primero con Senda/Intro/Crear intro de la micro.", "OK");
            return;
        }

        var modelo = AssetDatabase.LoadAssetAtPath<GameObject>(RutaModelo);
        if (modelo == null)
            foreach (string guid in AssetDatabase.FindAssets("Modelo_Unity t:Model"))
            {
                modelo = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
                if (modelo != null) break;
            }
        if (modelo == null)
        {
            EditorUtility.DisplayDialog("Modelo de la micro", "No encontré " + RutaModelo, "OK");
            return;
        }

        Transform micro = intro.micro;
        Transform anterior = micro.Find("Modelo micro");
        if (anterior != null)
        {
            if (!EditorUtility.DisplayDialog("Modelo de la micro", "La micro ya tiene un modelo. ¿Reemplazarlo?", "Reemplazar", "Cancelar")) return;
            Undo.DestroyObjectImmediate(anterior.gameObject);
        }

        var go = (GameObject)PrefabUtility.InstantiatePrefab(modelo, micro);
        Undo.RegisterCreatedObjectUndo(go, "Poner modelo de la micro");
        go.name = "Modelo micro";
        go.transform.localPosition = Vector3.zero;
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = Vector3.one;
        foreach (var c in go.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);

        // Que el largo de la micro quede hacia adelante (eje Z), que es hacia donde avanza
        Bounds b = LimitesLocales(micro, go);
        if (b.size.x > b.size.z) go.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);

        // Escalarla al tamaño de una micro real
        b = LimitesLocales(micro, go);
        float largo = Mathf.Max(0.001f, b.size.z);
        go.transform.localScale = Vector3.one * (LargoMicro / largo);

        // Centrada y con las ruedas en el suelo
        b = LimitesLocales(micro, go);
        go.transform.localPosition -= new Vector3(b.center.x, b.min.y, b.center.z);

        // Esconder el cubo de prueba (no lo borro, por si acaso)
        foreach (Transform hijo in micro)
            if (hijo.name.StartsWith("Carroceria"))
            {
                Undo.RecordObject(hijo.gameObject, "Poner modelo de la micro");
                hijo.gameObject.SetActive(false);
            }

        Selection.activeGameObject = go;
        EditorGUIUtility.PingObject(go);
        Debug.Log($"[Senda] Modelo de la micro puesto (escala {go.transform.localScale.x:0.00}). " +
                  "Si avanza de reversa, gira 'Modelo micro' 180° en Y.", go);
    }

    // Caja que envuelve todos los renderers del modelo, en el espacio de la micro
    static Bounds LimitesLocales(Transform micro, GameObject go)
    {
        bool primero = true;
        var b = new Bounds();
        foreach (var r in go.GetComponentsInChildren<Renderer>())
        {
            var mf = r.GetComponent<MeshFilter>();
            Mesh m = mf != null ? mf.sharedMesh : (r is SkinnedMeshRenderer s ? s.sharedMesh : null);
            if (m == null) continue;
            Bounds mb = m.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 esquina = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                Vector3 p = micro.InverseTransformPoint(r.transform.TransformPoint(esquina));
                if (primero) { b = new Bounds(p, Vector3.zero); primero = false; }
                else b.Encapsulate(p);
            }
        }
        return b;
    }

    static Vector3 Suelo(Vector3 p, float porDefecto)
    {
        if (Physics.Raycast(p + Vector3.up * 50f, Vector3.down, out RaycastHit hit, 200f, ~0, QueryTriggerInteraction.Ignore))
            return hit.point;
        p.y = porDefecto;
        return p;
    }
}
