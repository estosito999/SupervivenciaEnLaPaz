Shader "SupervivenciaEnLaPaz/Cielo Altiplano"
{
    Properties
    {
        _Zenit ("Azul del cielo", Color) = (0.33, 0.58, 0.79, 1)
        _Horizonte ("Bruma del horizonte", Color) = (0.79, 0.85, 0.89, 1)
        _Luz ("Luz de las nubes", Color) = (1, 0.94, 0.84, 1)
        _Sombra ("Sombra de las nubes", Color) = (0.61, 0.72, 0.81, 1)
        _Sol ("Dirección del sol", Vector) = (-0.54, 0.57, -0.62, 0)
        _SolIntensidad ("Brillo del sol", Range(0, 2)) = 1.0
        _Estrellas ("Visibilidad de estrellas", Range(0, 1)) = 0.0
        _Luna ("Dirección de la luna", Vector) = (0.52, 0.48, 0.65, 0)
        _ColorLuna ("Color de la luna", Color) = (0.86, 0.92, 1.0, 1)
    }

    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off
        ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"

            float4 _Zenit, _Horizonte, _Luz, _Sombra, _Sol, _Luna, _ColorLuna;
            float _SolIntensidad, _Estrellas;

            struct Varyings
            {
                float4 position : SV_POSITION;
                float3 direction : TEXCOORD0;
            };

            Varyings Vert(appdata_base input)
            {
                Varyings output;
                output.position = UnityObjectToClipPos(input.vertex);
                output.direction = input.vertex.xyz;
                return output;
            }

            float Hash(float2 cell)
            {
                float3 p = frac(float3(cell.x, cell.y, cell.x) * 0.1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            float Noise(float2 samplePosition)
            {
                float2 cell = floor(samplePosition);
                float2 u = frac(samplePosition);
                u = u * u * (3.0 - 2.0 * u);
                return lerp(lerp(Hash(cell), Hash(cell + float2(1, 0)), u.x),
                            lerp(Hash(cell + float2(0, 1)), Hash(cell + 1), u.x), u.y);
            }

            float CloudDensity(float2 uv)
            {
                return 0.53 * Noise(uv) + 0.24 * Noise(uv * 2.06 + 3.7)
                     + 0.12 * Noise(uv * 4.19 - 7.1) + 0.07 * Noise(uv * 8.37 + 13.6)
                     + 0.04 * Noise(uv * 17.13 - 2.4);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 view = normalize(input.direction);
                float height = saturate(view.y);
                float3 color = lerp(_Horizonte.rgb, _Zenit.rgb, pow(height, 0.55));

                float horizonFade = saturate(view.y * 8.0 + 0.15);
                float sun = saturate(dot(view, normalize(_Sol.xyz))) * horizonFade;
                color += (0.10 * pow(sun, 8.0) + 0.55 * smoothstep(0.9997, 0.99985, sun)) * _Luz.rgb * _SolIntensidad;

                if (_Estrellas > 0.001)
                {
                    float moon = saturate(dot(view, normalize(_Luna.xyz))) * horizonFade;
                    color += (0.045 * pow(moon, 12.0) + 0.75 * smoothstep(0.99962, 0.99980, moon)) * _ColorLuna.rgb * _Estrellas;

                    float3 absV = abs(view);
                    float2 faceUV = (absV.y >= absV.x && absV.y >= absV.z) ? view.xz / max(absV.y, 0.001)
                                  : (absV.x >= absV.z ? view.zy / max(absV.x, 0.001) : view.xy / max(absV.z, 0.001));
                    float faceId = (absV.y >= absV.x && absV.y >= absV.z) ? 1.0 : (absV.x >= absV.z ? 2.0 : 3.0);
                    faceUV *= 56.0;
                    float2 cell = floor(faceUV);
                    float2 f = frac(faceUV) - 0.5;
                    float seed = Hash(cell + float2(faceId * 17.3, sign(view.x) * 7.0 + sign(view.z) * 19.0));
                    float2 offset = (float2(Hash(cell + 11.3), Hash(cell + 29.7)) - 0.5) * 0.52;
                    float dist = length(f - offset);
                    float star = step(0.966, seed) * smoothstep(0.16, 0.02, dist) * saturate(view.y * 4.5);
                    float twinkle = 0.72 + 0.28 * sin(_Time.y * 2.2 + seed * 80.0);
                    color += star * twinkle * _Estrellas * float3(0.92, 0.95, 1.0);
                }

                float2 cloudUV = view.xz * 1.8 / (max(view.y, 0.01) + 0.23) + float2(-2.0, 5.6);
                float density = CloudDensity(cloudUV);
                float opacity = smoothstep(0.50, 0.68, density) * smoothstep(0.015, 0.17, height);
                float litEdge = CloudDensity(cloudUV + float2(-0.18, -0.13));
                float light = saturate(0.53 + (density - litEdge) * 4.0);
                float3 clouds = lerp(_Sombra.rgb, _Luz.rgb, light);
                return half4(lerp(color, clouds, opacity), 1);
            }
            ENDCG
        }
    }
}
