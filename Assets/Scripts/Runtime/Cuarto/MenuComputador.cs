using System.Collections;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace SendaVR
{
    /// <summary>
    /// Menú del computador del cuarto (diseño de Figma "Menú"), dibujado en la pantalla del monitor.
    ///   • Clic en el computador: la cámara se acerca y queda centrada frente a la pantalla
    ///     (se ve también el escritorio alrededor). El jugador no camina: solo mueve un poco la cabeza.
    ///   • El punto del centro es el puntero: apuntas a un botón de la pantalla y haces clic.
    ///   • Esc: la cámara vuelve atrás y el jugador queda libre otra vez.
    ///   • Menú principal: Empezar / Ajustes / Créditos.  Elegir sendero: carrusel de parques
    ///     (solo Aguas de Ramón disponible; los demás dicen "Próximamente disponible").
    /// Va en el Canvas "Menu computador" (lo crea Senda.vr > Cuarto > Agregar menú del computador).
    /// </summary>
    public class MenuComputador : MonoBehaviour
    {
        public static MenuComputador Instancia { get; private set; }
        /// <summary>True mientras el jugador está frente a la pantalla y puede usarla.</summary>
        public static bool EnUsoAhora => Instancia != null && Instancia.enUso;

        [System.Serializable]
        public class Parque
        {
            public string nombre;
            [TextArea(2, 5)] public string descripcion;
            [TextArea(2, 4)] public string datos;
            public Sprite fondo;
            public Color colorBoton = Color.gray;
            public bool disponible;
            [Tooltip("Escena del sendero (debe estar en Build Profiles > Scene List).")]
            public string escena;
        }

        [Header("General")]
        public Computador computador;
        public CanvasGroup grupo;
        public CanvasGroup pantallaInicio;
        public CanvasGroup pantallaParques;
        public Image fundidoNegro;

        [Header("Menú principal")]
        public Button botonEmpezar;
        public Button botonAjustes;
        public Button botonCreditos;
        public CanvasGroup avisoInicio;
        public TextMeshProUGUI textoAvisoInicio;

        [Header("Elegir sendero")]
        public Parque[] parques;
        public Image fondoA;
        public Image fondoB;
        public CanvasGroup grupoTexto;
        public TextMeshProUGUI textoNombre;
        public TextMeshProUGUI textoDescripcion;
        public TextMeshProUGUI textoDatos;
        public Button botonEmpezarSendero;
        public Button botonVolver;
        public RectTransform[] tarjetas;      // una por parque, mismo orden
        public Image[] puntos;
        public CanvasGroup avisoParques;
        public TextMeshProUGUI textoAvisoParques;

        [Header("Acercamiento")]
        public float duracionZoom = 0.8f;
        [Tooltip("Qué parte del ancho de la vista ocupa la pantalla al acercarse (0,45 = se ve el escritorio alrededor).")]
        [Range(0.2f, 1f)] public float relleno = 0.7f;
        [Tooltip("Distancia mínima entre la cámara y la pantalla (metros).")]
        public float distanciaMinima = 0.3f;
        [Tooltip("Cuánto se puede girar la cabeza con el mouse frente a la pantalla, en grados.")]
        public float giroMaxHorizontal = 35f, giroMaxVertical = 22f;
        public float sensibilidadMouse = 0.1f;
        [Tooltip("Opcional: punto exacto donde queda la cámara (mirando a la pantalla). Vacío = se calcula solo.")]
        public Transform puntoZoom;
        [HideInInspector] public Sprite spritePuntero;

        // Posiciones del carrusel (Figma, frame 1920x1080, borde inferior en y = 898)
        const float XActiva = 1000f, XPrimera = 1420f, PasoX = 332f, Base = 898f;
        static readonly Vector2 TamActiva = new Vector2(380f, 450f), TamChica = new Vector2(292f, 346f);

        bool enUso, ocupado;
        Vector3 camPosLocal;
        Quaternion camRotLocal, giroBase;
        float giroX, giroY;
        Transform rigVR;
        Vector3 rigPosAntes;
        int actual;
        Camera cam;
        PunteroMirada puntero;
        InputAction atras, salir, izquierda, derecha;
        Coroutine rutinaCarrusel, rutinaAvisoInicio, rutinaAvisoParques, rutinaFondo;
        bool fondoAMostrando = true;

        void Awake()
        {
            Instancia = this;

            atras = new InputAction("Atras", InputActionType.Button);
            atras.AddBinding("<Keyboard>/backspace");
            salir = new InputAction("Salir", InputActionType.Button);
            salir.AddBinding("<Keyboard>/escape");
            salir.AddBinding("<Gamepad>/buttonEast");
            salir.AddBinding("<XRController>{RightHand}/{SecondaryButton}");
            izquierda = new InputAction("Izquierda", InputActionType.Button);
            izquierda.AddBinding("<Keyboard>/leftArrow");
            izquierda.AddBinding("<Keyboard>/a");
            derecha = new InputAction("Derecha", InputActionType.Button);
            derecha.AddBinding("<Keyboard>/rightArrow");
            derecha.AddBinding("<Keyboard>/d");

            if (botonEmpezar != null) botonEmpezar.onClick.AddListener(() => StartCoroutine(CambiarPantalla(pantallaInicio, pantallaParques)));
            if (botonAjustes != null) botonAjustes.onClick.AddListener(() => AvisoInicio("Próximamente disponible"));
            if (botonCreditos != null) botonCreditos.onClick.AddListener(() => AvisoInicio("Próximamente disponible"));
            if (botonVolver != null) botonVolver.onClick.AddListener(() => StartCoroutine(CambiarPantalla(pantallaParques, pantallaInicio)));
            if (botonEmpezarSendero != null) botonEmpezarSendero.onClick.AddListener(EmpezarSendero);
            for (int i = 0; i < tarjetas.Length; i++)
            {
                int k = i;
                var b = tarjetas[i].GetComponent<Button>();
                if (b != null) b.onClick.AddListener(() => IrAParque(k));
            }
            for (int i = 0; i < puntos.Length; i++)
            {
                int k = i;
                var b = puntos[i].GetComponent<Button>();
                if (b != null) b.onClick.AddListener(() => IrAParque(k));
            }

            // El menú se ve siempre en la pantalla del computador; solo se puede usar al acercarse
            if (grupo != null) { grupo.alpha = 1f; grupo.interactable = false; grupo.blocksRaycasts = false; }
            Mostrar(pantallaInicio, true);
            Mostrar(pantallaParques, false);
            var canvas = GetComponent<Canvas>();
            if (canvas != null && canvas.renderMode == RenderMode.WorldSpace && canvas.worldCamera == null) canvas.worldCamera = Camera.main;
            Ocultar(avisoInicio);
            Ocultar(avisoParques);
            if (parques != null && parques.Length > 0 && tarjetas != null && tarjetas.Length == parques.Length) ElegirSinAnimar(0);
            if (fundidoNegro != null) { fundidoNegro.color = new Color(0, 0, 0, 0); fundidoNegro.raycastTarget = false; }
        }

        void OnEnable() { atras.Enable(); salir.Enable(); izquierda.Enable(); derecha.Enable(); }
        void OnDisable() { atras.Disable(); salir.Disable(); izquierda.Disable(); derecha.Disable(); }
        void OnDestroy() { if (Instancia == this) Instancia = null; }

        static void Ocultar(CanvasGroup g)
        {
            if (g == null) return;
            g.alpha = 0f;
            g.interactable = false;
            g.blocksRaycasts = false;
        }

        static void Mostrar(CanvasGroup g, bool si)
        {
            if (g == null) return;
            g.alpha = si ? 1f : 0f;
            g.interactable = si;
            g.blocksRaycasts = si;
        }

        // ------------------------------------------------------------------ abrir / cerrar

        /// <summary>Clic en el computador: la cámara se acerca a la pantalla.</summary>
        public void Abrir()
        {
            if (enUso || ocupado) return;
            StartCoroutine(RutinaAbrir());
        }

        IEnumerator RutinaAbrir()
        {
            cam = Camera.main;
            if (cam == null) yield break;
            ocupado = true;
            enUso = true;
            EstadoJugador.AbrirVentana();        // el jugador no camina mientras usa el computador
            EstadoJugador.CursorPropio = true;   // el mouse sigue capturado (mueve la cabeza)
            var canvas = GetComponent<Canvas>();
            if (canvas != null) canvas.worldCamera = cam;

            CalcularDestino(out var destino, out var giro);
            if (!EstadoJugador.EnVR)
            {
                camPosLocal = cam.transform.localPosition;
                camRotLocal = cam.transform.localRotation;
                Vector3 desde = cam.transform.position;
                Quaternion giroDesde = cam.transform.rotation;
                for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / duracionZoom)
                {
                    float e = SendaEstilo.EaseInOutCubic(Mathf.Clamp01(t));
                    cam.transform.SetPositionAndRotation(Vector3.Lerp(desde, destino, e), Quaternion.Slerp(giroDesde, giro, e));
                    yield return null;
                }
                cam.transform.SetPositionAndRotation(destino, giro);
                giroBase = giro;
                giroX = giroY = 0f;
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
                ActivarPuntero(true);
            }
            else
            {
                // VR: el jugador aparece frente a la pantalla de un salto (moverse suave marea)
                var cc = cam.GetComponentInParent<CharacterController>();
                rigVR = cc != null ? cc.transform : cam.transform.root;
                rigPosAntes = rigVR.position;
                Vector3 mover = destino - cam.transform.position;
                mover.y = 0f;
                if (cc != null) cc.enabled = false;
                rigVR.position += mover;
                if (cc != null) cc.enabled = true;
            }
            grupo.interactable = true;
            grupo.blocksRaycasts = true;
            ocupado = false;
        }

        /// <summary>Esc: la cámara vuelve a la cabeza del jugador.</summary>
        public void Cerrar()
        {
            if (!enUso || ocupado) return;
            StartCoroutine(RutinaCerrar());
        }

        IEnumerator RutinaCerrar()
        {
            ocupado = true;
            grupo.interactable = false;
            grupo.blocksRaycasts = false;
            ActivarPuntero(false);
            if (!EstadoJugador.EnVR && cam != null)
            {
                Vector3 desde = cam.transform.position;
                Quaternion giroDesde = cam.transform.rotation;
                var padre = cam.transform.parent;
                for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / (duracionZoom * 0.8f))
                {
                    float e = SendaEstilo.EaseInOutCubic(Mathf.Clamp01(t));
                    Vector3 hasta = padre != null ? padre.TransformPoint(camPosLocal) : camPosLocal;
                    Quaternion giroHasta = padre != null ? padre.rotation * camRotLocal : camRotLocal;
                    cam.transform.SetPositionAndRotation(Vector3.Lerp(desde, hasta, e), Quaternion.Slerp(giroDesde, giroHasta, e));
                    yield return null;
                }
                cam.transform.localPosition = camPosLocal;
                cam.transform.localRotation = camRotLocal;
            }
            else if (rigVR != null)
            {
                var cc = rigVR.GetComponent<CharacterController>();
                if (cc != null) cc.enabled = false;
                rigVR.position = rigPosAntes;
                if (cc != null) cc.enabled = true;
            }
            // la pantalla vuelve al menú principal
            Mostrar(pantallaInicio, true);
            Mostrar(pantallaParques, false);
            enUso = false;
            ocupado = false;
            EstadoJugador.CursorPropio = false;
            EstadoJugador.CerrarVentana();       // el mouse vuelve a quedar capturado para mirar
        }

        /// <summary>Dónde queda la cámara: centrada frente a la pantalla, con el escritorio alrededor.</summary>
        void CalcularDestino(out Vector3 pos, out Quaternion giro)
        {
            if (puntoZoom != null)
            {
                pos = puntoZoom.position;
                giro = puntoZoom.rotation;
                return;
            }
            var rt = (RectTransform)transform;
            var esquinas = new Vector3[4];
            rt.GetWorldCorners(esquinas);          // 0 abajo-izq, 1 arriba-izq, 2 arriba-der, 3 abajo-der
            float ancho = Vector3.Distance(esquinas[0], esquinas[3]);
            float alto = Vector3.Distance(esquinas[0], esquinas[1]);
            Vector3 centro = (esquinas[0] + esquinas[2]) / 2f;
            Vector3 adentro = transform.forward;   // el canvas mira hacia adentro del monitor
            float vfov = cam.fieldOfView * Mathf.Deg2Rad;
            float hfov = 2f * Mathf.Atan(Mathf.Tan(vfov / 2f) * cam.aspect);
            float d = Mathf.Max((ancho / 2f) / (Mathf.Tan(hfov / 2f) * relleno), (alto / 2f) / (Mathf.Tan(vfov / 2f) * relleno));
            d = Mathf.Max(d, distanciaMinima);
            pos = centro - adentro * d;
            giro = Quaternion.LookRotation(adentro, transform.up);
        }

        void Update()
        {
            if (!enUso || ocupado) return;

            if (salir.WasPressedThisFrame()) { Cerrar(); return; }

            // mover un poco la cabeza con el mouse
            if (!EstadoJugador.EnVR && cam != null && Mouse.current != null)
            {
                if (Cursor.lockState != CursorLockMode.Locked && Mouse.current.leftButton.wasPressedThisFrame)
                {
                    Cursor.lockState = CursorLockMode.Locked;
                    Cursor.visible = false;
                }
                if (Cursor.lockState == CursorLockMode.Locked)
                {
                    var d = Mouse.current.delta.ReadValue() * sensibilidadMouse;
                    giroY = Mathf.Clamp(giroY + d.x, -giroMaxHorizontal, giroMaxHorizontal);
                    giroX = Mathf.Clamp(giroX - d.y, -giroMaxVertical, giroMaxVertical);
                    cam.transform.rotation = giroBase * Quaternion.Euler(giroX, giroY, 0f);
                }
            }

            bool enParques = pantallaParques != null && pantallaParques.alpha > 0.5f;
            if (enParques && atras.WasPressedThisFrame()) StartCoroutine(CambiarPantalla(pantallaParques, pantallaInicio));
            else if (enParques && izquierda.WasPressedThisFrame()) IrAParque((actual - 1 + parques.Length) % parques.Length);
            else if (enParques && derecha.WasPressedThisFrame()) IrAParque((actual + 1) % parques.Length);
        }

        void ActivarPuntero(bool si)
        {
            if (si && puntero == null)
            {
                puntero = gameObject.AddComponent<PunteroMirada>();
                puntero.camara = cam;
                puntero.spritePunto = spritePuntero;
                puntero.manejarCursor = false;   // el mouse lo maneja este menú (queda capturado)
                puntero.mostrarPunto = true;
                puntero.segundosAyuda = 5f;
                puntero.ayuda = "Mueve el mouse para mirar  ·  Apunta con el punto y haz clic  ·  Esc para salir";
                return;
            }
            if (puntero != null) puntero.enabled = si;
        }

        IEnumerator CambiarPantalla(CanvasGroup desde, CanvasGroup hacia)
        {
            if (ocupado) yield break;
            ocupado = true;
            desde.interactable = false;
            desde.blocksRaycasts = false;
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.3f)
            {
                desde.alpha = 1f - t;
                hacia.alpha = t;
                yield return null;
            }
            Mostrar(desde, false);
            Mostrar(hacia, true);
            ocupado = false;
        }

        // ------------------------------------------------------------------ carrusel

        void ElegirSinAnimar(int k)
        {
            actual = k;
            for (int i = 0; i < tarjetas.Length; i++)
            {
                int rel = Rel(i, k);
                tarjetas[i].anchoredPosition = new Vector2(XDe(rel), -Base);
                tarjetas[i].sizeDelta = TamDe(rel);
                AlfaMarco(tarjetas[i], rel == 0 ? 1f : 0f);
                var g = tarjetas[i].GetComponent<CanvasGroup>();
                if (g != null) g.alpha = 1f;
            }
            if (fondoA != null) { fondoA.sprite = parques[k].fondo; fondoA.color = Color.white; }
            if (fondoB != null) fondoB.color = new Color(1, 1, 1, 0);
            fondoAMostrando = true;
            AplicarTextos(k);
            if (grupoTexto != null) grupoTexto.alpha = 1f;
            Ocultar(avisoParques);
        }

        int Rel(int i, int k) => (i - k + tarjetas.Length) % tarjetas.Length;
        static float XDe(int rel) => rel == 0 ? XActiva : XPrimera + (rel - 1) * PasoX;
        static Vector2 TamDe(int rel) => rel == 0 ? TamActiva : TamChica;

        static void AlfaMarco(RectTransform tarjeta, float a)
        {
            var marco = tarjeta.Find("Marco");
            if (marco == null) return;
            var img = marco.GetComponent<Image>();
            if (img != null) img.color = new Color(1f, 1f, 1f, a);
        }

        void AplicarTextos(int k)
        {
            var p = parques[k];
            if (textoNombre != null) textoNombre.text = p.nombre.ToUpperInvariant();
            if (textoDescripcion != null) textoDescripcion.text = p.descripcion;
            if (textoDatos != null) textoDatos.text = p.datos;
            for (int i = 0; i < puntos.Length; i++)
                if (puntos[i] != null) puntos[i].color = i == k ? new Color(0.95f, 0.95f, 0.95f) : new Color(0.48f, 0.48f, 0.48f);
            if (botonEmpezarSendero != null)
            {
                var anim = botonEmpezarSendero.GetComponent<BotonAnimado>();
                if (anim != null)
                {
                    anim.colorNormal = p.colorBoton;
                    anim.colorHover = Color.Lerp(p.colorBoton, Color.white, 0.15f);
                }
                var img = botonEmpezarSendero.GetComponent<Image>();
                if (img != null) img.color = p.colorBoton;
            }
        }

        public void IrAParque(int k)
        {
            if (k == actual || parques == null || k < 0 || k >= parques.Length) return;
            if (rutinaCarrusel != null) StopCoroutine(rutinaCarrusel);
            rutinaCarrusel = StartCoroutine(AnimarCarrusel(actual, k));
            actual = k;
        }

        IEnumerator AnimarCarrusel(int antes, int despues)
        {
            Ocultar(avisoParques);
            int n = tarjetas.Length;
            var x0 = new float[n]; var t0 = new Vector2[n]; var x1 = new float[n]; var t1 = new Vector2[n];
            var salta = new bool[n]; var m0 = new float[n]; var m1 = new float[n];
            for (int i = 0; i < n; i++)
            {
                x0[i] = tarjetas[i].anchoredPosition.x;
                t0[i] = tarjetas[i].sizeDelta;
                int rel = Rel(i, despues);
                x1[i] = XDe(rel);
                t1[i] = TamDe(rel);
                salta[i] = x1[i] > x0[i] + 1f;   // la que vuelve al final de la fila: sale por la izquierda y reaparece a la derecha
                var marco = tarjetas[i].Find("Marco");
                m0[i] = marco != null ? marco.GetComponent<Image>().color.a : 0f;
                m1[i] = rel == 0 ? 1f : 0f;
            }

            // fondo con fundido cruzado
            if (rutinaFondo != null) StopCoroutine(rutinaFondo);
            rutinaFondo = StartCoroutine(CambiarFondo(parques[despues].fondo));

            const float dur = 0.55f;
            bool textoCambiado = false;
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / dur)
            {
                float e = SendaEstilo.EaseInOutCubic(Mathf.Clamp01(t));
                for (int i = 0; i < n; i++)
                {
                    var g = tarjetas[i].GetComponent<CanvasGroup>();
                    if (salta[i])
                    {
                        if (e < 0.5f)
                        {
                            float k = e / 0.5f;
                            tarjetas[i].anchoredPosition = new Vector2(Mathf.Lerp(x0[i], x0[i] - 260f, k), -Base);
                            if (g != null) g.alpha = 1f - k;
                        }
                        else
                        {
                            float k = (e - 0.5f) / 0.5f;
                            tarjetas[i].sizeDelta = t1[i];
                            tarjetas[i].anchoredPosition = new Vector2(Mathf.Lerp(x1[i] + 200f, x1[i], k), -Base);
                            if (g != null) g.alpha = k;
                        }
                    }
                    else
                    {
                        tarjetas[i].anchoredPosition = new Vector2(Mathf.Lerp(x0[i], x1[i], e), -Base);
                        tarjetas[i].sizeDelta = Vector2.Lerp(t0[i], t1[i], e);
                    }
                    AlfaMarco(tarjetas[i], Mathf.Lerp(m0[i], m1[i], e));
                }
                // texto: se apaga, cambia y vuelve
                if (grupoTexto != null) grupoTexto.alpha = Mathf.Abs(1f - 2f * e);
                if (!textoCambiado && e >= 0.5f) { AplicarTextos(despues); textoCambiado = true; }
                yield return null;
            }
            for (int i = 0; i < n; i++)
            {
                tarjetas[i].anchoredPosition = new Vector2(x1[i], -Base);
                tarjetas[i].sizeDelta = t1[i];
                AlfaMarco(tarjetas[i], m1[i]);
                var g = tarjetas[i].GetComponent<CanvasGroup>();
                if (g != null) g.alpha = 1f;
            }
            if (!textoCambiado) AplicarTextos(despues);
            if (grupoTexto != null) grupoTexto.alpha = 1f;
            rutinaCarrusel = null;
        }

        IEnumerator CambiarFondo(Sprite nuevo)
        {
            var entra = fondoAMostrando ? fondoB : fondoA;
            var sale = fondoAMostrando ? fondoA : fondoB;
            if (entra == null || sale == null) yield break;
            entra.sprite = nuevo;
            entra.transform.SetAsLastSibling();   // los dos fondos están solos en "Fondos": el nuevo queda encima
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.5f)
            {
                entra.color = new Color(1, 1, 1, t);
                yield return null;
            }
            entra.color = Color.white;
            sale.color = new Color(1, 1, 1, 0);
            fondoAMostrando = !fondoAMostrando;
            rutinaFondo = null;
        }

        // ------------------------------------------------------------------ empezar

        void EmpezarSendero()
        {
            var p = parques[actual];
            if (!p.disponible)
            {
                SonidoBotones.ReproducirError();
                AvisoParques("Próximamente disponible");
                return;
            }
            var inv = Inventario.Instancia;
            if (inv != null && !inv.Completo)
            {
                SonidoBotones.ReproducirError();
                AvisoParques("Antes de salir prepara tu equipo. Te falta: " +
                             string.Join(", ", inv.Faltantes.Select(TextosObjetos.Nombre)));
                return;
            }
            string escena = !string.IsNullOrEmpty(p.escena) ? p.escena : (computador != null ? computador.escenaSendero : "");
            if (string.IsNullOrEmpty(escena) || !Application.CanStreamedLevelBeLoaded(escena))
            {
                SonidoBotones.ReproducirError();
                AvisoParques("La escena '" + escena + "' no está en Build Profiles > Scene List.");
                return;
            }
            StartCoroutine(IrAlSendero(escena));
        }

        IEnumerator IrAlSendero(string escena)
        {
            ocupado = true;
            grupo.interactable = false;
            var carga = SceneManager.LoadSceneAsync(escena);
            carga.allowSceneActivation = false;
            if (puntero != null) puntero.enabled = false;
            // fundido a negro de toda la vista (el canvas del menú está solo en la pantalla del computador)
            var fundido = new GameObject("Fundido al sendero", typeof(Canvas));
            var cf = fundido.GetComponent<Canvas>();
            cf.renderMode = RenderMode.ScreenSpaceOverlay;
            cf.sortingOrder = 999;
            var negro = new GameObject("Negro", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            negro.transform.SetParent(fundido.transform, false);
            var nrt = negro.rectTransform;
            nrt.anchorMin = Vector2.zero; nrt.anchorMax = Vector2.one; nrt.offsetMin = nrt.offsetMax = Vector2.zero;
            negro.raycastTarget = false;
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.8f)
            {
                negro.color = new Color(0, 0, 0, t);
                yield return null;
            }
            negro.color = Color.black;
            while (carga.progress < 0.9f) yield return null;
            enUso = false;
            EstadoJugador.CursorPropio = false;
            EstadoJugador.CerrarVentana();   // si no, el jugador del sendero quedaría bloqueado
            carga.allowSceneActivation = true;
        }

        // ------------------------------------------------------------------ avisos

        void AvisoInicio(string texto)
        {
            if (textoAvisoInicio != null) textoAvisoInicio.text = texto;
            if (rutinaAvisoInicio != null) StopCoroutine(rutinaAvisoInicio);
            rutinaAvisoInicio = StartCoroutine(MostrarAviso(avisoInicio));
        }

        void AvisoParques(string texto)
        {
            if (textoAvisoParques != null) textoAvisoParques.text = texto;
            if (rutinaAvisoParques != null) StopCoroutine(rutinaAvisoParques);
            rutinaAvisoParques = StartCoroutine(MostrarAviso(avisoParques));
        }

        static IEnumerator MostrarAviso(CanvasGroup g)
        {
            if (g == null) yield break;
            var rt = (RectTransform)g.transform;
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.2f)
            {
                g.alpha = t;
                rt.localScale = Vector3.one * Mathf.Lerp(0.9f, 1f, SendaEstilo.EaseOutCubic(t));
                yield return null;
            }
            g.alpha = 1f;
            rt.localScale = Vector3.one;
            yield return new WaitForSecondsRealtime(2.4f);
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.35f)
            {
                g.alpha = 1f - t;
                yield return null;
            }
            g.alpha = 0f;
        }
    }
}
