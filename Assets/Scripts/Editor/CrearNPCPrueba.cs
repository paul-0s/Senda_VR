using SendaVR;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Menú "Senda > NPC > Crear NPC de prueba (cubo)": crea un cubo con NPCCaminante, una ruta de 3 puntos
/// frente a donde está mirando la vista Scene, y un diálogo de ejemplo.
/// Después mueve los puntos de "Ruta NPC" por tu camino (se ven como esferas amarillas).
///
/// "Senda > NPC > Crear portero con ticket (cubo)": un NPC quieto ("Guardaparque") con NPCPortero y una
/// barrera invisible frente a donde mira la vista Scene. Mueve y gira la barrera para que tape la entrada.
///
/// "Senda > NPC > Crear tótem informativo": un tótem quieto; al interactuar, el texto sale flotando sobre él (PC y VR).
/// "Senda > NPC > Crear NPC que se va después de hablar (cubo)": quieto hasta que le hablas; después recorre su ruta y se va.
/// </summary>
public static class CrearNPCPrueba
{
    [MenuItem("Senda/NPC/Crear NPC de prueba (cubo)")]
    static void Crear()
    {
        var vista = SceneView.lastActiveSceneView;
        Vector3 centro = vista != null ? vista.pivot : Vector3.zero;
        Vector3 adelante = vista != null ? vista.camera.transform.forward : Vector3.forward;
        adelante.y = 0f;
        adelante = adelante.sqrMagnitude > 1e-4f ? adelante.normalized : Vector3.forward;
        Vector3 derecha = Vector3.Cross(Vector3.up, adelante);

        var ruta = new GameObject("Ruta NPC");
        Undo.RegisterCreatedObjectUndo(ruta, "Crear NPC de prueba");
        ruta.transform.position = Suelo(centro);

        Vector3[] posiciones =
        {
            centro - adelante * 6f,
            centro,
            centro + adelante * 6f + derecha * 2f
        };
        var puntos = new Transform[posiciones.Length];
        for (int i = 0; i < posiciones.Length; i++)
        {
            var p = new GameObject("Punto " + (i + 1)).transform;
            p.SetParent(ruta.transform, false);
            p.position = Suelo(posiciones[i]);
            puntos[i] = p;
        }

        var npc = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Undo.RegisterCreatedObjectUndo(npc, "Crear NPC de prueba");
        npc.name = "NPC Caminante";
        npc.transform.localScale = new Vector3(0.5f, 1.8f, 0.5f);
        npc.transform.position = puntos[0].position + Vector3.up * 0.9f;

        // "Nariz" para ver hacia dónde mira
        var nariz = GameObject.CreatePrimitive(PrimitiveType.Cube);
        nariz.name = "Frente";
        Object.DestroyImmediate(nariz.GetComponent<Collider>());
        nariz.transform.SetParent(npc.transform, false);
        nariz.transform.localPosition = new Vector3(0f, 0.3f, 0.6f);
        nariz.transform.localScale = new Vector3(0.6f, 0.08f, 0.3f);

        var c = npc.AddComponent<NPCCaminante>();
        c.puntos = puntos;
        c.alturaPies = 0.9f;
        c.alturaPanel = 1.4f;

        Selection.activeGameObject = npc;
        EditorGUIUtility.PingObject(npc);
    }

    [MenuItem("Senda/NPC/Crear portero con ticket (cubo)")]
    static void CrearPortero()
    {
        var vista = SceneView.lastActiveSceneView;
        Vector3 centro = vista != null ? vista.pivot : Vector3.zero;
        Vector3 adelante = vista != null ? vista.camera.transform.forward : Vector3.forward;
        adelante.y = 0f;
        adelante = adelante.sqrMagnitude > 1e-4f ? adelante.normalized : Vector3.forward;
        Vector3 derecha = Vector3.Cross(Vector3.up, adelante);
        Vector3 suelo = Suelo(centro);

        // Barrera invisible atravesada en el camino (en el editor se ve para poder ubicarla)
        var barrera = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Undo.RegisterCreatedObjectUndo(barrera, "Crear portero");
        barrera.name = "Barrera Entrada (invisible al jugar)";
        barrera.transform.position = suelo + Vector3.up * 3f;
        barrera.transform.rotation = Quaternion.LookRotation(adelante, Vector3.up);
        barrera.transform.localScale = new Vector3(5f, 6f, 0.3f);

        // Portero a un costado de la barrera, mirando hacia quien llega
        var npc = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Undo.RegisterCreatedObjectUndo(npc, "Crear portero");
        npc.name = "NPC Portero";
        npc.transform.localScale = new Vector3(0.5f, 1.8f, 0.5f);
        npc.transform.position = Suelo(centro + derecha * 3.2f - adelante * 0.8f) + Vector3.up * 0.9f;
        npc.transform.rotation = Quaternion.LookRotation(-adelante, Vector3.up);

        var nariz = GameObject.CreatePrimitive(PrimitiveType.Cube);
        nariz.name = "Frente";
        Object.DestroyImmediate(nariz.GetComponent<Collider>());
        nariz.transform.SetParent(npc.transform, false);
        nariz.transform.localPosition = new Vector3(0f, 0.3f, 0.6f);
        nariz.transform.localScale = new Vector3(0.6f, 0.08f, 0.3f);

        var caminante = npc.AddComponent<NPCCaminante>();
        caminante.puntos = new Transform[0];   // sin ruta: se queda quieto
        caminante.nombre = "Guardaparque";
        caminante.alturaPies = 0.9f;
        caminante.alturaPanel = 1.4f;

        var portero = npc.AddComponent<NPCPortero>();
        portero.barrera = barrera.GetComponent<Collider>();

        Selection.activeGameObject = npc;
        EditorGUIUtility.PingObject(npc);
    }

    // ------------------------------------------------------------------ tótem

    [MenuItem("Senda/NPC/Crear tótem informativo")]
    static void CrearTotem()
    {
        var vista = SceneView.lastActiveSceneView;
        Vector3 centro = vista != null ? vista.pivot : Vector3.zero;
        Vector3 haciaCamara = vista != null ? vista.camera.transform.position - centro : Vector3.back;
        haciaCamara.y = 0f;
        haciaCamara = haciaCamara.sqrMagnitude > 1e-4f ? haciaCamara.normalized : Vector3.back;

        var totem = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Undo.RegisterCreatedObjectUndo(totem, "Crear tótem");
        totem.name = "Tótem informativo";
        totem.transform.localScale = new Vector3(0.6f, 2f, 0.25f);
        totem.transform.position = Suelo(centro) + Vector3.up * 1f;
        totem.transform.rotation = Quaternion.LookRotation(haciaCamara, Vector3.up);   // mirando hacia ti

        var c = totem.AddComponent<NPCCaminante>();
        c.puntos = new Transform[0];
        c.nombre = "Tótem informativo";
        c.textoAccion = "Leer";
        c.mirarAlJugador = false;
        c.textoEnPantalla = false;   // el texto sale en el mundo, sobre el tótem (en PC y en VR)
        c.alturaPies = 1f;
        c.alturaPanel = 1.25f;
        c.velocidadTexto = 70f;
        c.lineas = new[]
        {
            "Bienvenido al Sendero. Recorrido: 3,2 km · Dificultad: media · Duración aprox.: 1 h 30 min.",
            "Lleva agua, protector solar y gorro. No salgas del sendero marcado.",
            "Lo que traes, te lo llevas: no dejes basura."
        };

        Selection.activeGameObject = totem;
        EditorGUIUtility.PingObject(totem);
    }

    // ------------------------------------------------------------------ NPC que se va después de hablar

    [MenuItem("Senda/NPC/Crear NPC que se va después de hablar (cubo)")]
    static void CrearNPCQueSeVa()
    {
        var vista = SceneView.lastActiveSceneView;
        Vector3 centro = vista != null ? vista.pivot : Vector3.zero;
        Vector3 adelante = vista != null ? vista.camera.transform.forward : Vector3.forward;
        adelante.y = 0f;
        adelante = adelante.sqrMagnitude > 1e-4f ? adelante.normalized : Vector3.forward;
        Vector3 derecha = Vector3.Cross(Vector3.up, adelante);

        var ruta = new GameObject("Ruta NPC que se va");
        Undo.RegisterCreatedObjectUndo(ruta, "Crear NPC que se va");
        ruta.transform.position = Suelo(centro);
        Vector3[] posiciones = { centro + adelante * 6f, centro + adelante * 12f + derecha * 3f, centro + adelante * 25f + derecha * 4f };
        var puntos = new Transform[posiciones.Length];
        for (int i = 0; i < posiciones.Length; i++)
        {
            var t = new GameObject("Punto " + (i + 1)).transform;
            t.SetParent(ruta.transform, false);
            t.position = Suelo(posiciones[i]);
            puntos[i] = t;
        }

        var npc = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Undo.RegisterCreatedObjectUndo(npc, "Crear NPC que se va");
        npc.name = "NPC que se va";
        npc.transform.localScale = new Vector3(0.5f, 1.8f, 0.5f);
        npc.transform.position = Suelo(centro) + Vector3.up * 0.9f;
        npc.transform.rotation = Quaternion.LookRotation(-adelante, Vector3.up);   // mirando hacia ti

        var nariz = GameObject.CreatePrimitive(PrimitiveType.Cube);
        nariz.name = "Frente";
        Object.DestroyImmediate(nariz.GetComponent<Collider>());
        nariz.transform.SetParent(npc.transform, false);
        nariz.transform.localPosition = new Vector3(0f, 0.3f, 0.6f);
        nariz.transform.localScale = new Vector3(0.6f, 0.08f, 0.3f);

        var c = npc.AddComponent<NPCCaminante>();
        c.modoRuta = NPCCaminante.ModoRuta.IrseDespuesDeHablar;
        c.puntos = puntos;
        c.nombre = "Excursionista";
        c.alturaPies = 0.9f;
        c.alturaPanel = 1.4f;
        c.lineas = new[]
        {
            "¡Hola! Justo estaba descansando un rato.",
            "Bueno, me voy adelantando al mirador. ¡Nos vemos allá!"
        };

        Selection.activeGameObject = npc;
        EditorGUIUtility.PingObject(npc);
    }

    static Vector3 Suelo(Vector3 p)
    {
        return Physics.Raycast(p + Vector3.up * 50f, Vector3.down, out RaycastHit hit, 200f, ~0, QueryTriggerInteraction.Ignore)
            ? hit.point : p;
    }
}
