using System;
using UnityEngine;

namespace SendaVR
{
    /// <summary>
    /// Movimiento estilo Gorilla Tag, con bastones de trekking (solo VR).
    /// La punta de cada bastón choca con el mundo: cuando toca algo se queda clavada ahí,
    /// y al mover el brazo es el cuerpo el que se mueve (empujas el suelo hacia atrás → avanzas;
    /// empujas hacia abajo → subes). Al despegar los bastones te quedas con el impulso, así se puede
    /// correr y saltar. Basado en la idea de GorillaLocomotion (Another Axiom, licencia MIT).
    /// Lo agrega solo ManosModeloVR al jugador; los ajustes están en Resources/ConfigManosVR.
    /// </summary>
    [DisallowMultipleComponent]
    public class MovimientoGorilaVR : MonoBehaviour
    {
        /// <summary>¿Se están usando los bastones ahora? (la mano lo usa para cerrar el puño).</summary>
        public static bool BastonesActivos { get; private set; }

        /// <summary>Lo que llevas en las manos. Se elige con el menú del botón Y (MenuEquipoVR).</summary>
        public enum Equipo { Mano, Bastones }
        public static Equipo EquipoActual = Equipo.Bastones;

        public Camera Camara => jugador != null ? jugador.playerCamera : null;

        class Baston
        {
            public string nombreControl;
            public bool derecha;
            public Transform control;
            public Transform raiz;
            public float largoConstruido;
            public AudioSource audio;

            public bool tocando;
            public Vector3 ancla;
            public Vector3 normal = Vector3.up;
            public Vector3 ultimaPunta;
            public float ultimoGolpe;
            public Collider colliderTocado;
            public AudioClip ultimoClip;

            public Quaternion rotacionSuave;   // inclinación suavizada, relativa al jugador
            public bool suaveIniciado;
        }

        ConfigManosVR cfg;
        PlayerController jugador;
        CharacterController cuerpo;
        Func<float, bool> delegado;

        readonly Baston izquierdo = new Baston { nombreControl = "Control Izquierdo", derecha = false };
        readonly Baston derecho = new Baston { nombreControl = "Control Derecho", derecha = true };
        Baston[] bastones;

        Vector3 velocidad;
        readonly Vector3[] historial = new Vector3[8];
        int historialCantidad, historialIndice;
        Quaternion rotacionAnterior;
        bool reiniciar = true;

        readonly RaycastHit[] golpes = new RaycastHit[16];
        readonly Collider[] solapes = new Collider[16];
        Material materialTubo, materialMango;

        public void Iniciar(ConfigManosVR config, PlayerController pc)
        {
            cfg = config;
            jugador = pc;
            cuerpo = pc.GetComponent<CharacterController>();
            bastones = new[] { izquierdo, derecho };
            delegado = Mover;
            jugador.moverExterno = delegado;
            if (GetComponent<MenuEquipoVR>() == null) gameObject.AddComponent<MenuEquipoVR>().Iniciar(this);
            Application.onBeforeRender += AlRenderizar;
        }

        void OnDestroy()
        {
            Application.onBeforeRender -= AlRenderizar;
            if (jugador != null && jugador.moverExterno == delegado) jugador.moverExterno = null;
            BastonesActivos = false;
            if (materialTubo != null) Destroy(materialTubo);
            if (materialMango != null) Destroy(materialMango);
        }

        /// <summary>¿Se pueden usar bastones en esta escena? (VR, modo activado y escena no excluida).</summary>
        public bool Permitido()
        {
            if (cfg == null || jugador == null || !cfg.modoGorila || !jugador.EnVR) return false;
            if (cfg.escenasSinGorila != null && Array.IndexOf(cfg.escenasSinGorila, gameObject.scene.name) >= 0) return false;
            return true;
        }

        // Con "mano sola" elegida, el jugador vuelve al joystick.
        bool Usable() => Permitido() && EquipoActual == Equipo.Bastones;

        void Update()
        {
            if (bastones == null) return;
            bool usar = Usable();
            if (usar) AsegurarBastones();

            bool listos = usar;
            foreach (var b in bastones)
            {
                if (b.raiz != null) b.raiz.gameObject.SetActive(usar);
                if (b.raiz == null) listos = false;
            }
            BastonesActivos = listos;
            if (!usar) reiniciar = true;
        }

        // ================================================================== Movimiento

        /// <summary>Lo llama PlayerController cada frame. Devuelve true si este componente movió al jugador.</summary>
        bool Mover(float dt)
        {
            if (!Usable()) { reiniciar = true; return false; }
            AsegurarBastones();
            if (izquierdo.raiz == null || derecho.raiz == null) return false;

            Transform t = jugador.transform;

            // Suavizar la inclinación de los bastones (quita el temblor de la mano,
            // que en la punta de un bastón de más de un metro se nota mucho).
            foreach (var b in bastones)
            {
                if (reiniciar) b.suaveIniciado = false;
                Suavizar(b, dt);
            }

            // Al empezar, o si giraste con el joystick, los bastones se sueltan
            // (si no, el giro se interpretaría como un empujón enorme).
            if (reiniciar || Quaternion.Angle(t.rotation, rotacionAnterior) > 0.5f)
            {
                if (reiniciar) velocidad = jugador.Velocidad;
                foreach (var b in bastones) { b.tocando = false; b.ultimaPunta = Punta(b); }
                historialCantidad = 0;
                reiniciar = false;
            }
            rotacionAnterior = t.rotation;

            // 1) ¿Qué bastones están clavados y cuánto hay que mover el cuerpo?
            Vector3 suma = Vector3.zero;
            int clavados = 0;
            foreach (var b in bastones)
            {
                Vector3 actual = Punta(b);
                if (!b.tocando)
                {
                    Vector3 movimiento = actual - b.ultimaPunta;
                    if (Lanzar(b.ultimaPunta, movimiento, out Vector3 punto, out Vector3 normal, out Collider tocado))
                    {
                        b.tocando = true;
                        b.ancla = punto;
                        b.normal = normal;
                        b.colliderTocado = tocado;
                        Golpe(b, movimiento.magnitude / dt);
                    }
                    else if (Solapa(actual, out Collider dentro))
                    {
                        // La punta ya estaba dentro de algo: se queda donde estaba
                        b.tocando = true;
                        b.ancla = b.ultimaPunta;
                        b.normal = Vector3.up;
                        b.colliderTocado = dentro;
                        Golpe(b, movimiento.magnitude / dt);
                    }
                }
                if (b.tocando)
                {
                    suma += b.ancla - actual;
                    clavados++;
                }
            }

            // 2) Mover el cuerpo
            Vector3 antes = t.position;
            if (clavados > 0)
            {
                // Con un bastón clavado el cuerpo lo mueven tus brazos (sin gravedad, como en Gorilla Tag)
                Vector3 delta = Vector3.ClampMagnitude(suma / clavados, 0.5f);
                cuerpo.Move(delta);
            }
            else
            {
                velocidad.y = Mathf.Max(velocidad.y - cfg.gravedadGorila * dt, -50f);
                CollisionFlags choques = cuerpo.Move(velocidad * dt);
                Vector3 real = (t.position - antes) / dt;

                if ((choques & CollisionFlags.Below) != 0 || cuerpo.isGrounded)
                {
                    if (velocidad.y < 0f) velocidad.y = -1f;
                    float frenado = Mathf.Exp(-cfg.friccionSuelo * dt);
                    velocidad.x *= frenado;
                    velocidad.z *= frenado;
                }
                if ((choques & CollisionFlags.Above) != 0 && velocidad.y > 0f) velocidad.y = 0f;
                if ((choques & CollisionFlags.Sides) != 0) { velocidad.x = real.x; velocidad.z = real.z; }
            }
            Vector3 velocidadReal = (t.position - antes) / dt;
            GuardarVelocidad(velocidadReal);

            // 3) Soltar los bastones que se despegaron o quedaron muy lejos
            Vector3 cabeza = jugador.playerCamera != null ? jugador.playerCamera.transform.position : t.position;
            float alcance = cfg.largoMaximoBrazo + cfg.largoBaston;
            foreach (var b in bastones)
            {
                Vector3 p = Punta(b);
                if (b.tocando)
                {
                    Vector3 separacion = p - b.ancla;
                    if (Vector3.Dot(separacion, b.normal) > 0.02f || separacion.magnitude > 0.1f
                        || (p - cabeza).magnitude > alcance)
                        b.tocando = false;
                }
                b.ultimaPunta = b.tocando ? b.ancla : p;
            }

            // 4) Al soltar todo, quedarse con el impulso del empujón
            if (clavados > 0)
            {
                if (!izquierdo.tocando && !derecho.tocando)
                {
                    Vector3 v = PromedioVelocidad();
                    if (v.magnitude > cfg.velocidadMinimaImpulso)
                        v = Vector3.ClampMagnitude(v * cfg.multiplicadorSalto, cfg.velocidadMaximaSalto);
                    velocidad = v;
                }
                else velocidad = velocidadReal;
            }

            jugador.Velocidad = velocidad;   // por si se vuelve al joystick, conserva el impulso
            foreach (var b in bastones) AplicarVisual(b);
            return true;
        }

        // ================================================================== Suavizado

        void Suavizar(Baston b, float dt)
        {
            Quaternion objetivo = Quaternion.Inverse(jugador.transform.rotation) * b.control.rotation
                                  * Quaternion.Euler(cfg.anguloBaston, 0f, 0f);
            if (!b.suaveIniciado)
            {
                b.rotacionSuave = objetivo;
                b.suaveIniciado = true;
                return;
            }
            float k = 1f - Mathf.Exp(-Mathf.Max(0.5f, cfg.suavizadoBaston) * dt);
            b.rotacionSuave = Quaternion.Slerp(b.rotacionSuave, objetivo, k);
        }

        Quaternion RotacionBaston(Baston b) => jugador.transform.rotation * b.rotacionSuave;

        // Dibuja el bastón con la inclinación suavizada; si está clavado, apunta justo a donde se clavó.
        void AplicarVisual(Baston b)
        {
            if (b.raiz == null || b.control == null || !b.suaveIniciado) return;
            Quaternion r = RotacionBaston(b);
            if (b.tocando)
            {
                Vector3 haciaAncla = b.ancla - b.control.position;
                if (haciaAncla.sqrMagnitude > 0.01f)
                    r = Quaternion.FromToRotation(r * Vector3.back, haciaAncla.normalized) * r;
            }
            b.raiz.rotation = r;
        }

        // Justo antes de dibujar, el visor actualiza la posición de los controles: re-aplicamos
        // la rotación para que el temblor no vuelva a colarse.
        void AlRenderizar()
        {
            if (!BastonesActivos || bastones == null) return;
            foreach (var b in bastones) AplicarVisual(b);
        }

        Vector3 Punta(Baston b) => b.control.position + RotacionBaston(b) * new Vector3(0f, 0f, -b.largoConstruido);

        bool Lanzar(Vector3 origen, Vector3 movimiento, out Vector3 punto, out Vector3 normal, out Collider tocado)
        {
            punto = normal = Vector3.zero;
            tocado = null;
            float distancia = movimiento.magnitude;
            if (distancia < 1e-5f) return false;
            Vector3 dir = movimiento / distancia;

            int n = Physics.SphereCastNonAlloc(origen, cfg.radioPunta, dir, golpes, distancia, ~0, QueryTriggerInteraction.Ignore);
            float mejor = float.MaxValue;
            bool encontrado = false;
            for (int i = 0; i < n; i++)
            {
                var h = golpes[i];
                if (h.distance <= 0f || !Valido(h.collider)) continue;
                if (Vector3.Dot(dir, h.normal) >= 0f) continue;   // solo si vas hacia la superficie
                if (h.distance < mejor)
                {
                    mejor = h.distance;
                    punto = origen + dir * Mathf.Max(0f, h.distance - 0.002f);
                    normal = h.normal;
                    tocado = h.collider;
                    encontrado = true;
                }
            }
            return encontrado;
        }

        bool Solapa(Vector3 p, out Collider dentro)
        {
            dentro = null;
            int n = Physics.OverlapSphereNonAlloc(p, cfg.radioPunta * 0.9f, solapes, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (Valido(solapes[i])) { dentro = solapes[i]; return true; }
            return false;
        }

        bool Valido(Collider c)
        {
            if (c == null || c == cuerpo || c.isTrigger) return false;
            if (c.transform.IsChildOf(jugador.transform)) return false;
            var agarrable = c.GetComponentInParent<AgarrableVR>();
            if (agarrable != null && agarrable.Sostenido) return false;
            return true;
        }

        void GuardarVelocidad(Vector3 v)
        {
            historial[historialIndice] = v;
            historialIndice = (historialIndice + 1) % historial.Length;
            historialCantidad = Mathf.Min(historialCantidad + 1, historial.Length);
        }

        Vector3 PromedioVelocidad()
        {
            if (historialCantidad == 0) return Vector3.zero;
            Vector3 suma = Vector3.zero;
            for (int i = 0; i < historialCantidad; i++) suma += historial[i];
            return suma / historialCantidad;
        }

        // Cada vez que un bastón toca algo: vibración + una pisada (según la superficie: tierra, roca...)
        void Golpe(Baston b, float rapidez)
        {
            if (Time.time - b.ultimoGolpe < 0.15f) return;
            b.ultimoGolpe = Time.time;

            ModoCuartoVR.VibrarControl(b.control, Mathf.Clamp(0.15f + rapidez * 0.15f, 0.15f, 0.8f), 0.05f);

            AudioClip clip = ElegirSonido(b, out float volumenSuperficie);
            if (clip == null || b.audio == null) return;
            b.ultimoClip = clip;
            b.audio.transform.position = b.ancla;
            float vol = cfg.volumenBaston * volumenSuperficie * Mathf.Clamp(0.6f + rapidez * 0.25f, 0.6f, 1f);
            b.audio.pitch = UnityEngine.Random.Range(0.92f, 1.08f);
            b.audio.PlayOneShot(clip, vol);
        }

        AudioClip ElegirSonido(Baston b, out float volumen)
        {
            volumen = 1f;
            AudioClip[] clips = null;
            if (cfg.sonidosBaston != null && cfg.sonidosBaston.Length > 0)
                clips = cfg.sonidosBaston;
            else
            {
                // Los mismos pasos del jugador, según lo que tocó la punta
                var s = jugador.SuperficieEn(b.colliderTocado, b.ancla);
                if (s != null && s.pasos != null && s.pasos.Length > 0)
                {
                    clips = s.pasos;
                    volumen = Mathf.Max(0.3f, s.volumenCaminando);
                }
                else if (jugador.superficies != null)
                    foreach (var otra in jugador.superficies)
                        if (otra != null && otra.pasos != null && otra.pasos.Length > 0) { clips = otra.pasos; break; }
            }
            if (clips == null || clips.Length == 0) return null;

            // No repetir el mismo sonido dos veces seguidas
            int i = UnityEngine.Random.Range(0, clips.Length);
            if (clips.Length > 1 && clips[i] == b.ultimoClip) i = (i + 1) % clips.Length;
            return clips[i];
        }

        // ================================================================== Bastones (modelo)

        void AsegurarBastones()
        {
            foreach (var b in bastones)
            {
                if (b.control == null)
                {
                    var go = GameObject.Find(b.nombreControl);
                    if (go == null) continue;
                    b.control = go.transform;
                }

                if (b.raiz == null || !Mathf.Approximately(b.largoConstruido, cfg.largoBaston))
                {
                    if (b.raiz != null) Destroy(b.raiz.gameObject);
                    CrearBaston(b);
                    b.tocando = false;
                    reiniciar = true;
                }
            }
        }

        void CrearBaston(Baston b)
        {
            var raiz = new GameObject(b.derecha ? "Baston Derecho" : "Baston Izquierdo").transform;
            raiz.SetParent(b.control, false);
            raiz.localRotation = Quaternion.Euler(cfg.anguloBaston, 0f, 0f);
            b.raiz = raiz;
            b.largoConstruido = cfg.largoBaston;

            if (cfg.modeloBaston != null)
            {
                var modelo = Instantiate(cfg.modeloBaston, raiz, false);
                foreach (var c in modelo.GetComponentsInChildren<Collider>(true)) Destroy(c);
            }
            else
            {
                PrepararMateriales();
                float largo = cfg.largoBaston;
                Cilindro(raiz, 0.08f, -0.10f, 0.032f, materialMango);            // mango
                Cilindro(raiz, -0.10f, -largo + 0.02f, 0.016f, materialTubo);    // tubo
                Cilindro(raiz, -largo + 0.09f, -largo + 0.10f, 0.06f, materialMango); // rodela
                Cilindro(raiz, -largo + 0.02f, -largo, 0.008f, materialMango);    // punta
            }

            var audioGo = new GameObject("Sonido baston");
            audioGo.transform.SetParent(raiz, false);
            b.audio = audioGo.AddComponent<AudioSource>();
            b.audio.playOnAwake = false;
            b.audio.spatialBlend = 0.6f;   // en parte 3D (viene de la punta), pero siempre se escucha bien
            b.audio.minDistance = 0.5f;
            b.audio.maxDistance = 15f;
        }

        void PrepararMateriales()
        {
            if (materialTubo != null) return;
            var shader = Shader.Find("HDRP/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            materialTubo = new Material(shader) { name = "Baston tubo" };
            materialTubo.SetColor("_BaseColor", new Color(0.32f, 0.36f, 0.42f));
            materialTubo.SetFloat("_Metallic", 0.7f);
            materialTubo.SetFloat("_Smoothness", 0.55f);
            materialMango = new Material(shader) { name = "Baston mango" };
            materialMango.SetColor("_BaseColor", new Color(0.05f, 0.05f, 0.05f));
            materialMango.SetFloat("_Smoothness", 0.25f);
        }

        static void Cilindro(Transform padre, float desde, float hasta, float diametro, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = "Pieza";
            var col = go.GetComponent<Collider>();
            col.enabled = false;
            Destroy(col);
            var tr = go.transform;
            tr.SetParent(padre, false);
            tr.localRotation = Quaternion.Euler(90f, 0f, 0f);
            tr.localPosition = new Vector3(0f, 0f, (desde + hasta) * 0.5f);
            tr.localScale = new Vector3(diametro, Mathf.Abs(desde - hasta) * 0.5f, diametro);
            go.GetComponent<Renderer>().sharedMaterial = mat;
        }
    }
}
