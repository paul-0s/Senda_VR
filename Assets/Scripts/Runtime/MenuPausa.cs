using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR;
using CommonUsages = UnityEngine.XR.CommonUsages;

namespace SendaVR
{
    /// <summary>
    /// Menú de pausa del sendero. Se abre y cierra con Escape (en VR, con el botón de menú del control).
    /// Permite seguir, volver a la habitación (con el equipo ya guardado), volver al inicio o salir.
    /// Se crea solo al cargar la escena del sendero: no hay que agregarlo a ninguna escena.
    /// </summary>
    public class MenuPausa : MonoBehaviour
    {
        /// <summary>Escenas donde existe el menú de pausa (la del sendero).</summary>
        public static readonly string[] EscenasConPausa = { "OutdoorsScene" };
        public const string EscenaCuarto = "Cuarto";
        public static readonly string[] EscenasInicio = { "Inicio360", "Logo360" };

        public static bool Abierto { get; private set; }

        static TMP_FontAsset fuente;

        Canvas canvas;
        CanvasAdaptable adaptable;
        GameObject raiz;
        TextMeshProUGUI subtitulo;
        readonly List<Button> botones = new List<Button>();
        float escalaTiempoAntes = 1f;
        bool cargando;

        // VR
        bool menuAntes, gatilloAntes, ejeAntes;
        int seleccion;

        // ------------------------------------------------------------------ instalación automática

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Arrancar()
        {
            SceneManager.sceneLoaded -= AlCargar;
            SceneManager.sceneLoaded += AlCargar;
            Revisar(SceneManager.GetActiveScene());
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reiniciar() { Abierto = false; }

        static void AlCargar(Scene s, LoadSceneMode m) => Revisar(s);

        static void Revisar(Scene s)
        {
            GuardarFuente();
            if (System.Array.IndexOf(EscenasConPausa, s.name) < 0) return;
            if (FindAnyObjectByType<MenuPausa>() != null) return;
            new GameObject("Menú de pausa (Esc)").AddComponent<MenuPausa>();
        }

        /// <summary>Usa la misma fuente del resto de la experiencia (Nunito), si está cargada.</summary>
        static void GuardarFuente()
        {
            if (fuente != null && fuente.name.Contains("Nunito")) return;
            foreach (var t in FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (t.font == null) continue;
                if (fuente == null || t.font.name.Contains("Nunito")) fuente = t.font;
                if (fuente.name.Contains("Nunito")) return;
            }
            if (fuente == null) fuente = TMP_Settings.defaultFontAsset;
        }

        // ------------------------------------------------------------------ interfaz

        void Start()
        {
            AsegurarEventSystem();
            Construir();
            raiz.SetActive(false);
        }

        void Construir()
        {
            canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 500;
            var escalador = gameObject.AddComponent<CanvasScaler>();
            escalador.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            escalador.referenceResolution = new Vector2(1920f, 1080f);
            escalador.matchWidthOrHeight = 0.5f;
            gameObject.AddComponent<GraphicRaycaster>();

            raiz = new GameObject("Contenido", typeof(RectTransform));
            raiz.transform.SetParent(transform, false);
            Estirar((RectTransform)raiz.transform);

            // Oscurecido de fondo (solo PC)
            var velo = Imagen("Velo", raiz.transform, SendaEstilo.Velo);
            Estirar(velo.rectTransform);

            // Tarjeta central
            var tarjeta = Imagen("Tarjeta", raiz.transform, SendaEstilo.Panel);
            var rt = tarjeta.rectTransform;
            rt.sizeDelta = new Vector2(760f, 700f);
            var vertical = tarjeta.gameObject.AddComponent<VerticalLayoutGroup>();
            vertical.padding = new RectOffset(64, 64, 56, 48);
            vertical.spacing = 18f;
            vertical.childAlignment = TextAnchor.UpperCenter;
            vertical.childControlWidth = true; vertical.childControlHeight = true;
            vertical.childForceExpandWidth = true; vertical.childForceExpandHeight = false;

            Texto("Título", tarjeta.transform, "Pausa", SendaEstilo.TamTitulo, FontStyles.Bold, SendaEstilo.Blanco, 64f);
            subtitulo = Texto("Subtítulo", tarjeta.transform, "El sendero te espera. ¿Qué quieres hacer?",
                              SendaEstilo.TamSubtitulo, FontStyles.Normal, SendaEstilo.TextoSuave, 64f);
            Espacio(tarjeta.transform, 8f);

            botones.Add(Boton(tarjeta.transform, "Continuar el recorrido", SendaEstilo.Naranja, Cerrar));
            if (Application.CanStreamedLevelBeLoaded(EscenaCuarto))
                botones.Add(Boton(tarjeta.transform, "Volver a la habitación", SendaEstilo.Azul, VolverAlCuarto));
            string inicio = EscenaInicio();
            if (inicio != null)
                botones.Add(Boton(tarjeta.transform, "Volver al inicio", SendaEstilo.Gris, () => Ir(inicio)));
            botones.Add(Boton(tarjeta.transform, "Salir del juego", SendaEstilo.Gris, Salir));

            Espacio(tarjeta.transform, 4f);
            Texto("Ayuda", tarjeta.transform,
                  EstadoJugador.EnVR ? "Stick: elegir  ·  Gatillo: aceptar  ·  Botón de menú: continuar" : "Esc: continuar",
                  18f, FontStyles.Normal, SendaEstilo.TextoSuave, 30f);

            // Navegación con flechas / teclado de arriba hacia abajo
            for (int i = 0; i < botones.Count; i++)
            {
                var nav = new Navigation { mode = Navigation.Mode.Explicit };
                nav.selectOnUp = botones[(i - 1 + botones.Count) % botones.Count];
                nav.selectOnDown = botones[(i + 1) % botones.Count];
                botones[i].navigation = nav;
            }

            // En VR el panel flota frente al jugador
            adaptable = gameObject.AddComponent<CanvasAdaptable>();
            adaptable.distancia = 1.3f;
            adaptable.soloPC = new[] { velo.gameObject };
        }

        static string EscenaInicio()
        {
            foreach (var e in EscenasInicio) if (Application.CanStreamedLevelBeLoaded(e)) return e;
            return null;
        }

        // ------------------------------------------------------------------ abrir / cerrar

        void Update()
        {
            if (cargando) return;

            bool alternar = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
            if (Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame) alternar = true;
            if (EstadoJugador.EnVR)
            {
                bool menu = BotonXR(CommonUsages.menuButton);
                if (menu && !menuAntes) alternar = true;
                menuAntes = menu;
            }

            if (alternar) { if (Abierto) Cerrar(); else Abrir(); }
            if (Abierto && EstadoJugador.EnVR) NavegarVR();
        }

        void Abrir()
        {
            if (Abierto || raiz == null) return;
            Abierto = true;
            raiz.SetActive(true);
            subtitulo.text = "El sendero te espera. ¿Qué quieres hacer?";

            escalaTiempoAntes = Time.timeScale > 0f ? Time.timeScale : 1f;
            Time.timeScale = 0f;
            AudioListener.pause = true;

            EstadoJugador.AbrirVentana(); // el jugador se queda quieto y el mouse queda libre
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            if (adaptable != null) adaptable.PonerFrenteA(Camera.main);
            seleccion = 0;
            Seleccionar(0);
        }

        public void Cerrar()
        {
            if (!Abierto) return;
            Abierto = false;
            raiz.SetActive(false);
            Time.timeScale = escalaTiempoAntes;
            AudioListener.pause = false;
            EstadoJugador.CerrarVentana(); // vuelve a capturar el mouse
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }

        void OnDestroy()
        {
            // Por si la escena se cierra con el menú abierto
            if (Abierto)
            {
                Abierto = false;
                Time.timeScale = escalaTiempoAntes;
                AudioListener.pause = false;
                EstadoJugador.CerrarVentana();
            }
        }

        // ------------------------------------------------------------------ acciones

        void VolverAlCuarto()
        {
            Inventario.VolverDelSendero = true; // el equipo guardado sigue en la mochila
            Ir(EscenaCuarto);
        }

        void Ir(string escena)
        {
            if (cargando) return;
            cargando = true;
            subtitulo.text = "Cargando…";
            foreach (var b in botones) b.interactable = false;
            StartCoroutine(Cargar(escena));
        }

        IEnumerator Cargar(string escena)
        {
            yield return null; // deja que se dibuje "Cargando…"
            Abierto = false;
            Time.timeScale = 1f;
            AudioListener.pause = false;
            EstadoJugador.CerrarVentana();
            SceneManager.LoadScene(escena);
        }

        void Salir()
        {
#if UNITY_EDITOR
            Cerrar();
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        // ------------------------------------------------------------------ VR: stick + gatillo

        void NavegarVR()
        {
            float eje = 0f;
            foreach (var mano in new[] { XRNode.LeftHand, XRNode.RightHand })
            {
                var d = InputDevices.GetDeviceAtXRNode(mano);
                if (d.isValid && d.TryGetFeatureValue(CommonUsages.primary2DAxis, out Vector2 v) && Mathf.Abs(v.y) > Mathf.Abs(eje)) eje = v.y;
            }
            bool ejeActivo = Mathf.Abs(eje) > 0.6f;
            if (ejeActivo && !ejeAntes)
            {
                seleccion = (seleccion + (eje < 0f ? 1 : -1) + botones.Count) % botones.Count;
                Seleccionar(seleccion);
            }
            ejeAntes = ejeActivo;

            bool gatillo = BotonXR(CommonUsages.triggerButton) || BotonXR(CommonUsages.primaryButton);
            if (gatillo && !gatilloAntes && botones.Count > 0) botones[seleccion].onClick.Invoke();
            gatilloAntes = gatillo;
        }

        static bool BotonXR(InputFeatureUsage<bool> uso)
        {
            foreach (var mano in new[] { XRNode.LeftHand, XRNode.RightHand })
            {
                var d = InputDevices.GetDeviceAtXRNode(mano);
                if (d.isValid && d.TryGetFeatureValue(uso, out bool v) && v) return true;
            }
            return false;
        }

        void Seleccionar(int i)
        {
            if (i < 0 || i >= botones.Count || EventSystem.current == null) return;
            EventSystem.current.SetSelectedGameObject(botones[i].gameObject);
        }

        // ------------------------------------------------------------------ piezas de UI

        static void AsegurarEventSystem()
        {
            if (EventSystem.current != null || FindAnyObjectByType<EventSystem>() != null) return;
            var go = new GameObject("EventSystem", typeof(EventSystem));
            go.AddComponent<InputSystemUIInputModule>();
        }

        static void Estirar(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
        }

        static Image Imagen(string nombre, Transform padre, Color color)
        {
            var go = new GameObject(nombre, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(padre, false);
            var img = go.GetComponent<Image>();
            img.color = color;
            return img;
        }

        static TextMeshProUGUI Texto(string nombre, Transform padre, string texto, float tam, FontStyles estilo, Color color, float alto)
        {
            var go = new GameObject(nombre, typeof(RectTransform), typeof(TextMeshProUGUI), typeof(LayoutElement));
            go.transform.SetParent(padre, false);
            var t = go.GetComponent<TextMeshProUGUI>();
            if (fuente != null) t.font = fuente;
            t.text = texto; t.fontSize = tam; t.fontStyle = estilo; t.color = color;
            t.alignment = TextAlignmentOptions.Center;
            t.raycastTarget = false;
            go.GetComponent<LayoutElement>().preferredHeight = alto;
            return t;
        }

        static void Espacio(Transform padre, float alto)
        {
            var go = new GameObject("Espacio", typeof(RectTransform), typeof(LayoutElement));
            go.transform.SetParent(padre, false);
            go.GetComponent<LayoutElement>().preferredHeight = alto;
        }

        static Button Boton(Transform padre, string texto, Color color, UnityEngine.Events.UnityAction accion)
        {
            var img = Imagen("Botón " + texto, padre, Color.white);
            img.gameObject.AddComponent<LayoutElement>().preferredHeight = 84f;
            var b = img.gameObject.AddComponent<Button>();
            var colores = b.colors;
            colores.normalColor = color;
            colores.highlightedColor = Color.Lerp(color, Color.white, 0.18f);
            colores.selectedColor = Color.Lerp(color, Color.white, 0.18f);
            colores.pressedColor = Color.Lerp(color, Color.black, 0.2f);
            colores.disabledColor = new Color(color.r, color.g, color.b, 0.4f);
            colores.fadeDuration = 0.08f;
            b.colors = colores;
            b.targetGraphic = img;
            b.onClick.AddListener(accion);

            var t = Texto("Texto", img.transform, texto, SendaEstilo.TamBoton * 0.85f, FontStyles.Bold, SendaEstilo.Blanco, 84f);
            Estirar(t.rectTransform);
            Object.Destroy(t.GetComponent<LayoutElement>());

            // Un clic o pasar el mouse no debe dejar seleccionado otro botón "pegado"
            var cursorEncima = img.gameObject.AddComponent<EventTrigger>();
            var entrar = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            entrar.callback.AddListener(_ => { if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(b.gameObject); });
            cursorEncima.triggers.Add(entrar);
            return b;
        }
    }
}
