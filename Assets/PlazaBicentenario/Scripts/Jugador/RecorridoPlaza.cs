using SupervivenciaEnLaPaz.Core;
using SupervivenciaEnLaPaz.Utilidades;
using UnityEngine;

namespace SupervivenciaEnLaPaz
{
    /// <summary>
    /// Fachada de compatibilidad para el controlador del jugador en la Plaza del Bicentenario.
    /// Delega la ejecución real a <see cref="Ped"/> y <see cref="PlayerController"/> para evitar
    /// duplicar movimiento, rotación o animación sobre el CharacterController.
    /// </summary>
    [DisallowMultipleComponent, RequireComponent(typeof(CharacterController))]
    public sealed class RecorridoPlaza : MonoBehaviour
    {
        [Header("Configuración ScriptableObject (Recomendado)")]
        [Tooltip("Asset de configuración que separa los datos de la física de la lógica. Si se asigna, sobrescribe los valores locales.")]
        [SerializeField] private ConfiguracionJugador datosConfiguracion;
        public ConfiguracionJugador DatosConfiguracion => datosConfiguracion;

        // Se conservan los nombres serializados del controlador original como respaldo.
        [Header("Locomoción Respaldo (Si no hay ScriptableObject)")]
        [SerializeField, Min(0.1f)] private float velocidad = 3.2f;
        [SerializeField, Min(0.1f)] private float velocidadCarrera = 5.8f;
        [SerializeField, Min(0.1f)] private float velocidadCaminar = 1.8f;
        [SerializeField, Min(0.1f)] private float aceleracion = 12f;
        [SerializeField, Min(0.1f)] private float frenado = 18f;
        [SerializeField, Min(1f)] private float giroPorSegundo = 720f;
        [SerializeField, Min(0.1f)] private float alturaSalto = 1.0f;
        [SerializeField, Range(0.1f, 1f)] private float controlAereo = 0.35f;
        [SerializeField] private bool mostrarHudGTA = true;

        public enum EstadoLocomocion
        {
            Reposo,
            Caminar,
            Correr,
            Sprint,
            Saltar,
            Caer,
            Combate,
            Agachado,
            CaminarAgachado,
            Rodar,
            Esquivar,
            Golpeado
        }

        public EstadoLocomocion EstadoActual => ped != null ? ped.EstadoActual : EstadoLocomocion.Reposo;
        public float VelocidadActual => ped != null ? ped.VelocidadHorizontalActual : 0f;
        public bool EnSuelo => ped != null ? ped.EnSuelo : (controlador != null && controlador.isGrounded);
        public Ped Ped => ped;

        private CharacterController controlador;
        private Ped ped;
        private PersonalizadorJugador personalizador;
        private PlayerController controladorJugador;
        private VistaPlazaBicentenario vista;

        private void Awake()
        {
            controlador = GetComponent<CharacterController>();
            ped = gameObject.GetOrAddComponent<Ped>();
            ped.Rol = PedestrianRole.Jugador;
            personalizador = gameObject.GetOrAddComponent<PersonalizadorJugador>();

            if (datosConfiguracion == null)
            {
#if UNITY_EDITOR
                string[] guids = UnityEditor.AssetDatabase.FindAssets("t:ConfiguracionJugador");
                if (guids.Length > 0)
                {
                    string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guids[0]);
                    datosConfiguracion = UnityEditor.AssetDatabase.LoadAssetAtPath<ConfiguracionJugador>(path);
                }
#endif
            }

            if (datosConfiguracion != null)
            {
                ped.AsignarConfiguracion(datosConfiguracion);
                personalizador.AsignarConfiguracion(datosConfiguracion);
            }
            else
            {
                ped.ConfigurarParametros(velocidadCaminar, velocidad, velocidadCarrera, aceleracion, frenado,
                    giroPorSegundo, alturaSalto, controlAereo);
            }

            controladorJugador = gameObject.GetOrAddComponent<PlayerController>();
            var mundo = EstadoMundoPlaza.ObtenerOCrear();
            if (datosConfiguracion != null)
                mundo.AsignarConfiguracion(datosConfiguracion);
        }

        private void Start()
        {
            Camera camara = Camera.main;
            if (camara != null)
                vista = camara.GetComponent<VistaPlazaBicentenario>();

            if (vista != null)
            {
                vista.Seguir(transform);
                if (controladorJugador != null)
                    controladorJugador.EstablecerVista(vista);
            }
            else
            {
                Debug.LogWarning("RecorridoPlaza: no se encontró VistaPlazaBicentenario en Main Camera.", this);
            }

            if (mostrarHudGTA)
            {
                gameObject.GetOrAddComponent<HudGTA>();
                gameObject.GetOrAddComponent<MinimapaGTA>();
            }
        }

        private void OnValidate()
        {
            if (ped != null)
            {
                if (datosConfiguracion != null)
                {
                    ped.AsignarConfiguracion(datosConfiguracion);
                    personalizador?.AsignarConfiguracion(datosConfiguracion);
                }
                else
                {
                    ped.ConfigurarParametros(velocidadCaminar, velocidad, velocidadCarrera, aceleracion, frenado,
                        giroPorSegundo, alturaSalto, controlAereo);
                }
            }
        }

        // API conservada para CombateArena.
        internal void FijarRival(Transform objetivo)
        {
            if (ped != null)
                ped.FijarRival(objetivo);

            if (vista != null)
                vista.EnfocarRival(objetivo);
        }

        // API conservada para GestorMisiones.
        internal void Reubicar(Vector3 punto, Vector3 mirarHacia)
        {
            if (ped != null)
                ped.Reubicar(punto, mirarHacia, true);

            if (vista != null)
                vista.Seguir(transform);
        }

        private void OnDisable()
        {
            if (ped != null && !enabled)
                ped.ResetearEntrada();
        }
    }
}
