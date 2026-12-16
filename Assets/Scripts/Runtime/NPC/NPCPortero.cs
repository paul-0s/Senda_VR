using UnityEngine;

namespace SendaVR
{
    /// <summary>
    /// NPC quieto en la entrada que revisa el ticket del celular.
    /// Hasta que lo valida, una barrera invisible bloquea el paso.
    ///
    /// Va junto a NPCCaminante (que pone el diálogo y el panel flotante). Sin puntos de ruta, el NPC se queda quieto.
    /// Para mostrarle el ticket: saca el celular (PC: F, VR: X), acércate y míralo. Lo escanea en un segundo.
    /// Lo arma solo el menú Senda/NPC/Crear portero con ticket.
    /// </summary>
    [RequireComponent(typeof(NPCCaminante))]
    public class NPCPortero : MonoBehaviour
    {
        [Tooltip("Collider que bloquea el paso hasta mostrar el ticket. Se vuelve invisible al jugar.")]
        public Collider barrera;

        [Header("Diálogos ({celular} se cambia por la tecla para sacar el celular)")]
        [TextArea(2, 4)]
        public string[] lineasSinTicket =
        {
            "¡Hola! Bienvenido a la entrada del sendero.",
            "Para entrar necesito ver tu ticket. Saca tu celular con [{celular}] y muéstramelo."
        };
        [TextArea(2, 4)]
        public string[] lineasAlto =
        {
            "¡Alto ahí! Antes de pasar tengo que revisar tu ticket.",
            "Saca tu celular con [{celular}] y muéstramelo."
        };
        [TextArea(2, 4)]
        public string[] lineasValidado =
        {
            "¡Listo, tu ticket es válido! Ya puedes pasar.",
            "Que disfrutes el sendero. Recuerda: lo que traes, te lo llevas de vuelta."
        };
        [TextArea(2, 4)]
        public string[] lineasDespues =
        {
            "¡Buen viaje! Si te cansas, descansa a la sombra y toma agüita."
        };

        [Header("Escaneo")]
        [Tooltip("Distancia máxima entre el celular y el portero para escanear (metros).")]
        public float distanciaEscaneo = 2.2f;
        [Tooltip("Segundos que tarda en escanear.")]
        public float tiempoEscaneo = 1f;
        [Tooltip("Qué tan centrado tienes que mirar al portero (grados).")]
        public float anguloMirada = 40f;
        [Tooltip("Si te acercas a la barrera sin ticket a esta distancia, el portero te detiene.")]
        public float distanciaAvisoBarrera = 1.5f;

        [Header("Celular (puedes moverlo mientras juegas y ver el cambio al tiro)")]
        [Tooltip("PC: dónde queda el celular al sacarlo, en metros desde la cámara.\nX = derecha (+) / izquierda (-), Y = arriba (+) / abajo (-), Z = distancia hacia adelante.")]
        public Vector3 posicionCelularPC = new Vector3(0.15f, -0.12f, 0.42f);
        [Tooltip("PC: inclinación del celular en grados.\nX = hacia adelante/atrás, Y = girar a los lados, Z = ladear.")]
        public Vector3 rotacionCelularPC = new Vector3(6f, -14f, 4f);
        [Tooltip("PC: desde dónde sube al sacarlo (fuera de la vista).")]
        public Vector3 posicionCelularGuardadoPC = new Vector3(0.17f, -0.45f, 0.38f);
        [Tooltip("VR: posición del celular respecto a tu mano izquierda (en metros).\nX = hacia el lado, Y = arriba, Z = adelante.")]
        public Vector3 posicionCelularVR = new Vector3(0f, 0.03f, 0.05f);
        [Tooltip("Tamaño del celular (1 = un celular normal).")]
        [Range(0.5f, 2f)] public float tamanoCelular = 1f;

        public bool Validado { get; private set; }

        NPCCaminante npc;
        CelularTicket celular;
        AudioSource audioFuente;
        AudioClip pitido;
        float progreso;
        float ultimoAlto = -99f;
        bool ultimoVR;
        bool listoDespues;

        void Start()
        {
            npc = GetComponent<NPCCaminante>();
            celular = CelularTicket.Asegurar();
            ultimoVR = MostrarSoloEnVR.VisorActivo();
            npc.lineas = Con(lineasSinTicket);

            if (barrera != null)
                foreach (var r in barrera.GetComponentsInChildren<Renderer>()) r.enabled = false;

            audioFuente = gameObject.AddComponent<AudioSource>();
            audioFuente.playOnAwake = false;
            audioFuente.spatialBlend = 0.8f;
            pitido = CrearPitido();
        }

        void Update()
        {
            if (celular != null)
            {
                celular.posicionPC = posicionCelularPC;
                celular.rotacionPC = rotacionCelularPC;
                celular.posicionGuardadoPC = posicionCelularGuardadoPC;
                celular.posicionVR = posicionCelularVR;
                celular.tamano = tamanoCelular;
            }

            // Si cambias entre PC y VR, actualiza el texto de la tecla
            bool vr = MostrarSoloEnVR.VisorActivo();
            if (vr != ultimoVR && !npc.Hablando)
            {
                ultimoVR = vr;
                npc.lineas = Validado ? lineasDespues : Con(lineasSinTicket);
            }

            if (Validado)
            {
                if (!listoDespues && !npc.Hablando)
                {
                    npc.lineas = lineasDespues;
                    listoDespues = true;
                }
                return;
            }

            Camera cam = Camera.main;
            if (cam == null) return;

            // ¿Le estás mostrando el celular?
            Vector3 cabezaNPC = transform.position + Vector3.up * (npc.alturaPanel * 0.5f);
            bool mostrando = celular != null && celular.Visible && !EstadoJugador.Bloqueado
                             && (celular.Posicion - cabezaNPC).magnitude < distanciaEscaneo
                             && Vector3.Angle(cam.transform.forward, cabezaNPC - cam.transform.position) < anguloMirada;

            if (mostrando)
            {
                progreso += Time.deltaTime;
                celular.escaneando = true;
                npc.avisoForzado = "Escaneando ticket... " + Mathf.Clamp(Mathf.RoundToInt(progreso / tiempoEscaneo * 100f), 0, 100) + "%";
                if (progreso >= tiempoEscaneo) Validar();
            }
            else
            {
                progreso = Mathf.Max(0f, progreso - Time.deltaTime * 2f);
                if (celular != null) celular.escaneando = false;
                npc.avisoForzado = null;
            }

            // Si intentas pasar sin ticket, te detiene
            if (barrera != null && barrera.enabled && !npc.Hablando && Time.time - ultimoAlto > 8f)
            {
                Vector3 p = cam.transform.position;
                if ((barrera.ClosestPoint(p) - p).magnitude < distanciaAvisoBarrera)
                {
                    ultimoAlto = Time.time;
                    npc.Decir(Con(lineasAlto));
                }
            }
        }

        void Validar()
        {
            Validado = true;
            npc.avisoForzado = null;
            if (celular != null)
            {
                celular.escaneando = false;
                celular.MarcarValidado();
            }
            if (barrera != null) barrera.enabled = false;
            if (pitido != null) audioFuente.PlayOneShot(pitido, 0.6f);
            npc.Decir(lineasValidado);
        }

        string[] Con(string[] lineas)
        {
            string tecla = MostrarSoloEnVR.VisorActivo() ? "X" : "F";
            var r = new string[lineas.Length];
            for (int i = 0; i < lineas.Length; i++) r[i] = lineas[i].Replace("{celular}", tecla);
            return r;
        }

        // "Bip-bip" de lector de tickets, generado por código (no necesita archivo de audio)
        static AudioClip CrearPitido()
        {
            const int frecuencia = 44100;
            int muestras = (int)(frecuencia * 0.32f);
            var datos = new float[muestras];
            for (int i = 0; i < muestras; i++)
            {
                float t = i / (float)frecuencia;
                bool sonando = t < 0.1f || (t > 0.16f && t < 0.3f);
                float tono = t < 0.13f ? 1320f : 1760f;
                float env = sonando ? 0.5f : 0f;
                datos[i] = Mathf.Sin(2f * Mathf.PI * tono * t) * env;
            }
            var clip = AudioClip.Create("Pitido ticket", muestras, 1, frecuencia, false);
            clip.SetData(datos, 0);
            return clip;
        }

        void OnDrawGizmos()
        {
            if (barrera == null || !barrera.enabled) return;
            Gizmos.color = new Color(1f, 0.3f, 0.2f, 0.25f);
            var b = barrera.bounds;
            Gizmos.DrawCube(b.center, b.size);
            Gizmos.color = new Color(1f, 0.3f, 0.2f, 0.9f);
            Gizmos.DrawWireCube(b.center, b.size);
        }
    }
}
