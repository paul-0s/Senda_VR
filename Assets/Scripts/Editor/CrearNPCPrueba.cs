using SendaVR;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Menú "Senda > NPC > Crear NPC de prueba (cubo)": crea un cubo con NPCCaminante, una ruta de 3 puntos
/// frente a donde está mirando la vista Scene, y un diálogo de ejemplo.
/// Después mueve los puntos de "Ruta NPC" por tu camino (se ven como esferas amarillas).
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

    static Vector3 Suelo(Vector3 p)
    {
        return Physics.Raycast(p + Vector3.up * 50f, Vector3.down, out RaycastHit hit, 200f, ~0, QueryTriggerInteraction.Ignore)
            ? hit.point : p;
    }
}
