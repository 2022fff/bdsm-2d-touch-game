Shader "BDSMGame/Garment2D"
{
    Properties
    {
        _MainTex ("Sprite Texture", 2D) = "white" {}
        _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        _UseNativeColor ("Use Native Color", Range(0, 1)) = 0
        _Glossiness ("Glossiness", Range(0, 1)) = 0.85
        _SheerAlpha ("Sheer Alpha", Range(0, 1)) = 1
        _WetDarken ("Wet Darken", Range(0, 1)) = 0.2
        _ClipProgress ("Clip Progress", Range(0, 1)) = 0
        _ZipperOpen ("Zipper Open", Range(0, 1)) = 0
        _ChestZipperOpen ("Chest Zipper Open", Range(0, 1)) = 0
        _CrotchZipperOpen ("Crotch Zipper Open", Range(0, 1)) = 0
        _BulgeCenter ("Bulge Center", Vector) = (0.5, 0.5, 0, 0)
        _BulgeAmp ("Bulge Amp", Range(0, 1)) = 0
        _XRayAlpha ("X-Ray Alpha", Range(0, 1)) = 1
        _ResidueAmount ("Residue Amount", Range(0, 1)) = 0
        _MaskEdgeStretch ("Mask Edge Stretch", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
        }

        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        Cull Off
        ZWrite Off

        Pass
        {
            Tags { "LightMode" = "Universal2D" }

            HLSLPROGRAM
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"

            #pragma vertex GarmentVertex
            #pragma fragment GarmentFragment
            #pragma multi_compile_instancing
            #pragma multi_compile _ SKINNED_SPRITE

            struct Attributes
            {
                COMMON_2D_INPUTS
                half4 color : COLOR;
                UNITY_SKINNED_VERTEX_INPUTS
            };

            struct Varyings
            {
                COMMON_2D_OUTPUTS
                half4 color : COLOR;
            };

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _UseNativeColor;
                half _Glossiness;
                half _SheerAlpha;
                half _WetDarken;
                half _ClipProgress;
                half _ZipperOpen;
                half _ChestZipperOpen;
                half _CrotchZipperOpen;
                float4 _BulgeCenter;
                half _BulgeAmp;
                half _XRayAlpha;
                half _ResidueAmount;
                half _MaskEdgeStretch;
            CBUFFER_END

            Varyings GarmentVertex(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                UNITY_SKINNED_VERTEX_COMPUTE(input);

                float3 posOS = UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);

                // Subtle vertex stretch along the lower mask edge while pulled
                float lowerWeight = saturate(1.0 - input.uv.y * 2.0);
                posOS.y -= lowerWeight * _MaskEdgeStretch * 0.08;

                o.positionCS = TransformObjectToHClip(posOS);
                o.uv = input.uv;
                o.color = input.color * unity_SpriteColor;
                return o;
            }

            half4 GarmentFragment(Varyings input) : SV_Target
            {
                float2 uv = input.uv;

                // Vertical undress/peel clip
                if (_ClipProgress > 0.001h && uv.y > (1.0 - _ClipProgress))
                {
                    discard;
                }

                // Upper chest V-split zipper opening (y > 0.55)
                half chestZip = max(_ChestZipperOpen, _ZipperOpen);
                if (chestZip > 0.001h)
                {
                    float chestStart = lerp(1.0, 0.55, (float)chestZip);
                    if (uv.y > chestStart)
                    {
                        float t = saturate((uv.y - chestStart) / max(0.001, 1.0 - chestStart));
                        float halfWidth = t * 0.24 * (float)chestZip;
                        if (abs(uv.x - 0.5) < halfWidth)
                        {
                            discard;
                        }
                    }
                }

                // Lower crotch slit zipper opening (y < 0.35)
                if (_CrotchZipperOpen > 0.001h)
                {
                    float crotchEnd = lerp(0.0, 0.35, (float)_CrotchZipperOpen);
                    if (uv.y < crotchEnd)
                    {
                        float t = saturate((crotchEnd - uv.y) / max(0.001, crotchEnd));
                        float halfWidth = t * 0.22 * (float)_CrotchZipperOpen;
                        if (abs(uv.x - 0.5) < halfWidth)
                        {
                            discard;
                        }
                    }
                }

                // Under-suit rotor bulge + vibration UV displacement
                float bulgeMask = 0.0;
                if (_BulgeAmp > 0.001h)
                {
                    float2 toCenter = uv - _BulgeCenter.xy;
                    float dist = length(toCenter);
                    bulgeMask = smoothstep(0.22, 0.0, dist);
                    float vibe = sin(_Time.y * 55.0) * 0.008 * _BulgeAmp;
                    uv = saturate(uv - toCenter * (bulgeMask * _BulgeAmp * 0.35) + float2(vibe, vibe * 0.5));
                }

                half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv);

                // Preserve highlight sheen when tinting greyscale/white AI assets
                half luma = dot(tex.rgb, half3(0.299h, 0.587h, 0.114h));
                half highlightPreserve = pow(saturate(luma), 3.0h) * _Glossiness * 0.35h;
                half3 tintedRgb = tex.rgb * _BaseColor.rgb + highlightPreserve;
                half3 rgb = lerp(tintedRgb, tex.rgb, saturate(_UseNativeColor)) * input.color.rgb;

                // Procedural latex/PVC gloss band + rotor bulge rim highlight
                float specBand = pow(saturate(1.0 - abs((uv.x * 0.9 - uv.y * 0.25) - 0.38) * 3.0), 6.0);
                rgb += (half)(specBand * 0.34 + bulgeMask * 0.18 * _BulgeAmp) * saturate(_Glossiness);

                // Wetness darkening & subtle Zentai translucency
                half wet = saturate(_WetDarken * _ResidueAmount);
                rgb *= lerp(1.0h, 0.58h, wet);
                rgb += (half)(specBand * 0.16) * saturate(_ResidueAmount);

                half alpha = tex.a * _BaseColor.a * input.color.a * saturate(_SheerAlpha) * saturate(_XRayAlpha);
                alpha *= lerp(1.0h, 0.75h, wet);

                return half4(saturate(rgb), saturate(alpha));
            }
            ENDHLSL
        }
    }
}
