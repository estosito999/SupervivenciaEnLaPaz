using UnityEngine;

namespace SupervivenciaEnLaPaz
{
    /// <summary>
    /// Permite cambiar el modelo visual del jugador entre Luis y los NPCs del proyecto
    /// (Ezequiel, Hansel, Josue o Peatón Civil) y personalizar sus colores en tiempo real
    /// desde <see cref="ConfiguracionJugador"/>.
    /// </summary>
    [DefaultExecutionOrder(25)]
    [DisallowMultipleComponent]
    public sealed class PersonalizadorJugador : MonoBehaviour
    {
        private static readonly int IdBaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int IdColor = Shader.PropertyToID("_Color");

        private ConfiguracionJugador configuracion;
        private Ped ped;
        private PedModel pedModel;

        private Animator animadorOriginal;
        private RuntimeAnimatorController controladorOriginal;
        private SkinnedMeshRenderer mallaOriginal;
        private Mesh meshLuisOriginal;
        private Material[] materialesLuisOriginal;

        private GameObject instanciaVisualNpc;
        private SkinnedMeshRenderer mallaActiva;
        private Material[] materialesInstancia;
        private Color[] coloresBaseOriginales;

        private bool baseInicializada;
        private bool aplicadoAlgunaVez;
        private PersonajeJugador personajeAplicado = (PersonajeJugador)(-1);
        private Color colorPrincipalAplicado = new Color(-1f, -1f, -1f, -1f);
        private Color colorSecundarioAplicado = new Color(-1f, -1f, -1f, -1f);
        private int ultimaVersionAspecto = -1;

        private void Awake()
        {
            AsegurarBaseOriginal();
        }

        private void Update()
        {
            if (configuracion == null)
            {
                if (ped != null && ped.Configuracion != null)
                    configuracion = ped.Configuracion;
                else
                    return;
            }

            bool cambio = !aplicadoAlgunaVez ||
                          ultimaVersionAspecto != configuracion.VersionAspecto ||
                          personajeAplicado != configuracion.personaje ||
                          colorPrincipalAplicado != configuracion.colorPersonaje ||
                          colorSecundarioAplicado != configuracion.colorSecundario;

            if (cambio)
                AplicarConfiguracionActual();
        }

        private void OnDestroy()
        {
            DestruirMaterialesClonados();
            if (instanciaVisualNpc != null)
            {
                Destroy(instanciaVisualNpc);
                instanciaVisualNpc = null;
            }
        }

        public void AsignarConfiguracion(ConfiguracionJugador nuevaConfiguracion)
        {
            configuracion = nuevaConfiguracion;
            if (configuracion != null)
                AplicarConfiguracionActual();
        }

        private void AsegurarBaseOriginal()
        {
            if (baseInicializada)
                return;

            baseInicializada = true;
            ped = GetComponent<Ped>();
            pedModel = GetComponent<PedModel>();
            animadorOriginal = GetComponent<Animator>();
            controladorOriginal = animadorOriginal != null ? animadorOriginal.runtimeAnimatorController : null;
            mallaOriginal = GetComponentInChildren<SkinnedMeshRenderer>(true);

            if (mallaOriginal != null)
            {
                meshLuisOriginal = mallaOriginal.sharedMesh;
                materialesLuisOriginal = ClonarArregloReferencias(mallaOriginal.sharedMaterials);
            }
        }

        private void AplicarConfiguracionActual()
        {
            if (configuracion == null)
                return;

            AsegurarBaseOriginal();

            bool cambioPersonaje = !aplicadoAlgunaVez || personajeAplicado != configuracion.personaje;
            if (cambioPersonaje)
            {
                CambiarModeloPersonaje(configuracion.personaje);
                personajeAplicado = configuracion.personaje;
            }

            AplicarColores(configuracion.personaje, configuracion.colorPersonaje, configuracion.colorSecundario);

            aplicadoAlgunaVez = true;
            ultimaVersionAspecto = configuracion.VersionAspecto;
            colorPrincipalAplicado = configuracion.colorPersonaje;
            colorSecundarioAplicado = configuracion.colorSecundario;
        }

        private void CambiarModeloPersonaje(PersonajeJugador objetivo)
        {
            DestruirVisualNpcAnterior();
            DestruirMaterialesClonados();

            if (objetivo == PersonajeJugador.Ezequiel ||
                objetivo == PersonajeJugador.Hansel ||
                objetivo == PersonajeJugador.Josue)
            {
                GameObject modeloOrigen = ObtenerModeloNpc(objetivo);
                if (modeloOrigen != null && MontarModeloNpcExterno(objetivo, modeloOrigen))
                    return;

                Debug.LogWarning($"PersonalizadorJugador: falta el modelo asignado para {objetivo}; se mantiene el modelo actual.", this);
            }

            MontarModeloDummyBase(objetivo);
        }

        private GameObject ObtenerModeloNpc(PersonajeJugador personaje)
        {
            return personaje switch
            {
                PersonajeJugador.Ezequiel => configuracion.modeloEzequiel,
                PersonajeJugador.Hansel => configuracion.modeloHansel,
                PersonajeJugador.Josue => configuracion.modeloJosue,
                _ => null
            };
        }

        private bool MontarModeloNpcExterno(PersonajeJugador objetivo, GameObject modeloOrigen)
        {
            // Se instancia temporalmente bajo un contenedor inactivo para retirar componentes NPC
            // antes de activar el jerarquizado bajo el jugador.
            var contenedorInactivo = new GameObject("TmpVisualJugador");
            contenedorInactivo.SetActive(false);

            GameObject inst = Instantiate(modeloOrigen, contenedorInactivo.transform);
            LimpiarComponentesNpc(inst);

            inst.name = $"ModeloVisual_{objetivo}";
            inst.transform.SetParent(transform, false);
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;
            inst.transform.localScale = Vector3.one;
            Destroy(contenedorInactivo);

            AsignarLayerRecursivo(inst.transform, gameObject.layer);

            Animator animVisual = inst.GetComponentInChildren<Animator>(true);
            SkinnedMeshRenderer smrVisual = inst.GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (animVisual == null || smrVisual == null)
            {
                Destroy(inst);
                return false;
            }

            RuntimeAnimatorController ctrl = configuracion.controladorJugador != null
                ? configuracion.controladorJugador
                : controladorOriginal;

            animVisual.runtimeAnimatorController = ctrl;
            animVisual.applyRootMotion = false;
            animVisual.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animVisual.enabled = true;
            animVisual.Rebind();
            animVisual.Update(0f);

            smrVisual.enabled = true;
            smrVisual.updateWhenOffscreen = true;

            if (mallaOriginal != null)
                mallaOriginal.enabled = false;
            if (animadorOriginal != null)
                animadorOriginal.enabled = false;

            instanciaVisualNpc = inst;
            mallaActiva = smrVisual;
            PrepararMaterialesInstancia(mallaActiva);

            pedModel?.EstablecerVisual(animVisual, mallaActiva);
            SincronizarPoseInicial();
            return true;
        }

        private void MontarModeloDummyBase(PersonajeJugador objetivo)
        {
            if (animadorOriginal != null)
            {
                if (configuracion.controladorJugador != null)
                    animadorOriginal.runtimeAnimatorController = configuracion.controladorJugador;
                animadorOriginal.applyRootMotion = false;
                animadorOriginal.enabled = true;
                animadorOriginal.Rebind();
                animadorOriginal.Update(0f);
            }

            if (mallaOriginal != null)
            {
                mallaOriginal.enabled = true;
                if (objetivo == PersonajeJugador.PeatonCivil && configuracion.mallaPeatonCivil != null)
                {
                    mallaOriginal.sharedMesh = configuracion.mallaPeatonCivil;
                    Material fallback = materialesLuisOriginal != null && materialesLuisOriginal.Length > 0
                        ? materialesLuisOriginal[0]
                        : null;
                    mallaOriginal.sharedMaterials = new[]
                    {
                        configuracion.materialLuis != null ? configuracion.materialLuis : fallback,
                        configuracion.materialChaquetaCivil != null ? configuracion.materialChaquetaCivil : fallback,
                        configuracion.materialPielCivil != null ? configuracion.materialPielCivil : fallback,
                        configuracion.materialCabelloCivil != null ? configuracion.materialCabelloCivil : fallback
                    };
                }
                else
                {
                    mallaOriginal.sharedMesh = configuracion.mallaLuis != null ? configuracion.mallaLuis : meshLuisOriginal;
                    if (materialesLuisOriginal != null && materialesLuisOriginal.Length > 0)
                        mallaOriginal.sharedMaterials = materialesLuisOriginal;
                }
            }

            mallaActiva = mallaOriginal;
            PrepararMaterialesInstancia(mallaActiva);

            pedModel?.EstablecerVisual(animadorOriginal, mallaActiva);
            SincronizarPoseInicial();
        }

        private void PrepararMaterialesInstancia(SkinnedMeshRenderer rendererObjetivo)
        {
            DestruirMaterialesClonados();
            if (rendererObjetivo == null)
                return;

            Material[] actuales = rendererObjetivo.sharedMaterials;
            materialesInstancia = new Material[actuales.Length];
            coloresBaseOriginales = new Color[actuales.Length];

            for (int i = 0; i < actuales.Length; i++)
            {
                Material src = actuales[i];
                if (src == null)
                {
                    coloresBaseOriginales[i] = Color.white;
                    continue;
                }

                var copia = new Material(src) { name = $"{src.name} (Jugador)" };
                materialesInstancia[i] = copia;
                coloresBaseOriginales[i] = copia.HasProperty(IdBaseColor)
                    ? copia.GetColor(IdBaseColor)
                    : (copia.HasProperty(IdColor) ? copia.GetColor(IdColor) : Color.white);
            }

            rendererObjetivo.sharedMaterials = materialesInstancia;
        }

        private void AplicarColores(PersonajeJugador objetivo, Color principal, Color secundario)
        {
            if (materialesInstancia == null || materialesInstancia.Length == 0)
                return;

            principal.a = 1f;
            secundario.a = 1f;

            if (objetivo == PersonajeJugador.PeatonCivil && materialesInstancia.Length >= 4)
            {
                AplicarColorEnSlot(0, coloresBaseOriginales[0] * secundario);
                AplicarColorEnSlot(1, principal);
                AplicarColorEnSlot(2, coloresBaseOriginales[2]);
                AplicarColorEnSlot(3, coloresBaseOriginales[3]);
                return;
            }

            if (objetivo == PersonajeJugador.Hansel && materialesInstancia.Length >= 2)
            {
                AplicarColorEnSlot(0, coloresBaseOriginales[0] * principal);
                for (int i = 1; i < materialesInstancia.Length; i++)
                    AplicarColorEnSlot(i, coloresBaseOriginales[i] * secundario);
                return;
            }

            for (int i = 0; i < materialesInstancia.Length; i++)
            {
                Color baseSlot = i < coloresBaseOriginales.Length ? coloresBaseOriginales[i] : Color.white;
                AplicarColorEnSlot(i, baseSlot * principal);
            }
        }

        private void AplicarColorEnSlot(int indice, Color color)
        {
            if (indice < 0 || indice >= materialesInstancia.Length)
                return;

            Material m = materialesInstancia[indice];
            if (m == null)
                return;

            if (m.HasProperty(IdBaseColor))
                m.SetColor(IdBaseColor, color);
            if (m.HasProperty(IdColor))
                m.SetColor(IdColor, color);
        }

        private void SincronizarPoseInicial()
        {
            if (ped == null || pedModel == null)
                return;

            float refCorrer = Mathf.Max(0.1f, ped.VelocidadCorrer);
            float speedNorm = Mathf.Clamp(ped.VelocidadHorizontalActual / refCorrer, 0f, 1.55f);
            pedModel.ActualizarParametros(
                speedNorm,
                ped.EnSuelo,
                ped.VelocidadVertical,
                ped.EstaAgachado,
                ped.EstaEnCombate,
                ped.IsPanicOn,
                inmediato: true);
        }

        private void DestruirVisualNpcAnterior()
        {
            if (instanciaVisualNpc == null)
                return;

            instanciaVisualNpc.SetActive(false);
            Destroy(instanciaVisualNpc);
            instanciaVisualNpc = null;
        }

        private void DestruirMaterialesClonados()
        {
            if (materialesInstancia == null)
                return;

            for (int i = 0; i < materialesInstancia.Length; i++)
            {
                if (materialesInstancia[i] != null)
                    Destroy(materialesInstancia[i]);
            }

            materialesInstancia = null;
            coloresBaseOriginales = null;
        }

        private static void LimpiarComponentesNpc(GameObject raiz)
        {
            if (raiz == null)
                return;

            if (raiz.TryGetComponent<Peaton>(out var peaton))
                DestroyImmediate(peaton);
            if (raiz.TryGetComponent<AI.PedAI>(out var pedAI))
                DestroyImmediate(pedAI);
            if (raiz.TryGetComponent<Ped>(out var pedNpc))
                DestroyImmediate(pedNpc);
            if (raiz.TryGetComponent<CharacterController>(out var cc))
                DestroyImmediate(cc);

            foreach (Collider col in raiz.GetComponentsInChildren<Collider>(true))
                DestroyImmediate(col);
        }

        private static void AsignarLayerRecursivo(Transform nodo, int layer)
        {
            nodo.gameObject.layer = layer;
            for (int i = 0; i < nodo.childCount; i++)
                AsignarLayerRecursivo(nodo.GetChild(i), layer);
        }

        private static Material[] ClonarArregloReferencias(Material[] origen)
        {
            if (origen == null)
                return null;

            var copia = new Material[origen.Length];
            for (int i = 0; i < origen.Length; i++)
                copia[i] = origen[i];
            return copia;
        }
    }
}
