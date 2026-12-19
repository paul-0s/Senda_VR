using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR;
using CommonUsages = UnityEngine.XR.CommonUsages;

namespace SendaVR
{
    /// <summary>
    /// La micro de regreso: después de un rato en el sendero (contador invisible), si el jugador
    /// vuelve al paradero, la micro llega por el camino, se estaciona y abre la puerta.
    /// Al subirse (E / gatillo), fundido a negro y vuelta a la habitación con el equipo guardado.
    /// Usa la misma micro de la intro (IntroMicro). Lo arma el menú Senda.vr > Sendero > Crear paradero.
    /// </summary>
    public class MicroRegreso : MonoBehaviour
    {
        [Tooltip("La intro de la micro (de ahí se toma la micro, la puerta y los sonidos).")]
        public IntroMicro intro;
        [Tooltip("El paradero (donde hay que volver para que pase la micro).")]
        public Transform paradero;
        [Tooltip("Por dónde llega la micro, en orden. Deben estar sobre el camino, detrás de donde se estaciona.")]
        public Transform[] rutaLlegada;
        [Tooltip("Dónde y mirando hacia dónde se estaciona la micro.")]
        public Transform puntoEstacionar;

        [Header("Contador invisible")]
        [Tooltip("Segundos de recorrido (sin contar la intro ni la pausa) antes de que la micro pueda volver.")]
        public float esperaSegundos = 15f;
        [Tooltip("Además, el jugador tiene que haberse alejado al menos esto del paradero (metros).")]
        public float distanciaAlejarse = 15f;

        [Header("Llegada")]
        [Tooltip("Cuando el jugador vuelve a esta distancia del paradero, la micro sale a buscarlo (metros).")]
        public float distanciaLlamar = 25f;
        [Tooltip("Distancia a la puerta para poder subirse (metros).")]
        public float distanciaSubir = 3.5f;
        public float velocidadMaxima = 8f;
        [Tooltip("Segundos para frenar desde la velocidad máxima.")]
        public float tiempoFrenar = 3.5f;

        [Header("Al subirse")]
        public string escenaCuarto = "Cuarto";
        public string mensajeAlVolver = "Volviste a casa en micro. ¡Buen recorrido! Si quieres volver al sendero, ve al computador.";
        [Tooltip("VR: segundos manteniendo el gatillo para subirse (evita subirse sin querer).")]
        public float mantenerVR = 1f;

        enum Estado { Contando, Disponible, Llegando, Estacionada, Subiendo }
        Estado estado = Estado.Contando;

        Transform micro;
        Transform jugador;
        CharacterController cuerpo;
        Vector3 puertaLocal;
        float contador;
        bool seAlejo;
        Vector3 ultimaPosMicro;
        float microQuieta;
        AudioSource motor;
        float mantenido;

        // Interfaz
        TextMeshProUGUI textoAviso;
        CanvasGroup grupoAviso;
        Image barraVR;
        Image negro;

        public bool Estacionada => estado == Estado.Estacionada;

        bool listo;

        void Start()
        {
            var pc = FindAnyObjectByType<PlayerController>();
            if (pc != null) { jugador = pc.transform; cuerpo = pc.GetComponent<CharacterController>(); }
            CrearInterfaz();
            Preparar();
        }

        /// <summary>Se prepara cuando ya tiene todo (no se apaga si al principio falta algo).</summary>
        bool Preparar()
        {
            if (listo) return true;
            if (intro == null) intro = FindAnyObjectByType<IntroMicro>();
            micro = intro != null ? intro.micro : null;
            if (micro == null || paradero == null || puntoEstacionar == null || jugador == null) return false;
            // La puerta: donde parte el jugador dentro de la micro (guardado en relación a la micro)
            Vector3 puerta = intro.puntoDentro != null ? intro.puntoDentro.position : micro.position;
            puertaLocal = micro.InverseTransformPoint(puerta);
            ultimaPosMicro = micro.position;
            listo = true;
            return true;
        }

        Vector3 Puerta => micro.TransformPoint(puertaLocal);

        static float DistanciaPlana(Vector3 a, Vector3 b) { a.y = b.y = 0f; return Vector3.Distance(a, b); }

        void Update()
        {
            if (!Preparar()) return;
            bool jugando = !EstadoJugador.Bloqueado && !MenuPausa.Abierto && (cuerpo == null || cuerpo.enabled);
            float distParadero = DistanciaPlana(jugador.position, paradero.position);

            // ¿Sigue la micro de la intro andando? (no tomarla hasta que se quede quieta o se oculte)
            if (micro.gameObject.activeInHierarchy && (micro.position - ultimaPosMicro).sqrMagnitude > 0.0001f) microQuieta = 0f;
            else microQuieta += Time.deltaTime;
            ultimaPosMicro = micro.position;

            switch (estado)
            {
                case Estado.Contando:
                    if (!jugando) break;
                    contador += Time.deltaTime;
                    if (distParadero > distanciaAlejarse) seAlejo = true;
                    if (contador >= esperaSegundos && seAlejo) estado = Estado.Disponible;
                    break;

                case Estado.Disponible:
                    if (jugando && distParadero < distanciaLlamar && microQuieta > 1f) StartCoroutine(Llegar());
                    break;

                case Estado.Estacionada:
                    RevisarSubida(jugando);
                    break;
            }

            if (estado != Estado.Estacionada) MostrarAviso(false);
        }

        // ------------------------------------------------------------------ la micro llega y se estaciona

        IEnumerator Llegar()
        {
            estado = Estado.Llegando;
            var puntos = new List<Vector3>();
            if (rutaLlegada != null) foreach (var p in rutaLlegada) if (p != null) puntos.Add(p.position);
            puntos.Add(puntoEstacionar.position);

            micro.gameObject.SetActive(true);
            Vector3 inicio = puntos[0];
            Vector3 siguiente = puntos.Count > 1 ? puntos[1] : puntoEstacionar.position + puntoEstacionar.forward;
            Vector3 dir = siguiente - inicio; dir.y = 0f;
            micro.SetPositionAndRotation(inicio, dir.sqrMagnitude > 0.01f ? Quaternion.LookRotation(dir.normalized) : puntoEstacionar.rotation);
            if (puntos.Count > 1) puntos.RemoveAt(0);

            PrepararMotor();
            float frenado = velocidadMaxima / Mathf.Max(0.5f, tiempoFrenar);
            float velocidad = velocidadMaxima * 0.8f; // ya viene andando
            int i = 0;
            while (i < puntos.Count)
            {
                float restante = Vector3.Distance(micro.position, puntos[i]);
                for (int k = i + 1; k < puntos.Count; k++) restante += Vector3.Distance(puntos[k - 1], puntos[k]);

                // Frena suave hasta detenerse justo en el punto de estacionar
                float vFreno = Mathf.Sqrt(2f * frenado * restante) + 0.15f;
                velocidad = Mathf.Min(velocidadMaxima, vFreno, velocidad + frenado * Time.deltaTime);

                Vector3 objetivo = puntos[i];
                Vector3 plano = objetivo - micro.position; plano.y = 0f;
                Quaternion mirar = restante < 10f || plano.sqrMagnitude < 0.01f
                    ? puntoEstacionar.rotation
                    : Quaternion.LookRotation(plano.normalized, Vector3.up);
                micro.rotation = Quaternion.RotateTowards(micro.rotation, mirar, 40f * Time.deltaTime * Mathf.Max(0.4f, velocidad / velocidadMaxima));
                micro.position = Vector3.MoveTowards(micro.position, objetivo, velocidad * Time.deltaTime);
                if (motor != null) motor.pitch = Mathf.Lerp(0.7f, 1.2f, velocidad / velocidadMaxima);

                if ((objetivo - micro.position).sqrMagnitude < 0.04f) i++;
                yield return null;
            }

            // Termina de acomodarse
            Quaternion desde = micro.rotation;
            for (float t = 0f; t < 0.6f; t += Time.deltaTime)
            {
                micro.rotation = Quaternion.Slerp(desde, puntoEstacionar.rotation, t / 0.6f);
                yield return null;
            }
            micro.SetPositionAndRotation(puntoEstacionar.position, puntoEstacionar.rotation);

            if (motor != null) { motor.pitch = 0.65f; motor.volume *= 0.5f; } // motor en ralentí
            yield return Esperar(0.4f);
            if (intro.sonidoPuerta != null) AudioSource.PlayClipAtPoint(intro.sonidoPuerta, Puerta, 0.9f);
            estado = Estado.Estacionada;
        }

        void PrepararMotor()
        {
            // La intro deja un AudioSource con el motor en la micro: se reutiliza
            foreach (var a in micro.GetComponents<AudioSource>())
                if (intro.sonidoMotor != null && a.clip == intro.sonidoMotor) { motor = a; break; }
            if (motor == null && intro.sonidoMotor != null)
            {
                motor = micro.gameObject.AddComponent<AudioSource>();
                motor.clip = intro.sonidoMotor;
                motor.loop = true;
                motor.spatialBlend = 1f;
                motor.minDistance = 4f;
                motor.maxDistance = 80f;
            }
            if (motor != null)
            {
                motor.volume = intro.volumenMotor;
                if (!motor.isPlaying) motor.Play();
            }
        }

        // ------------------------------------------------------------------ subirse

        void RevisarSubida(bool jugando)
        {
            bool cerca = jugando && DistanciaPlana(jugador.position, Puerta) < distanciaSubir;
            bool vr = EstadoJugador.EnVR;
            MostrarAviso(cerca);
            if (!cerca) { mantenido = 0f; ActualizarBarra(); return; }

            if (vr)
            {
                textoAviso.text = "Mantén el gatillo para subir a la micro y volver a casa";
                if (BotonXR(CommonUsages.triggerButton)) mantenido += Time.deltaTime;
                else mantenido = 0f;
                ActualizarBarra();
                if (mantenido >= mantenerVR) StartCoroutine(Subir());
            }
            else
            {
                textoAviso.text = "Presiona <b>E</b> para subir a la micro y volver a casa";
                bool presiono = Keyboard.current != null && (Keyboard.current.eKey.wasPressedThisFrame || Keyboard.current.enterKey.wasPressedThisFrame);
                if (Gamepad.current != null && Gamepad.current.buttonSouth.wasPressedThisFrame) presiono = true;
                if (presiono) StartCoroutine(Subir());
            }
        }

        IEnumerator Subir()
        {
            if (estado == Estado.Subiendo) yield break;
            estado = Estado.Subiendo;
            MostrarAviso(false);
            EstadoJugador.AbrirVentana(); // el jugador se queda quieto
            if (intro.sonidoPuerta != null) AudioSource.PlayClipAtPoint(intro.sonidoPuerta, Puerta, 0.9f);

            for (float t = 0f; t < 1.2f; t += Time.unscaledDeltaTime)
            {
                negro.color = new Color(0f, 0f, 0f, Mathf.SmoothStep(0f, 1f, t / 1.2f));
                AudioListener.volume = 1f - t / 1.2f;
                yield return null;
            }
            negro.color = Color.black;
            yield return null;

            Inventario.VolverDelSendero = true;           // el equipo sigue en la mochila
            Inventario.MensajeAlVolver = mensajeAlVolver;
            EstadoJugador.CerrarVentana();
            AudioListener.volume = 1f;
            SceneManager.LoadScene(escenaCuarto);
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

        static IEnumerator Esperar(float s) { for (float t = 0f; t < s; t += Time.deltaTime) yield return null; }

        // ------------------------------------------------------------------ interfaz (aviso y fundido)

        void CrearInterfaz()
        {
            // Aviso abajo al centro (en VR sigue a la cabeza)
            var go = new GameObject("Micro de regreso (aviso)");
            go.transform.SetParent(transform, false);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 400;
            var escalador = go.AddComponent<CanvasScaler>();
            escalador.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            escalador.referenceResolution = new Vector2(1920f, 1080f);
            escalador.matchWidthOrHeight = 0.5f;
            grupoAviso = go.AddComponent<CanvasGroup>();
            grupoAviso.alpha = 0f;
            grupoAviso.blocksRaycasts = false;

            var fondo = new GameObject("Fondo", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            fondo.transform.SetParent(go.transform, false);
            fondo.color = SendaEstilo.Panel;
            fondo.raycastTarget = false;
            var rf = fondo.rectTransform;
            rf.anchorMin = rf.anchorMax = new Vector2(0.5f, 0f);
            rf.pivot = new Vector2(0.5f, 0f);
            rf.anchoredPosition = new Vector2(0f, 120f);
            rf.sizeDelta = new Vector2(900f, 96f);

            textoAviso = new GameObject("Texto", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            textoAviso.transform.SetParent(fondo.transform, false);
            var fuente = BuscarFuente();
            if (fuente != null) textoAviso.font = fuente;
            textoAviso.fontSize = 30f;
            textoAviso.color = Color.white;
            textoAviso.alignment = TextAlignmentOptions.Center;
            textoAviso.raycastTarget = false;
            var rt = textoAviso.rectTransform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(24f, 10f); rt.offsetMax = new Vector2(-24f, -10f);

            barraVR = new GameObject("Barra (VR)", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            barraVR.transform.SetParent(fondo.transform, false);
            barraVR.color = SendaEstilo.Naranja;
            barraVR.raycastTarget = false;
            var rb = barraVR.rectTransform;
            rb.anchorMin = new Vector2(0f, 0f); rb.anchorMax = new Vector2(0f, 0f);
            rb.pivot = new Vector2(0f, 0f);
            rb.sizeDelta = new Vector2(0f, 6f);

            var adaptable = go.AddComponent<CanvasAdaptable>();
            adaptable.seguirCabeza = true;
            adaptable.distancia = 0.9f;

            // Fundido a negro (en VR, pegado delante de los ojos como en la intro)
            var goNegro = new GameObject("Micro de regreso (fundido)");
            var cNegro = goNegro.AddComponent<Canvas>();
            cNegro.sortingOrder = 1000;
            negro = new GameObject("Negro", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            negro.transform.SetParent(goNegro.transform, false);
            negro.color = new Color(0f, 0f, 0f, 0f);
            negro.raycastTarget = false;
            var rn = negro.rectTransform;
            rn.anchorMin = Vector2.zero; rn.anchorMax = Vector2.one; rn.offsetMin = rn.offsetMax = Vector2.zero;
            var cam = Camera.main;
            if (EstadoJugador.EnVR && cam != null)
            {
                cNegro.renderMode = RenderMode.WorldSpace;
                goNegro.transform.SetParent(cam.transform, false);
                goNegro.transform.localPosition = new Vector3(0f, 0f, 0.3f);
                ((RectTransform)goNegro.transform).sizeDelta = new Vector2(100f, 100f);
                goNegro.transform.localScale = Vector3.one * 0.05f;
                var mat = new Material(Graphic.defaultGraphicMaterial);
                mat.SetInt("unity_GUIZTestMode", (int)CompareFunction.Always);
                negro.material = mat;
            }
            else
            {
                cNegro.renderMode = RenderMode.ScreenSpaceOverlay;
                goNegro.transform.SetParent(transform, false);
            }
        }

        void MostrarAviso(bool mostrar)
        {
            if (grupoAviso == null) return;
            grupoAviso.alpha = Mathf.MoveTowards(grupoAviso.alpha, mostrar ? 1f : 0f, Time.unscaledDeltaTime * 4f);
        }

        void ActualizarBarra()
        {
            if (barraVR == null) return;
            float ancho = ((RectTransform)barraVR.transform.parent).rect.width;
            barraVR.rectTransform.sizeDelta = new Vector2(ancho * Mathf.Clamp01(mantenido / Mathf.Max(0.1f, mantenerVR)), 6f);
        }

        static TMP_FontAsset BuscarFuente()
        {
            TMP_FontAsset cualquiera = null;
            foreach (var f in Resources.FindObjectsOfTypeAll<TMP_FontAsset>())
            {
                if (f.name.Contains("Nunito")) return f;
                if (cualquiera == null) cualquiera = f;
            }
            return cualquiera != null ? cualquiera : TMP_Settings.defaultFontAsset;
        }

        // ------------------------------------------------------------------ ayuda en el editor

        void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0.5f, 0.1f);
            Vector3? anterior = null;
            if (rutaLlegada != null)
                foreach (var p in rutaLlegada)
                {
                    if (p == null) continue;
                    Gizmos.DrawWireSphere(p.position, 0.6f);
                    if (anterior.HasValue) Gizmos.DrawLine(anterior.Value, p.position);
                    anterior = p.position;
                }
            if (puntoEstacionar != null)
            {
                if (anterior.HasValue) Gizmos.DrawLine(anterior.Value, puntoEstacionar.position);
                Gizmos.DrawWireCube(puntoEstacionar.position + Vector3.up * 1.5f, new Vector3(2.5f, 3f, 2.5f));
                Gizmos.DrawRay(puntoEstacionar.position + Vector3.up * 1.5f, puntoEstacionar.forward * 4f);
            }
            if (paradero != null)
            {
                Gizmos.color = new Color(0.3f, 0.6f, 1f, 0.6f);
                Gizmos.DrawWireSphere(paradero.position, distanciaLlamar);
            }
        }
    }
}
