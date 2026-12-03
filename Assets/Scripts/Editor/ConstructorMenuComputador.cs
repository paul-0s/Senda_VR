using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace SendaVR.EditorTools
{
    /// <summary>
    /// "Senda.vr > Cuarto > Agregar menú del computador":
    /// arma en la escena Cuarto el menú de Figma "Menú" (menú principal + elegir sendero)
    /// que aparece al hacer clic en el computador (con zoom a la pantalla).
    /// Se puede volver a ejecutar: reemplaza el menú anterior.
    /// </summary>
    public static partial class ConstructorMenuSenda
    {
        const string NombreMenuComputador = "Menu computador";
        static bool menuComputadorSilencioso;   // true = sin el mensaje final (lo usa "Restaurar sonidos")

        [MenuItem("Senda.vr/Cuarto/Agregar menú del computador", priority = 25)]
        static void AgregarMenuComputador()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("Senda.vr", "Detén el Play ▶ antes de construir.", "OK");
                return;
            }
            if (!File.Exists(EscenaCuarto))
            {
                EditorUtility.DisplayDialog("Senda.vr", "No encontré la escena Cuarto. Constrúyela primero (Senda.vr > Cuarto).", "OK");
                return;
            }
            if (SceneManager.GetActiveScene().path != EscenaCuarto)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                EditorSceneManager.OpenScene(EscenaCuarto, OpenSceneMode.Single);
            }

            var pc = Object.FindAnyObjectByType<Computador>();
            if (pc == null)
            {
                EditorUtility.DisplayDialog("Senda.vr",
                    "No encontré el computador en el cuarto.\nSelecciona la pantalla y usa Senda.vr > Cuarto > Marcar selección como... > Computador.", "OK");
                return;
            }

            ConfigurarImportadores();
            fuente = BuscarFuente();

            var viejo = GameObject.Find(NombreMenuComputador);
            if (viejo != null) Object.DestroyImmediate(viejo);

            // ---------------------------------------------------------------- canvas pegado a la pantalla del computador
            var canvasGO = new GameObject(NombreMenuComputador, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGO.layer = LayerMask.NameToLayer("UI");
            var canvas = canvasGO.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = Camera.main;
            canvasGO.GetComponent<CanvasScaler>().dynamicPixelsPerUnit = 2f;
            AgregarPorNombre(canvasGO, "UnityEngine.XR.Interaction.Toolkit.UI.TrackedDeviceGraphicRaycaster, Unity.XR.Interaction.Toolkit");
            var crt = (RectTransform)canvasGO.transform;
            crt.sizeDelta = new Vector2(1920, 1080);
            var jugadorPC = Object.FindAnyObjectByType<PlayerController>();
            Vector3 desdeDonde = jugadorPC != null ? jugadorPC.transform.position : (Camera.main != null ? Camera.main.transform.position : Vector3.zero);
            bool ubicado = UbicarEnPantalla(pc.gameObject, desdeDonde, crt);

            var cont = Nuevo("Contenido", crt);
            Estirar(cont);
            var grupo = canvasGO.AddComponent<CanvasGroup>();
            grupo.interactable = false;    // se usa solo al acercarse
            grupo.blocksRaycasts = false;

            var menu = canvasGO.AddComponent<MenuComputador>();
            menu.computador = pc;
            menu.grupo = grupo;

            // ---------------------------------------------------------------- menú principal
            var inicio = Nuevo("Pantalla menu principal", cont);
            Estirar(inicio);
            menu.pantallaInicio = inicio.gameObject.AddComponent<CanvasGroup>();
            var fondoMenu = Img("Fondo", inicio, Spr("menu_fondo_principal"), Color.white);
            Estirar(fondoMenu.rectTransform);
            fondoMenu.raycastTarget = true;   // bloquea clics hacia atrás
            var velo = Img("Velo", inicio, Spr("menu_velo"), Color.white);
            Estirar(velo.rectTransform);
            velo.raycastTarget = false;
            Logo("Logo inacap", inicio, "logo_inacap", 50, 32, 110, 32);
            Logo("Logo oculus", inicio, "logo_oculus", 184, 35, 118, 25);
            Logo("Logo senda.vr", inicio, "logo_senda_menu", 853, 251, 223, 194);

            var azul = new Color(77 / 255f, 118 / 255f, 221 / 255f);
            menu.botonEmpezar = BotonMenu("Boton Empezar", inicio, 709, 478, 502, 97, "Empezar", azul, 34);
            menu.botonAjustes = BotonMenu("Boton Ajustes", inicio, 709, 606, 502, 97, "Ajustes", azul, 34);
            menu.botonCreditos = BotonMenu("Boton Creditos", inicio, 709, 733, 502, 97, "Créditos", azul, 34);
            menu.avisoInicio = Aviso("Aviso", inicio, 710, 870, 500, 58, out menu.textoAvisoInicio);

            // ---------------------------------------------------------------- elegir sendero
            var parquesRT = Nuevo("Pantalla elegir sendero", cont);
            Estirar(parquesRT);
            menu.pantallaParques = parquesRT.gameObject.AddComponent<CanvasGroup>();

            var fondos = Nuevo("Fondos", parquesRT);
            Estirar(fondos);
            menu.fondoA = Img("Fondo A", fondos, null, Color.white);
            Estirar(menu.fondoA.rectTransform);
            menu.fondoA.raycastTarget = true;
            menu.fondoB = Img("Fondo B", fondos, null, new Color(1, 1, 1, 0));
            Estirar(menu.fondoB.rectTransform);
            menu.fondoB.raycastTarget = false;
            var degr = Img("Degradado", parquesRT, Spr("parque_degradado"), Color.white);
            Estirar(degr.rectTransform);
            degr.raycastTarget = false;

            // Volver (círculo gris con flecha, Group 67)
            var volver = Img("Boton Volver", parquesRT, Spr("circulo"), new Color(0.88f, 0.88f, 0.9f));
            Figma(volver.rectTransform, 89, 65, 62, 62);
            var flecha = Img("Flecha", volver.rectTransform, Spr("icono_volver") ?? Spr("flecha_circulo"), new Color(0.08f, 0.08f, 0.1f));
            flecha.preserveAspect = true;
            flecha.raycastTarget = false;
            Estirar(flecha.rectTransform, 16, 16, 16, 16);
            menu.botonVolver = volver.gameObject.AddComponent<Button>();
            menu.botonVolver.targetGraphic = volver;
            menu.botonVolver.transition = Selectable.Transition.None;
            var animVolver = volver.gameObject.AddComponent<BotonAnimado>();
            animVolver.fondo = volver;
            animVolver.colorNormal = new Color(0.88f, 0.88f, 0.9f);
            animVolver.colorHover = Color.white;

            Logo("Logo inacap", parquesRT, "logo_inacap", 1769, 80, 110, 32);

            var parque = Txt("PARQUE", parquesRT, "PARQUE", 112, Color.white, true, TextAlignmentOptions.TopLeft);
            Figma(parque.rectTransform, 105, 261, 430, 125);
            parque.textWrappingMode = TextWrappingModes.NoWrap;
            Logo("Icono montañas", parquesRT, "parque_icono_montana", 530, 280, 172, 60);

            var textos = Nuevo("Textos del parque", parquesRT);
            Estirar(textos);
            menu.grupoTexto = textos.gameObject.AddComponent<CanvasGroup>();
            menu.grupoTexto.blocksRaycasts = false;
            menu.textoNombre = Txt("Nombre", textos, "AGUAS DE RAMÓN", 52, Color.white, true, TextAlignmentOptions.TopLeft);
            Figma(menu.textoNombre.rectTransform, 108, 448, 860, 66);
            menu.textoNombre.textWrappingMode = TextWrappingModes.NoWrap;
            menu.textoDescripcion = Txt("Descripcion", textos, "", 24, Color.white, false, TextAlignmentOptions.TopJustified);
            Figma(menu.textoDescripcion.rectTransform, 109, 520, 788, 112);
            menu.textoDatos = Txt("Datos", textos, "", 24, Color.white, false, TextAlignmentOptions.TopLeft);
            menu.textoDatos.fontStyle = FontStyles.Italic;
            menu.textoDatos.lineSpacing = -6f;
            Figma(menu.textoDatos.rectTransform, 120, 636, 800, 112);

            menu.botonEmpezarSendero = BotonMenu("Boton Empezar sendero", parquesRT, 120, 764, 198, 67, "Empezar", new Color(31 / 255f, 103 / 255f, 170 / 255f), 26);
            menu.avisoParques = Aviso("Aviso", parquesRT, 345, 770, 600, 56, out menu.textoAvisoParques);

            // Carrusel de tarjetas (se recorta en el borde del diseño, también en VR)
            var carrusel = Nuevo("Carrusel", parquesRT);
            Estirar(carrusel);
            carrusel.gameObject.AddComponent<RectMask2D>();
            string[] claves = { "ramon", "macul", "hualtatas", "sancarlos" };
            menu.tarjetas = new RectTransform[claves.Length];
            for (int i = 0; i < claves.Length; i++)
            {
                var img = Img("Tarjeta " + claves[i], carrusel, Spr("parque_tarjeta_" + claves[i]), Color.white);
                var rt = img.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
                rt.pivot = new Vector2(0, 0);     // se apoya en el borde inferior (y = 898)
                rt.anchoredPosition = new Vector2(i == 0 ? 1000 : 1420 + (i - 1) * 332, -898);
                rt.sizeDelta = i == 0 ? new Vector2(380, 450) : new Vector2(292, 346);
                img.gameObject.AddComponent<CanvasGroup>();
                var marco = Img("Marco", rt, Spr("parque_tarjeta_marco"), new Color(1, 1, 1, i == 0 ? 1 : 0));
                Estirar(marco.rectTransform);
                marco.raycastTarget = false;
                var b = img.gameObject.AddComponent<Button>();
                b.targetGraphic = img;
                b.transition = Selectable.Transition.None;
                var anim = img.gameObject.AddComponent<BotonAnimado>();
                anim.fondo = img;
                anim.colorNormal = Color.white;
                anim.colorHover = Color.white;
                anim.escalaHover = 1.02f;
                menu.tarjetas[i] = rt;
            }

            // Puntos de paginación
            menu.puntos = new Image[claves.Length];
            for (int i = 0; i < claves.Length; i++)
            {
                var d = Img("Punto " + (i + 1), parquesRT, Spr("circulo"), new Color(0.48f, 0.48f, 0.48f));
                Figma(d.rectTransform, 905 + i * 31, 983, 18, 18);
                var b = d.gameObject.AddComponent<Button>();
                b.transition = Selectable.Transition.None;
                menu.puntos[i] = d;
            }

            // ---------------------------------------------------------------- datos de los parques
            string escenaRamon = string.IsNullOrEmpty(pc.escenaSendero) ? "OutdoorsScene" : pc.escenaSendero;
            menu.parques = new[]
            {
                new MenuComputador.Parque
                {
                    nombre = "Aguas de Ramón", disponible = true, escena = escenaRamon,
                    fondo = Spr("parque_fondo_ramon"), colorBoton = new Color(31 / 255f, 103 / 255f, 170 / 255f),
                    descripcion = "Atraviesa un denso bosque esclerófilo de peumos, cruza puentes colgantes, pasa por pequeñas cascadas (como una caída de agua de 5 metros) y ofrece miradores panorámicos hacia Santiago.",
                    datos = "•  Distancia: 6,5 km (circuito)\n•  Duración: 4 horas\n•  Dificultad: Media",
                },
                new MenuComputador.Parque
                {
                    nombre = "Quebrada de Macul", disponible = false,
                    fondo = Spr("parque_fondo_macul"), colorBoton = new Color(86 / 255f, 98 / 255f, 26 / 255f),
                    descripcion = "El Sendero Parque Natural Quebrada de Macul es una ruta de trekking de dificultad fácil a moderada, ideal para recorrer en familia o con amigos en la precordillera de Santiago (Peñalolén).",
                    datos = "•  Distancia: Alrededor de 4,3 a 5,1 km (solo ida hacia la cascada)\n•  Duración: 1,5 a 2 horas\n•  Dificultad: Fácil",
                },
                new MenuComputador.Parque
                {
                    nombre = "Las Hualtatas", disponible = false,
                    fondo = Spr("parque_fondo_hualtatas"), colorBoton = new Color(157 / 255f, 86 / 255f, 23 / 255f),
                    descripcion = "Bordea el estero Las Hualtatas, ve la vegetación de bosque esclerófilo como quillayes y culmina en una pequeña cascada o salto de agua. Se pueden observar la fauna y animales locales muy cerca.",
                    datos = "•  Distancia: 5 km\n•  Duración: 3 horas\n•  Dificultad: Fácil",
                },
                new MenuComputador.Parque
                {
                    nombre = "San Carlos de Apoquindo", disponible = false,
                    fondo = Spr("parque_fondo_sancarlos"), colorBoton = new Color(100 / 255f, 121 / 255f, 125 / 255f),
                    descripcion = "El sendero es una ruta precordillerana seca, con tierra suelta y matorral nativo. Ofrece vistas panorámicas de Santiago y conecta con hitos como el Morro Las Papas y el Alto del Naranjo.",
                    datos = "•  Distancia: 6,4 km\n•  Duración: 3 horas\n•  Dificultad: Media",
                },
            };
            menu.fondoA.sprite = menu.parques[0].fondo;
            menu.textoNombre.text = "AGUAS DE RAMÓN";
            menu.textoDescripcion.text = menu.parques[0].descripcion;
            menu.textoDatos.text = menu.parques[0].datos;
            menu.puntos[0].color = new Color(0.95f, 0.95f, 0.95f);

            // Fundido a negro al ir al sendero (encima de todo)
            menu.fundidoNegro = Img("Fundido", crt, null, new Color(0, 0, 0, 0));
            Estirar(menu.fundidoNegro.rectTransform);
            menu.fundidoNegro.raycastTarget = false;

            // ---------------------------------------------------------------- sonidos
            var sb = canvasGO.AddComponent<SonidoBotones>();
            sb.clic = AssetDatabase.LoadAssetAtPath<AudioClip>(Raiz + "/Audio/clic_boton.wav");
            sb.clicImportante = AssetDatabase.LoadAssetAtPath<AudioClip>(Raiz + "/Audio/clic_importante.wav");
            sb.error = AssetDatabase.LoadAssetAtPath<AudioClip>(Raiz + "/Audio/error_login.wav");
            sb.botonesImportantes = new[] { "Boton Empezar", "Boton Empezar sendero" };
            menu.spritePuntero = Spr("circulo");
            menu.relleno = 0.7f;           // la pantalla ocupa ~70 % del ancho de la vista (texto legible)
            menu.distanciaMinima = 0.3f;

            if (Object.FindAnyObjectByType<UnityEngine.EventSystems.EventSystem>() == null) CrearEventSystem(false);

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());

            int faltan = 0;
            foreach (var n in new[] { "menu_fondo_principal", "parque_fondo_ramon", "parque_tarjeta_ramon", "parque_degradado", "parque_icono_montana" })
                if (Spr(n) == null) faltan++;
            if (!menuComputadorSilencioso)
            EditorUtility.DisplayDialog("Senda.vr",
                "Menú del computador listo en la escena Cuarto.\n\n" +
                (ubicado ? "" : "⚠ No pude calcular la forma de la pantalla: revisa la posición de \"Menu computador\".\n\n") +
                "• El menú se ve en la pantalla del computador.\n" +
                "• Clic en el computador: la cámara se acerca y queda centrada en la pantalla. Mueves la cabeza con el mouse, apuntas con el punto y haces clic.\n" +
                "• Esc: salir del computador. Flechas ← →: cambiar de parque. Retroceso: volver al menú principal.\n" +
                (sb.error != null ? "" : "\n(Falta Audio/error_login.wav)\n") +
                (faltan == 0 ? "" : "\n⚠ Faltan " + faltan + " imágenes en Sprites/MenuComputador (presiona Ctrl+R y vuelve a ejecutar).\n") +
                "\nSi el menú no calza con la pantalla: selecciona \"Menu computador\" y ajústalo con las herramientas Mover / Escalar (se guarda con la escena).\n" +
                "Si el acercamiento no queda bien: crea un objeto vacío donde quieras que quede la cámara, mirando a la pantalla, y arrástralo a 'Punto Zoom'.", "OK");
        }

        /// <summary>
        /// Calcula dónde está la pantalla del monitor (cara delgada que mira al jugador) y pone el canvas encima.
        /// Supone un monitor tipo iMac: la pantalla ocupa casi todo el ancho y está arriba (abajo va el mentón y el pie).
        /// </summary>
        static bool UbicarEnPantalla(GameObject monitor, Vector3 jugador, RectTransform canvas)
        {
            var puntos = new System.Collections.Generic.List<Vector3>();
            foreach (var mf in monitor.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null || !mf.sharedMesh.isReadable && !Application.isEditor) continue;
                var vs = mf.sharedMesh.vertices;
                int paso = Mathf.Max(1, vs.Length / 4000);
                for (int i = 0; i < vs.Length; i += paso) puntos.Add(mf.transform.TransformPoint(vs[i]));
            }
            if (puntos.Count < 4)
                foreach (var r in monitor.GetComponentsInChildren<Renderer>())
                {
                    var b = r.bounds;
                    puntos.Add(b.min); puntos.Add(b.max);
                    puntos.Add(new Vector3(b.min.x, b.min.y, b.max.z)); puntos.Add(new Vector3(b.max.x, b.max.y, b.min.z));
                }
            if (puntos.Count < 4) return false;

            // Probar con los ejes del objeto y con los del mundo; quedarse con los que dejan la caja más delgada
            Vector3[][] juegos =
            {
                new[] { monitor.transform.right, monitor.transform.up, monitor.transform.forward },
                new[] { Vector3.right, Vector3.up, Vector3.forward },
            };
            float mejor = float.MaxValue;
            Vector3 normal = Vector3.forward, lado = Vector3.right, arriba = Vector3.up;
            float minN = 0, maxN = 0, minL = 0, maxL = 0, minA = 0, maxA = 0;
            foreach (var ejes in juegos)
            {
                int iv = 0;
                for (int k = 1; k < 3; k++) if (Mathf.Abs(Vector3.Dot(ejes[k], Vector3.up)) > Mathf.Abs(Vector3.Dot(ejes[iv], Vector3.up))) iv = k;
                var v = ejes[iv] * Mathf.Sign(Vector3.Dot(ejes[iv], Vector3.up));
                var otros = new System.Collections.Generic.List<Vector3>();
                for (int k = 0; k < 3; k++) if (k != iv) otros.Add(ejes[k]);
                Rango(puntos, otros[0], out var a0, out var b0);
                Rango(puntos, otros[1], out var a1, out var b1);
                bool primeroEsNormal = (b0 - a0) < (b1 - a1);
                var n = primeroEsNormal ? otros[0] : otros[1];
                var l = primeroEsNormal ? otros[1] : otros[0];
                float grosor = primeroEsNormal ? b0 - a0 : b1 - a1;
                if (grosor >= mejor) continue;
                mejor = grosor;
                normal = n; lado = l; arriba = v;
                Rango(puntos, normal, out minN, out maxN);
                Rango(puntos, lado, out minL, out maxL);
                Rango(puntos, arriba, out minA, out maxA);
            }

            // la normal apunta hacia el jugador
            var centroCaja = normal * (minN + maxN) / 2f + lado * (minL + maxL) / 2f + arriba * (minA + maxA) / 2f;
            if (Vector3.Dot(jugador - centroCaja, normal) < 0f)
            {
                normal = -normal;
                float t = minN; minN = -maxN; maxN = -t;
            }
            lado = Vector3.Cross(arriba, normal).normalized;   // derecha vista desde el jugador
            Rango(puntos, lado, out minL, out maxL);

            float ancho = (maxL - minL) * 0.93f;
            float altoTotal = maxA - minA;
            float alto = Mathf.Min(ancho * 9f / 16f, altoTotal * 0.92f);
            ancho = alto * 16f / 9f;
            float bisel = (maxL - minL) * 0.035f;
            float centroArriba = maxA - bisel - alto / 2f;
            // el frente de la pantalla: solo con los puntos a la altura de la pantalla (el pie puede sobresalir más)
            float frente = float.MinValue;
            float abajoPantalla = centroArriba - alto / 2f;
            foreach (var p in puntos)
            {
                float h = Vector3.Dot(p, arriba);
                if (h < abajoPantalla || h > maxA) continue;
                float dn = Vector3.Dot(p, normal);
                if (dn > frente) frente = dn;
            }
            if (frente == float.MinValue) frente = maxN;
            Vector3 centro = normal * (frente + 0.004f) + lado * (minL + maxL) / 2f + arriba * centroArriba;

            canvas.position = centro;
            canvas.rotation = Quaternion.LookRotation(-normal, arriba);   // el canvas se ve desde el lado del jugador
            canvas.localScale = Vector3.one * (ancho / 1920f);
            return true;
        }

        static void Rango(System.Collections.Generic.List<Vector3> pts, Vector3 eje, out float min, out float max)
        {
            min = float.MaxValue; max = float.MinValue;
            foreach (var p in pts)
            {
                float d = Vector3.Dot(p, eje);
                if (d < min) min = d;
                if (d > max) max = d;
            }
        }

        static Image Logo(string nombre, RectTransform padre, string sprite, float x, float y, float w, float h)
        {
            var img = Img(nombre, padre, Spr(sprite), Color.white);
            img.preserveAspect = true;
            img.raycastTarget = false;
            if (img.sprite == null) img.enabled = false;   // sin imagen no dibuja un cuadro blanco
            Figma(img.rectTransform, x, y, w, h);
            return img;
        }

        /// <summary>Botón rectangular con esquinas redondeadas (como en el Figma del menú).</summary>
        static Button BotonMenu(string nombre, RectTransform padre, float x, float y, float w, float h, string texto, Color color, float tamTexto)
        {
            var img = Img(nombre, padre, Spr("panel_redondeado"), color);
            Figma(img.rectTransform, x, y, w, h);
            img.rectTransform.pivot = new Vector2(0.5f, 0.5f);           // crece desde el centro al pasar el mouse
            img.rectTransform.anchoredPosition = new Vector2(x + w / 2f, -y - h / 2f);
            if (img.type == Image.Type.Sliced) img.pixelsPerUnitMultiplier = 1.4f;
            var b = img.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            b.transition = Selectable.Transition.None;
            var anim = img.gameObject.AddComponent<BotonAnimado>();
            anim.fondo = img;
            anim.colorNormal = color;
            anim.colorHover = Color.Lerp(color, Color.white, 0.15f);
            var t = Txt("Texto", img.rectTransform, texto, tamTexto, Color.white, true, TextAlignmentOptions.Center);
            Estirar(t.rectTransform, 8, 0, 8, 0);
            return b;
        }

        static CanvasGroup Aviso(string nombre, RectTransform padre, float x, float y, float w, float h, out TextMeshProUGUI texto)
        {
            var img = Img(nombre, padre, Spr("pildora"), new Color(20 / 255f, 24 / 255f, 29 / 255f, 0.92f));
            Figma(img.rectTransform, x, y, w, h);
            img.raycastTarget = false;
            var g = img.gameObject.AddComponent<CanvasGroup>();
            g.alpha = 0f;
            g.blocksRaycasts = false;
            g.interactable = false;
            texto = Txt("Texto", img.rectTransform, "Próximamente disponible", 24, SendaEstilo.Error, true, TextAlignmentOptions.Center);
            Estirar(texto.rectTransform, 20, 0, 20, 0);
            texto.enableAutoSizing = true;
            texto.fontSizeMin = 16;
            texto.fontSizeMax = 24;
            return g;
        }
    }
}
