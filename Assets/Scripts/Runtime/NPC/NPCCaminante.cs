using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace SendaVR
{
    /// <summary>
    /// NPC que camina por una ruta (puntos), va y vuelve, y al hablarle muestra un diálogo de solo lectura.
    ///
    /// Cómo usarlo:
    ///  1. Ponle este componente a tu NPC (por ahora un cubo; después un personaje con animaciones).
    ///  2. Crea objetos vacíos a lo largo del camino y arrástralos a "Puntos" en orden.
    ///  3. Escribe las líneas en "Lineas".
    /// O usa el menú Senda/NPC/Crear NPC de prueba, que arma todo.
    ///
    /// Hablar: en PC, míralo de cerca y aprieta E. En VR, míralo y aprieta el gatillo.
    /// Para avanzar el diálogo, el mismo botón.
    /// </summary>
    [DisallowMultipleComponent]
    public class NPCCaminante : MonoBehaviour
    {
        public enum ModoRuta
        {
            [InspectorName("Va y vuelve todo el rato")] IdaYVuelta,
            [InspectorName("Quieto, y se va al terminar de hablar")] IrseDespuesDeHablar
        }

        [Header("Ruta")]
        [Tooltip("Va y vuelve: camina por la ruta todo el rato.\nIrse después de hablar: se queda quieto; cuando terminas de hablarle, recorre la ruta una vez y se va.")]
        public ModoRuta modoRuta = ModoRuta.IdaYVuelta;
        [Tooltip("Puntos del camino, en orden. Sin puntos, el NPC se queda quieto.")]
        public Transform[] puntos;
        [Tooltip("Solo en \"se va al terminar de hablar\": desaparecer al llegar al último punto.")]
        public bool desaparecerAlFinal = true;
        public float velocidad = 1.2f;
        [Tooltip("Qué tan rápido gira en las curvas (grados por segundo).")]
        public float velocidadGiro = 240f;
        [Tooltip("Segundos que espera al llegar a cada extremo antes de devolverse.")]
        public float esperaEnExtremos = 2f;
        [Tooltip("Pegar el NPC al suelo (terreno, rocas...).")]
        public bool pegarAlSuelo = true;
        [Tooltip("Distancia desde el pivote del NPC hasta sus pies. Para un cubo centrado de 1.8 m de alto: 0.9.")]
        public float alturaPies = 0.9f;

        [Header("Diálogo")]
        public string nombre = "Caminante";
        [Tooltip("Lo que dice el aviso: \"Hablar\" para personas, \"Leer\" para un tótem o un cartel, etc.")]
        public string textoAccion = "Hablar";
        [Tooltip("Girarse hacia el jugador mientras habla (desmárcalo para un tótem o un cartel).")]
        public bool mirarAlJugador = true;
        [TextArea(2, 5)]
        public string[] lineas =
        {
            "¡Hola! Qué buen día para caminar por el sendero.",
            "Si sigues este camino llegas al mirador. Desde ahí se ve todo el valle.",
            "Cuidado con las piedras sueltas. ¡Nos vemos!"
        };
        [Tooltip("Letras por segundo.")]
        public float velocidadTexto = 40f;
        [Tooltip("Sonido corto que suena mientras habla (opcional).")]
        public AudioClip sonidoVoz;
        [Range(0f, 1f)] public float volumenVoz = 0.5f;

        [Header("Dónde se muestra el texto")]
        [Tooltip("Solo en PC. Activado: el diálogo sale en la pantalla, como subtítulos.\n" +
                 "Desactivado: sale flotando sobre el NPC. En VR siempre sale flotando sobre el NPC.")]
        public bool textoEnPantalla = true;

        [Header("Interacción")]
        [Tooltip("Desde qué distancia se le puede hablar (metros).")]
        public float distanciaHablar = 3f;
        [Tooltip("Qué tan centrado tiene que estar en tu mirada (grados).")]
        public float anguloMirada = 25f;
        [Tooltip("Altura del panel sobre el pivote del NPC.")]
        public float alturaPanel = 1.4f;

        // ------------------------------------------------------------------ estado

        static readonly List<NPCCaminante> todos = new List<NPCCaminante>();
        static NPCCaminante enfocado;
        static int frameEnfoque = -1;
        static InputAction accionHablar;

        int indice;
        int sentido = 1;
        float esperando;
        bool hablando;
        bool seVa;   // en modo "se va al terminar de hablar": ya está yéndose

        /// <summary>¿Está mostrando un diálogo ahora?</summary>
        public bool Hablando => hablando;

        /// <summary>Si tiene texto, el aviso sobre el NPC muestra esto (y se ve aunque no lo estés mirando).
        /// Lo usa por ejemplo NPCPortero para mostrar "Escaneando...".</summary>
        [System.NonSerialized] public string avisoForzado;

        /// <summary>Hace que el NPC diga estas líneas ahora mismo (las reemplaza en "Lineas").</summary>
        public void Decir(params string[] nuevas)
        {
            if (nuevas == null || nuevas.Length == 0) return;
            lineas = nuevas;
            hablando = false;
            EmpezarDialogo();
            enfocado = this;
        }
        int linea;
        float letras;
        int letrasSonadas;
        AudioSource voz;

        Canvas canvas;
        TextMeshProUGUI textoNombre, textoDialogo, textoPie;
        GameObject panelDialogo, panelAviso;
        TextMeshProUGUI textoAviso;

        void OnEnable()
        {
            todos.Add(this);
            if (accionHablar == null)
            {
                accionHablar = new InputAction("Hablar NPC", InputActionType.Button);
                accionHablar.AddBinding("<Keyboard>/e");
                accionHablar.AddBinding("<XRController>{RightHand}/{TriggerButton}");
                accionHablar.AddBinding("<XRController>{LeftHand}/{TriggerButton}");
            }
            accionHablar.Enable();
        }

        void OnDisable()
        {
            todos.Remove(this);
            if (enfocado == this) enfocado = null;
            if (todos.Count == 0) accionHablar?.Disable();
            TerminarDialogo();
            if (canvas != null) canvas.gameObject.SetActive(false);
        }

        void OnDestroy()
        {
            if (canvas != null) Destroy(canvas.gameObject);
        }

        void Start()
        {
            if (puntos != null && puntos.Length > 0)
                indice = modoRuta == ModoRuta.IdaYVuelta ? PuntoMasCercano() : 0;
            voz = gameObject.AddComponent<AudioSource>();
            voz.playOnAwake = false;
            voz.spatialBlend = 1f;
            voz.minDistance = 1f;
            voz.maxDistance = 15f;
        }

        // ------------------------------------------------------------------ cada frame

        void Update()
        {
            Camera cam = Camera.main;
            ElegirEnfocado(cam);

            bool bloqueado = EstadoJugador.Bloqueado;
            if (!bloqueado && enfocado == this && accionHablar.WasPressedThisFrame())
            {
                if (!hablando) EmpezarDialogo();
                else Avanzar();
            }

            if (hablando)
            {
                // Si te alejas mucho, se corta la conversación
                if (cam == null || (cam.transform.position - transform.position).magnitude > distanciaHablar * 2f)
                    TerminarDialogo(false);
                else
                {
                    if (mirarAlJugador) MirarA(cam.transform.position, Time.deltaTime);
                    EscribirLetras();
                }
            }
            else if (modoRuta == ModoRuta.IdaYVuelta || seVa)
            {
                Caminar(Time.deltaTime);
            }

            ActualizarUI(cam, bloqueado);
        }

        // ------------------------------------------------------------------ caminar

        void Caminar(float dt)
        {
            if (puntos == null || puntos.Length == 0) return;
            if (esperando > 0f) { esperando -= dt; return; }

            Transform objetivo = puntos[indice];
            if (objetivo == null) { SiguientePunto(); return; }

            Vector3 pos = transform.position;
            Vector3 hacia = objetivo.position - pos;
            hacia.y = 0f;
            float distancia = hacia.magnitude;

            if (distancia < 0.15f)
            {
                SiguientePunto();
                return;
            }

            Vector3 dir = hacia / distancia;
            MirarA(pos + dir, dt);

            // Avanza más lento mientras gira mucho (se ve más natural)
            float alineado = Mathf.Clamp01(Vector3.Dot(transform.forward, dir));
            Vector3 nueva = pos + dir * Mathf.Min(distancia, velocidad * Mathf.Lerp(0.3f, 1f, alineado) * dt);
            if (pegarAlSuelo) nueva.y = AlturaSuelo(nueva, pos.y);
            transform.position = nueva;
        }

        void SiguientePunto()
        {
            if (modoRuta == ModoRuta.IrseDespuesDeHablar)
            {
                if (indice + 1 >= puntos.Length) Llegar();
                else indice++;
                return;
            }
            if (puntos.Length == 1) return;
            int siguiente = indice + sentido;
            if (siguiente >= puntos.Length || siguiente < 0)
            {
                sentido = -sentido;
                siguiente = indice + sentido;
                esperando = esperaEnExtremos;
            }
            indice = Mathf.Clamp(siguiente, 0, puntos.Length - 1);
        }

        // Modo "se va": llegó al último punto
        void Llegar()
        {
            seVa = false;
            puntos = new Transform[0];   // se queda quieto donde llegó
            if (desaparecerAlFinal) gameObject.SetActive(false);
        }

        int PuntoMasCercano()
        {
            int mejor = 0;
            float min = float.MaxValue;
            for (int i = 0; i < puntos.Length; i++)
            {
                if (puntos[i] == null) continue;
                float d = (puntos[i].position - transform.position).sqrMagnitude;
                if (d < min) { min = d; mejor = i; }
            }
            return mejor;
        }

        float AlturaSuelo(Vector3 p, float actual)
        {
            var golpes = Physics.RaycastAll(p + Vector3.up * 3f, Vector3.down, 10f, ~0, QueryTriggerInteraction.Ignore);
            float mejor = float.MaxValue;
            float y = actual;
            foreach (var g in golpes)
            {
                if (g.collider.transform.IsChildOf(transform)) continue;
                if (g.distance < mejor) { mejor = g.distance; y = g.point.y + alturaPies; }
            }
            return y;
        }

        void MirarA(Vector3 punto, float dt)
        {
            Vector3 dir = punto - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude < 1e-4f) return;
            Quaternion objetivo = Quaternion.LookRotation(dir.normalized, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, objetivo, velocidadGiro * dt);
        }

        // ------------------------------------------------------------------ a quién estás mirando

        // Una vez por frame se elige el NPC más centrado en tu mirada (si hay varios cerca).
        static void ElegirEnfocado(Camera cam)
        {
            if (frameEnfoque == Time.frameCount) return;
            frameEnfoque = Time.frameCount;

            if (enfocado != null && enfocado.hablando) return;   // mientras hablas, no cambia
            enfocado = null;
            if (cam == null) return;

            Vector3 ojo = cam.transform.position;
            Vector3 mirada = cam.transform.forward;
            float mejor = float.MaxValue;
            foreach (var npc in todos)
            {
                if (npc.seVa) continue;   // ya se está yendo: no se le puede hablar
                Vector3 centro = npc.transform.position + Vector3.up * (npc.alturaPanel * 0.5f);
                Vector3 hacia = centro - ojo;
                float dist = hacia.magnitude;
                if (dist > npc.distanciaHablar) continue;
                float angulo = Vector3.Angle(mirada, hacia);
                if (angulo > npc.anguloMirada && dist > 1.2f) continue;  // muy cerca vale aunque no lo mires
                if (angulo < mejor) { mejor = angulo; enfocado = npc; }
            }
        }

        // ------------------------------------------------------------------ diálogo

        void EmpezarDialogo()
        {
            if (lineas == null || lineas.Length == 0) return;
            hablando = true;
            linea = 0;
            letras = 0f;
            letrasSonadas = 0;
        }

        void Avanzar()
        {
            string actual = lineas[linea];
            if (letras < actual.Length)
            {
                letras = actual.Length;   // si aún está escribiendo, muestra la línea completa
                return;
            }
            linea++;
            letras = 0f;
            letrasSonadas = 0;
            if (linea >= lineas.Length) TerminarDialogo(true);
        }

        // completo = llegó a la última línea (no se cortó porque te alejaste)
        void TerminarDialogo(bool completo = false)
        {
            if (completo && hablando && modoRuta == ModoRuta.IrseDespuesDeHablar && puntos != null && puntos.Length > 0)
                seVa = true;
            hablando = false;
            linea = 0;
            if (panelDialogo != null) panelDialogo.SetActive(false);
        }

        void EscribirLetras()
        {
            if (linea >= lineas.Length) return;
            string actual = lineas[linea];
            letras = Mathf.Min(actual.Length, letras + velocidadTexto * Time.deltaTime);

            int visibles = Mathf.FloorToInt(letras);
            if (sonidoVoz != null && voz != null && visibles - letrasSonadas >= 3)
            {
                letrasSonadas = visibles;
                voz.pitch = Random.Range(0.9f, 1.15f);
                voz.PlayOneShot(sonidoVoz, volumenVoz);
            }
        }

        // ------------------------------------------------------------------ interfaz flotante

        void ActualizarUI(Camera cam, bool bloqueado)
        {
            bool forzado = !string.IsNullOrEmpty(avisoForzado);
            bool mostrarAviso = !hablando && !bloqueado && (enfocado == this || forzado);

            // En PC el texto sale en la pantalla; en VR sigue flotando sobre el NPC
            if (textoEnPantalla && !MostrarSoloEnVR.VisorActivo())
            {
                if (canvas != null) canvas.gameObject.SetActive(false);
                if (!hablando && !mostrarAviso) return;
                string botonP = "E";
                if (hablando && linea < lineas.Length)
                {
                    string actualP = lineas[linea];
                    bool ultimaP = linea == lineas.Length - 1;
                    string pieP = letras < actualP.Length ? "" : ultimaP ? $"[{botonP}] Cerrar" : $"[{botonP}] Siguiente ▸";
                    DialogoPantalla.Enviar(null, nombre, actualP, Mathf.FloorToInt(letras), pieP);
                }
                else if (mostrarAviso)
                {
                    string accion = textoAccion == "Hablar" ? $"Hablar con {nombre}" : textoAccion;
                    string avisoP = forzado ? avisoForzado : $"{accion}  [{botonP}]";
                    DialogoPantalla.Enviar(avisoP, null, null, 0, null);
                }
                return;
            }

            if (!hablando && !mostrarAviso)
            {
                if (canvas != null) canvas.gameObject.SetActive(false);
                return;
            }

            if (canvas == null) Construir();
            canvas.gameObject.SetActive(true);
            panelAviso.SetActive(mostrarAviso);
            panelDialogo.SetActive(hablando);

            bool vr = MostrarSoloEnVR.VisorActivo();
            string boton = vr ? "Gatillo" : "E";
            if (mostrarAviso) textoAviso.text = forzado ? avisoForzado : $"{textoAccion}  [{boton}]";
            if (hablando && linea < lineas.Length)
            {
                textoNombre.text = nombre;
                string actual = lineas[linea];
                textoDialogo.text = actual;
                textoDialogo.maxVisibleCharacters = Mathf.FloorToInt(letras);
                bool ultima = linea == lineas.Length - 1;
                textoPie.text = letras < actual.Length ? "" : ultima ? $"[{boton}] Cerrar" : $"[{boton}] Siguiente ▸";
            }

            // Sobre el NPC, mirando a la cámara
            Transform c = canvas.transform;
            c.position = transform.position + Vector3.up * alturaPanel;
            if (cam != null)
            {
                Vector3 mirada = c.position - cam.transform.position;
                if (mirada.sqrMagnitude > 1e-4f) c.rotation = Quaternion.LookRotation(mirada.normalized, Vector3.up);
            }
        }

        void Construir()
        {
            var go = new GameObject("Dialogo " + nombre);   // suelto en la escena (no hijo), para que la escala del NPC no lo deforme
            canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 150;
            go.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 10f;
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(820f, 320f);
            rt.localScale = Vector3.one * 0.001f;   // 1 unidad = 1 mm → el panel mide 82 cm de ancho

            var encima = new Material(Graphic.defaultGraphicMaterial);
            encima.SetInt("unity_GUIZTestMode", (int)CompareFunction.Always);

            TMP_FontAsset fuente = null;
            var algun = FindAnyObjectByType<TMP_Text>();
            if (algun != null) fuente = algun.font;
            if (fuente == null) fuente = TMP_Settings.defaultFontAsset;

            // Aviso "Hablar [E]"
            panelAviso = Panel(rt, "Aviso", new Vector2(440f, 70f), new Vector2(0f, -100f), new Color(0f, 0f, 0f, 0.65f), encima);
            textoAviso = Texto(panelAviso.transform, fuente, 34f, FontStyles.Bold, TextAlignmentOptions.Center, Vector4.zero);

            // Diálogo
            panelDialogo = Panel(rt, "Dialogo", new Vector2(820f, 300f), Vector2.zero, new Color(0.06f, 0.07f, 0.08f, 0.88f), encima);
            textoNombre = Texto(panelDialogo.transform, fuente, 34f, FontStyles.Bold, TextAlignmentOptions.TopLeft, new Vector4(30f, 20f, 30f, 240f));
            textoNombre.color = new Color(0.98f, 0.82f, 0.38f);
            textoDialogo = Texto(panelDialogo.transform, fuente, 32f, FontStyles.Normal, TextAlignmentOptions.TopLeft, new Vector4(30f, 70f, 30f, 60f));
            textoPie = Texto(panelDialogo.transform, fuente, 24f, FontStyles.Italic, TextAlignmentOptions.BottomRight, new Vector4(30f, 240f, 30f, 18f));
            textoPie.color = new Color(1f, 1f, 1f, 0.7f);

            panelDialogo.SetActive(false);
        }

        static GameObject Panel(RectTransform padre, string nombre, Vector2 tamano, Vector2 pos, Color color, Material mat)
        {
            var img = new GameObject(nombre).AddComponent<Image>();
            img.transform.SetParent(padre, false);
            img.color = color;
            img.material = mat;
            img.raycastTarget = false;
            img.rectTransform.sizeDelta = tamano;
            img.rectTransform.anchoredPosition = pos;
            return img.gameObject;
        }

        // margenes: izquierda, arriba, derecha, abajo
        static TextMeshProUGUI Texto(Transform padre, TMP_FontAsset fuente, float tamano, FontStyles estilo,
                                     TextAlignmentOptions alineacion, Vector4 margenes)
        {
            var t = new GameObject("Texto").AddComponent<TextMeshProUGUI>();
            t.transform.SetParent(padre, false);
            if (fuente != null) t.font = fuente;
            t.fontSize = tamano;
            t.fontStyle = estilo;
            t.alignment = alineacion;
            t.color = Color.white;
            t.raycastTarget = false;
            var r = t.rectTransform;
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = new Vector2(margenes.x, margenes.w);
            r.offsetMax = new Vector2(-margenes.z, -margenes.y);
            t.fontMaterial.SetInt("unity_GUIZTestMode", (int)CompareFunction.Always);
            return t;
        }

        // ------------------------------------------------------------------ ayuda en el editor

        void OnDrawGizmos()
        {
            if (puntos == null) return;
            Gizmos.color = new Color(1f, 0.8f, 0.2f);
            for (int i = 0; i < puntos.Length; i++)
            {
                if (puntos[i] == null) continue;
                Gizmos.DrawSphere(puntos[i].position, 0.2f);
                if (i + 1 < puntos.Length && puntos[i + 1] != null)
                    Gizmos.DrawLine(puntos[i].position, puntos[i + 1].position);
            }
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.3f, 0.8f, 1f, 0.5f);
            Gizmos.DrawWireSphere(transform.position, distanciaHablar);
        }
    }
}
