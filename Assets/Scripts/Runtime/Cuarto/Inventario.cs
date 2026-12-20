using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;

namespace SendaVR
{
    /// <summary>
    /// Lista de equipo para el sendero (la "mochila"). Se muestra en una
    /// pequeña lista en la esquina de la vista.
    /// Al entrar al cuarto aparece primero una ventana de introducción; recién
    /// al cerrarla se muestra la lista y comienza la tarea. La mochila es la
    /// tarea principal: hasta guardarla no se pueden guardar los demás objetos.
    /// </summary>
    public class Inventario : MonoBehaviour
    {
        public static Inventario Instancia { get; private set; }

        [Tooltip("Objetos que hay que reunir antes de ir al sendero.")]
        public List<TipoObjeto> requeridos = new List<TipoObjeto>
        {
            TipoObjeto.Mochila, TipoObjeto.Botella, TipoObjeto.Zapatillas, TipoObjeto.PaloTrekking
        };

        public TextMeshProUGUI textoLista;
        public TextMeshProUGUI textoAviso;
        public CanvasGroup grupoAviso;

        [Header("Introducción al entrar al cuarto")]
        public bool mostrarIntroduccion = true;
        public string tituloIntroduccion = "Antes de salir al sendero";
        [TextArea(4, 10)]
        public string textoIntroduccion =
            "En el cerro, tu equipo es tu seguridad. Una buena mochila, agua suficiente, calzado con agarre " +
            "y un palo de trekking marcan la diferencia entre una caminata agradable y un mal momento.\n\n" +
            "Antes de ir al computador para comenzar el viaje, recorre el cuarto y reúne tu equipo. " +
            "Empieza por la <b>mochila</b>: ahí guardarás todo lo demás.";
        public string botonIntroduccion = "Comenzar";
        [Tooltip("Segundos de espera antes de mostrar la introducción.")]
        public float esperaIntroduccion = 0.8f;

        [Header("Altura del jugador en el cuarto (solo PC; en VR la da el visor)")]
        [Tooltip("Altura de los ojos en metros. Bájala si la cámara queda muy cerca del techo.")]
        public float alturaOjosCuarto = 1.35f;

        [Header("Luz tenue sobre los objetos que hay que tomar")]
        [Tooltip("Enciende un brillo suave y pulsante sobre los objetos que se pueden guardar ahora.")]
        public bool brilloObjetos = true;
        [Tooltip("Cuánto ilumina el brillo comparado con la luz del cuarto (0.15 = 15 %). Súbelo si no se nota.")]
        [Range(0f, 1f)] public float fuerzaLuzObjetos = 0.15f;
        [Tooltip("Solo si la escena no tiene 'Luz del cuarto'.")]
        public float intensidadSinReferencia = 5f;
        public Color colorLuzObjetos = new Color(1f, 0.96f, 0.88f); // blanco cálido
        [Tooltip("Velocidad del pulso de la luz.")]
        public float velocidadPulso = 2.2f;
        [Tooltip("Opacidad de la aureola alrededor del objeto (0 = sin aureola).")]
        [Range(0f, 1f)] public float opacidadAureola = 0.25f;
        [Tooltip("Tamaño de la aureola comparado con el objeto (1 = pegada al borde).")]
        [Range(0.8f, 2f)] public float tamanoAureola = 1.12f;

        readonly HashSet<TipoObjeto> tomados = new HashSet<TipoObjeto>();
        float avisoHasta;
        bool tareaIniciada;

        // Lo que ya se guardó se recuerda al volver del sendero con el menú de pausa
        static readonly HashSet<TipoObjeto> equipoGuardado = new HashSet<TipoObjeto>();
        /// <summary>Lo activa el menú de pausa justo antes de volver al cuarto desde el sendero.</summary>
        public static bool VolverDelSendero;
        /// <summary>Mensaje opcional para mostrar al volver (lo usa la micro de regreso).</summary>
        public static string MensajeAlVolver;
        bool volvio;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ReiniciarSesion() { equipoGuardado.Clear(); VolverDelSendero = false; MensajeAlVolver = null; }

        public bool TareaIniciada => tareaIniciada;

        public bool Completo => requeridos.All(tomados.Contains);
        public IEnumerable<TipoObjeto> Faltantes => requeridos.Where(r => !tomados.Contains(r));

        /// <summary>True si ya se puede guardar ese objeto (la mochila va primero).</summary>
        public bool PuedeGuardar(TipoObjeto t)
        {
            if (t == TipoObjeto.Mochila) return true;
            if (!requeridos.Contains(TipoObjeto.Mochila)) return true;
            return tomados.Contains(TipoObjeto.Mochila);
        }

        void Awake()
        {
            Instancia = this;
            volvio = VolverDelSendero;
            VolverDelSendero = false;
            if (volvio) foreach (var t in equipoGuardado) tomados.Add(t);
            else equipoGuardado.Clear();
            tareaIniciada = volvio || !mostrarIntroduccion;
            Refrescar();
            if (grupoAviso != null) grupoAviso.alpha = 0f;
            AjustarAltura();
        }

        IEnumerator Start()
        {
            if (volvio)
            {
                // Volviste del sendero: el equipo ya guardado no vuelve a aparecer en el cuarto
                foreach (var o in FindObjectsByType<ObjetoTomable>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                    if (tomados.Contains(o.tipo)) o.MarcarGuardado();
                MostrarLista(true);
                Refrescar();
                string mensaje = !string.IsNullOrEmpty(MensajeAlVolver) ? MensajeAlVolver
                    : Completo ? "Volviste a tu cuarto. Tu equipo sigue en la mochila: ve al computador cuando quieras volver al sendero."
                    : "Volviste a tu cuarto. Termina de reunir tu equipo y ve al computador.";
                MensajeAlVolver = null;
                Avisar(mensaje, 7f);
                yield break;
            }
            if (!mostrarIntroduccion) yield break;
            MostrarLista(false);
            yield return new WaitForSecondsRealtime(esperaIntroduccion);
            var ventana = VentanaObjeto.Instancia;
            if (ventana == null) { IniciarTarea(); yield break; }
            var mochila = FindObjectsByType<ObjetoTomable>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                          .FirstOrDefault(o => o.tipo == TipoObjeto.Mochila);
            ventana.MostrarMensaje(tituloIntroduccion, textoIntroduccion, botonIntroduccion,
                                   mochila != null ? mochila.gameObject : null, IniciarTarea);
        }

        void OnDestroy() { if (Instancia == this) Instancia = null; }

        void AjustarAltura()
        {
            var jugador = FindAnyObjectByType<PlayerController>();
            if (jugador != null && alturaOjosCuarto > 0.5f) jugador.eyeHeight = alturaOjosCuarto;
        }

        void IniciarTarea()
        {
            if (tareaIniciada) return;
            tareaIniciada = true;
            MostrarLista(true);
            Refrescar();
            Avisar("Tarea principal: busca la mochila y guárdala.", 5f);
        }

        void MostrarLista(bool mostrar)
        {
            if (textoLista == null) return;
            // La lista está dentro de su propio panel ("Lista mochila")
            var panel = textoLista.transform.parent;
            if (panel != null && panel != transform) panel.gameObject.SetActive(mostrar);
            else textoLista.enabled = mostrar;
        }

        public bool Tiene(TipoObjeto t) => tomados.Contains(t);

        public void Agregar(TipoObjeto t)
        {
            tomados.Add(t);
            equipoGuardado.Add(t);
            Refrescar();
            if (Completo)
                Avisar("¡Equipo completo! Ahora ve al computador para comenzar el viaje.", 6f);
            else if (t == TipoObjeto.Mochila)
                Avisar("¡Mochila lista! Ahora busca el resto de tu equipo.", 4f);
            else
                Avisar(TextosObjetos.Nombre(t) + " guardado en la mochila.", 2.5f);
        }

        public void Avisar(string texto, float segundos)
        {
            if (textoAviso == null) return;
            textoAviso.text = texto;
            avisoHasta = Time.unscaledTime + segundos;
        }

        void Update()
        {
            if (grupoAviso == null) return;
            float objetivo = Time.unscaledTime < avisoHasta ? 1f : 0f;
            grupoAviso.alpha = Mathf.MoveTowards(grupoAviso.alpha, objetivo, Time.unscaledDeltaTime * 3f);
        }

        void Refrescar()
        {
            if (textoLista == null) return;
            var sb = new System.Text.StringBuilder("<b>Mochila  " + requeridos.Where(tomados.Contains).Count() + "/" + requeridos.Count + "</b>\n");
            foreach (var r in requeridos)
            {
                bool ok = tomados.Contains(r);
                bool bloqueado = !ok && !PuedeGuardar(r);
                // (se usan caracteres simples para que existan en la fuente Nunito)
                if (ok) sb.Append("<color=#F17E07>• ");
                else if (bloqueado) sb.Append("<color=#FFFFFF55>• ");
                else sb.Append("<color=#FFFFFFDD>• ");
                sb.Append(TextosObjetos.Nombre(r));
                if (ok) sb.Append("  (listo)");
                else if (r == TipoObjeto.Mochila) sb.Append("  <size=80%>(primero)</size>");
                sb.Append("</color>\n");
            }
            textoLista.text = sb.ToString();
        }
    }
}
