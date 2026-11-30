using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace SupervivenciaEnLaPaz
{
    public enum PersonajeJugador
    {
        Luis = 0,
        Ezequiel = 1,
        Hansel = 2,
        Josue = 3,
        PeatonCivil = 4
    }

    /// <summary>
    /// ScriptableObject para la configuración física y de locomoción del jugador.
    /// Separa la capa de datos de la lógica de ejecución (Monobehaviour),
    /// cumpliendo con el patrón de diseño Flyweight y las mejores prácticas de Unity.
    /// 
    /// Permite alterar el comportamiento en tiempo real desde el Inspector
    /// o crear múltiples perfiles (ej. Normal, Salto Alto, Modo Dios) sin tocar el código.
    /// </summary>
    [CreateAssetMenu(fileName = "ConfiguracionJugador", menuName = "Supervivencia/Configuracion Jugador", order = 1)]
    public class ConfiguracionJugador : ScriptableObject
    {
        // NOTA: Un ScriptableObject guarda los valores activos en su archivo .asset
        // (Assets/PlazaBicentenario/ConfiguracionJugador_Luis.asset) y se editan en el Inspector.
        // Los valores de aquí abajo son únicamente la plantilla inicial para assets nuevos
        // o al usar el menú contextual "Restablecer Valores por Defecto" en el Inspector.

        public const float FactorKmhAMs = 1f / 3.6f;

        [Header("--- SALTO Y FÍSICA AÉREA ---")]
        [Tooltip("Altura máxima del salto en metros. Basado en la fórmula física: v = sqrt(-2 * g * h). Modificar aquí para variar la altura del salto.")]
        [Min(0.1f)] public float alturaSalto = 1.0f;

        [Tooltip("Control de maniobra mientras el personaje está en el aire (0 = sin control aéreo, 1 = control total horizontal).")]
        [Range(0.05f, 1f)] public float controlAereo = 0.35f;

        [Header("--- VELOCIDADES DE LOCOMOCIÓN (km/h) ---")]
        [Tooltip("Caminar normal al presionar WASD o Flechas (km/h). Escribir 15 equivale a 15.0 km/h en el HUD.")]
        [Min(0.1f)] public float velocidadCaminar = 6.5f;

        [Tooltip("Correr manteniendo ALT + WASD/Flechas (km/h).")]
        [Min(0.1f)] public float velocidadCorrer = 11.5f;

        [Tooltip("Esprintar manteniendo SHIFT + WASD/Flechas (km/h).")]
        [Min(0.1f)] public float velocidadSprint = 21f;

        [Tooltip("Desplazamiento agachado manteniendo C + WASD/Flechas (km/h).")]
        [Min(0.1f)] public float velocidadAgachado = 5f;

        public float VelocidadCaminarMs => Mathf.Max(0.1f, velocidadCaminar) * FactorKmhAMs;
        public float VelocidadCorrerMs => Mathf.Max(0.1f, velocidadCorrer) * FactorKmhAMs;
        public float VelocidadSprintMs => Mathf.Max(0.1f, velocidadSprint) * FactorKmhAMs;
        public float VelocidadAgachadoMs => Mathf.Max(0.1f, velocidadAgachado) * FactorKmhAMs;

        [Header("--- INERCIA Y ROTACIÓN ---")]
        [Tooltip("Aceleración al arrancar (m/s²). Con valores bajos (ej. 1.5) tarda segundos en acelerar; con 12+ arranca casi al instante.")]
        [Min(0.1f)] public float aceleracion = 12f;

        [Tooltip("Fuerza de frenado al soltar teclas (m/s²). Prueba bajarlo a 1.0 para que resbale/patine por inercia antes de parar.")]
        [Min(0.1f)] public float frenado = 18f;

        [Tooltip("Velocidad angular de giro en grados/segundo (720 = 2 vueltas/seg, casi instantáneo). Prueba bajarlo a 60–90 para ver giro lento.")]
        [Min(10f)] public float velocidadGiro = 720f;

        [Header("--- RESISTENCIA (STAMINA) ---")]
        [Tooltip("Puntos de resistencia máximos del jugador.")]
        [Min(10f)] public float resistenciaMaxima = 100f;

        [Tooltip("Tasa de recuperación de estamina por segundo.")]
        [Min(0f)] public float recuperacionResistencia = 15f;

        [Header("--- TIEMPO Y CICLO DÍA / NOCHE ---")]
        [Tooltip("Hora del día (0 a 23). Modifícala en el Inspector antes o durante Play para cambiar el reloj y el cielo al instante.")]
        [Range(0, 23)] public int hora = 16;

        [Tooltip("Minutos de la hora (0 a 59). Modifícalo en el Inspector para ajustar los minutos exactos.")]
        [Range(0, 59)] public int minuto = 30;

        [Tooltip("Velocidad del tiempo: 1 = cada minuto del juego dura 1 segundo real (60 seg = 1 hora). Usa 0 para pausar o súbelo para acelerar.")]
        [Range(0f, 120f)] public float minutosPorSegundoReal = 1f;

        [Tooltip("Activa el ciclo visual automático de día, atardecer, noche, estrellas y faroles.")]
        public bool cicloDiaNocheActivo = true;

        [Header("--- PERSONAJE Y PERSONALIZACIÓN DE COLOR ---")]
        [Tooltip("Elige con qué personaje jugar: Luis (original) o uno de los NPCs de la plaza (Ezequiel, Hansel, Josue o Peatón Civil).")]
        public PersonajeJugador personaje = PersonajeJugador.Luis;

        [Tooltip("Color principal del personaje o ropa (en Peatón Civil tiñe la chaqueta). Blanco (#FFFFFF) conserva su color original.")]
        public Color colorPersonaje = Color.white;

        [Tooltip("Color secundario opcional (en Peatón Civil tiñe pantalón/botas y en Hansel el segundo material). Blanco conserva el original.")]
        public Color colorSecundario = Color.white;

        [HideInInspector] public RuntimeAnimatorController controladorJugador;
        [HideInInspector] public Mesh mallaLuis;
        [HideInInspector] public Material materialLuis;
        [HideInInspector] public Mesh mallaPeatonCivil;
        [HideInInspector] public Material materialChaquetaCivil;
        [HideInInspector] public Material materialPielCivil;
        [HideInInspector] public Material materialCabelloCivil;
        [HideInInspector] public GameObject modeloEzequiel;
        [HideInInspector] public GameObject modeloHansel;
        [HideInInspector] public GameObject modeloJosue;

        [System.NonSerialized] private int ultimaHoraValidada = -1;
        [System.NonSerialized] private int ultimoMinutoValidado = -1;
        [System.NonSerialized] private int versionTiempo;

        [System.NonSerialized] private PersonajeJugador ultimoPersonajeValidado = (PersonajeJugador)(-1);
        [System.NonSerialized] private Color ultimoColorValidado = new Color(-1f, -1f, -1f, -1f);
        [System.NonSerialized] private Color ultimoSecundarioValidado = new Color(-1f, -1f, -1f, -1f);
        [System.NonSerialized] private int versionAspecto;

        public int VersionTiempo => versionTiempo;
        public int VersionAspecto => versionAspecto;

        private void OnValidate()
        {
            hora = Mathf.Clamp(hora, 0, 23);
            minuto = Mathf.Clamp(minuto, 0, 59);
            minutosPorSegundoReal = Mathf.Max(0f, minutosPorSegundoReal);
            colorPersonaje.a = 1f;
            colorSecundario.a = 1f;

            if (ultimaHoraValidada != hora || ultimoMinutoValidado != minuto)
            {
                ultimaHoraValidada = hora;
                ultimoMinutoValidado = minuto;
                versionTiempo++;
            }

            if (ultimoPersonajeValidado != personaje ||
                ultimoColorValidado != colorPersonaje ||
                ultimoSecundarioValidado != colorSecundario)
            {
                ultimoPersonajeValidado = personaje;
                ultimoColorValidado = colorPersonaje;
                ultimoSecundarioValidado = colorSecundario;
                versionAspecto++;
            }

#if UNITY_EDITOR
            AsegurarReferenciasPersonajes();
#endif
        }

        public void EstablecerHora(int nuevaHora, int nuevoMinuto)
        {
            hora = Mathf.Clamp(nuevaHora, 0, 23);
            minuto = Mathf.Clamp(nuevoMinuto, 0, 59);
            ultimaHoraValidada = hora;
            ultimoMinutoValidado = minuto;
            versionTiempo++;
#if UNITY_EDITOR
            EditorUtility.SetDirty(this);
#endif
        }

        public void EstablecerAspecto(PersonajeJugador nuevoPersonaje, Color principal, Color secundario)
        {
            personaje = nuevoPersonaje;
            colorPersonaje = principal;
            colorPersonaje.a = 1f;
            colorSecundario = secundario;
            colorSecundario.a = 1f;
            ultimoPersonajeValidado = personaje;
            ultimoColorValidado = colorPersonaje;
            ultimoSecundarioValidado = colorSecundario;
            versionAspecto++;
#if UNITY_EDITOR
            EditorUtility.SetDirty(this);
#endif
        }

#if UNITY_EDITOR
        public void AsegurarReferenciasPersonajes()
        {
            bool cambio = false;
            cambio |= CargarSiFalta(ref controladorJugador, "Assets/PlazaBicentenario/Animaciones/preparando_pelea_1.controller");
            cambio |= CargarSiFalta(ref mallaLuis, "Assets/PlazaBicentenario/Personajes/Luis_Animado.asset");
            cambio |= CargarSiFalta(ref materialLuis, "Assets/PlazaBicentenario/Personajes/Luis.mat");
            cambio |= CargarSiFalta(ref mallaPeatonCivil, "Assets/PlazaBicentenario/Personajes/Rival_Animado.asset");
            cambio |= CargarSiFalta(ref materialChaquetaCivil, "Assets/PlazaBicentenario/Personajes/Rival_Chaqueta.mat");
            cambio |= CargarSiFalta(ref materialPielCivil, "Assets/PlazaBicentenario/Personajes/Rival_Piel.mat");
            cambio |= CargarSiFalta(ref materialCabelloCivil, "Assets/PlazaBicentenario/Personajes/Rival_Cabello.mat");
            cambio |= CargarSiFalta(ref modeloEzequiel, "Assets/arte/personasjes_escaneados/ezequiel/movimientos/ezequiel_caminar_Walking.fbx");
            cambio |= CargarSiFalta(ref modeloHansel, "Assets/arte/personasjes_escaneados/hansel/movimientos/hansel_caminar_Walking.fbx");
            cambio |= CargarSiFalta(ref modeloJosue, "Assets/arte/personasjes_escaneados/josue/movimientos/josue_caminar_Walking.fbx");

            if (cambio)
                EditorUtility.SetDirty(this);
        }

        private static bool CargarSiFalta<T>(ref T destino, string ruta) where T : Object
        {
            if (destino != null)
                return false;

            T cargado = AssetDatabase.LoadAssetAtPath<T>(ruta);
            if (cargado == null)
                return false;

            destino = cargado;
            return true;
        }

        [ContextMenu("Personaje/Usar Luis (Original)")]
        private void PresetPersonajeLuis() => EstablecerAspecto(PersonajeJugador.Luis, colorPersonaje, colorSecundario);

        [ContextMenu("Personaje/Usar Ezequiel (NPC)")]
        private void PresetPersonajeEzequiel() => EstablecerAspecto(PersonajeJugador.Ezequiel, colorPersonaje, colorSecundario);

        [ContextMenu("Personaje/Usar Hansel (NPC)")]
        private void PresetPersonajeHansel() => EstablecerAspecto(PersonajeJugador.Hansel, colorPersonaje, colorSecundario);

        [ContextMenu("Personaje/Usar Josue (NPC)")]
        private void PresetPersonajeJosue() => EstablecerAspecto(PersonajeJugador.Josue, colorPersonaje, colorSecundario);

        [ContextMenu("Personaje/Usar Peatón Civil (NPC)")]
        private void PresetPersonajeCivil() => EstablecerAspecto(PersonajeJugador.PeatonCivil, colorPersonaje, colorSecundario);

        [ContextMenu("Personaje/Restablecer Color Original")]
        private void PresetColorOriginal() => EstablecerAspecto(personaje, Color.white, Color.white);

        [ContextMenu("Tiempo/Amanecer (06:15)")]
        private void PresetAmanecer() => EstablecerHora(6, 15);

        [ContextMenu("Tiempo/Mediodía (12:30)")]
        private void PresetMediodia() => EstablecerHora(12, 30);

        [ContextMenu("Tiempo/Tarde original (16:30)")]
        private void PresetTarde() => EstablecerHora(16, 30);

        [ContextMenu("Tiempo/Atardecer dorado (18:35)")]
        private void PresetAtardecer() => EstablecerHora(18, 35);

        [ContextMenu("Tiempo/Noche estrellada (22:00)")]
        private void PresetNoche() => EstablecerHora(22, 0);

        [ContextMenu("Restablecer Valores por Defecto")]
        public void RestablecerDefectos()
        {
            var plantilla = CreateInstance<ConfiguracionJugador>();
            JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(plantilla), this);
            DestroyImmediate(plantilla);
            AsegurarReferenciasPersonajes();
            ultimaHoraValidada = hora;
            ultimoMinutoValidado = minuto;
            versionTiempo++;
            ultimoPersonajeValidado = personaje;
            ultimoColorValidado = colorPersonaje;
            ultimoSecundarioValidado = colorSecundario;
            versionAspecto++;
            EditorUtility.SetDirty(this);
            AssetDatabase.SaveAssets();
        }

        [MenuItem("Supervivencia/Crear Asset de Configuración Jugador")]
        public static void CrearAssetMenu()
        {
            var nuevo = CreateInstance<ConfiguracionJugador>();
            string ruta = AssetDatabase.GenerateUniqueAssetPath("Assets/PlazaBicentenario/ConfiguracionJugador_Nuevo.asset");
            AssetDatabase.CreateAsset(nuevo, ruta);
            AssetDatabase.SaveAssets();
            EditorUtility.FocusProjectWindow();
            Selection.activeObject = nuevo;
            Debug.Log($"[Supervivencia] Asset creado en: {ruta}");
        }
#endif
    }
}
