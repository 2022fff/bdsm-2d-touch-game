Shader "BDSMGame/MucusStrand2D"
{
    Properties
    {
        _Color ("Color", Color) = (0.94, 0.97, 1.0, 0.78)
        _Gloss ("Gloss", Range(0, 1)) = 0.9
        _Alpha ("Alpha", Range(0, 1)) = 0.78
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            #pragma vertex StrandVertex
            #pragma fragment StrandFragment
            #pragma multi_compile_instancing

            struct Attributes
            {
                float3 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Gloss;
                half _Alpha;
            CBUFFER_END

            Varyings StrandVertex(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                o.positionCS = TransformObjectToHClip(input.positionOS);
                o.uv = input.uv;
                o.color = input.color * _Color;
                return o;
            }

            half4 StrandFragment(Varyings input) : SV_Target
            {
                // Soft cylindrical cross-section along uv.y (LineRenderer width axis)
                float across = abs(input.uv.y - 0.5) * 2.0;
                half edgeFade = saturate(1.0h - smoothstep(0.55h, 1.0h, (half)across));

                // Narrow glossy specular ridge slightly offset from center
                half ridge = pow(saturate(1.0h - abs((half)input.uv.y - 0.34h) * 3.8h), 5.0h) * saturate(_Gloss);

                half3 rgb = saturate(input.color.rgb + ridge * 0.65h);
                half alpha = saturate(edgeFade * input.color.a * saturate(_Alpha) + ridge * 0.25h * edgeFade);
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
}
