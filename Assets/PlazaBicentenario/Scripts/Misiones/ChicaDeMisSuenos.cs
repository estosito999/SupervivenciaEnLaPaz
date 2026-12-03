using System.Collections.Generic;
using SupervivenciaEnLaPaz.Utilidades;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

namespace SupervivenciaEnLaPaz
{
    /// <summary>
    /// NPC especial de final del juego. Permite al jugador acercarse y presionar 'E'
    /// en cualquier momento para declararse:
    /// - Si GestorMisiones.MisionesCompletadas es true -> Final Bueno (acepta).
    /// - Si GestorMisiones.MisionesCompletadas es false -> Final Malo (rechaza y se aleja caminando).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ChicaDeMisSuenos : MonoBehaviour
    {
        private enum EstadoChica
        {
            Esperando,
            Aceptada,
            RechazadaAlejandose,
            Retirada
        }

        private static readonly List<ChicaDeMisSuenos> activas = new();
        private static readonly int HashSpeed = Animator.StringToHash("Speed");
        private static readonly int HashVelocidad = Animator.StringToHash("Velocidad");
        private static readonly int HashEstaCaminando = Animator.StringToHash("EstaCaminando");
        private static readonly int HashCaminando = Animator.StringToHash("Caminando");

        [Header("Referencias")]
        [SerializeField] private GestorMisiones gestorMisiones;
        [Tooltip("Opcional: si el Animator no tiene AnimatorController asignado, usará este (ej. Peaton.controller con Idle y Caminar).")]
        [SerializeField] private RuntimeAnimatorController controladorRespaldo;

        [Header("Interacción (Tecla E)")]
        [SerializeField, Min(0.8f)] private float distanciaInteraccion = 3.2f;
        [SerializeField] private bool mirarAlJugadorMientrasEspera = true;
        [SerializeField] private bool actualizarCartelFinalBueno = true;
        [SerializeField] private bool permitirReintentoTrasMisiones;

        [Header("Diálogos en HUD")]
        [SerializeField] private string promptAcercarse = "Pulsa [E] para declararte";
        [SerializeField] private string tituloAceptacion = "Final Bueno · Chica de tus sueños";
        [SerializeField, TextArea(2, 4)]
        private string mensajeAceptacion = "¡Completaste todo por nuestra plaza! Sí quiero estar contigo.";
        [SerializeField] private string tituloRechazo = "Final Malo · Rechazado";
        [SerializeField, TextArea(2, 4)]
        private string mensajeRechazo = "Eres un feo y flojo. No terminaste tus misiones... ¡no te me acerques!";

        [Header("Animación y Retirada tras Rechazo")]
        [SerializeField, Min(0.5f)] private float velocidadCaminar = 2.1f;
        [SerializeField, Min(3f)] private float distanciaRetiro = 22f;
        [SerializeField, Min(1f)] private float duracionMaximaCaminata = 12f;
        [SerializeField] private bool usarNavMeshAgent = true;

        [Header("Estilo Femenino Expresivo")]
        [SerializeField] private bool animacionFemeninaExpresiva = true;
        [SerializeField, Range(0f, 2f)] private float intensidadExpresividad = 1f;

        private struct ParSpineRigify
        {
            public Transform org;
            public Transform def;
            public Vector3 posLocalEnOrg;
            public Quaternion rotLocalEnOrg;
        }

        private Animator animador;
        private SkinnedMeshRenderer renderizadorVisual;
        private NavMeshAgent agente;
        private Transform jugador;
        private GUIStyle estiloPrompt;

        private bool tieneParamSpeed;
        private bool tieneParamVelocidad;
        private bool tieneParamEstaCaminando;
        private bool tieneParamCaminando;

        private EstadoChica estado = EstadoChica.Esperando;
        private bool jugadorEnRango;
        private bool usandoNavMeshEnRetiro;
        private Vector3 direccionFallback;
        private float tiempoInicioCaminata;
        private bool advertidoSinControlador;

        private readonly List<ParSpineRigify> paresSpine = new();
        private readonly Dictionary<Transform, Quaternion> rotReposoLocal = new();
        private Transform huesoTorso;
        private Transform huesoSpine2;
        private Transform huesoChest;
        private Transform huesoNeck;
        private Transform huesoHead;
        private Transform huesoOrgSpine;
        private Transform huesoOrgSpine2;
        private Transform huesoShoulderL;
        private Transform huesoShoulderR;
        private Transform huesoUpperArmL;
        private Transform huesoUpperArmR;
        private Transform huesoForearmL;
        private Transform huesoForearmR;
        private Transform huesoHandL;
        private Transform huesoHandR;
        private Transform huesoThighL;
        private Transform huesoThighR;
        private Transform huesoShinL;
        private Transform huesoShinR;
        private Transform huesoFootL;
        private Transform huesoFootR;
        private Vector3 ejeDerechaLocal = Vector3.right;
        private bool rigifyCacheado;
        private float factorCaminataSuave;
        private float miradaCabezaSuave;
        private float velCaminataActual;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ReiniciarRegistroEstatico()
        {
            activas.Clear();
        }

        public bool PuedeConfesar =>
            estado == EstadoChica.Esperando ||
            (permitirReintentoTrasMisiones && estado == EstadoChica.Retirada);

        public static bool ExisteInteraccionCercana(Vector3 posicionJugador)
        {
            for (int i = 0; i < activas.Count; i++)
            {
                ChicaDeMisSuenos chica = activas[i];
                if (chica != null && chica.isActiveAndEnabled && chica.PuedeConfesar && chica.EstaDentroDeRango(posicionJugador))
                    return true;
            }
            return false;
        }

        private void Awake()
        {
            DesactivarLucesYCamarasEmbebidas();
            AsegurarVisibilidadMallas();
            if (renderizadorVisual == null)
            {
                Debug.LogError("El personaje ChicaDemisSuenos no tiene una malla animable. Revisa la importación del FBX.", this);
                enabled = false;
                return;
            }
            ResolverReferencias();
            CachearHuesosRigify();
            ConfigurarAnimador();
            ConfigurarAgenteInicial();
        }

        private void AsegurarVisibilidadMallas()
        {
            foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
            {
                r.enabled = true;
                if (r is SkinnedMeshRenderer smr && smr.sharedMesh != null && smr.sharedMesh.vertexCount > 0)
                {
                    smr.updateWhenOffscreen = true;
                    if (renderizadorVisual == null || smr.sharedMesh.vertexCount > renderizadorVisual.sharedMesh.vertexCount)
                        renderizadorVisual = smr;
                }
            }
        }

        private void DesactivarLucesYCamarasEmbebidas()
        {
            foreach (Light luz in GetComponentsInChildren<Light>(true))
                luz.enabled = false;

            foreach (Camera cam in GetComponentsInChildren<Camera>(true))
                cam.enabled = false;
        }

        private void OnEnable()
        {
            activas.AddIfNotPresent(this);
        }

        private void OnDisable()
        {
            activas.Remove(this);
        }

        private void Start()
        {
            ResolverReferencias();
            ActualizarParametrosAnimacion(0f);
#if UNITY_EDITOR
            int totalMallas = GetComponentsInChildren<Renderer>(true).Length;
            string modo = (animador != null && animador.enabled && animador.avatar != null && animador.avatar.isHuman)
                ? "Humanoid"
                : "RigifyProcedural";
            Vector3 tam = renderizadorVisual != null ? renderizadorVisual.bounds.size : Vector3.zero;
            Debug.Log($"[ChicaDeMisSuenos] Activa en pos={transform.position}, mallas={totalMallas}, bounds={tam}, modo={modo}", this);
#endif
        }

        private void Update()
        {
            ResolverJugadorSiFalta();

            if (estado == EstadoChica.RechazadaAlejandose)
            {
                ActualizarRetirada();
                return;
            }

            jugadorEnRango = jugador != null && PuedeConfesar && EstaDentroDeRango(jugador.position);

            if (estado == EstadoChica.Esperando && mirarAlJugadorMientrasEspera && jugador != null && jugadorEnRango)
            {
                MirarHacia(jugador.position, 180f);
            }
            else if (estado == EstadoChica.Aceptada && jugador != null)
            {
                MirarHacia(jugador.position, 180f);
            }

            ActualizarParametrosAnimacion(0f);

            if (jugadorEnRango && Time.timeScale > 0f && Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
            {
                ProcesarDeclaracion();
            }
        }

        private void LateUpdate()
        {
            if (!rigifyCacheado)
                CachearHuesosRigify();

            factorCaminataSuave = Mathf.MoveTowards(factorCaminataSuave, velCaminataActual > 0.08f ? 1f : 0f, Time.deltaTime * 4.5f);

            bool animatorActivo = animador != null &&
                animador.enabled &&
                animador.avatar != null &&
                animador.avatar.isValid &&
                animador.avatar.isHuman &&
                animador.runtimeAnimatorController != null;

            if (animatorActivo)
            {
                if (animacionFemeninaExpresiva && intensidadExpresividad > 0.001f)
                    AplicarEstiloFemeninoSobreAnimator();

                SincronizarColumnaRigify();
            }
            else
            {
                AplicarAnimacionFemeninaProcedural();
                SincronizarColumnaRigify();
            }
        }

        private void OnGUI()
        {
            if (!jugadorEnRango || Event.current.type != EventType.Repaint)
                return;

            AsegurarEstiloPrompt();

            float escala = Mathf.Clamp(Mathf.Min(Screen.width / 1280f, Screen.height / 720f), 0.65f, 1.6f);
            Matrix4x4 anteriorMatriz = GUI.matrix;
            Color anterior = GUI.color;
            int profundidadAnterior = GUI.depth;

            try
            {
                GUI.depth = -10;
                GUI.matrix = Matrix4x4.Scale(new Vector3(escala, escala, 1f));

                float ancho = 280f;
                float alto = 34f;
                float x = (Screen.width / escala - ancho) * 0.5f;
                float y = (Screen.height / escala) - 118f;

                GUI.color = new Color(0.06f, 0.09f, 0.14f, 0.92f);
                GUI.DrawTexture(new Rect(x, y, ancho, alto), Texture2D.whiteTexture);
                GUI.color = new Color(0.95f, 0.72f, 0.36f, 1f);
                GUI.DrawTexture(new Rect(x, y, 3f, alto), Texture2D.whiteTexture);
                GUI.color = Color.white;
                GUI.Label(new Rect(x + 8f, y, ancho - 16f, alto), promptAcercarse, estiloPrompt);
            }
            finally
            {
                GUI.depth = profundidadAnterior;
                GUI.color = anterior;
                GUI.matrix = anteriorMatriz;
            }
        }

        private void ProcesarDeclaracion()
        {
            if (gestorMisiones == null)
                gestorMisiones = FindAnyObjectByType<GestorMisiones>(FindObjectsInactive.Include);

            bool cumplioTodo = gestorMisiones != null && gestorMisiones.MisionesCompletadas;
            jugadorEnRango = false;

            if (cumplioTodo)
            {
                estado = EstadoChica.Aceptada;
                gestorMisiones.MostrarDialogoHUD(tituloAceptacion, mensajeAceptacion);
                if (actualizarCartelFinalBueno && gestorMisiones.Combate != null)
                {
                    gestorMisiones.Combate.MostrarResultado(
                        "¡FINAL BUENO!",
                        $"{mensajeAceptacion} Pulsa R para volver a jugar.");
                }
            }
            else
            {
                if (gestorMisiones != null)
                    gestorMisiones.MostrarDialogoHUD(tituloRechazo, mensajeRechazo);
                else
                    Debug.Log($"{tituloRechazo}: {mensajeRechazo}", this);

                IniciarRetirada();
            }
        }

        private void IniciarRetirada()
        {
            estado = EstadoChica.RechazadaAlejandose;
            tiempoInicioCaminata = Time.time;

            Vector3 lejos = jugador != null
                ? Vector3.ProjectOnPlane(transform.position - jugador.position, Vector3.up)
                : -transform.forward;
            if (lejos.sqrMagnitude < 0.001f)
                lejos = -transform.forward;
            direccionFallback = lejos.normalized;

            usandoNavMeshEnRetiro = IntentarIniciarNavMesh(direccionFallback);
            if (!usandoNavMeshEnRetiro)
            {
                transform.rotation = Quaternion.LookRotation(direccionFallback);
            }

            ActualizarParametrosAnimacion(1f);
        }

        private bool IntentarIniciarNavMesh(Vector3 direccionDeseada)
        {
            if (!usarNavMeshAgent)
                return false;

            if (agente == null)
                agente = GetComponent<NavMeshAgent>();
            if (agente == null)
                return false;

            NavegacionPlaza nav = NavegacionPlaza.Instancia;
            if (!nav.AsegurarMalla())
                return false;

            if (!agente.enabled || !agente.isOnNavMesh)
            {
                if (!nav.Muestrear(transform.position, out Vector3 inicioNav, 4f))
                    return false;

                if (!agente.enabled)
                {
                    transform.position = inicioNav;
                    agente.enabled = true;
                }
                if (!agente.Warp(inicioNav) || !agente.isOnNavMesh)
                {
                    agente.enabled = false;
                    return false;
                }
            }

            agente.speed = velocidadCaminar;
            agente.angularSpeed = 540f;
            agente.stoppingDistance = 0.45f;
            agente.updateRotation = true;
            agente.isStopped = false;

            if (BuscarDestinoRetiro(nav, direccionDeseada, out Vector3 destino) && agente.SetDestination(destino))
                return true;

            agente.enabled = false;
            return false;
        }

        private bool BuscarDestinoRetiro(NavegacionPlaza nav, Vector3 direccionBase, out Vector3 destinoValido)
        {
            float[] angulos = { 0f, 35f, -35f, 70f, -70f, 110f, -110f };
            float[] distancias = { distanciaRetiro, distanciaRetiro * 0.65f, 8f };
            var rutaCheck = new UnityEngine.AI.NavMeshPath();

            foreach (float dist in distancias)
            {
                foreach (float ang in angulos)
                {
                    Vector3 dir = Quaternion.Euler(0f, ang, 0f) * direccionBase;
                    Vector3 candidato = transform.position + dir * dist;
                    if (nav.Muestrear(candidato, out Vector3 muestreado, 3f) &&
                        nav.CalcularRuta(transform.position, muestreado, rutaCheck, 2f))
                    {
                        destinoValido = muestreado;
                        return true;
                    }
                }
            }

            destinoValido = transform.position;
            return false;
        }

        private void ActualizarRetirada()
        {
            float transcurrido = Time.time - tiempoInicioCaminata;
            if (transcurrido >= duracionMaximaCaminata)
            {
                FinalizarRetirada();
                return;
            }

            if (usandoNavMeshEnRetiro && agente != null && agente.enabled && agente.isOnNavMesh)
            {
                float velocidadNorm = Mathf.Clamp(agente.velocity.magnitude / Mathf.Max(0.1f, velocidadCaminar), 0f, 1.5f);
                ActualizarParametrosAnimacion(velocidadNorm > 0.05f ? velocidadNorm : (agente.hasPath ? 0.6f : 0f));

                if (!agente.pathPending && agente.remainingDistance <= agente.stoppingDistance + 0.1f)
                    FinalizarRetirada();
            }
            else
            {
                MirarHacia(transform.position + direccionFallback, 540f);
                transform.position += direccionFallback * (velocidadCaminar * Time.deltaTime);
                ActualizarParametrosAnimacion(1f);

                if (jugador != null)
                {
                    float distActual = Vector3.ProjectOnPlane(transform.position - jugador.position, Vector3.up).magnitude;
                    if (distActual >= distanciaRetiro)
                        FinalizarRetirada();
                }
            }
        }

        private void FinalizarRetirada()
        {
            if (agente != null && agente.enabled && agente.isOnNavMesh)
            {
                agente.isStopped = true;
                agente.ResetPath();
            }

            ActualizarParametrosAnimacion(0f);
            estado = EstadoChica.Retirada;
        }

        private void ResolverReferencias()
        {
            if (gestorMisiones == null)
                gestorMisiones = FindAnyObjectByType<GestorMisiones>(FindObjectsInactive.Include);

            ResolverJugadorSiFalta();
        }

        private void ResolverJugadorSiFalta()
        {
            if (jugador != null)
                return;

            if (Ped.JugadorPrincipal != null)
            {
                jugador = Ped.JugadorPrincipal.transform;
                return;
            }

            var recorrido = FindAnyObjectByType<RecorridoPlaza>();
            if (recorrido != null)
            {
                jugador = recorrido.transform;
                return;
            }

            if (gestorMisiones != null && gestorMisiones.Combate != null)
                jugador = gestorMisiones.Combate.Jugador;
        }

        private void ConfigurarAnimador()
        {
            animador = GetComponentInChildren<Animator>(true);
            if (animador == null)
                return;

            bool tieneAvatarHumano = animador.avatar != null && animador.avatar.isValid && animador.avatar.isHuman;
            if (!tieneAvatarHumano)
            {
                // En modelos Rigify sin Avatar Humanoid compatible (ej. escala x100), desactivamos
                // el Animator para evitar desplazamientos erróneos de 'torso' y usamos RigifyProcedural.
                animador.applyRootMotion = false;
                animador.enabled = false;
                return;
            }

#if UNITY_EDITOR
            if (controladorRespaldo == null)
            {
                controladorRespaldo = UnityEditor.AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(
                    "Assets/PlazaBicentenario/Animaciones/Peaton.controller");
            }
#endif

            if (animador.runtimeAnimatorController == null && controladorRespaldo != null)
                animador.runtimeAnimatorController = controladorRespaldo;

            animador.applyRootMotion = false;
            animador.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            CachearParametrosAnimador();

            if (animador.runtimeAnimatorController == null && !advertidoSinControlador)
            {
                advertidoSinControlador = true;
                Debug.LogWarning("ChicaDeMisSuenos: el Animator no tiene AnimatorController asignado (ej. Peaton.controller).", this);
            }
        }

        private void ConfigurarAgenteInicial()
        {
            agente = GetComponent<NavMeshAgent>();
            if (agente != null)
            {
                agente.speed = velocidadCaminar;
                agente.updateRotation = true;
            }
        }

        private void CachearParametrosAnimador()
        {
            tieneParamSpeed = tieneParamVelocidad = tieneParamEstaCaminando = tieneParamCaminando = false;
            if (animador == null || animador.runtimeAnimatorController == null)
                return;

            foreach (AnimatorControllerParameter p in animador.parameters)
            {
                if (p.nameHash == HashSpeed && p.type == AnimatorControllerParameterType.Float)
                    tieneParamSpeed = true;
                else if (p.nameHash == HashVelocidad && p.type == AnimatorControllerParameterType.Float)
                    tieneParamVelocidad = true;
                else if (p.nameHash == HashEstaCaminando && p.type == AnimatorControllerParameterType.Bool)
                    tieneParamEstaCaminando = true;
                else if (p.nameHash == HashCaminando && p.type == AnimatorControllerParameterType.Bool)
                    tieneParamCaminando = true;
            }
        }

        private void ActualizarParametrosAnimacion(float velocidadNormalizada)
        {
            velCaminataActual = velocidadNormalizada;
            if (animador == null || animador.runtimeAnimatorController == null)
                return;

            bool caminando = velocidadNormalizada > 0.05f;
            if (tieneParamSpeed)
                animador.SetFloat(HashSpeed, velocidadNormalizada, 0.1f, Time.deltaTime);
            if (tieneParamVelocidad)
                animador.SetFloat(HashVelocidad, velocidadNormalizada, 0.1f, Time.deltaTime);
            if (tieneParamEstaCaminando)
                animador.SetBool(HashEstaCaminando, caminando);
            if (tieneParamCaminando)
                animador.SetBool(HashCaminando, caminando);
        }

        private void CachearHuesosRigify()
        {
            rigifyCacheado = true;
            paresSpine.Clear();
            rotReposoLocal.Clear();

            Transform raizRig = BuscarHijoPorNombre(transform, "rig") ?? transform;
            var mapa = new Dictionary<string, Transform>(System.StringComparer.Ordinal);
            foreach (Transform t in raizRig.GetComponentsInChildren<Transform>(true))
            {
                if (!mapa.ContainsKey(t.name))
                    mapa.Add(t.name, t);
            }

            foreach (Transform t in GetComponentsInChildren<Transform>(true))
            {
                if (!mapa.ContainsKey(t.name))
                    mapa.Add(t.name, t);
            }

            huesoTorso = ObtenerYRegistrarReposo(mapa, "torso");
            huesoSpine2 = ObtenerYRegistrarReposo(mapa, "spine_fk.002");
            huesoChest = ObtenerYRegistrarReposo(mapa, "spine_fk.003");
            huesoNeck = ObtenerYRegistrarReposo(mapa, "ORG-spine.004");
            huesoHead = ObtenerYRegistrarReposo(mapa, "ORG-spine.006");
            huesoOrgSpine = ObtenerYRegistrarReposo(mapa, "ORG-spine");
            huesoOrgSpine2 = ObtenerYRegistrarReposo(mapa, "ORG-spine.002");

            huesoShoulderL = ObtenerYRegistrarReposo(mapa, "ORG-shoulder.L");
            huesoShoulderR = ObtenerYRegistrarReposo(mapa, "ORG-shoulder.R");
            huesoUpperArmL = ObtenerYRegistrarReposo(mapa, "DEF-upper_arm.L");
            huesoUpperArmR = ObtenerYRegistrarReposo(mapa, "DEF-upper_arm.R");
            huesoForearmL = ObtenerYRegistrarReposo(mapa, "DEF-forearm.L");
            huesoForearmR = ObtenerYRegistrarReposo(mapa, "DEF-forearm.R");
            huesoHandL = ObtenerYRegistrarReposo(mapa, "DEF-hand.L");
            huesoHandR = ObtenerYRegistrarReposo(mapa, "DEF-hand.R");
            huesoThighL = ObtenerYRegistrarReposo(mapa, "DEF-thigh.L");
            huesoThighR = ObtenerYRegistrarReposo(mapa, "DEF-thigh.R");
            huesoShinL = ObtenerYRegistrarReposo(mapa, "DEF-shin.L");
            huesoShinR = ObtenerYRegistrarReposo(mapa, "DEF-shin.R");
            huesoFootL = ObtenerYRegistrarReposo(mapa, "DEF-foot.L");
            huesoFootR = ObtenerYRegistrarReposo(mapa, "DEF-foot.R");

            if (huesoUpperArmR != null && huesoUpperArmL != null)
            {
                Vector3 dirDerLocal = Vector3.ProjectOnPlane(
                    transform.InverseTransformDirection(huesoUpperArmR.position - huesoUpperArmL.position),
                    Vector3.up);
                if (dirDerLocal.sqrMagnitude > 0.0001f)
                    ejeDerechaLocal = dirDerLocal.normalized;
            }

            string[] sufijosSpine =
            {
                "spine", "spine.001", "spine.002", "spine.003", "spine.004", "spine.005", "spine.006"
            };

            foreach (string sufijo in sufijosSpine)
            {
                if (!mapa.TryGetValue("ORG-" + sufijo, out Transform org) ||
                    !mapa.TryGetValue("DEF-" + sufijo, out Transform def))
                {
                    continue;
                }

                paresSpine.Add(new ParSpineRigify
                {
                    org = org,
                    def = def,
                    posLocalEnOrg = org.InverseTransformPoint(def.position),
                    rotLocalEnOrg = Quaternion.Inverse(org.rotation) * def.rotation
                });
            }
        }

        private Transform ObtenerYRegistrarReposo(Dictionary<string, Transform> mapa, string nombre)
        {
            if (!mapa.TryGetValue(nombre, out Transform t) || t == null)
                return null;

            if (!rotReposoLocal.ContainsKey(t))
                rotReposoLocal.Add(t, t.localRotation);

            return t;
        }

        private static Transform BuscarHijoPorNombre(Transform raiz, string nombre)
        {
            if (raiz == null)
                return null;

            foreach (Transform t in raiz.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == nombre)
                    return t;
            }

            return null;
        }

        private void RestaurarPosesReposo()
        {
            foreach (KeyValuePair<Transform, Quaternion> par in rotReposoLocal)
            {
                if (par.Key != null)
                    par.Key.localRotation = par.Value;
            }
        }

        private void ObtenerEjesYCurvasFemeninas(
            out Vector3 ejeDer,
            out Vector3 ejeArriba,
            out Vector3 ejeFrente,
            out float caderaRoll,
            out float caderaYaw,
            out float toraxPitch,
            out float cabezaTilt,
            out float miraYaw,
            out float faseCaminar)
        {
            ejeArriba = Vector3.up;
            ejeDer = Vector3.ProjectOnPlane(transform.TransformDirection(ejeDerechaLocal), ejeArriba).normalized;
            if (ejeDer.sqrMagnitude < 0.001f)
                ejeDer = transform.right;
            ejeFrente = Vector3.Cross(ejeDer, ejeArriba).normalized;

            float cam = Mathf.Clamp01(factorCaminataSuave);
            float amp = intensidadExpresividad;
            float t = Time.time;

            float faseReposo = t * 1.45f;
            float resp = t * 2.15f;
            faseCaminar = t * 5.6f;

            caderaRoll = Mathf.Lerp(Mathf.Sin(faseReposo) * 4.4f, Mathf.Sin(faseCaminar) * 8.5f, cam) * amp;
            caderaYaw = Mathf.Lerp(Mathf.Cos(faseReposo) * 3.6f, Mathf.Cos(faseCaminar) * 9.5f, cam) * amp;
            toraxPitch = Mathf.Lerp(Mathf.Sin(resp) * 2.2f, Mathf.Sin(faseCaminar * 2f) * 2.0f, cam) * amp;
            cabezaTilt = Mathf.Lerp(Mathf.Sin(faseReposo * 0.7f + 0.6f) * 4.2f, Mathf.Sin(faseCaminar) * -2.4f, cam) * amp;
            miraYaw = CalcularMiradaCabeza();
        }

        private float CalcularMiradaCabeza()
        {
            float objetivo = 0f;
            if (estado != EstadoChica.RechazadaAlejandose && jugador != null)
            {
                Vector3 dir = Vector3.ProjectOnPlane(jugador.position - transform.position, Vector3.up);
                float distSqr = dir.sqrMagnitude;
                if (distSqr > 0.04f && distSqr <= 36f)
                {
                    float ang = Vector3.SignedAngle(transform.forward, dir.normalized, Vector3.up);
                    objetivo = Mathf.Clamp(ang, -28f, 28f);
                }
            }

            miradaCabezaSuave = Mathf.Lerp(miradaCabezaSuave, objetivo, 1f - Mathf.Exp(-6f * Time.deltaTime));
            return miradaCabezaSuave;
        }

        private static void RotarHuesoMundo(Transform hueso, Vector3 ejeMundo, float grados)
        {
            if (hueso != null && Mathf.Abs(grados) > 0.001f)
                hueso.rotation = Quaternion.AngleAxis(grados, ejeMundo) * hueso.rotation;
        }

        private void AplicarEstiloFemeninoSobreAnimator()
        {
            ObtenerEjesYCurvasFemeninas(
                out Vector3 ejeDer, out Vector3 ejeArriba, out Vector3 ejeFrente,
                out float caderaRoll, out float caderaYaw, out float toraxPitch,
                out float cabezaTilt, out float miraYaw, out float faseCaminar);

            float cam = Mathf.Clamp01(factorCaminataSuave);
            float amp = intensidadExpresividad;

            AplicarCurvaColumnaYCabeza(ejeDer, ejeArriba, ejeFrente, caderaRoll, caderaYaw, toraxPitch, cabezaTilt, miraYaw);
            RotarHuesoMundo(huesoHead, ejeDer, -2.5f * cam * amp);

            // Suavizar abertura de hombros y codos en clips Mixamo para una silueta más femenina.
            RotarHuesoMundo(huesoUpperArmL, ejeFrente, 5.5f * amp);
            RotarHuesoMundo(huesoUpperArmR, ejeFrente, -5.5f * amp);
            RotarHuesoMundo(huesoForearmL, ejeDer, -9.0f * amp);
            RotarHuesoMundo(huesoForearmR, ejeDer, -9.0f * amp);

            // Línea de pisada ligeramente más cerrada al caminar.
            if (cam > 0.01f)
            {
                RotarHuesoMundo(huesoThighL, ejeFrente, -2.6f * cam * amp);
                RotarHuesoMundo(huesoThighR, ejeFrente, 2.6f * cam * amp);
                float vaivenBrazo = Mathf.Sin(faseCaminar) * 4.5f * cam * amp;
                RotarHuesoMundo(huesoHandL, ejeDer, vaivenBrazo);
                RotarHuesoMundo(huesoHandR, ejeDer, -vaivenBrazo);
            }
        }

        private void AplicarAnimacionFemeninaProcedural()
        {
            RestaurarPosesReposo();

            ObtenerEjesYCurvasFemeninas(
                out Vector3 ejeDer, out Vector3 ejeArriba, out Vector3 ejeFrente,
                out float caderaRoll, out float caderaYaw, out float toraxPitch,
                out float cabezaTilt, out float miraYaw, out float faseCaminar);

            float cam = Mathf.Clamp01(factorCaminataSuave);
            float t = Time.time;

            AplicarCurvaColumnaYCabeza(ejeDer, ejeArriba, ejeFrente, caderaRoll, caderaYaw, toraxPitch, cabezaTilt, miraYaw);

            // Hombros respirando suavemente y brazos relajados desde pose A hacia la cintura.
            float subeHombro = Mathf.Sin(t * 2.15f) * 2.0f * (1f - cam * 0.5f);
            RotarHuesoMundo(huesoShoulderL, ejeFrente, -subeHombro);
            RotarHuesoMundo(huesoShoulderR, ejeFrente, subeHombro);

            float cierreHombro = Mathf.Lerp(24f, 20f, cam);
            float codoBase = Mathf.Lerp(-22f - Mathf.Sin(t * 2.15f) * 3.5f, -25f, cam);
            float vaivenIzq = Mathf.Lerp(-3f + Mathf.Sin(t * 1.45f) * 3.8f, Mathf.Sin(faseCaminar) * 18f, cam);
            float vaivenDer = Mathf.Lerp(-3f - Mathf.Sin(t * 1.45f) * 3.8f, -Mathf.Sin(faseCaminar) * 18f, cam);

            RotarHuesoMundo(huesoUpperArmL, ejeFrente, cierreHombro);
            RotarHuesoMundo(huesoUpperArmL, ejeDer, vaivenIzq);
            RotarHuesoMundo(huesoForearmL, ejeDer, codoBase - Mathf.Max(0f, -vaivenIzq * 0.5f));
            RotarHuesoMundo(huesoHandL, ejeFrente, -7f);

            RotarHuesoMundo(huesoUpperArmR, ejeFrente, -cierreHombro);
            RotarHuesoMundo(huesoUpperArmR, ejeDer, vaivenDer);
            RotarHuesoMundo(huesoForearmR, ejeDer, codoBase - Mathf.Max(0f, -vaivenDer * 0.5f));
            RotarHuesoMundo(huesoHandR, ejeFrente, 7f);

            // Piernas: postura contrapposto sutil en espera y zancada pasarela al caminar.
            float faseDer = faseCaminar + Mathf.PI;
            float musloLWalk = -Mathf.Sin(faseCaminar) * 26f;
            float musloRWalk = -Mathf.Sin(faseDer) * 26f;
            float rodillaLWalk = Mathf.Max(0f, -Mathf.Cos(faseCaminar)) * 42f + 4f;
            float rodillaRWalk = Mathf.Max(0f, -Mathf.Cos(faseDer)) * 42f + 4f;
            float pesoDer = Mathf.Clamp01(0.5f + Mathf.Sin(t * 1.45f) * 0.45f);

            RotarHuesoMundo(huesoThighL, ejeDer, Mathf.Lerp(-2.5f * (1f - pesoDer), musloLWalk, cam));
            RotarHuesoMundo(huesoThighL, ejeFrente, Mathf.Lerp(-caderaRoll * 0.4f, -3.5f, cam));
            RotarHuesoMundo(huesoShinL, ejeDer, Mathf.Lerp(5f * (1f - pesoDer), rodillaLWalk, cam));
            RotarHuesoMundo(huesoFootL, ejeDer, Mathf.Lerp(-2.5f * (1f - pesoDer), Mathf.Cos(faseCaminar) * 13f, cam));

            RotarHuesoMundo(huesoThighR, ejeDer, Mathf.Lerp(-7.5f * pesoDer, musloRWalk, cam));
            RotarHuesoMundo(huesoThighR, ejeFrente, Mathf.Lerp(-caderaRoll * 0.4f, 3.5f, cam));
            RotarHuesoMundo(huesoShinR, ejeDer, Mathf.Lerp(13f * pesoDer, rodillaRWalk, cam));
            RotarHuesoMundo(huesoFootR, ejeDer, Mathf.Lerp(-5.5f * pesoDer, Mathf.Cos(faseDer) * 13f, cam));
        }

        private void AplicarCurvaColumnaYCabeza(
            Vector3 ejeDer,
            Vector3 ejeArriba,
            Vector3 ejeFrente,
            float caderaRoll,
            float caderaYaw,
            float toraxPitch,
            float cabezaTilt,
            float miraYaw)
        {
            RotarHuesoMundo(huesoTorso, ejeFrente, caderaRoll);
            RotarHuesoMundo(huesoTorso, ejeArriba, caderaYaw);

            RotarHuesoMundo(huesoSpine2, ejeFrente, -caderaRoll * 0.45f);
            RotarHuesoMundo(huesoSpine2, ejeArriba, -caderaYaw * 0.40f);
            RotarHuesoMundo(huesoChest, ejeFrente, -caderaRoll * 0.45f);
            RotarHuesoMundo(huesoChest, ejeArriba, -caderaYaw * 0.45f);
            RotarHuesoMundo(huesoChest, ejeDer, toraxPitch);

            RotarHuesoMundo(huesoNeck, ejeArriba, miraYaw * 0.4f);
            RotarHuesoMundo(huesoHead, ejeArriba, miraYaw * 0.6f);
            RotarHuesoMundo(huesoHead, ejeFrente, cabezaTilt);
        }

        private void SincronizarColumnaRigify()
        {
            for (int i = 0; i < paresSpine.Count; i++)
            {
                ParSpineRigify par = paresSpine[i];
                if (par.org == null || par.def == null)
                    continue;

                par.def.position = par.org.TransformPoint(par.posLocalEnOrg);

                if (i == 1 && huesoOrgSpine != null && huesoOrgSpine2 != null)
                {
                    Quaternion rotSuave = Quaternion.Slerp(huesoOrgSpine.rotation, huesoOrgSpine2.rotation, 0.45f);
                    par.def.rotation = rotSuave * par.rotLocalEnOrg;
                }
                else
                {
                    par.def.rotation = par.org.rotation * par.rotLocalEnOrg;
                }
            }
        }

        private bool EstaDentroDeRango(Vector3 posJugador)
        {
            Vector3 origen = renderizadorVisual != null ? renderizadorVisual.bounds.center : transform.position;
            Vector3 diffVisual = posJugador - origen;
            float distVisualSqr = diffVisual.x * diffVisual.x + diffVisual.z * diffVisual.z;
            if (distVisualSqr <= distanciaInteraccion * distanciaInteraccion && Mathf.Abs(posJugador.y - transform.position.y) <= 2.5f)
                return true;

            Vector3 diffTransform = posJugador - transform.position;
            float distTransformSqr = diffTransform.x * diffTransform.x + diffTransform.z * diffTransform.z;
            return distTransformSqr <= distanciaInteraccion * distanciaInteraccion && Mathf.Abs(diffTransform.y) <= 2.5f;
        }

        private void MirarHacia(Vector3 puntoMundo, float gradosPorSegundo)
        {
            Vector3 dir = Vector3.ProjectOnPlane(puntoMundo - transform.position, Vector3.up);
            if (dir.sqrMagnitude < 0.001f)
                return;

            Quaternion objetivo = Quaternion.LookRotation(dir.normalized);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, objetivo, gradosPorSegundo * Time.deltaTime);
        }

        private void AsegurarEstiloPrompt()
        {
            if (estiloPrompt != null)
                return;

            estiloPrompt = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 13,
                fontStyle = FontStyle.Bold
            };
            estiloPrompt.normal.textColor = Color.white;
        }
    }
}
