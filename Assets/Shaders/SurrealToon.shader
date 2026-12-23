Shader "RallyMonarch/SurrealToon"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (0.85, 0.80, 0.70, 1)
        _ShadowColor ("Shadow Tint", Color) = (0.15, 0.23, 0.36, 1)
        _MidThreshold ("Mid Band Threshold", Range(-0.5, 0.8)) = 0.08
        _HighThreshold ("Highlight Band Threshold", Range(0.1, 0.95)) = 0.56
        _BandSoftness ("Band Smoothness", Range(0.005, 0.15)) = 0.03
        _RimColor ("Rim Color", Color) = (0.95, 0.90, 0.78, 1)
        _RimStrength ("Rim Strength", Range(0, 1.5)) = 0.22
        _RimPower ("Rim Power", Range(1, 8)) = 4.0
        _HatchStrength ("Shadow Ink Hatch", Range(0, 0.35)) = 0.12
        [HDR] _EmissionColor ("Emission Color", Color) = (0, 0, 0, 1)
        _OutlineColor ("Outline Color", Color) = (0.06, 0.09, 0.14, 1)
        _OutlineWidth ("Outline Width", Range(0, 0.05)) = 0.012
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry"
        }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _SHADOWS_SOFT
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS  : SV_POSITION;
                float3 positionWS  : TEXCOORD0;
                float3 normalWS    : TEXCOORD1;
                float4 shadowCoord : TEXCOORD2;
                float  fogFactor   : TEXCOORD3;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _ShadowColor;
                half  _MidThreshold;
                half  _HighThreshold;
                half  _BandSoftness;
                half4 _RimColor;
                half  _RimStrength;
                half  _RimPower;
                half  _HatchStrength;
                half4 _EmissionColor;
                half4 _OutlineColor;
                half  _OutlineWidth;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs pos = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs norm = GetVertexNormalInputs(IN.normalOS);

                OUT.positionCS  = pos.positionCS;
                OUT.positionWS  = pos.positionWS;
                OUT.normalWS    = normalize(norm.normalWS);
                OUT.shadowCoord = GetShadowCoord(pos);
                OUT.fogFactor   = ComputeFogFactor(pos.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 N = normalize(IN.normalWS);
                float3 V = normalize(GetWorldSpaceViewDir(IN.positionWS));

                Light mainLight = GetMainLight(IN.shadowCoord);
                float3 L = normalize(mainLight.direction);
                float ndotl = dot(N, L);
                float litInput = ndotl * mainLight.shadowAttenuation;

                half bandMid  = smoothstep(_MidThreshold - _BandSoftness, _MidThreshold + _BandSoftness, litInput);
                half bandHigh = smoothstep(_HighThreshold - _BandSoftness, _HighThreshold + _BandSoftness, litInput);

                // Three-tone Blue Prince architectural shading: cool Prussian shadow, true base mid, sunlit highlight
                half3 shadowCol = _BaseColor.rgb * lerp(_ShadowColor.rgb * 1.45h, _ShadowColor.rgb, 0.55h);
                half3 midCol    = _BaseColor.rgb;
                half3 highCol   = _BaseColor.rgb * (0.94h + 0.22h * mainLight.color);

                // Subtle Obra-Dinn style diagonal ink hatching inside shadowed faces
                float2 screenPx = IN.positionCS.xy;
                float hatchWave = sin((screenPx.x + screenPx.y) * 0.785398);
                float hatchMask = step(0.55, hatchWave) * (1.0 - bandMid) * _HatchStrength;
                shadowCol = lerp(shadowCol, _OutlineColor.rgb, hatchMask);

                half3 color = lerp(shadowCol, midCol, bandMid);
                color = lerp(color, highCol, bandHigh);

                // Subtle ambient SH bounce so shadows stay alive
                half3 ambient = SampleSH(N) * _BaseColor.rgb * 0.18h;
                color += ambient;

                // Architectural crisp rim on sunlit silhouettes
                half fresnel = pow(saturate(1.0h - saturate(dot(N, V))), _RimPower);
                half rimBand = smoothstep(0.35h, 0.48h, fresnel * (0.35h + 0.65h * bandMid));
                color += _RimColor.rgb * rimBand * _RimStrength;

                // HDR emission (crosses Bloom threshold for energized balls/windows)
                color += _EmissionColor.rgb;

                // Palette-tinted hall fog
                color = MixFog(color, IN.fogFactor);
                return half4(color, 1.0h);
            }
            ENDHLSL
        }

        // Inverted-hull ink outline pass (screen-space consistent width)
        Pass
        {
            Name "InkOutline"
            Tags { "LightMode" = "SRPDefaultUnlit" }

            Cull Front
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vertOutline
            #pragma fragment fragOutline
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float  fogFactor  : TEXCOORD0;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _ShadowColor;
                half  _MidThreshold;
                half  _HighThreshold;
                half  _BandSoftness;
                half4 _RimColor;
                half  _RimStrength;
                half  _RimPower;
                half  _HatchStrength;
                half4 _EmissionColor;
                half4 _OutlineColor;
                half  _OutlineWidth;
            CBUFFER_END

            Varyings vertOutline(Attributes IN)
            {
                Varyings OUT;
                if (_OutlineWidth <= 0.0001h)
                {
                    OUT.positionCS = float4(0, 0, -2, 1);
                    OUT.fogFactor = 0;
                    return OUT;
                }

                VertexPositionInputs pos = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs norm = GetVertexNormalInputs(IN.normalOS);

                // Extrude subtly in clip space scaled by w so outline thickness stays readable at distance
                float4 clipPos = pos.positionCS;
                float3 clipNorm = TransformWorldToHClipDir(norm.normalWS);
                float2 offset = normalize(clipNorm.xy + float2(1e-5, 1e-5)) * (_OutlineWidth * 0.22) * clipPos.w;
                float aspect = _ScreenParams.x / max(_ScreenParams.y, 1.0);
                offset.x /= aspect;
                clipPos.xy += offset;

                OUT.positionCS = clipPos;
                OUT.fogFactor  = ComputeFogFactor(clipPos.z);
                return OUT;
            }

            half4 fragOutline(Varyings IN) : SV_Target
            {
                half3 col = MixFog(_OutlineColor.rgb, IN.fogFactor);
                return half4(col, 1.0h);
            }
            ENDHLSL
        }

        // URP Shadow Caster pass
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }

            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings ShadowPassVertex(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, _LightDirection));
                #if UNITY_REVERSED_Z
                    output.positionCS.z = min(output.positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    output.positionCS.z = max(output.positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                return output;
            }

            half4 ShadowPassFragment(Varyings input) : SV_TARGET
            {
                return 0;
            }
            ENDHLSL
        }

        // DepthOnly pass for URP depth prepass / post-processing
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }

            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings DepthOnlyVertex(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return output;
            }

            half4 DepthOnlyFragment(Varyings input) : SV_TARGET
            {
                return 0;
            }
            ENDHLSL
        }
    }
}
