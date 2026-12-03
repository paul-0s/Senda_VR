using System.Collections;
using UnityEngine;

namespace SendaVR
{
    /// <summary>
    /// Al empezar, ubica este objeto (por ejemplo el canvas del menú) frente a la cámara,
    /// a la altura de los ojos. Sirve en PC y en VR (donde la altura de la cabeza la da el visor).
    /// Mientras se lee una pantalla el panel queda fijo; cuando aparece una pantalla nueva y el jugador
    /// está mirando hacia otro lado (más de "anguloRecentrar"), el panel se vuelve a poner frente a él.
    /// </summary>
    public class PanelFrente : MonoBehaviour
    {
        public float distancia = 2.2f;
        [Tooltip("Cuánto más abajo de los ojos queda el centro del panel (metros).")]
        public float bajarCentro = 0.1f;
        [Tooltip("Si al cambiar de pantalla el jugador mira a más de estos grados del panel, este se reubica frente a él.")]
        public float anguloRecentrar = 20f;

        NavegadorPantallas nav;
        bool listo;

        void OnEnable()
        {
            nav = GetComponent<NavegadorPantallas>();
            if (nav != null) nav.AlCambiarPantalla += AlCambiar;
        }

        void OnDisable()
        {
            if (nav != null) nav.AlCambiarPantalla -= AlCambiar;
        }

        IEnumerator Start()
        {
            yield return null; // espera un cuadro para que el visor entregue la posición de la cabeza
            Ubicar();
            listo = true;
        }

        void AlCambiar(PantallaBase p)
        {
            if (!listo) return;
            var cam = Camera.main;
            if (cam == null) return;
            var mirada = Plano(cam.transform.forward);
            var haciaPanel = Plano(transform.position - cam.transform.position);
            if (Vector3.Angle(mirada, haciaPanel) > anguloRecentrar) Ubicar();
        }

        /// <summary>Pone el panel frente a la mirada actual (solo gira en horizontal).</summary>
        public void Ubicar()
        {
            var cam = Camera.main;
            if (cam == null) return;
            var adelante = Plano(cam.transform.forward);
            transform.position = cam.transform.position + adelante * distancia + Vector3.down * bajarCentro;
            transform.rotation = Quaternion.LookRotation(adelante, Vector3.up);
        }

        static Vector3 Plano(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude < 0.001f ? Vector3.forward : v.normalized;
        }
    }
}
