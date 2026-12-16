using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SendaVR
{
    /// <summary>
    /// Celular con el ticket de entrada (código QR). Lo crea solo NPCPortero en las escenas donde hay portero.
    ///  - PC: tecla F para sacarlo / guardarlo (aparece abajo a la derecha de la vista).
    ///  - VR: botón X (control izquierdo); aparece en la mano izquierda mirando hacia ti.
    /// Para que el portero lo escanee: sácalo, acércate y míralo.
    /// </summary>
    public class CelularTicket : MonoBehaviour
    {
        public static CelularTicket Instancia { get; private set; }

        public static CelularTicket Asegurar()
        {
            if (Instancia != null) return Instancia;
            var go = new GameObject("Celular (ticket)");
            Instancia = go.AddComponent<CelularTicket>();
            return Instancia;
        }

        /// <summary>¿Está fuera y a la vista?</summary>
        public bool Visible => sacado && mezcla > 0.85f;
        /// <summary>Posición de la pantalla en el mundo.</summary>
        public Vector3 Posicion => modelo != null ? modelo.position : transform.position;
        /// <summary>Lo pone el portero mientras lo escanea.</summary>
        [System.NonSerialized] public bool escaneando;

        // Posición del celular. El NPCPortero copia aquí lo que pongas en su Inspector.
        [System.NonSerialized] public Vector3 posicionPC = new Vector3(0.15f, -0.12f, 0.42f);
        [System.NonSerialized] public Vector3 posicionGuardadoPC = new Vector3(0.17f, -0.45f, 0.38f);
        [System.NonSerialized] public Vector3 rotacionPC = new Vector3(6f, -14f, 4f);
        [System.NonSerialized] public Vector3 posicionVR = new Vector3(0f, 0.03f, 0.05f);
        [System.NonSerialized] public float tamano = 1f;

        InputAction accion;
        Transform modelo;
        bool sacado;
        float mezcla;
        bool validado;
        Image fondoEstado;
        TextMeshProUGUI textoEstado;

        void Awake()
        {
            accion = new InputAction("Sacar celular", InputActionType.Button);
            accion.AddBinding("<Keyboard>/f");
            accion.AddBinding("<XRController>{LeftHand}/{PrimaryButton}");
            accion.Enable();
            Construir();
            modelo.gameObject.SetActive(false);
        }

        void OnDestroy()
        {
            accion?.Dispose();
            if (Instancia == this) Instancia = null;
        }

        /// <summary>El portero lo llama cuando el ticket es aceptado.</summary>
        public void MarcarValidado()
        {
            validado = true;
            ActualizarEstado();
        }

        public void Mostrar(bool si) => sacado = si;

        void Update()
        {
            if (!EstadoJugador.Bloqueado && accion.WasPressedThisFrame()) sacado = !sacado;
            mezcla = Mathf.MoveTowards(mezcla, sacado ? 1f : 0f, Time.deltaTime * 4f);
            ActualizarEstado();
        }

        // Después de que se mueven la cámara y los controles
        void LateUpdate()
        {
            Camera cam = Camera.main;
            bool activo = mezcla > 0.001f && cam != null;
            modelo.gameObject.SetActive(activo);
            if (!activo) return;

            float t = Mathf.SmoothStep(0f, 1f, mezcla);
            Transform ojo = cam.transform;
            GameObject mano = MostrarSoloEnVR.VisorActivo() ? GameObject.Find("Control Izquierdo") : null;

            Vector3 pos;
            Quaternion rot;
            if (mano != null)
            {
                // VR: en la mano izquierda, girado hacia tu cara
                Transform m = mano.transform;
                pos = m.TransformPoint(posicionVR);
                Vector3 haciaPantalla = pos - ojo.position;
                rot = Quaternion.LookRotation(haciaPantalla.normalized, m.up);
                modelo.localScale = Vector3.one * (t * tamano);
            }
            else
            {
                // PC: abajo a la derecha de la vista; sube al sacarlo
                pos = ojo.TransformPoint(Vector3.Lerp(posicionGuardadoPC, posicionPC, t));
                rot = ojo.rotation * Quaternion.Euler(rotacionPC);
                modelo.localScale = Vector3.one * tamano;
            }
            modelo.SetPositionAndRotation(pos, rot);
        }

        void ActualizarEstado()
        {
            if (textoEstado == null) return;
            if (validado)
            {
                textoEstado.text = "VALIDADO";
                fondoEstado.color = new Color(0.16f, 0.62f, 0.3f);
            }
            else if (escaneando)
            {
                bool parpadeo = Mathf.Repeat(Time.time * 3f, 1f) < 0.5f;
                textoEstado.text = "Escaneando...";
                fondoEstado.color = parpadeo ? new Color(0.95f, 0.55f, 0.1f) : new Color(0.75f, 0.42f, 0.05f);
            }
            else
            {
                textoEstado.text = "Muestra este código";
                fondoEstado.color = new Color(0.2f, 0.22f, 0.26f);
            }
        }

        // ------------------------------------------------------------------ modelo

        // La pantalla se ve mirando en la dirección +Z del celular (como si lo tuvieras de frente).
        void Construir()
        {
            modelo = new GameObject("Modelo").transform;
            modelo.SetParent(transform, false);

            // Cuerpo
            var cuerpo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cuerpo.name = "Cuerpo";
            Destroy(cuerpo.GetComponent<Collider>());
            cuerpo.transform.SetParent(modelo, false);
            cuerpo.transform.localScale = new Vector3(0.072f, 0.148f, 0.009f);
            cuerpo.transform.localPosition = new Vector3(0f, 0f, 0.0046f);
            var shader = Shader.Find("HDRP/Lit");
            if (shader != null)
            {
                var mat = new Material(shader);
                mat.SetColor("_BaseColor", new Color(0.05f, 0.05f, 0.06f));
                mat.SetFloat("_Smoothness", 0.7f);
                cuerpo.GetComponent<Renderer>().sharedMaterial = mat;
            }

            // Pantalla (canvas pegado a la cara de adelante)
            var go = new GameObject("Pantalla");
            go.transform.SetParent(modelo, false);
            go.transform.localPosition = new Vector3(0f, 0f, -0.0002f);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            go.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 10f;
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(660f, 1380f);
            rt.localScale = Vector3.one * 0.0001f;   // 1 unidad = 0.1 mm → 6.6 x 13.8 cm

            TMP_FontAsset fuente = null;
            var algun = FindAnyObjectByType<TMP_Text>();
            if (algun != null) fuente = algun.font;
            if (fuente == null) fuente = TMP_Settings.defaultFontAsset;

            Imagen(rt, new Vector2(660f, 1380f), Vector2.zero, new Color(0.97f, 0.96f, 0.93f));
            Imagen(rt, new Vector2(660f, 190f), new Vector2(0f, 595f), new Color(0.95f, 0.5f, 0.03f));
            Texto(rt, fuente, "SENDA", 84f, FontStyles.Bold, Color.white, new Vector2(600f, 120f), new Vector2(0f, 610f));
            Texto(rt, fuente, "Ticket de entrada", 46f, FontStyles.Bold, new Color(0.15f, 0.15f, 0.17f), new Vector2(600f, 80f), new Vector2(0f, 420f));
            Texto(rt, fuente, "Sendero de precordillera\nVálido para 1 persona", 34f, FontStyles.Normal, new Color(0.3f, 0.3f, 0.33f), new Vector2(600f, 110f), new Vector2(0f, 330f));

            // Código QR (de mentira, pero se ve como uno)
            var qr = new GameObject("QR").AddComponent<RawImage>();
            qr.transform.SetParent(rt, false);
            qr.texture = CrearQR(29, 1234);
            qr.rectTransform.sizeDelta = new Vector2(460f, 460f);
            qr.rectTransform.anchoredPosition = new Vector2(0f, 20f);

            Texto(rt, fuente, "N° 0042-SND", 30f, FontStyles.Normal, new Color(0.35f, 0.35f, 0.38f), new Vector2(600f, 50f), new Vector2(0f, -240f));

            fondoEstado = Imagen(rt, new Vector2(560f, 130f), new Vector2(0f, -400f), new Color(0.2f, 0.22f, 0.26f));
            textoEstado = Texto(rt, fuente, "", 44f, FontStyles.Bold, Color.white, new Vector2(540f, 120f), new Vector2(0f, -400f));
            Texto(rt, fuente, "PC: F   ·   VR: X", 26f, FontStyles.Italic, new Color(0.45f, 0.45f, 0.48f), new Vector2(600f, 50f), new Vector2(0f, -600f));
        }

        static Image Imagen(RectTransform padre, Vector2 tamano, Vector2 pos, Color color)
        {
            var img = new GameObject("Imagen").AddComponent<Image>();
            img.transform.SetParent(padre, false);
            img.color = color;
            img.raycastTarget = false;
            img.rectTransform.sizeDelta = tamano;
            img.rectTransform.anchoredPosition = pos;
            return img;
        }

        static TextMeshProUGUI Texto(RectTransform padre, TMP_FontAsset fuente, string texto, float tamano, FontStyles estilo,
                                     Color color, Vector2 caja, Vector2 pos)
        {
            var t = new GameObject("Texto").AddComponent<TextMeshProUGUI>();
            t.transform.SetParent(padre, false);
            if (fuente != null) t.font = fuente;
            t.text = texto;
            t.fontSize = tamano;
            t.fontStyle = estilo;
            t.color = color;
            t.alignment = TextAlignmentOptions.Center;
            t.raycastTarget = false;
            t.rectTransform.sizeDelta = caja;
            t.rectTransform.anchoredPosition = pos;
            return t;
        }

        // Cuadrícula con los tres cuadros de las esquinas, como un QR de verdad
        static Texture2D CrearQR(int n, int semilla)
        {
            var tex = new Texture2D(n + 2, n + 2, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var rnd = new System.Random(semilla);
            var negro = new Color32(20, 20, 24, 255);
            var blanco = new Color32(255, 255, 255, 255);
            for (int y = 0; y < n + 2; y++)
                for (int x = 0; x < n + 2; x++)
                {
                    bool borde = x == 0 || y == 0 || x == n + 1 || y == n + 1;
                    int cx = x - 1, cy = y - 1;
                    bool lleno = !borde && rnd.NextDouble() < 0.5;
                    if (!borde)
                    {
                        if (Esquina(cx, cy, 0, 0, out bool e1)) lleno = e1;
                        else if (Esquina(cx, cy, n - 7, 0, out bool e2)) lleno = e2;
                        else if (Esquina(cx, cy, 0, n - 7, out bool e3)) lleno = e3;
                    }
                    tex.SetPixel(x, y, lleno ? negro : blanco);
                }
            tex.Apply();
            return tex;
        }

        static bool Esquina(int x, int y, int ox, int oy, out bool lleno)
        {
            lleno = false;
            int dx = x - ox, dy = y - oy;
            if (dx < -1 || dy < -1 || dx > 7 || dy > 7) return false;
            if (dx == -1 || dy == -1 || dx == 7 || dy == 7) { lleno = false; return true; }   // margen blanco
            int d = Mathf.Max(Mathf.Abs(dx - 3), Mathf.Abs(dy - 3));
            lleno = d != 2;   // anillo negro, anillo blanco, centro negro
            return true;
        }
    }
}
