using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace SendaVR
{
    /// <summary>
    /// Intro de la experiencia: el jugador parte dentro de la micro, se baja, la micro se va por su ruta
    /// y la cámara mira de izquierda a derecha. Después el jugador toma el control.
    ///
    ///  - PC: la cámara hace todo el recorrido (bajar los escalones y mirar a los lados), sin fundidos.
    ///  - VR: mover la cabeza por ti marea, así que se hace con fundidos a negro: ves la micro por dentro,
    ///        fundido, apareces abajo y ves cómo se va la micro (miras tú, con tu cabeza).
    ///
    /// El jugador termina donde está ubicado en la escena ("abajo"), mirando hacia donde mira el Jugador.
    /// Lo arma solo el menú Senda/Intro/Crear intro de la micro.
    /// </summary>
    public class IntroMicro : MonoBehaviour
    {
        [Tooltip("Desmárcalo para saltarte la intro mientras pruebas otras cosas.")]
        public bool activa = true;

        [Header("Micro")]
        [Tooltip("La micro (el objeto que se mueve).")]
        public Transform micro;
        [Tooltip("Dónde están los pies del jugador al empezar, dentro de la micro (junto a la puerta).")]
        public Transform puntoDentro;
        [Tooltip("Por dónde se va la micro, en orden. Ponlos sobre el camino.")]
        public Transform[] ruta;
        public float velocidadMaxima = 9f;
        [Tooltip("Segundos que tarda en llegar a la velocidad máxima.")]
        public float tiempoAcelerar = 4f;
        [Tooltip("Esconder la micro cuando llega al final de la ruta.")]
        public bool ocultarAlFinal = true;

        [Header("Tiempos (segundos)")]
        public float esperaInicial = 1.2f;
        public float duracionBajar = 2.4f;
        [Tooltip("Mirar de izquierda a derecha (solo PC).")]
        public float duracionMirar = 5f;
        [Tooltip("Cuánto gira la cámara hacia cada lado al mirar (grados).")]
        public float anguloMirar = 60f;
        [Tooltip("VR: segundos que te quedas mirando cómo se va la micro antes de tener el control.")]
        public float esperaFinalVR = 3f;

        [Header("Sonidos (opcionales)")]
        public AudioClip sonidoPuerta;
        public AudioClip sonidoMotor;
        [Range(0f, 1f)] public float volumenMotor = 0.7f;

        PlayerController jugador;
        CharacterController cuerpo;
        Transform camara;
        Image fundido;
        Canvas canvasFundido;
        AudioSource audioMotor;

        IEnumerator Start()
        {
            if (!activa) yield break;

            jugador = FindAnyObjectByType<PlayerController>();
            if (jugador == null || puntoDentro == null)
            {
                Debug.LogWarning("[Senda] IntroMicro: falta el Jugador o el Punto Dentro.", this);
                yield break;
            }
            cuerpo = jugador.GetComponent<CharacterController>();
            camara = jugador.playerCamera != null ? jugador.playerCamera.transform : Camera.main.transform;

            // Bloquear al jugador durante la intro
            EstadoJugador.AbrirVentana();
            EstadoJugador.CursorPropio = true;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            if (cuerpo != null) cuerpo.enabled = false;

            Vector3 abajo = jugador.transform.position;
            Quaternion rotacionFinal = Quaternion.Euler(0f, jugador.transform.eulerAngles.y, 0f);
            Vector3 adelante = rotacionFinal * Vector3.forward;

            jugador.transform.SetPositionAndRotation(puntoDentro.position, rotacionFinal);

            // Unos frames para que el visor VR (si hay) alcance a iniciarse
            for (int f = 0; f < 10 && !MostrarSoloEnVR.VisorActivo(); f++) yield return null;
            bool vr = MostrarSoloEnVR.VisorActivo();
            if (vr)
            {
                // El fundido a negro solo se usa en VR (para bajarse sin mover la cabeza por ti)
                CrearFundido();
                Fundir(1f);
            }
            jugador.transform.SetPositionAndRotation(puntoDentro.position, rotacionFinal);

            if (vr) yield return IntroVR(abajo);
            else yield return IntroPC(abajo, adelante);

            // Fin: el jugador toma el control
            jugador.transform.SetPositionAndRotation(abajo, rotacionFinal);
            if (!vr)
            {
                camara.localRotation = Quaternion.identity;
                jugador.FijarInclinacion(0f);
            }
            if (cuerpo != null) cuerpo.enabled = true;
            EstadoJugador.CerrarVentana();   // vuelve a capturar el mouse en PC
            if (canvasFundido != null) Destroy(canvasFundido.gameObject);
        }

        // ------------------------------------------------------------------ PC

        IEnumerator IntroPC(Vector3 abajo, Vector3 adelante)
        {
            Vector3 dentro = puntoDentro.position;
            Vector3 salida = abajo - dentro;
            salida.y = 0f;
            float anguloSalida = salida.sqrMagnitude > 1e-4f ? Vector3.SignedAngle(adelante, salida, Vector3.up) : 0f;

            // 1) Dentro de la micro, mirando hacia la puerta
            camara.localRotation = Quaternion.Euler(5f, anguloSalida, 0f);
            Sonar(sonidoPuerta, dentro, 0.8f);
            yield return Esperar(esperaInicial);

            // 2) Bajar los escalones
            for (float t = 0f; t < duracionBajar; t += Time.deltaTime)
            {
                float s = t / duracionBajar;
                float avance = Mathf.SmoothStep(0f, 1f, s);
                Vector3 p = Vector3.Lerp(dentro, abajo, avance);
                // Dos escalones: la altura baja de golpe (suave) en dos momentos
                float escalones = 0.5f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 0.45f, s))
                                + 0.5f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.6f, 0.75f, s));
                p.y = Mathf.Lerp(dentro.y, abajo.y, escalones);
                jugador.transform.position = p;

                // Mira un poco hacia abajo mientras baja
                float mirarAbajo = Mathf.Sin(Mathf.Clamp01(s * 1.2f) * Mathf.PI) * 18f;
                camara.localRotation = Quaternion.Euler(5f + mirarAbajo, anguloSalida, 0f);
                yield return null;
            }
            jugador.transform.position = abajo;

            // 3) La micro se va, y la cámara mira de izquierda a derecha
            StartCoroutine(IrseMicro());
            float[] tiempos = { 0f, 0.35f, 0.75f, 1f };
            float[] angulos = { anguloSalida, -anguloMirar, anguloMirar * 0.9f, 0f };
            for (float t = 0f; t < duracionMirar; t += Time.deltaTime)
            {
                float s = t / duracionMirar;
                int i = 0;
                while (i < tiempos.Length - 2 && s > tiempos[i + 1]) i++;
                float k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(tiempos[i], tiempos[i + 1], s));
                float angulo = Mathf.LerpAngle(angulos[i], angulos[i + 1], k);
                float inclinacion = Mathf.Lerp(5f, 0f, Mathf.Clamp01(s * 3f));
                camara.localRotation = Quaternion.Euler(inclinacion, angulo, 0f);
                yield return null;
            }
        }

        // ------------------------------------------------------------------ VR

        IEnumerator IntroVR(Vector3 abajo)
        {
            Sonar(sonidoPuerta, puntoDentro.position, 0.8f);
            yield return Fundido(1f, 0f, 0.8f);
            yield return Esperar(esperaInicial + 0.8f);

            // Fundido para "bajarse" sin mover la cabeza por ti
            yield return Fundido(0f, 1f, 0.45f);
            jugador.transform.position = abajo;
            yield return Esperar(0.2f);
            yield return Fundido(1f, 0f, 0.6f);

            StartCoroutine(IrseMicro());
            yield return Esperar(esperaFinalVR);
        }

        // ------------------------------------------------------------------ la micro se va

        IEnumerator IrseMicro()
        {
            if (micro == null || ruta == null || ruta.Length == 0) yield break;

            if (sonidoMotor != null)
            {
                audioMotor = micro.gameObject.AddComponent<AudioSource>();
                audioMotor.clip = sonidoMotor;
                audioMotor.loop = true;
                audioMotor.spatialBlend = 1f;
                audioMotor.minDistance = 4f;
                audioMotor.maxDistance = 80f;
                audioMotor.volume = volumenMotor;
                audioMotor.Play();
            }

            float alturaSobreRuta = micro.position.y - ruta[0].position.y;
            float velocidad = 0f;
            float tiempo = 0f;
            int i = 0;
            while (i < ruta.Length)
            {
                if (ruta[i] == null) { i++; continue; }
                tiempo += Time.deltaTime;
                velocidad = velocidadMaxima * Mathf.SmoothStep(0f, 1f, tiempo / Mathf.Max(0.01f, tiempoAcelerar));

                Vector3 objetivo = ruta[i].position + Vector3.up * alturaSobreRuta;
                Vector3 hacia = objetivo - micro.position;
                Vector3 plano = new Vector3(hacia.x, 0f, hacia.z);
                if (plano.sqrMagnitude > 0.01f)
                {
                    Quaternion mirar = Quaternion.LookRotation(plano.normalized, Vector3.up);
                    micro.rotation = Quaternion.RotateTowards(micro.rotation, mirar, 45f * Time.deltaTime * Mathf.Max(0.3f, velocidad / velocidadMaxima));
                }
                micro.position = Vector3.MoveTowards(micro.position, objetivo, velocidad * Time.deltaTime);
                if (audioMotor != null) audioMotor.pitch = Mathf.Lerp(0.75f, 1.25f, velocidad / velocidadMaxima);

                if ((objetivo - micro.position).sqrMagnitude < 0.25f) i++;
                yield return null;
            }

            if (ocultarAlFinal) micro.gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------ fundido a negro

        void CrearFundido()
        {
            var go = new GameObject("Fundido intro");
            canvasFundido = go.AddComponent<Canvas>();
            canvasFundido.sortingOrder = 1000;
            fundido = new GameObject("Negro").AddComponent<Image>();
            fundido.transform.SetParent(go.transform, false);
            fundido.color = Color.black;
            fundido.raycastTarget = false;
            var r = fundido.rectTransform;

            if (MostrarSoloEnVR.VisorActivo())
            {
                // En VR: un panel negro grande pegado delante de los ojos, dibujado encima de todo
                canvasFundido.renderMode = RenderMode.WorldSpace;
                go.transform.SetParent(camara, false);
                go.transform.localPosition = new Vector3(0f, 0f, 0.3f);
                ((RectTransform)go.transform).sizeDelta = new Vector2(100f, 100f);
                go.transform.localScale = Vector3.one * 0.05f;
                var mat = new Material(Graphic.defaultGraphicMaterial);
                mat.SetInt("unity_GUIZTestMode", (int)CompareFunction.Always);
                fundido.material = mat;
            }
            else canvasFundido.renderMode = RenderMode.ScreenSpaceOverlay;

            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = r.offsetMax = Vector2.zero;
        }

        void Fundir(float alfa)
        {
            if (fundido != null) fundido.color = new Color(0f, 0f, 0f, alfa);
        }

        IEnumerator Fundido(float desde, float hasta, float duracion)
        {
            for (float t = 0f; t < duracion; t += Time.deltaTime)
            {
                Fundir(Mathf.Lerp(desde, hasta, t / duracion));
                yield return null;
            }
            Fundir(hasta);
        }

        static IEnumerator Esperar(float segundos)
        {
            for (float t = 0f; t < segundos; t += Time.deltaTime) yield return null;
        }

        void Sonar(AudioClip clip, Vector3 donde, float volumen)
        {
            if (clip != null) AudioSource.PlayClipAtPoint(clip, donde, volumen);
        }

        // ------------------------------------------------------------------ ayuda en el editor

        void OnDrawGizmos()
        {
            if (puntoDentro != null)
            {
                Gizmos.color = new Color(0.3f, 0.9f, 0.4f);
                Gizmos.DrawWireSphere(puntoDentro.position, 0.25f);
                Gizmos.DrawLine(puntoDentro.position, puntoDentro.position + Vector3.up * 1.7f);
            }
            if (ruta == null) return;
            Gizmos.color = new Color(0.3f, 0.7f, 1f);
            Vector3? anterior = micro != null ? micro.position : (Vector3?)null;
            foreach (var p in ruta)
            {
                if (p == null) continue;
                Gizmos.DrawSphere(p.position, 0.35f);
                if (anterior.HasValue) Gizmos.DrawLine(anterior.Value, p.position);
                anterior = p.position;
            }
        }
    }
}
