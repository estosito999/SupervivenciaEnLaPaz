using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace SupervivenciaEnLaPaz.Editor
{
    /// <summary>
    /// Configura el FBX importado de ChicaDemisSuenos (desactiva luces/cámaras de Blender
    /// que queman la escena, genera y remapea materiales URP con color y evita el retargeting
    /// Humanoid incompatible con su armature Rigify a escala 100) y prepara su instancia en la escena activa.
    /// </summary>
    public static class ConstructorChicaDeMisSuenos
    {
        private const string RutaEscena = "Assets/PlazaBicentenario/Scenes/PlazaBicentenario.unity";
        private const string RutaFBX = "Assets/arte/personasjes_escaneados/ChicaDemisSuenos/ChicaDemisSuenos.fbx";
        private const string CarpetaMateriales = "Assets/arte/personasjes_escaneados/ChicaDemisSuenos/Materiales";

        private readonly struct SpecMaterialChica
        {
            public readonly string nombreFbx;
            public readonly string archivoMat;
            public readonly Color colorBase;
            public readonly float metalico;
            public readonly float suavidad;
            public readonly bool transparente;

            public SpecMaterialChica(
                string nombreFbx,
                string archivoMat,
                Color colorBase,
                float metalico,
                float suavidad,
                bool transparente = false)
            {
                this.nombreFbx = nombreFbx;
                this.archivoMat = archivoMat;
                this.colorBase = colorBase;
                this.metalico = metalico;
                this.suavidad = suavidad;
                this.transparente = transparente;
            }
        }

        private static readonly SpecMaterialChica[] EspecificacionesMaterial =
        {
            new("Skin mat", "Mat_Chica_Piel.mat", new Color(0.87f, 0.64f, 0.50f, 1f), 0.00f, 0.28f),
            new("UV_test", "Mat_Chica_Piel.mat", new Color(0.87f, 0.64f, 0.50f, 1f), 0.00f, 0.28f),
            new("Outfit main mat", "Mat_Chica_RopaPrincipal.mat", new Color(0.62f, 0.11f, 0.21f, 1f), 0.06f, 0.44f),
            new("Outfit metal", "Mat_Chica_MetalDorado.mat", new Color(0.84f, 0.65f, 0.28f, 1f), 0.86f, 0.78f),
            new("Hair mat", "Mat_Chica_Cabello.mat", new Color(0.14f, 0.07f, 0.05f, 1f), 0.00f, 0.42f),
            new("Hair other mat", "Mat_Chica_CejasPestanas.mat", new Color(0.06f, 0.03f, 0.025f, 1f), 0.00f, 0.18f),
            new("Eyeball mat", "Mat_Chica_Esclerotica.mat", new Color(0.95f, 0.93f, 0.91f, 1f), 0.00f, 0.62f),
            new("Iris mat", "Mat_Chica_Iris.mat", new Color(0.36f, 0.20f, 0.08f, 1f), 0.00f, 0.65f),
            new("Pupil mat", "Mat_Chica_Pupila.mat", new Color(0.02f, 0.02f, 0.02f, 1f), 0.00f, 0.88f),
            new("Cornea mat", "Mat_Chica_Cornea.mat", new Color(1.00f, 1.00f, 1.00f, 0.06f), 0.00f, 0.95f, true),
            new("Teeth mat", "Mat_Chica_Dientes.mat", new Color(0.92f, 0.90f, 0.84f, 1f), 0.00f, 0.48f),
            new("Gums mat", "Mat_Chica_Encias.mat", new Color(0.66f, 0.17f, 0.19f, 1f), 0.00f, 0.38f),
            new("Dagger mat", "Mat_Chica_Daga.mat", new Color(0.58f, 0.62f, 0.68f, 1f), 0.85f, 0.76f),
            new("Material", "Mat_Chica_Espadas.mat", new Color(0.72f, 0.76f, 0.82f, 1f), 0.88f, 0.80f)
        };

        [InitializeOnLoadMethod]
        private static void AutoConfigurar()
        {
            if (AssetDatabase.IsAssetImportWorkerProcess())
                return;

            EditorSceneManager.sceneOpened += AlAbrirEscena;
            ProgramarComprobacion();
        }

        private static void AlAbrirEscena(Scene escena, OpenSceneMode modo)
        {
            if (escena.path == RutaEscena)
                ProgramarComprobacion();
        }

        private static void ProgramarComprobacion()
        {
            EditorApplication.delayCall -= ComprobarPlaza;
            EditorApplication.delayCall += ComprobarPlaza;
        }

        private static void ComprobarPlaza()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return;

            Scene escena = SceneManager.GetActiveScene();
            if (!escena.isLoaded || escena.path != RutaEscena)
                return;

            var importer = AssetImporter.GetAtPath(RutaFBX) as ModelImporter;
            GameObject chica = BuscarChica(escena);
            if (importer == null || !RigConfigurado(importer) || !TienePaleta(importer) ||
                !TieneMallaAnimable(AssetDatabase.LoadAssetAtPath<GameObject>(RutaFBX)) ||
                !TieneMallaAnimable(chica) || chica.GetComponent<ChicaDeMisSuenos>() == null ||
                chica.GetComponent<NavMeshAgent>() == null)
            {
                Configurar(false);
            }
        }

        private static bool RigConfigurado(ModelImporter importer)
        {
            return importer.animationType == ModelImporterAnimationType.Generic &&
                importer.avatarSetup == ModelImporterAvatarSetup.NoAvatar && !importer.importAnimation &&
                !importer.optimizeGameObjects && !importer.optimizeBones &&
                !importer.importLights && !importer.importCameras && !importer.importVisibility;
        }

        private static bool TienePaleta(ModelImporter importer)
        {
            var remapeos = importer.GetExternalObjectMap();
            foreach (var spec in EspecificacionesMaterial)
            {
                var id = new AssetImporter.SourceAssetIdentifier(typeof(Material), spec.nombreFbx);
                if (!remapeos.TryGetValue(id, out Object mat) || mat == null ||
                    AssetDatabase.GetAssetPath(mat) != $"{CarpetaMateriales}/{spec.archivoMat}")
                    return false;
            }
            return true;
        }

        private static bool TieneMallaAnimable(GameObject raiz)
        {
            if (raiz == null)
                return false;

            bool tieneHuesos = false;
            foreach (var piel in raiz.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (piel.sharedMesh == null || piel.sharedMesh.vertexCount == 0)
                    return false;

                if (!tieneHuesos)
                    tieneHuesos = Array.Exists(piel.bones, hueso => hueso != null);
            }
            return tieneHuesos;
        }

        [MenuItem("Supervivencia/Configurar Chica de mis Sueños (Colores, Rig e Interacción)")]
        public static void ConfigurarTodo()
        {
            Configurar(true);
        }

        private static void Configurar(bool forzarReimportacion)
        {
            var sb = new StringBuilder();
            if (!ConfigurarFBX(forzarReimportacion, sb))
            {
                Debug.LogError($"[ChicaDeMisSuenos] {sb}");
                return;
            }

            Scene escena = SceneManager.GetActiveScene();
            if (escena.isLoaded && escena.path == RutaEscena && !EditorApplication.isPlayingOrWillChangePlaymode)
                ConfigurarInstancia(escena, sb);

            Debug.Log($"[ChicaDeMisSuenos] {sb}");
        }

        [MenuItem("Supervivencia/Restaurar Colores Chica de mis Sueños")]
        public static void RestaurarColoresPaleta()
        {
            AsegurarCarpetaMateriales();

            Shader shaderUrp = ObtenerShaderUrp();
            if (shaderUrp == null)
                return;

            var hechos = new HashSet<string>(StringComparer.Ordinal);
            foreach (SpecMaterialChica spec in EspecificacionesMaterial)
            {
                string rutaMat = $"{CarpetaMateriales}/{spec.archivoMat}";
                if (!hechos.Add(rutaMat))
                    continue;

                Material mat = AssetDatabase.LoadAssetAtPath<Material>(rutaMat);
                if (mat == null)
                {
                    mat = new Material(shaderUrp);
                    AplicarPropiedadesMaterial(mat, spec);
                    AssetDatabase.CreateAsset(mat, rutaMat);
                }
                else
                {
                    mat.shader = shaderUrp;
                    AplicarPropiedadesMaterial(mat, spec);
                    AssetDatabase.SaveAssetIfDirty(mat);
                }
            }

            ConfigurarTodo();
        }

        private static void AsegurarCarpetaMateriales()
        {
            if (!AssetDatabase.IsValidFolder(CarpetaMateriales))
                AssetDatabase.CreateFolder(Path.GetDirectoryName(RutaFBX).Replace('\\', '/'), "Materiales");
        }

        private static void ReimportarModelo()
        {
            AssetDatabase.ImportAsset(RutaFBX, ImportAssetOptions.ForceUpdate |
                ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.DontDownloadFromCacheServer);
        }

        private static bool ConfigurarFBX(bool forzarReimportacion, StringBuilder sb)
        {
            if (!File.Exists(RutaFBX))
            {
                sb.AppendLine($"Falta el archivo {RutaFBX}.");
                return false;
            }

            var importer = AssetImporter.GetAtPath(RutaFBX) as ModelImporter;
            if (importer == null)
            {
                ReimportarModelo();
                importer = AssetImporter.GetAtPath(RutaFBX) as ModelImporter;
                if (importer == null)
                {
                    sb.AppendLine($"Unity no pudo importar {RutaFBX}.");
                    return false;
                }
                forzarReimportacion = false;
            }

            bool cambioRig = !RigConfigurado(importer);
            if (cambioRig)
            {
                // La animación de este Rigify mueve sus huesos directamente en LateUpdate.
                importer.animationType = ModelImporterAnimationType.Generic;
                importer.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
                importer.importAnimation = false;
                importer.optimizeGameObjects = false;
                importer.optimizeBones = false;
                importer.importLights = false;
                importer.importCameras = false;
                importer.importVisibility = false;
            }

            bool cambioMateriales = ConfigurarMaterialesYColores(importer, sb);
            if (cambioRig || cambioMateriales)
            {
                EditorUtility.SetDirty(importer);
                AssetDatabase.WriteImportSettingsIfDirty(RutaFBX);
            }

            if (forzarReimportacion || cambioRig || cambioMateriales ||
                !TieneMallaAnimable(AssetDatabase.LoadAssetAtPath<GameObject>(RutaFBX)))
                ReimportarModelo();

            if (!TieneMallaAnimable(AssetDatabase.LoadAssetAtPath<GameObject>(RutaFBX)))
            {
                sb.AppendLine($"El modelo importado carece de mallas con huesos: {RutaFBX}.");
                return false;
            }
            importer = AssetImporter.GetAtPath(RutaFBX) as ModelImporter;
            if (importer == null || !TienePaleta(importer))
            {
                sb.AppendLine("No se pudieron vincular los materiales del personaje.");
                return false;
            }
            return true;
        }

        private static Shader ObtenerShaderUrp()
        {
            return Shader.Find("Universal Render Pipeline/Lit")
                ?? Shader.Find("Universal Render Pipeline/Simple Lit")
                ?? Shader.Find("Standard");
        }

        private static bool ConfigurarMaterialesYColores(
            ModelImporter importer,
            StringBuilder sb)
        {
            AsegurarCarpetaMateriales();

            Shader shaderUrp = ObtenerShaderUrp();
            if (shaderUrp == null)
            {
                sb.AppendLine("No se encontró shader URP Lit/Standard para materiales de ChicaDemisSuenos.");
                return false;
            }

            var mapaMateriales = new Dictionary<string, Material>(StringComparer.Ordinal);
            var materialesCreadosPorArchivo = new Dictionary<string, Material>(StringComparer.Ordinal);
            foreach (SpecMaterialChica spec in EspecificacionesMaterial)
            {
                string rutaMat = $"{CarpetaMateriales}/{spec.archivoMat}";
                if (!materialesCreadosPorArchivo.TryGetValue(rutaMat, out Material mat))
                {
                    mat = AssetDatabase.LoadAssetAtPath<Material>(rutaMat);
                    if (mat == null)
                    {
                        mat = new Material(shaderUrp);
                        AplicarPropiedadesMaterial(mat, spec);
                        AssetDatabase.CreateAsset(mat, rutaMat);
                    }
                    materialesCreadosPorArchivo[rutaMat] = mat;
                }

                mapaMateriales[spec.nombreFbx] = mat;
            }

            Dictionary<AssetImporter.SourceAssetIdentifier, Object> mapaActual = importer.GetExternalObjectMap();
            bool huboCambio = false;
            foreach (KeyValuePair<string, Material> par in mapaMateriales)
            {
                var id = new AssetImporter.SourceAssetIdentifier(typeof(Material), par.Key);
                if (!mapaActual.TryGetValue(id, out Object existente) || existente != par.Value)
                {
                    importer.AddRemap(id, par.Value);
                    huboCambio = true;
                }
            }

            sb.AppendLine($"Materiales URP remapeados ({mapaMateriales.Count} ranuras en {CarpetaMateriales}).");
            return huboCambio;
        }

        private static void AplicarPropiedadesMaterial(Material mat, SpecMaterialChica spec)
        {
            if (mat.HasProperty("_BaseColor"))
                mat.SetColor("_BaseColor", spec.colorBase);
            if (mat.HasProperty("_Color"))
                mat.SetColor("_Color", spec.colorBase);
            if (mat.HasProperty("_Metallic"))
                mat.SetFloat("_Metallic", spec.metalico);
            if (mat.HasProperty("_Smoothness"))
                mat.SetFloat("_Smoothness", spec.suavidad);
            if (mat.HasProperty("_Glossiness"))
                mat.SetFloat("_Glossiness", spec.suavidad);

            if (spec.transparente)
            {
                if (mat.HasProperty("_Surface"))
                    mat.SetFloat("_Surface", 1f);
                if (mat.HasProperty("_Blend"))
                    mat.SetFloat("_Blend", 0f);
                if (mat.HasProperty("_SrcBlend"))
                    mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                if (mat.HasProperty("_DstBlend"))
                    mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                if (mat.HasProperty("_ZWrite"))
                    mat.SetFloat("_ZWrite", 0f);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            }
            else
            {
                if (mat.HasProperty("_Surface"))
                    mat.SetFloat("_Surface", 0f);
                if (mat.HasProperty("_ZWrite"))
                    mat.SetFloat("_ZWrite", 1f);
                mat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = -1;
            }

            EditorUtility.SetDirty(mat);
        }

        private static void ConfigurarInstancia(Scene escena, StringBuilder sb)
        {
            GameObject chica = BuscarChica(escena);
            // Una escena abierta durante una importación dañada puede conservar el marcador vacío.
            // Al volver a leer la escena guardada, Unity recupera sus referencias e interacciones.
            if (chica != null && !TieneMallaAnimable(chica) && !escena.isDirty && SceneManager.sceneCount == 1)
            {
                EditorSceneManager.sceneOpened -= AlAbrirEscena;
                try
                {
                    escena = EditorSceneManager.OpenScene(RutaEscena);
                }
                finally
                {
                    EditorSceneManager.sceneOpened += AlAbrirEscena;
                }
                chica = BuscarChica(escena);
            }
            if (chica == null)
            {
                var modelo = AssetDatabase.LoadAssetAtPath<GameObject>(RutaFBX);
                chica = (GameObject)PrefabUtility.InstantiatePrefab(modelo, escena);
                Undo.RegisterCreatedObjectUndo(chica, "Colocar Chica de mis Sueños");
                chica.transform.SetPositionAndRotation(new Vector3(19.184584f, 0f, 2.78f), Quaternion.Euler(0f, -90f, 0f));
                PrefabUtility.RecordPrefabInstancePropertyModifications(chica.transform);
            }
            if (!TieneMallaAnimable(chica))
            {
                Debug.LogWarning("[ChicaDeMisSuenos] El FBX se importó, pero su instancia en la plaza sigue vacía. " +
                    "Guarda tus cambios pendientes y vuelve a abrir PlazaBicentenario.");
                return;
            }

            var componente = chica.GetComponent<ChicaDeMisSuenos>();
            if (componente == null)
                componente = Undo.AddComponent<ChicaDeMisSuenos>(chica);

            var so = new SerializedObject(componente);
            var gestor = so.FindProperty("gestorMisiones");
            if (gestor.objectReferenceValue == null)
            {
                foreach (GameObject raiz in escena.GetRootGameObjects())
                {
                    var misiones = raiz.GetComponentInChildren<GestorMisiones>(true);
                    if (misiones == null)
                        continue;
                    gestor.objectReferenceValue = misiones;
                    so.ApplyModifiedProperties();
                    break;
                }
            }

            if (chica.GetComponent<NavMeshAgent>() == null)
            {
                var agente = Undo.AddComponent<NavMeshAgent>(chica);
                agente.enabled = false;
                agente.radius = 0.25f;
                agente.height = 1.7f;
                agente.speed = 2.1f;
                agente.angularSpeed = 540f;
            }
            int mallas = chica.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length;
            sb.AppendLine($"{chica.name} en {chica.transform.position}: {mallas} mallas, animación Rigify.");
        }

        private static GameObject BuscarChica(Scene escena)
        {
            foreach (GameObject raiz in escena.GetRootGameObjects())
            {
                ChicaDeMisSuenos chica = raiz.GetComponentInChildren<ChicaDeMisSuenos>(true);
                if (chica != null)
                    return chica.gameObject;

                if (PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(raiz) == RutaFBX ||
                    raiz.name == "ChicaDemisSuenos" || raiz.name.StartsWith("ChicaDemisSuenos (Missing Prefab", StringComparison.Ordinal))
                    return raiz;
            }
            return null;
        }
    }
}
