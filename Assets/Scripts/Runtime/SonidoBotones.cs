using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SendaVR
{
    /// <summary>
    /// Pone sonido de clic a todos los botones y casillas (Button / Toggle) que estén dentro de este objeto.
    /// Hay dos sonidos: uno normal y otro para los botones importantes (los que avanzan de pantalla o de fase),
    /// que se reconocen por el nombre del objeto (lista "botonesImportantes").
    /// Funciona con el mouse, con el punto de mira en PC y con los rayos de VR (todos pasan por el EventSystem).
    /// Para cambiar un sonido basta con reemplazar Audio/clic_boton.wav o Audio/clic_importante.wav (mismo nombre).
    /// Va en el Canvas del menú.
    /// </summary>
    public class SonidoBotones : MonoBehaviour
    {
        public AudioClip clic;
        public AudioClip clicImportante;
        [Tooltip("Suena cuando hay un error en el inicio de sesión o al crear cuenta (en vez del clic).")]
        public AudioClip error;
        [Range(0f, 1f)] public float volumenError = 0.85f;
        [Range(0f, 1f)] public float volumen = 0.8f;
        [Range(0f, 1f)] public float volumenImportante = 0.9f;
        [Tooltip("Variación leve de tono en el clic normal para que no suene repetitivo (0 = siempre igual).")]
        [Range(0f, 0.1f)] public float variacionTono = 0.03f;
        [Tooltip("Nombres de los botones que usan el sonido importante.")]
        public string[] botonesImportantes =
        {
            "Boton Aceptar terminos", "Boton Iniciar sesion", "Boton Crear cuenta",
            "Boton Google", "Boton Oculus", "Boton Apple",
        };

        public static SonidoBotones Instancia { get; private set; }

        // El clic se reproduce al final del cuadro: si en ese mismo cuadro hubo un error, suena solo el error.
        bool clicPendiente, pendienteImportante;
        int cuadroError = -1;

        void OnDestroy() { if (Instancia == this) Instancia = null; }

        /// <summary>Lo llaman el inicio de sesión y crear cuenta cuando algo está mal.</summary>
        public static void ReproducirError()
        {
            var i = Instancia;
            if (i == null) return;
            i.cuadroError = Time.frameCount;
            i.clicPendiente = false;
            if (i.error != null) i.Reproducir(i.error, 1f, i.volumenError);
        }

        public void Sonar(bool importante)
        {
            if (cuadroError == Time.frameCount) return;
            clicPendiente = true;
            pendienteImportante |= importante;
        }

        void LateUpdate()
        {
            if (!clicPendiente) return;
            bool importante = pendienteImportante;
            clicPendiente = pendienteImportante = false;
            if (cuadroError == Time.frameCount) return;
            var clip = importante && clicImportante != null ? clicImportante : clic;
            if (clip == null) return;
            float tono = importante ? 1f : 1f + Random.Range(-variacionTono, variacionTono);
            Reproducir(clip, tono, importante ? volumenImportante : volumen);
        }

        void Awake()
        {
            Instancia = this;
            foreach (var s in GetComponentsInChildren<Selectable>(true))
            {
                if (!(s is Button) && !(s is Toggle)) continue;   // los campos de texto no suenan
                var sc = s.GetComponent<SonidoClic>();
                if (sc == null) sc = s.gameObject.AddComponent<SonidoClic>();
                sc.dueno = this;
                sc.importante = System.Array.IndexOf(botonesImportantes, s.gameObject.name) >= 0;
            }
        }

        void Reproducir(AudioClip clip, float tono, float vol)
        {
            // Fuente propia que sobrevive al cambio de escena (así el sonido de "Entrar" no se corta)
            var go = new GameObject("Sonido UI");
            DontDestroyOnLoad(go);
            var f = go.AddComponent<AudioSource>();
            f.spatialBlend = 0f;
            f.pitch = tono;
            f.volume = vol;
            f.clip = clip;
            f.Play();
            Destroy(go, clip.length / tono + 0.1f);
        }
    }

    /// <summary>Se agrega solo a cada botón (lo pone SonidoBotones).</summary>
    public class SonidoClic : MonoBehaviour, IPointerClickHandler
    {
        public SonidoBotones dueno;
        public bool importante;
        Selectable sel;

        void Awake() { sel = GetComponent<Selectable>(); }

        public void OnPointerClick(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left) return;
            if (sel != null && !sel.IsInteractable()) return;
            if (dueno != null) dueno.Sonar(importante);
        }
    }
}
