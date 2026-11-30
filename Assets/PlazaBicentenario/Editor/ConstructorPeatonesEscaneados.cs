using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace SupervivenciaEnLaPaz.Editor
{
    /// <summary>
    /// Importa, configura y construye los prefabs caminantes de los personajes escaneados
    /// ubicados en Assets/arte/personasjes_escaneados (Ezequiel, Hansel y Josue),
    /// integrándolos automáticamente en <see cref="GestorPeatones"/> dentro de la plaza.
    /// </summary>
    public static class ConstructorPeatonesEscaneados
    {
        private const string MarcaVersion = "Temp/escaneados_build_v2.txt";
        private const string RutaIdleCompartido = "Assets/PlazaBicentenario/Animaciones/Idle.fbx";
        private const string RutaEscena = "Assets/PlazaBicentenario/Scenes/PlazaBicentenario.unity";
        private const string CarpetaAnimaciones = "Assets/PlazaBicentenario/Animaciones";
        private const string CarpetaPrefabs = "Assets/PlazaBicentenario/Prefabs";

        private struct PerfilEscaneado
        {
            public string nombre;
            public string carpeta;
            public string rutaWalking;
            public string rutaIdlePropio;
            public float escalaObjetivo;
        }

        private static readonly PerfilEscaneado[] Perfiles =
        {
            new()
            {
                nombre = "Ezequiel",
                carpeta = "Assets/arte/personasjes_escaneados/ezequiel",
                rutaWalking = "Assets/arte/personasjes_escaneados/ezequiel/movimientos/ezequiel_caminar_Walking.fbx",
                rutaIdlePropio = "Assets/arte/personasjes_escaneados/ezequiel/movimientos/ezequiel_IDLE_FightingIdle.fbx",
                escalaObjetivo = 1.70f
            },
            new()
            {
                nombre = "Hansel",
                carpeta = "Assets/arte/personasjes_escaneados/hansel",
                rutaWalking = "Assets/arte/personasjes_escaneados/hansel/movimientos/hansel_caminar_Walking.fbx",
                rutaIdlePropio = "Assets/arte/personasjes_escaneados/hansel/movimientos/hansel_idl_Taunt.fbx",
                escalaObjetivo = 1.88f
            },
            new()
            {
                nombre = "Josue",
                carpeta = "Assets/arte/personasjes_escaneados/josue",
                rutaWalking = "Assets/arte/personasjes_escaneados/josue/movimientos/josue_caminar_Walking.fbx",
                rutaIdlePropio = "Assets/arte/personasjes_escaneados/josue/movimientos/josue_idl_FightIdle.fbx",
                escalaObjetivo = 2.30f
            }
        };

        [InitializeOnLoadMethod]
        private static void AutoEjecutar()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode)
                    return;

                if (!File.Exists(MarcaVersion) || FaltanPrefabs())
                {
                    ConstruirEIntegrarTodos();
                }
            };
        }

        private static bool FaltanPrefabs()
        {
            foreach (PerfilEscaneado perfil in Perfiles)
            {
                string rutaPrefab = $"{CarpetaPrefabs}/Peaton_{perfil.nombre}.prefab";
                if (AssetDatabase.LoadAssetAtPath<GameObject>(rutaPrefab) == null)
                    return true;
            }
            return false;
        }

        [MenuItem("Supervivencia/Integrar personajes escaneados como peatones")]
        public static void ConstruirEIntegrarTodos()
        {
            var sb = new StringBuilder();
            sb.AppendLine("=== BUILD_PEATONES_ESCANEADOS_V2 ===");

            AnimationClip clipIdleCompartido = BuscarClipMixamo(RutaIdleCompartido);
            var prefabsGenerados = new List<Peaton>();

            foreach (PerfilEscaneado perfil in Perfiles)
            {
                Material mat0 = AssetDatabase.LoadAssetAtPath<Material>($"{perfil.carpeta}/Material_0.mat");
                Material mat001 = AssetDatabase.LoadAssetAtPath<Material>($"{perfil.carpeta}/Material.001.mat");

                if (mat0 == null)
                    throw new InvalidOperationException($"Falta Material_0.mat en {perfil.carpeta}");

                // 1. Configurar FBX de caminar como modelo base Humanoid y recuperar Avatar.
                ConfigurarFBX(perfil.rutaWalking, null, perfil.escalaObjetivo, true, mat0, mat001);
                Avatar avatarBase = CargarAvatar(perfil.rutaWalking);
                if (avatarBase == null || !avatarBase.isValid || !avatarBase.isHuman)
                    throw new InvalidOperationException($"No se pudo generar Avatar Humanoid válido para {perfil.nombre} en {perfil.rutaWalking}");

                // 2. Configurar resto de animaciones de la carpeta movimientos/ compartiendo el Avatar.
                string dirMov = $"{perfil.carpeta}/movimientos";
                foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { dirMov }))
                {
                    string ruta = AssetDatabase.GUIDToAssetPath(guid);
                    if (ruta == perfil.rutaWalking)
                        continue;

                    bool esLoop = ruta == perfil.rutaIdlePropio ||
                                  ruta.IndexOf("Dancing", StringComparison.OrdinalIgnoreCase) >= 0;
                    ConfigurarFBX(ruta, avatarBase, perfil.escalaObjetivo, esLoop, mat0, mat001);
                }

                AnimationClip clipCaminar = BuscarClipMixamo(perfil.rutaWalking);
                AnimationClip clipReposo = clipIdleCompartido != null ? clipIdleCompartido : BuscarClipMixamo(perfil.rutaIdlePropio);
                if (clipCaminar == null || clipReposo == null)
                    throw new InvalidOperationException($"Faltan clips de animación para {perfil.nombre}: Caminar={clipCaminar != null}, Reposo={clipReposo != null}");

                // 3. Crear AnimatorController específico con parámetro Speed (Reposo <-> Caminar).
                string rutaControlador = $"{CarpetaAnimaciones}/Peaton_{perfil.nombre}.controller";
                AnimatorController controlador = CrearControlador(rutaControlador, clipReposo, clipCaminar);

                // 4. Construir Prefab compatible con Peaton / Ped / PedAI / PedModel.
                string rutaPrefab = $"{CarpetaPrefabs}/Peaton_{perfil.nombre}.prefab";
                GameObject prefab = CrearPrefabEscaneado(perfil, controlador, avatarBase, mat0, mat001, rutaPrefab, sb);

                Peaton compPeaton = prefab.GetComponent<Peaton>();
                if (compPeaton == null)
                    throw new InvalidOperationException($"El prefab generado {rutaPrefab} no tiene componente Peaton.");

                prefabsGenerados.Add(compPeaton);
            }

            // 5. Registrar los prefabs en GestorPeatones de PlazaBicentenario.unity.
            RegistrarEnEscena(prefabsGenerados, sb);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            // 6. Ejecutar validación de integridad de prefabs y escena.
            ValidadorIntegracion.ValidarTodo();
            sb.AppendLine("VALIDACION_OK");

            File.WriteAllText(MarcaVersion, sb.ToString());
            Debug.Log(sb.ToString());
        }

        private static void ConfigurarFBX(
            string ruta,
            Avatar avatarFuente,
            float escalaGlobal,
            bool loop,
            Material mat0,
            Material mat001)
        {
            var importer = AssetImporter.GetAtPath(ruta) as ModelImporter;
            if (importer == null)
                return;

            // Descubrir nombres internos de materiales (Mixamo suele renombrar Material_0 a un hash MD5).
            var nombresMaterialesPrincipales = new HashSet<string> { "Material_0" };
            foreach (Object sub in AssetDatabase.LoadAllAssetsAtPath(ruta))
            {
                if (sub is Material subMat && subMat.name != "Material.001")
                    nombresMaterialesPrincipales.Add(subMat.name);
            }

            importer.importCameras = false;
            importer.importLights = false;
            importer.globalScale = escalaGlobal;
            importer.animationType = ModelImporterAnimationType.Human;

            if (avatarFuente != null)
            {
                importer.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
                importer.sourceAvatar = avatarFuente;
            }
            else
            {
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                importer.autoGenerateAvatarMappingIfUnspecified = true;
            }

            if (mat0 != null)
            {
                foreach (string nombreMat in nombresMaterialesPrincipales)
                    importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), nombreMat), mat0);
            }

            if (mat001 != null)
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Material.001"), mat001);

            var defaults = importer.defaultClipAnimations;
            if (defaults != null && defaults.Length > 0)
            {
                var lista = new List<ModelImporterClipAnimation>();
                foreach (var def in defaults)
                {
                    if (defaults.Length > 1 && def.takeName.Contains("Mesh_0Action"))
                        continue;

                    var clip = def;
                    clip.loopTime = loop;
                    clip.loopPose = loop;
                    clip.lockRootRotation = true;
                    clip.keepOriginalOrientation = true;
                    clip.lockRootHeightY = true;
                    clip.keepOriginalPositionY = true;
                    clip.lockRootPositionXZ = true;
                    clip.keepOriginalPositionXZ = true;
                    lista.Add(clip);
                }

                if (lista.Count > 0)
                    importer.clipAnimations = lista.ToArray();
            }

            importer.SaveAndReimport();
        }

        private static AnimatorController CrearControlador(string rutaControlador, AnimationClip reposo, AnimationClip caminar)
        {
            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(rutaControlador) != null)
                AssetDatabase.DeleteAsset(rutaControlador);

            AnimatorController controlador = AnimatorController.CreateAnimatorControllerAtPath(rutaControlador);
            controlador.AddParameter("Speed", AnimatorControllerParameterType.Float);

            AnimatorStateMachine maquina = controlador.layers[0].stateMachine;
            AnimatorState estadoReposo = maquina.AddState("Reposo", new Vector3(260f, 80f));
            estadoReposo.motion = reposo;

            AnimatorState estadoCaminar = maquina.AddState("Caminar", new Vector3(520f, 80f));
            estadoCaminar.motion = caminar;
            estadoCaminar.speedParameterActive = true;
            estadoCaminar.speedParameter = "Speed";

            maquina.defaultState = estadoReposo;

            AnimatorStateTransition haciaCaminar = estadoReposo.AddTransition(estadoCaminar);
            haciaCaminar.hasExitTime = false;
            haciaCaminar.duration = 0.14f;
            haciaCaminar.AddCondition(AnimatorConditionMode.Greater, 0.05f, "Speed");

            AnimatorStateTransition haciaReposo = estadoCaminar.AddTransition(estadoReposo);
            haciaReposo.hasExitTime = false;
            haciaReposo.duration = 0.18f;
            haciaReposo.AddCondition(AnimatorConditionMode.Less, 0.05f, "Speed");

            EditorUtility.SetDirty(controlador);
            return controlador;
        }

        private static GameObject CrearPrefabEscaneado(
            PerfilEscaneado perfil,
            AnimatorController controlador,
            Avatar avatar,
            Material mat0,
            Material mat001,
            string rutaPrefab,
            StringBuilder sb)
        {
            GameObject modelo = AssetDatabase.LoadAssetAtPath<GameObject>(perfil.rutaWalking);
            if (modelo == null)
                throw new InvalidOperationException($"No se encontró modelo base: {perfil.rutaWalking}");

            Scene escenaAnterior = SceneManager.GetActiveScene();
            Scene escenaTemporal = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(escenaTemporal);
            GameObject instancia = null;
            try
            {
                instancia = (GameObject)PrefabUtility.InstantiatePrefab(modelo);
                instancia.name = $"Peaton_{perfil.nombre}";
                instancia.layer = 2;
                foreach (Transform parte in instancia.GetComponentsInChildren<Transform>(true))
                    parte.gameObject.layer = 2;

                SkinnedMeshRenderer renderizador = instancia.GetComponentInChildren<SkinnedMeshRenderer>(true);
                if (renderizador == null)
                    throw new InvalidOperationException($"{perfil.nombre} no tiene SkinnedMeshRenderer.");

                Material[] matsActuales = renderizador.sharedMaterials;
                var matsFinales = new Material[Mathf.Max(1, matsActuales.Length)];
                for (int i = 0; i < matsFinales.Length; i++)
                {
                    Material original = i < matsActuales.Length ? matsActuales[i] : null;
                    if (original != null && original.name == "Material.001" && mat001 != null)
                        matsFinales[i] = mat001;
                    else
                        matsFinales[i] = mat0;
                }
                renderizador.sharedMaterials = matsFinales;
                renderizador.enabled = true;

                Animator animador = instancia.GetComponent<Animator>();
                if (animador == null)
                    animador = instancia.AddComponent<Animator>();

                animador.avatar = avatar;
                animador.runtimeAnimatorController = controlador;
                animador.applyRootMotion = false;
                animador.cullingMode = AnimatorCullingMode.CullUpdateTransforms;

                CharacterController controladorFisico = instancia.GetComponent<CharacterController>();
                if (controladorFisico == null)
                    controladorFisico = instancia.AddComponent<CharacterController>();

                controladorFisico.height = 1.7f;
                controladorFisico.radius = 0.22f;
                controladorFisico.center = new Vector3(0f, 0.85f, 0f);
                controladorFisico.stepOffset = 0.3f;
                controladorFisico.slopeLimit = 45f;
                controladorFisico.skinWidth = 0.03f;

                Peaton peaton = instancia.GetComponent<Peaton>();
                if (peaton == null)
                    peaton = instancia.AddComponent<Peaton>();
                peaton.PermiteVariantesColor = false;
                var soPeaton = new SerializedObject(peaton);
                SerializedProperty propVariantes = soPeaton.FindProperty("permitirVariantesColor");
                if (propVariantes != null)
                    propVariantes.boolValue = false;
                soPeaton.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(peaton);

                Transform leftFoot = animador.GetBoneTransform(HumanBodyBones.LeftFoot);
                Transform rightFoot = animador.GetBoneTransform(HumanBodyBones.RightFoot);
                Transform hips = animador.GetBoneTransform(HumanBodyBones.Hips);
                Transform head = animador.GetBoneTransform(HumanBodyBones.Head);

                string nombresMats = string.Join(", ", Array.ConvertAll(renderizador.sharedMaterials, m => m != null ? m.name : "NULL"));
                sb.AppendLine($"PREFAB Peaton_{perfil.nombre}: mats=[{nombresMats}], " +
                              $"leftFootY={(leftFoot != null ? leftFoot.position.y.ToString("F3") : "N/A")}, " +
                              $"rightFootY={(rightFoot != null ? rightFoot.position.y.ToString("F3") : "N/A")}, " +
                              $"hipsY={(hips != null ? hips.position.y.ToString("F3") : "N/A")}, " +
                              $"headY={(head != null ? head.position.y.ToString("F3") : "N/A")}, " +
                              $"boundsSize={renderizador.bounds.size}");

                if (AssetDatabase.LoadAssetAtPath<GameObject>(rutaPrefab) != null)
                    AssetDatabase.DeleteAsset(rutaPrefab);

                return PrefabUtility.SaveAsPrefabAsset(instancia, rutaPrefab);
            }
            finally
            {
                if (instancia != null)
                    Object.DestroyImmediate(instancia);
                if (escenaAnterior.IsValid())
                    SceneManager.SetActiveScene(escenaAnterior);
                EditorSceneManager.CloseScene(escenaTemporal, true);
            }
        }

        private static void RegistrarEnEscena(List<Peaton> prefabsGenerados, StringBuilder sb)
        {
            Scene escena = EditorSceneManager.GetActiveScene();
            bool eraEscenaPlaza = escena.path == RutaEscena;
            if (!eraEscenaPlaza)
                escena = EditorSceneManager.OpenScene(RutaEscena, OpenSceneMode.Single);

            GestorPeatones gestor = Object.FindAnyObjectByType<GestorPeatones>(FindObjectsInactive.Include);
            if (gestor == null)
                throw new InvalidOperationException($"No se encontró GestorPeatones en {RutaEscena}.");

            var serializado = new SerializedObject(gestor);
            SerializedProperty listaProp = serializado.FindProperty("prefabsAdicionales");
            listaProp.ClearArray();
            for (int i = 0; i < prefabsGenerados.Count; i++)
            {
                listaProp.InsertArrayElementAtIndex(i);
                listaProp.GetArrayElementAtIndex(i).objectReferenceValue = prefabsGenerados[i];
            }

            SerializedProperty cantidadProp = serializado.FindProperty("cantidad");
            if (cantidadProp != null && cantidadProp.intValue < 14)
                cantidadProp.intValue = 14;

            serializado.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(gestor);

            EditorSceneManager.MarkSceneDirty(escena);
            EditorSceneManager.SaveScene(escena);

            sb.AppendLine($"ESCENA actualizada ({RutaEscena}): prefabsAdicionales={listaProp.arraySize}, cantidad={cantidadProp?.intValue}");
        }

        private static Avatar CargarAvatar(string ruta)
        {
            foreach (Object obj in AssetDatabase.LoadAllAssetsAtPath(ruta))
                if (obj is Avatar av)
                    return av;
            return null;
        }

        private static AnimationClip BuscarClipMixamo(string ruta)
        {
            AnimationClip respaldo = null;
            foreach (Object obj in AssetDatabase.LoadAllAssetsAtPath(ruta))
            {
                if (obj is AnimationClip clip && !clip.name.StartsWith("__preview__"))
                {
                    if (clip.name.Contains("mixamo"))
                        return clip;
                    if (respaldo == null || clip.length > respaldo.length)
                        respaldo = clip;
                }
            }
            return respaldo;
        }
    }
}
