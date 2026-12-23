Shader "RallyMonarch/SurrealSkybox"
{
    Properties
    {
        _ZenithColor ("Zenith Color", Color) = (0.07, 0.12, 0.20, 1)
        _HorizonColor ("Horizon Color", Color) = (0.23, 0.36, 0.51, 1)
        _GroundColor ("Ground Color", Color) = (0.10, 0.16, 0.25, 1)
        _SunGlowColor ("Sun Glow Color", Color) = (0.87, 0.75, 0.56, 1)
        _SunDir ("Sun Direction", Vector) = (0.45, 0.65, 0.60, 0)
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Background"
            "RenderType" = "Background"
            "PreviewType" = "Skybox"
            "RenderPipeline" = "UniversalPipeline"
        }

        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 dir        : TEXCOORD0;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _ZenithColor;
                half4 _HorizonColor;
                half4 _GroundColor;
                half4 _SunGlowColor;
                float4 _SunDir;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.dir = IN.positionOS.xyz;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 d = normalize(IN.dir);
                half up = saturate(d.y);
                half down = saturate(-d.y);

                // Stepped architectural sky gradient
                half3 sky = lerp(_HorizonColor.rgb, _ZenithColor.rgb, pow(up, 0.65h));
                sky = lerp(sky, _GroundColor.rgb, pow(down, 0.5h));

                // Soft warm glow toward skylight sun
                float3 sunDir = normalize(_SunDir.xyz);
                half sunDot = saturate(dot(d, sunDir));
                half sunHalo = pow(sunDot, 10.0h) * 0.45h + smoothstep(0.985h, 0.996h, sunDot) * 0.55h;
                sky += _SunGlowColor.rgb * sunHalo;

                return half4(sky, 1.0h);
            }
            ENDHLSL
        }
    }
}
