using SupervivenciaEnLaPaz.Utilidades;
using UnityEngine;

namespace SupervivenciaEnLaPaz.Core
{
    /// <summary>
    /// Mantiene el reloj (horas/minutos) de la Plaza del Bicentenario y coordina
    /// el ciclo de día y noche enlazado con ConfiguracionJugador.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class EstadoMundoPlaza : MonoBehaviour
    {
        public static EstadoMundoPlaza Instancia { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ReiniciarInstanciaEstatica()
        {
            Instancia = null;
        }

        [Header("Reloj de La Paz")]
        [SerializeField, Range(0, 23)] private int horaInicial = 16;
        [SerializeField, Range(0, 59)] private int minutoInicial = 30;
        [Tooltip("Minutos de juego que transcurren por cada segundo real (1 = 1 min por segundo).")]
        [SerializeField, Min(0f)] private float minutosPorSegundoReal = 1f;
        [SerializeField] private bool cicloDiaNocheActivo = true;
        [SerializeField] private ConfiguracionJugador configuracion;

        private float minutosAcumulados;
        private CicloDiaNochePlaza cicloVisual;
        private int ultimaVersionTiempoConfig = -1;
        private int ultimaHoraConfig = -1;
        private int ultimoMinutoConfig = -1;

        public int HoraActual
        {
            get
            {
                int totalMinutos = Mathf.FloorToInt(Mathf.Repeat(minutosAcumulados, 24f * 60f));
                return totalMinutos / 60;
            }
        }

        public int MinutoActual
        {
            get
            {
                int totalMinutos = Mathf.FloorToInt(Mathf.Repeat(minutosAcumulados, 24f * 60f));
                return totalMinutos % 60;
            }
        }

        public float HoraDecimal => Mathf.Repeat(minutosAcumulados, 24f * 60f) / 60f;
        public float MinutosPorSegundoReal => minutosPorSegundoReal;
        public bool CicloDiaNocheActivo => cicloDiaNocheActivo;
        public bool EsDeNoche => HoraDecimal >= 19f || HoraDecimal < 6f;

        public string PeriodoDia
        {
            get
            {
                float h = HoraDecimal;
                if (h >= 5.5f && h < 7.5f) return "Alba";
                if (h >= 7.5f && h < 12f) return "Mañana";
                if (h >= 12f && h < 17.5f) return "Tarde";
                if (h >= 17.5f && h < 19.25f) return "Ocaso";
                return "Noche";
            }
        }

        public string HoraFormateada => $"{HoraActual:00}:{MinutoActual:00}";

        public static EstadoMundoPlaza ObtenerOCrear()
        {
            if (Instancia != null)
                return Instancia;

            Instancia = FindAnyObjectByType<EstadoMundoPlaza>();
            if (Instancia == null)
            {
                var go = new GameObject("Estado Mundo Plaza");
                Instancia = go.AddComponent<EstadoMundoPlaza>();
            }
            return Instancia;
        }

        public void AsignarConfiguracion(ConfiguracionJugador nuevaConfiguracion)
        {
            configuracion = nuevaConfiguracion;
            if (configuracion == null)
                return;

            ultimaVersionTiempoConfig = configuracion.VersionTiempo;
            ultimaHoraConfig = configuracion.hora;
            ultimoMinutoConfig = configuracion.minuto;
            minutosPorSegundoReal = Mathf.Max(0f, configuracion.minutosPorSegundoReal);
            cicloDiaNocheActivo = configuracion.cicloDiaNocheActivo;
            EstablecerHora(configuracion.hora, configuracion.minuto);
        }

        public void EstablecerHora(int hora, int minuto)
        {
            horaInicial = Mathf.Clamp(hora, 0, 23);
            minutoInicial = Mathf.Clamp(minuto, 0, 59);
            minutosAcumulados = horaInicial * 60f + minutoInicial;
            cicloVisual?.AplicarHora(HoraDecimal, cicloDiaNocheActivo);
        }

        private void Awake()
        {
            if (Instancia != null && Instancia != this)
            {
                Destroy(this);
                return;
            }

            Instancia = this;
            minutosAcumulados = Mathf.Clamp(horaInicial, 0, 23) * 60f + Mathf.Clamp(minutoInicial, 0, 59);
        }

        private void Start()
        {
            if (configuracion == null)
            {
                var recorrido = FindAnyObjectByType<RecorridoPlaza>();
                if (recorrido != null && recorrido.DatosConfiguracion != null)
                    AsignarConfiguracion(recorrido.DatosConfiguracion);
            }

            cicloVisual = gameObject.GetOrAddComponent<CicloDiaNochePlaza>();
            cicloVisual.AplicarHora(HoraDecimal, cicloDiaNocheActivo);
        }

        private void OnDestroy()
        {
            if (Instancia == this)
                Instancia = null;
        }

        private void Update()
        {
            SincronizarConfiguracion();

            float dt = Time.deltaTime;
            if (dt > 0f && minutosPorSegundoReal > 0f)
            {
                minutosAcumulados = Mathf.Repeat(minutosAcumulados + minutosPorSegundoReal * dt, 24f * 60f);
            }

            cicloVisual?.AplicarHora(HoraDecimal, cicloDiaNocheActivo);
        }

        private void SincronizarConfiguracion()
        {
            if (configuracion == null)
                return;

            minutosPorSegundoReal = Mathf.Max(0f, configuracion.minutosPorSegundoReal);
            cicloDiaNocheActivo = configuracion.cicloDiaNocheActivo;

            if (configuracion.VersionTiempo != ultimaVersionTiempoConfig ||
                configuracion.hora != ultimaHoraConfig ||
                configuracion.minuto != ultimoMinutoConfig)
            {
                ultimaVersionTiempoConfig = configuracion.VersionTiempo;
                ultimaHoraConfig = configuracion.hora;
                ultimoMinutoConfig = configuracion.minuto;
                EstablecerHora(configuracion.hora, configuracion.minuto);
            }
        }
    }
}

