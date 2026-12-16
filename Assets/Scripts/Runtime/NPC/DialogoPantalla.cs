using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace SendaVR
{
    /// <summary>
    /// Muestra los diálogos de los NPC en la pantalla (como subtítulos de un juego), solo en PC:
    /// un recuadro abajo al centro, y el aviso "Hablar [E]" bajo el centro de la pantalla.
    /// En VR no se usa: ahí el diálogo sigue flotando sobre el NPC.
    /// Se crea solo; lo usan los NPCCaminante que tienen "Texto En Pantalla" activado.
    /// </summary>
    public class DialogoPantalla : MonoBehaviour
    {
        static DialogoPantalla instancia;

        // Lo que pidieron mostrar este frame
        int frameEnvio = -1;
        bool hayDialogo;
        string aviso, nombre, texto, pie;
        int visibles;

        Canvas canvas;
        GameObject panelDialogo, panelAviso;
        TextMeshProUGUI textoNombre, textoDialogo, textoPie, textoAviso;
        bool construido;

        /// <summary>
        /// Lo llama cada NPC en cada frame que tiene algo que mostrar.
        /// Si un NPC está hablando, gana sobre los que solo muestran el aviso.
        /// </summary>
        public static void Enviar(string avisoNuevo, string nombreNuevo, string textoNuevo, int letrasVisibles, string pieNuevo)
        {
            if (instancia == null)
            {
                var go = new GameObject("Dialogo en pantalla");
                instancia = go.AddComponent<DialogoPantalla>();
            }
            var d = instancia;
            bool esDialogo = textoNuevo != null;
            if (d.frameEnvio == Time.frameCount && d.hayDialogo && !esDialogo) return;   // ya hay un diálogo este frame

            d.frameEnvio = Time.frameCount;
            d.hayDialogo = esDialogo;
            d.aviso = esDialogo ? null : avisoNuevo;
            d.nombre = nombreNuevo;
            d.texto = textoNuevo;
            d.visibles = letrasVisibles;
            d.pie = pieNuevo;
        }

        void OnDestroy()
        {
            if (instancia == this) instancia = null;
        }

        void LateUpdate()
        {
            bool algo = frameEnvio == Time.frameCount && (hayDialogo || !string.IsNullOrEmpty(aviso));
            if (!algo)
            {
                if (canvas != null) canvas.gameObject.SetActive(false);
                return;
            }

            if (!construido) Construir();
            canvas.gameObject.SetActive(true);

            panelDialogo.SetActive(hayDialogo);
            panelAviso.SetActive(!hayDialogo);
            if (hayDialogo)
            {
                textoNombre.text = nombre ?? "";
                textoDialogo.text = texto;
                textoDialogo.maxVisibleCharacters = visibles;
                textoPie.text = pie ?? "";
            }
            else textoAviso.text = aviso;
        }

        // ------------------------------------------------------------------ construir

        void Construir()
        {
            construido = true;
            // El canvas va en un hijo: así se puede ocultar sin apagar este script
            var hijo = new GameObject("Canvas");
            hijo.transform.SetParent(transform, false);
            canvas = hijo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 500;
            var scaler = hijo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            Material encima = null;   // en pantalla no hace falta material especial

            TMP_FontAsset fuente = null;
            var algun = FindAnyObjectByType<TMP_Text>();
            if (algun != null) fuente = algun.font;
            if (fuente == null) fuente = TMP_Settings.defaultFontAsset;

            // Recuadro del diálogo: abajo al centro
            panelDialogo = Panel("Dialogo", new Vector2(0.5f, 0f), new Vector2(1240f, 250f), new Vector2(0f, 70f),
                                 new Color(0.05f, 0.06f, 0.07f, 0.86f), encima);
            var borde = Panel("Borde", new Vector2(0.5f, 1f), new Vector2(1240f, 6f), Vector2.zero,
                              new Color(0.95f, 0.5f, 0.03f, 1f), encima, panelDialogo.transform);
            borde.GetComponent<RectTransform>().pivot = new Vector2(0.5f, 1f);
            textoNombre = Texto(panelDialogo.transform, fuente, 36f, FontStyles.Bold, TextAlignmentOptions.TopLeft, new Vector4(36f, 24f, 36f, 180f), encima);
            textoNombre.color = new Color(0.98f, 0.72f, 0.25f);
            textoDialogo = Texto(panelDialogo.transform, fuente, 34f, FontStyles.Normal, TextAlignmentOptions.TopLeft, new Vector4(36f, 76f, 36f, 50f), encima);
            textoPie = Texto(panelDialogo.transform, fuente, 24f, FontStyles.Italic, TextAlignmentOptions.BottomRight, new Vector4(36f, 190f, 36f, 18f), encima);
            textoPie.color = new Color(1f, 1f, 1f, 0.7f);

            // Aviso "Hablar [E]": un poco bajo el centro de la pantalla
            panelAviso = Panel("Aviso", new Vector2(0.5f, 0.5f), new Vector2(560f, 66f), new Vector2(0f, -130f),
                               new Color(0f, 0f, 0f, 0.6f), encima);
            textoAviso = Texto(panelAviso.transform, fuente, 32f, FontStyles.Bold, TextAlignmentOptions.Center, Vector4.zero, encima);
        }

        GameObject Panel(string nombrePanel, Vector2 ancla, Vector2 tamano, Vector2 pos, Color color, Material mat, Transform padre = null)
        {
            var img = new GameObject(nombrePanel).AddComponent<Image>();
            img.transform.SetParent(padre != null ? padre : canvas.transform, false);
            img.color = color;
            img.material = mat;
            img.raycastTarget = false;
            var r = img.rectTransform;
            r.anchorMin = r.anchorMax = ancla;
            r.pivot = new Vector2(0.5f, ancla.y == 0f ? 0f : 0.5f);
            r.sizeDelta = tamano;
            r.anchoredPosition = pos;
            return img.gameObject;
        }

        // margenes: izquierda, arriba, derecha, abajo
        static TextMeshProUGUI Texto(Transform padre, TMP_FontAsset fuente, float tamano, FontStyles estilo,
                                     TextAlignmentOptions alineacion, Vector4 margenes, Material encima)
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
            return t;
        }
    }
}
