Shader "BDSMGame/CharacterSkin2D"
{
    Properties
    {
        _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
        _BlushAmount ("Blush Amount", Range(0, 1)) = 0
        _CyanosisTint ("Cyanosis Tint", Range(0, 1)) = 0
        _FaceFlushAmount ("Face Flush Amount", Range(0, 1)) = 0
        _FacePallorAmount ("Face Pallor Amount", Range(0, 1)) = 0
        _LipCyanosisAmount ("Lip Cyanosis Amount", Range(0, 1)) = 0
        _SweatGloss ("Sweat Gloss", Range(0, 1)) = 0
        _BodyResidueAmount ("Body Residue Amount", Range(0, 1)) = 0
        _WhipMarkAmount ("Whip Mark Amount", Range(0, 1)) = 0
        _PinchCenter ("Pinch Center", Vector) = (0.5, 0.5, 0, 0)
        _PinchVector ("Pinch Vector", Vector) = (0, 0, 0, 0)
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

            #pragma vertex SkinVertex
            #pragma fragment SkinFragment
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
                half4 _Color;
                half _BlushAmount;
                half _CyanosisTint;
                half _FaceFlushAmount;
                half _FacePallorAmount;
                half _LipCyanosisAmount;
                half _SweatGloss;
                half _BodyResidueAmount;
                half _WhipMarkAmount;
                float4 _PinchCenter;
                float4 _PinchVector;
            CBUFFER_END

            Varyings SkinVertex(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                UNITY_SKINNED_VERTEX_COMPUTE(input);

                input.positionOS = UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);
                o.positionCS = TransformObjectToHClip(input.positionOS);
                o.uv = input.uv;
                o.color = input.color * _Color * unity_SpriteColor;
                return o;
            }

            half4 SkinFragment(Varyings input) : SV_Target
            {
                float2 uv = input.uv;

                // Localized pinch UV warp around _PinchCenter along _PinchVector
                float2 delta = uv - _PinchCenter.xy;
                float dist = length(delta);
                float pinchFalloff = smoothstep(0.24, 0.0, dist);
                uv = saturate(uv - _PinchVector.xy * pinchFalloff);

                half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv) * input.color;

                half3 rgb = tex.rgb;

                // Soft blush warmth
                half3 blushTarget = half3(1.0h, 0.48h, 0.54h);
                rgb = lerp(rgb, rgb * blushTarget + half3(0.14h, 0.0h, 0.02h), saturate(_BlushAmount) * 0.48h);

                // Hypoxia cyanosis tint
                half3 cyanosisTarget = half3(0.46h, 0.56h, 0.88h);
                rgb = lerp(rgb, rgb * cyanosisTarget + half3(0.0h, 0.03h, 0.12h), saturate(_CyanosisTint) * 0.48h);

                // Dedicated face flush (warm rosy), face pallor (cool pale), and lip cyanosis
                half3 faceFlushTarget = half3(1.0h, 0.42h, 0.48h);
                rgb = lerp(rgb, rgb * faceFlushTarget + half3(0.18h, 0.01h, 0.03h), saturate(_FaceFlushAmount) * 0.52h);

                half luma = dot(rgb, half3(0.299h, 0.587h, 0.114h));
                half3 pallorColor = lerp(rgb, half3(luma, luma, luma), 0.65h) * half3(0.92h, 0.96h, 1.02h) + half3(0.04h, 0.05h, 0.06h);
                rgb = lerp(rgb, pallorColor, saturate(_FacePallorAmount) * 0.58h);

                half3 lipCyanTarget = half3(0.48h, 0.46h, 0.82h);
                rgb = lerp(rgb, rgb * lipCyanTarget + half3(0.02h, 0.01h, 0.10h), saturate(_LipCyanosisAmount) * 0.42h);

                // Diagonal whip mark welts
                float stripeCoord = frac((uv.x * 1.35 + uv.y * 0.85) * 4.5);
                half stripeMask = smoothstep(0.40, 0.50, stripeCoord) * smoothstep(0.60, 0.50, stripeCoord);
                half radialFade = smoothstep(0.55, 0.12, length(uv - float2(0.5, 0.5)));
                half whipMask = stripeMask * radialFade * saturate(_WhipMarkAmount);
                rgb = lerp(rgb, half3(0.84h, 0.18h, 0.24h), whipMask * 0.65h);

                // Sweat specular sheen + body residue wetness
                half wetness = saturate(max(_SweatGloss, _BodyResidueAmount));
                float sheenBand = pow(saturate(1.0 - abs((uv.x * 0.8 + uv.y * 0.35) - 0.52) * 3.2), 5.0);
                float dropletShimmer = pow(saturate(sin(uv.x * 28.0) * sin(uv.y * 28.0) * 0.5 + 0.5), 6.0);
                rgb *= lerp(1.0h, 0.92h, wetness * 0.5h);
                rgb += (half)(sheenBand * 0.28 + dropletShimmer * 0.14) * wetness;

                return half4(saturate(rgb), tex.a);
            }
            ENDHLSL
        }
    }
}
