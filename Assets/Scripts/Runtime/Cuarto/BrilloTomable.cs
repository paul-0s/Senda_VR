using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace SendaVR
{
    /// <summary>
    /// Luz tenue y pulsante sobre los objetos que se pueden tomar, para que se entienda
    /// que hay que agarrarlos. Brilla solo lo que se puede guardar en ese momento:
    /// primero la mochila; cuando ya está guardada, el resto del equipo.
    /// Se agrega sola a cada ObjetoTomable al cargar una escena (no hay que reconstruir el cuarto).
    /// Los ajustes (encendido, fuerza, color, velocidad) están en el Inventario.
    /// </summary>
    [DisallowMultipleComponent]
    public class BrilloTomable : MonoBehaviour
    {
        ObjetoTomable objeto;
        Light luz;
        Light luzReferencia;
        float distanciaReferencia = 1.5f;
        float fase;
        float actual;
        Vector3 desfase;

        // Halo: un círculo suave detrás del objeto, siempre mirando a la cámara (se ve como una aureola)
        Canvas halo;
        Image imagenHalo;
        Vector3 centroLocal;
        float radio = 0.3f;
        static Sprite spriteHalo;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Arrancar()
        {
            SceneManager.sceneLoaded -= AlCargar;
            SceneManager.sceneLoaded += AlCargar;
            Preparar();
        }

        static void AlCargar(Scene s, LoadSceneMode m) => Preparar();

        static void Preparar()
        {
            foreach (var o in FindObjectsByType<ObjetoTomable>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (o.GetComponent<BrilloTomable>() == null) o.gameObject.AddComponent<BrilloTomable>();
        }

        void Awake()
        {
            objeto = GetComponent<ObjetoTomable>();
            fase = Random.value * Mathf.PI * 2f;
        }

        void Start()
        {
            // La copia que usa la vista previa (en el estudio, muy abajo) no lleva brillo
            if (transform.position.y < -1000f) { Destroy(this); return; }

            // La luz no es hija del objeto: así no se copia a la vista previa. Lo sigue desde afuera.
            var go = new GameObject("Brillo (" + name + ")");
            go.transform.SetParent(transform.parent, false);
            luz = go.AddComponent<Light>();
            luz.type = LightType.Point;
            luz.shadows = LightShadows.None;
            luz.intensity = 0f;
            luz.enabled = false;
            Ubicar();
            CrearHalo(go.transform.parent);

            // La fuerza se calcula en relación a la luz del cuarto, así queda tenue
            // sin importar las unidades de luz de HDRP ni lo fuerte que sea esa luz.
            Light mejor = null;
            foreach (var l in FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (l == luz || l.type != LightType.Point || l.GetComponentInParent<BrilloTomable>() != null) continue;
                if (l.GetComponentInParent<VentanaObjeto>() != null || l.transform.position.y < -1000f) continue; // luz del estudio de la vista previa
                if (l.name.Contains("Luz del cuarto")) { mejor = l; break; }
                if (mejor == null || l.intensity > mejor.intensity) mejor = l;
            }
            luzReferencia = mejor;
            if (luzReferencia != null)
                distanciaReferencia = Mathf.Max(0.5f, Vector3.Distance(luzReferencia.transform.position, luz.transform.position));
        }

        void Ubicar()
        {
            var renders = GetComponentsInChildren<Renderer>();
            if (renders.Length == 0) return;
            var caja = renders[0].bounds;
            foreach (var r in renders) caja.Encapsulate(r.bounds);
            // Un poco por encima del objeto: ilumina su cara superior y deja un halo en la superficie donde está
            centroLocal = caja.center - transform.position;
            radio = Mathf.Clamp(Mathf.Max(caja.extents.x, caja.extents.y, caja.extents.z) * 1.05f, 0.06f, 0.5f);
            desfase = caja.center + Vector3.up * (caja.extents.y * 0.6f) - transform.position;
            luz.transform.position = transform.position + desfase;
            luz.range = Mathf.Clamp(caja.extents.magnitude * 1.25f, 0.2f, 0.55f); // alcance corto: solo toca el objeto
        }

        void OnDisable()
        {
            actual = 0f;
            if (luz != null) { luz.intensity = 0f; luz.enabled = false; }
            if (halo != null) halo.gameObject.SetActive(false);
        }

        void OnDestroy()
        {
            if (luz != null) Destroy(luz.gameObject);
            if (halo != null) Destroy(halo.gameObject);
        }

        void CrearHalo(Transform padre)
        {
            var go = new GameObject("Halo (" + name + ")", typeof(RectTransform));
            go.transform.SetParent(padre, false);
            halo = go.AddComponent<Canvas>();
            halo.renderMode = RenderMode.WorldSpace;
            ((RectTransform)go.transform).sizeDelta = new Vector2(100f, 100f);
            imagenHalo = new GameObject("Aureola", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            imagenHalo.transform.SetParent(go.transform, false);
            imagenHalo.rectTransform.sizeDelta = new Vector2(100f, 100f);
            imagenHalo.sprite = SpriteHalo();
            imagenHalo.raycastTarget = false;
            imagenHalo.color = new Color(1f, 0.8f, 0.45f, 0f);
            go.SetActive(false);
        }

        static Sprite SpriteHalo()
        {
            if (spriteHalo != null) return spriteHalo;
            const int n = 128;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Halo objetos" };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    // Anillo suave: el centro casi transparente (no tapa el objeto), brilla alrededor
                    float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 0.72f, r)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.72f, 1f, r)));
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply();
            spriteHalo = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
            return spriteHalo;
        }

        void ActualizarHalo(float fuerza, Inventario inv)
        {
            if (halo == null) return;
            bool ver = fuerza > 0.01f;
            if (halo.gameObject.activeSelf != ver) halo.gameObject.SetActive(ver);
            if (!ver) return;
            var cam = Camera.main;
            if (cam == null) return;
            Vector3 centro = transform.position + centroLocal;
            Vector3 haciaAtras = (centro - cam.transform.position).normalized;
            // En el centro del objeto, un poco hacia la cámara (para que una pared detrás no lo tape)
            halo.transform.position = centro - haciaAtras * radio * 0.3f;
            halo.transform.rotation = Quaternion.LookRotation(haciaAtras, Vector3.up);
            float diametro = radio * 2f * (inv != null ? inv.tamanoAureola : 1.12f);
            halo.transform.localScale = Vector3.one * (diametro / 100f);
            Color c = inv != null ? inv.colorLuzObjetos : new Color(1f, 0.96f, 0.88f);
            c.a = fuerza * (inv != null ? inv.opacidadAureola : 0.25f);
            imagenHalo.color = c;
        }

        void Update()
        {
            if (luz == null || objeto == null) return;
            luz.transform.position = transform.position + desfase; // en VR el objeto se puede mover
            var inv = Inventario.Instancia;
            bool encendido = inv != null && inv.brilloObjetos && inv.TareaIniciada && !objeto.Tomado && objeto.PuedeGuardarse;

            float objetivo = 0f;
            float pulsoHalo = 0f;
            if (encendido)
            {
                // A esta distancia del objeto, la luz aporta "fuerzaBrillo" veces lo que aporta la luz del cuarto
                float d = Mathf.Max(0.1f, Vector3.Distance(luz.transform.position, transform.position));
                float baseIntensidad = luzReferencia != null
                    ? luzReferencia.intensity * inv.fuerzaLuzObjetos * (d * d) / (distanciaReferencia * distanciaReferencia)
                    : inv.intensidadSinReferencia;
                float pulso = 0.55f + 0.45f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * inv.velocidadPulso + fase));
                objetivo = baseIntensidad * pulso;
                pulsoHalo = pulso;
            }

            actual = Mathf.Lerp(actual, objetivo, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 6f));
            luz.intensity = actual;
            luz.enabled = actual > 0.00001f;
            if (inv != null) luz.color = inv.colorLuzObjetos;

            alfaHalo = Mathf.Lerp(alfaHalo, pulsoHalo, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 6f));
            ActualizarHalo(alfaHalo, inv);
        }

        float alfaHalo;
    }
}
