using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SupervivenciaEnLaPaz.Core
{
    /// <summary>
    /// Controla el ciclo visual de día y noche de la Plaza del Bicentenario:
    /// trayectoria del sol y la luna, cielo procedural del Altiplano, luz ambiental,
    /// niebla y encendido automático de los faroles urbanos durante la noche.
    /// Opera sobre copias en memoria para no ensuciar materiales ni la escena al detener Play.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CicloDiaNochePlaza : MonoBehaviour
    {
        private struct FotogramaAtmosfera
        {
            public float hora;
            public Color zenit;
            public Color horizonte;
            public Color nubeLuz;
            public Color nubeSombra;
            public Color luzColor;
            public float luzIntensidad;
            public float fuerzaSombras;
            public Color ambCielo;
            public Color ambEcuador;
            public Color ambSuelo;
            public Color nieblaColor;
            public float nieblaDensidad;
            public float estrellas;
            public float solBrillo;
            public float faroles;
        }

        private struct EstadoFarol
        {
            public Light luz;
            public Material materialBombilla;
            public Color emisionOriginal;
            public bool teniaEmision;
        }

        private static readonly int IdZenit = Shader.PropertyToID("_Zenit");
        private static readonly int IdHorizonte = Shader.PropertyToID("_Horizonte");
        private static readonly int IdLuz = Shader.PropertyToID("_Luz");
        private static readonly int IdSombra = Shader.PropertyToID("_Sombra");
        private static readonly int IdSol = Shader.PropertyToID("_Sol");
        private static readonly int IdSolIntensidad = Shader.PropertyToID("_SolIntensidad");
        private static readonly int IdEstrellas = Shader.PropertyToID("_Estrellas");
        private static readonly int IdLuna = Shader.PropertyToID("_Luna");
        private static readonly int IdColorLuna = Shader.PropertyToID("_ColorLuna");
        private static readonly int IdEmissionColor = Shader.PropertyToID("_EmissionColor");

        private static readonly Vector3 EjeEsteOeste = new Vector3(0.73f, 0f, 0.68f).normalized;
        private static readonly Vector3 EjeCenit = new Vector3(-0.14f, 0.94f, -0.31f).normalized;

        private static readonly FotogramaAtmosfera[] Fotogramas =
        {
            new FotogramaAtmosfera
            {
                hora = 0f,
                zenit = Hex("050A17"), horizonte = Hex("101D34"), nubeLuz = Hex("324870"), nubeSombra = Hex("0D1526"),
                luzColor = Hex("7FA2E0"), luzIntensidad = 0.34f, fuerzaSombras = 0.32f,
                ambCielo = Hex("1E2E4D"), ambEcuador = Hex("162136"), ambSuelo = Hex("0D111A"),
                nieblaColor = Hex("0E182B"), nieblaDensidad = 0.0042f,
                estrellas = 1f, solBrillo = 0f, faroles = 1f
            },
            new FotogramaAtmosfera
            {
                hora = 5f,
                zenit = Hex("091124"), horizonte = Hex("1D2745"), nubeLuz = Hex("485A82"), nubeSombra = Hex("151D33"),
                luzColor = Hex("7B9CD6"), luzIntensidad = 0.26f, fuerzaSombras = 0.25f,
                ambCielo = Hex("22314F"), ambEcuador = Hex("1A2438"), ambSuelo = Hex("10141E"),
                nieblaColor = Hex("19233B"), nieblaDensidad = 0.0040f,
                estrellas = 0.85f, solBrillo = 0.05f, faroles = 1f
            },
            new FotogramaAtmosfera
            {
                hora = 6f,
                zenit = Hex("2B4A7E"), horizonte = Hex("DF8C66"), nubeLuz = Hex("FFD09E"), nubeSombra = Hex("686685"),
                luzColor = Hex("FFAA6E"), luzIntensidad = 0.08f, fuerzaSombras = 0.30f,
                ambCielo = Hex("6D6E85"), ambEcuador = Hex("6F636B"), ambSuelo = Hex("423A36"),
                nieblaColor = Hex("B98470"), nieblaDensidad = 0.0038f,
                estrellas = 0.10f, solBrillo = 0.65f, faroles = 0.55f
            },
            new FotogramaAtmosfera
            {
                hora = 6.5f,
                zenit = Hex("3E70A8"), horizonte = Hex("F0B98E"), nubeLuz = Hex("FFE6C4"), nubeSombra = Hex("8D94AA"),
                luzColor = Hex("FFC285"), luzIntensidad = 0.95f, fuerzaSombras = 0.60f,
                ambCielo = Hex("8EA6BD"), ambEcuador = Hex("8A8682"), ambSuelo = Hex("5A4F45"),
                nieblaColor = Hex("D1B4A1"), nieblaDensidad = 0.0033f,
                estrellas = 0f, solBrillo = 1f, faroles = 0f
            },
            new FotogramaAtmosfera
            {
                hora = 8.5f,
                zenit = Hex("4787C4"), horizonte = Hex("CDE0EA"), nubeLuz = Hex("FFF8EC"), nubeSombra = Hex("9EB7CA"),
                luzColor = Hex("FFF2DD"), luzIntensidad = 1.32f, fuerzaSombras = 0.72f,
                ambCielo = Hex("A8C0D6"), ambEcuador = Hex("939CA3"), ambSuelo = Hex("6B6056"),
                nieblaColor = Hex("BDD2DF"), nieblaDensidad = 0.0029f,
                estrellas = 0f, solBrillo = 1f, faroles = 0f
            },
            new FotogramaAtmosfera
            {
                hora = 12.5f,
                zenit = Hex("3B80CC"), horizonte = Hex("D5E8F2"), nubeLuz = Hex("FFFFFF"), nubeSombra = Hex("A8C0D4"),
                luzColor = Hex("FFF8ED"), luzIntensidad = 1.50f, fuerzaSombras = 0.78f,
                ambCielo = Hex("B5CEE3"), ambEcuador = Hex("9EA8B0"), ambSuelo = Hex("73685D"),
                nieblaColor = Hex("C8DCE8"), nieblaDensidad = 0.0026f,
                estrellas = 0f, solBrillo = 1f, faroles = 0f
            },
            new FotogramaAtmosfera
            {
                // Estado original exacto de la tarde paceña definido en ConstructorPlaza.
                hora = 16.5f,
                zenit = Hex("5691C7"), horizonte = Hex("D3E1E7"), nubeLuz = Hex("FFF5E5"), nubeSombra = Hex("A7BED1"),
                luzColor = Hex("FFE2BF"), luzIntensidad = 1.38f, fuerzaSombras = 0.73f,
                ambCielo = Hex("AABDD2"), ambEcuador = Hex("959DA2"), ambSuelo = Hex("6D6257"),
                nieblaColor = Hex("B5CAD7"), nieblaDensidad = 0.0030f,
                estrellas = 0f, solBrillo = 1f, faroles = 0f
            },
            new FotogramaAtmosfera
            {
                hora = 18.3f,
                zenit = Hex("314D80"), horizonte = Hex("EA8958"), nubeLuz = Hex("FFB873"), nubeSombra = Hex("675273"),
                luzColor = Hex("FF934F"), luzIntensidad = 0.85f, fuerzaSombras = 0.58f,
                ambCielo = Hex("7F778D"), ambEcuador = Hex("786365"), ambSuelo = Hex("493B36"),
                nieblaColor = Hex("BF7C62"), nieblaDensidad = 0.0036f,
                estrellas = 0.05f, solBrillo = 0.95f, faroles = 0.50f
            },
            new FotogramaAtmosfera
            {
                hora = 19f,
                zenit = Hex("1A2850"), horizonte = Hex("6E465C"), nubeLuz = Hex("A86D73"), nubeSombra = Hex("2C2A45"),
                luzColor = Hex("7E9AD6"), luzIntensidad = 0.08f, fuerzaSombras = 0.25f,
                ambCielo = Hex("404766"), ambEcuador = Hex("383547"), ambSuelo = Hex("221F29"),
                nieblaColor = Hex("41384D"), nieblaDensidad = 0.0040f,
                estrellas = 0.45f, solBrillo = 0.25f, faroles = 0.90f
            },
            new FotogramaAtmosfera
            {
                hora = 19.75f,
                zenit = Hex("091124"), horizonte = Hex("16233D"), nubeLuz = Hex("3D527D"), nubeSombra = Hex("121A2E"),
                luzColor = Hex("7FA2E0"), luzIntensidad = 0.34f, fuerzaSombras = 0.32f,
                ambCielo = Hex("20304F"), ambEcuador = Hex("182338"), ambSuelo = Hex("0F141F"),
                nieblaColor = Hex("121D33"), nieblaDensidad = 0.0042f,
                estrellas = 0.95f, solBrillo = 0f, faroles = 1f
            },
            new FotogramaAtmosfera
            {
                hora = 24f,
                zenit = Hex("050A17"), horizonte = Hex("101D34"), nubeLuz = Hex("324870"), nubeSombra = Hex("0D1526"),
                luzColor = Hex("7FA2E0"), luzIntensidad = 0.34f, fuerzaSombras = 0.32f,
                ambCielo = Hex("1E2E4D"), ambEcuador = Hex("162136"), ambSuelo = Hex("0D111A"),
                nieblaColor = Hex("0E182B"), nieblaDensidad = 0.0042f,
                estrellas = 1f, solBrillo = 0f, faroles = 1f
            }
        };

        private readonly List<EstadoFarol> faroles = new List<EstadoFarol>();

        private Light solPrincipal;
        private Material skyboxOriginal;
        private Material skyboxRuntime;
        private bool inicializado;

        // Respaldo del estado base por si se desactiva el ciclo dinámico en vivo.
        private Quaternion rotacionSolOriginal;
        private Color colorSolOriginal;
        private float intensidadSolOriginal;
        private float fuerzaSombrasOriginal;
        private AmbientMode modoAmbientalOriginal;
        private Color ambCieloOriginal;
        private Color ambEcuadorOriginal;
        private Color ambSueloOriginal;
        private Color nieblaColorOriginal;
        private float nieblaDensidadOriginal;

        private void OnDestroy()
        {
            RestaurarOriginal();

            if (skyboxRuntime != null)
            {
                Destroy(skyboxRuntime);
                skyboxRuntime = null;
            }

            foreach (EstadoFarol farol in faroles)
            {
                if (farol.luz != null)
                    Destroy(farol.luz.gameObject);
            }
            faroles.Clear();
        }

        public void AplicarHora(float horaDecimal, bool activo)
        {
            if (!inicializado)
                Inicializar();

            if (!activo)
            {
                RestaurarOriginal();
                ActualizarFaroles(0f);
                return;
            }

            float hora = Mathf.Repeat(horaDecimal, 24f);
            FotogramaAtmosfera estado = EvaluarFotograma(hora);
            Vector3 haciaSol = CalcularDireccionSol(hora);
            Vector3 haciaLuna = -haciaSol;

            if (solPrincipal != null)
            {
                bool esDia = hora >= 6f && hora < 19f;
                Vector3 direccionAstro = esDia ? haciaSol : haciaLuna;
                direccionAstro.y = Mathf.Max(esDia ? 0.10f : 0.24f, direccionAstro.y);
                solPrincipal.transform.rotation = Quaternion.LookRotation(-direccionAstro.normalized);
                solPrincipal.color = estado.luzColor;
                solPrincipal.intensity = estado.luzIntensidad;
                solPrincipal.shadowStrength = estado.fuerzaSombras;
            }

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = estado.ambCielo;
            RenderSettings.ambientEquatorColor = estado.ambEcuador;
            RenderSettings.ambientGroundColor = estado.ambSuelo;
            RenderSettings.fogColor = estado.nieblaColor;
            RenderSettings.fogDensity = estado.nieblaDensidad;

            if (skyboxRuntime != null)
            {
                RenderSettings.skybox = skyboxRuntime;
                skyboxRuntime.SetColor(IdZenit, estado.zenit);
                skyboxRuntime.SetColor(IdHorizonte, estado.horizonte);
                skyboxRuntime.SetColor(IdLuz, estado.nubeLuz);
                skyboxRuntime.SetColor(IdSombra, estado.nubeSombra);
                skyboxRuntime.SetVector(IdSol, haciaSol);
                skyboxRuntime.SetFloat(IdSolIntensidad, estado.solBrillo);
                skyboxRuntime.SetFloat(IdEstrellas, estado.estrellas);
                skyboxRuntime.SetVector(IdLuna, haciaLuna);
                skyboxRuntime.SetColor(IdColorLuna, new Color(0.86f, 0.92f, 1.0f, 1f));
            }

            ActualizarFaroles(estado.faroles);
        }

        private void Inicializar()
        {
            inicializado = true;
            solPrincipal = ResolverLuzDireccional();

            if (solPrincipal != null)
            {
                rotacionSolOriginal = solPrincipal.transform.rotation;
                colorSolOriginal = solPrincipal.color;
                intensidadSolOriginal = solPrincipal.intensity;
                fuerzaSombrasOriginal = solPrincipal.shadowStrength;
            }

            modoAmbientalOriginal = RenderSettings.ambientMode;
            ambCieloOriginal = RenderSettings.ambientSkyColor;
            ambEcuadorOriginal = RenderSettings.ambientEquatorColor;
            ambSueloOriginal = RenderSettings.ambientGroundColor;
            nieblaColorOriginal = RenderSettings.fogColor;
            nieblaDensidadOriginal = RenderSettings.fogDensity;

            skyboxOriginal = RenderSettings.skybox;
            if (skyboxOriginal != null)
            {
                skyboxRuntime = new Material(skyboxOriginal) { name = skyboxOriginal.name + " (Ciclo Dia/Noche)" };
                RenderSettings.skybox = skyboxRuntime;
            }

            PrepararFaroles();
        }

        private void RestaurarOriginal()
        {
            if (!inicializado)
                return;

            if (solPrincipal != null)
            {
                solPrincipal.transform.rotation = rotacionSolOriginal;
                solPrincipal.color = colorSolOriginal;
                solPrincipal.intensity = intensidadSolOriginal;
                solPrincipal.shadowStrength = fuerzaSombrasOriginal;
            }

            RenderSettings.ambientMode = modoAmbientalOriginal;
            RenderSettings.ambientSkyColor = ambCieloOriginal;
            RenderSettings.ambientEquatorColor = ambEcuadorOriginal;
            RenderSettings.ambientGroundColor = ambSueloOriginal;
            RenderSettings.fogColor = nieblaColorOriginal;
            RenderSettings.fogDensity = nieblaDensidadOriginal;

            if (skyboxOriginal != null)
                RenderSettings.skybox = skyboxOriginal;
        }

        private static Light ResolverLuzDireccional()
        {
            if (RenderSettings.sun != null && RenderSettings.sun.type == LightType.Directional)
                return RenderSettings.sun;

            Light[] luces = FindObjectsByType<Light>(FindObjectsSortMode.None);
            foreach (Light luz in luces)
            {
                if (luz.type == LightType.Directional)
                {
                    RenderSettings.sun = luz;
                    return luz;
                }
            }

            return null;
        }

        private void PrepararFaroles()
        {
            MeshRenderer[] renderers = FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None);
            foreach (MeshRenderer mr in renderers)
            {
                if (!mr.gameObject.name.StartsWith("Farol urbano"))
                    continue;

                BoxCollider caja = mr.GetComponent<BoxCollider>();
                float altura = caja != null ? caja.size.y : 5.4f;

                var goLuz = new GameObject("Luz Farol Nocturno");
                goLuz.transform.SetParent(mr.transform, false);
                goLuz.transform.localPosition = new Vector3(0f, altura * 0.87f, 0f);

                Light punto = goLuz.AddComponent<Light>();
                punto.type = LightType.Point;
                punto.color = new Color(1.0f, 0.78f, 0.44f);
                punto.range = 18f;
                punto.intensity = 0f;
                punto.shadows = LightShadows.None;
                punto.enabled = false;

                Material materialBombilla = null;
                Color emisionOriginal = Color.black;
                bool teniaEmision = false;

                Material[] materialesInstancia = mr.materials;
                for (int i = 0; i < materialesInstancia.Length; i++)
                {
                    Material m = materialesInstancia[i];
                    if (m != null && m.name.StartsWith("Lona cruda"))
                    {
                        materialBombilla = m;
                        teniaEmision = m.IsKeywordEnabled("_EMISSION");
                        emisionOriginal = m.HasProperty(IdEmissionColor) ? m.GetColor(IdEmissionColor) : Color.black;
                        break;
                    }
                }

                faroles.Add(new EstadoFarol
                {
                    luz = punto,
                    materialBombilla = materialBombilla,
                    emisionOriginal = emisionOriginal,
                    teniaEmision = teniaEmision
                });
            }
        }

        private void ActualizarFaroles(float nivel)
        {
            bool encendidos = nivel > 0.01f;
            Color colorEmision = new Color(1.0f, 0.78f, 0.42f) * (2.2f * nivel);

            for (int i = 0; i < faroles.Count; i++)
            {
                EstadoFarol f = faroles[i];
                if (f.luz != null)
                {
                    f.luz.enabled = encendidos;
                    f.luz.intensity = encendidos ? 14f * nivel : 0f;
                }

                if (f.materialBombilla != null)
                {
                    if (encendidos)
                    {
                        f.materialBombilla.EnableKeyword("_EMISSION");
                        f.materialBombilla.SetColor(IdEmissionColor, colorEmision);
                    }
                    else
                    {
                        if (!f.teniaEmision)
                            f.materialBombilla.DisableKeyword("_EMISSION");
                        f.materialBombilla.SetColor(IdEmissionColor, f.emisionOriginal);
                    }
                }
            }
        }

        private static Vector3 CalcularDireccionSol(float horaDecimal)
        {
            float rad;
            if (horaDecimal >= 6f && horaDecimal < 19f)
            {
                float tDia = (horaDecimal - 6f) / 13f;
                rad = tDia * Mathf.PI;
            }
            else
            {
                float horasDesdeOcaso = horaDecimal >= 19f ? horaDecimal - 19f : horaDecimal + 5f;
                float tNoche = horasDesdeOcaso / 11f;
                rad = Mathf.PI + tNoche * Mathf.PI;
            }

            return (EjeEsteOeste * Mathf.Cos(rad) + EjeCenit * Mathf.Sin(rad)).normalized;
        }

        private static FotogramaAtmosfera EvaluarFotograma(float hora)
        {
            for (int i = 0; i < Fotogramas.Length - 1; i++)
            {
                FotogramaAtmosfera a = Fotogramas[i];
                FotogramaAtmosfera b = Fotogramas[i + 1];
                if (hora <= b.hora)
                {
                    float t = Mathf.InverseLerp(a.hora, b.hora, hora);
                    t = t * t * (3f - 2f * t);
                    return Interpolar(a, b, t);
                }
            }

            return Fotogramas[Fotogramas.Length - 1];
        }

        private static FotogramaAtmosfera Interpolar(FotogramaAtmosfera a, FotogramaAtmosfera b, float t)
        {
            return new FotogramaAtmosfera
            {
                hora = Mathf.Lerp(a.hora, b.hora, t),
                zenit = Color.Lerp(a.zenit, b.zenit, t),
                horizonte = Color.Lerp(a.horizonte, b.horizonte, t),
                nubeLuz = Color.Lerp(a.nubeLuz, b.nubeLuz, t),
                nubeSombra = Color.Lerp(a.nubeSombra, b.nubeSombra, t),
                luzColor = Color.Lerp(a.luzColor, b.luzColor, t),
                luzIntensidad = Mathf.Lerp(a.luzIntensidad, b.luzIntensidad, t),
                fuerzaSombras = Mathf.Lerp(a.fuerzaSombras, b.fuerzaSombras, t),
                ambCielo = Color.Lerp(a.ambCielo, b.ambCielo, t),
                ambEcuador = Color.Lerp(a.ambEcuador, b.ambEcuador, t),
                ambSuelo = Color.Lerp(a.ambSuelo, b.ambSuelo, t),
                nieblaColor = Color.Lerp(a.nieblaColor, b.nieblaColor, t),
                nieblaDensidad = Mathf.Lerp(a.nieblaDensidad, b.nieblaDensidad, t),
                estrellas = Mathf.Lerp(a.estrellas, b.estrellas, t),
                solBrillo = Mathf.Lerp(a.solBrillo, b.solBrillo, t),
                faroles = Mathf.Lerp(a.faroles, b.faroles, t)
            };
        }

        private static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString("#" + hex, out Color c);
            return c;
        }
    }
}
