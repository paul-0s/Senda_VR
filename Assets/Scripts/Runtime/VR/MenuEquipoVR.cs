using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace SendaVR
{
    /// <summary>
    /// Menú de equipo estilo Half-Life: Alyx (solo VR).
    /// Mantén apretado Y (control izquierdo): aparece un menú en tu mano con 4 casillas.
    /// Mueve la mano hacia una casilla y suelta Y para elegir.
    /// Arriba = bastones (movimiento tipo Gorilla Tag). Las demás = mano sola (joystick).
    /// Lo agrega solo MovimientoGorilaVR.
    /// </summary>
    public class MenuEquipoVR : MonoBehaviour
    {
        // Casillas: 0 arriba, 1 derecha, 2 abajo, 3 izquierda
        static readonly string[] Nombres = { "Bastones", "Mano", "Mano", "Mano" };
        static readonly MovimientoGorilaVR.Equipo[] Equipos =
        {
            MovimientoGorilaVR.Equipo.Bastones, MovimientoGorilaVR.Equipo.Mano,
            MovimientoGorilaVR.Equipo.Mano, MovimientoGorilaVR.Equipo.Mano
        };

        const float Escala = 0.0005f;          // 1 unidad del canvas = 0.5 mm
        const float SeparacionCasillas = 120f; // 6 cm desde el centro
        const float ZonaMuerta = 0.035f;       // metros: dentro de esto no se elige nada

        static readonly Color ColorCasilla = new Color(0.08f, 0.09f, 0.1f, 0.82f);
        static readonly Color ColorActual = new Color(0.18f, 0.32f, 0.22f, 0.9f);
        static readonly Color ColorElegida = new Color(0.95f, 0.78f, 0.3f, 0.95f);

        MovimientoGorilaVR gorila;
        InputAction boton;
        Transform control;

        Canvas canvas;
        readonly Image[] casillas = new Image[4];
        readonly TextMeshProUGUI[] textos = new TextMeshProUGUI[4];
        RectTransform puntero;

        bool abierto;
        int seleccion = -1;
        Vector3 centro;

        public void Iniciar(MovimientoGorilaVR movimiento)
        {
            gorila = movimiento;
            boton = new InputAction("Menu equipo", InputActionType.Button, "<XRController>{LeftHand}/{SecondaryButton}");
            boton.Enable();
        }

        void OnEnable() => boton?.Enable();
        void OnDisable() { boton?.Disable(); Cerrar(false); }

        void OnDestroy()
        {
            boton?.Dispose();
            if (canvas != null) Destroy(canvas.gameObject);
        }

        void Update()
        {
            if (gorila == null || boton == null) return;
            if (!gorila.Permitido() || EstadoJugador.Bloqueado)
            {
                Cerrar(false);
                return;
            }

            if (!abierto && boton.WasPressedThisFrame()) Abrir();
            if (!abierto) return;

            if (control == null) { Cerrar(false); return; }
            ActualizarSeleccion();
            if (!boton.IsPressed()) Cerrar(true);
        }

        // ------------------------------------------------------------------ Abrir / cerrar

        void Abrir()
        {
            var go = GameObject.Find("Control Izquierdo");
            if (go == null) return;
            control = go.transform;
            if (canvas == null) Construir();

            Camera cam = gorila.Camara;
            centro = control.position;
            Vector3 mirada = cam != null ? centro - cam.transform.position : control.forward;
            if (mirada.sqrMagnitude < 1e-4f) mirada = Vector3.forward;

            canvas.transform.SetPositionAndRotation(centro, Quaternion.LookRotation(mirada.normalized, Vector3.up));
            canvas.gameObject.SetActive(true);
            abierto = true;
            seleccion = -1;
            Pintar();
            ModoCuartoVR.VibrarControl(control, 0.25f, 0.04f);
        }

        void Cerrar(bool aplicar)
        {
            if (!abierto) return;
            abierto = false;
            if (canvas != null) canvas.gameObject.SetActive(false);

            if (aplicar && seleccion >= 0)
            {
                MovimientoGorilaVR.EquipoActual = Equipos[seleccion];
                if (control != null) ModoCuartoVR.VibrarControl(control, 0.6f, 0.08f);
            }
        }

        void ActualizarSeleccion()
        {
            Transform c = canvas.transform;
            Vector3 d = control.position - centro;
            float x = Vector3.Dot(d, c.right);
            float y = Vector3.Dot(d, c.up);

            int nueva = -1;
            if (new Vector2(x, y).magnitude > ZonaMuerta)
                nueva = Mathf.Abs(y) >= Mathf.Abs(x) ? (y > 0f ? 0 : 2) : (x > 0f ? 1 : 3);

            if (nueva != seleccion)
            {
                seleccion = nueva;
                if (seleccion >= 0) ModoCuartoVR.VibrarControl(control, 0.15f, 0.02f);
                Pintar();
            }

            Vector2 enCanvas = new Vector2(x, y) / Escala;
            puntero.anchoredPosition = Vector2.ClampMagnitude(enCanvas, SeparacionCasillas * 1.4f);
        }

        void Pintar()
        {
            for (int i = 0; i < 4; i++)
            {
                bool actual = Equipos[i] == MovimientoGorilaVR.EquipoActual;
                casillas[i].color = i == seleccion ? ColorElegida : actual ? ColorActual : ColorCasilla;
                textos[i].color = i == seleccion ? Color.black : Color.white;
            }
        }

        // ------------------------------------------------------------------ Construir el menú

        void Construir()
        {
            var go = new GameObject("Menu de equipo (Y)");
            canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 200;
            go.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 10f;
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(420f, 420f);
            rt.localScale = Vector3.one * Escala;

            // Material que se dibuja encima de todo (para que no lo tape el terreno)
            var matEncima = new Material(Graphic.defaultGraphicMaterial);
            matEncima.SetInt("unity_GUIZTestMode", (int)CompareFunction.Always);

            TMP_FontAsset fuente = null;
            var algunTexto = FindAnyObjectByType<TMP_Text>();
            if (algunTexto != null) fuente = algunTexto.font;
            if (fuente == null) fuente = TMP_Settings.defaultFontAsset;

            Vector2[] posiciones =
            {
                new Vector2(0f, SeparacionCasillas), new Vector2(SeparacionCasillas, 0f),
                new Vector2(0f, -SeparacionCasillas), new Vector2(-SeparacionCasillas, 0f)
            };

            for (int i = 0; i < 4; i++)
            {
                var casilla = new GameObject("Casilla " + Nombres[i]).AddComponent<Image>();
                casilla.transform.SetParent(rt, false);
                casilla.material = matEncima;
                var crt = casilla.rectTransform;
                crt.sizeDelta = new Vector2(150f, 74f);
                crt.anchoredPosition = posiciones[i];
                casillas[i] = casilla;

                var texto = new GameObject("Texto").AddComponent<TextMeshProUGUI>();
                texto.transform.SetParent(crt, false);
                if (fuente != null) texto.font = fuente;
                texto.text = Nombres[i];
                texto.fontSize = 30f;
                texto.fontStyle = i == 0 ? FontStyles.Bold : FontStyles.Normal;
                texto.alignment = TextAlignmentOptions.Center;
                texto.raycastTarget = false;
                var trt = texto.rectTransform;
                trt.anchorMin = Vector2.zero;
                trt.anchorMax = Vector2.one;
                trt.offsetMin = trt.offsetMax = Vector2.zero;
                texto.fontMaterial.SetInt("unity_GUIZTestMode", (int)CompareFunction.Always);
                textos[i] = texto;
            }

            // Centro y puntero que sigue tu mano
            var punto = new GameObject("Centro").AddComponent<Image>();
            punto.transform.SetParent(rt, false);
            punto.material = matEncima;
            punto.color = new Color(1f, 1f, 1f, 0.35f);
            punto.rectTransform.sizeDelta = new Vector2(18f, 18f);

            var p = new GameObject("Puntero").AddComponent<Image>();
            p.transform.SetParent(rt, false);
            p.material = matEncima;
            p.color = new Color(1f, 1f, 1f, 0.9f);
            p.rectTransform.sizeDelta = new Vector2(14f, 14f);
            puntero = p.rectTransform;

            go.SetActive(false);
        }
    }
}
