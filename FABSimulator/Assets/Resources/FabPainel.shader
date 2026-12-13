Shader "FAB/Painel"
{
    Properties { _Mapa ("Mapa", 2D) = "black" {} }
    SubShader
    {
        Tags { "RenderPipeline" = "HDRenderPipeline" "Queue" = "AlphaTest+1" }
        Pass
        {
            Tags { "LightMode" = "ForwardOnly" }
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
            #include "Packages/com.unity.render-pipelines.high-definition/Runtime/ShaderLibrary/ShaderVariables.hlsl"

            TEXTURE2D(_Mapa);
            SAMPLER(sampler_Mapa);
            float4 _Mapa_ST, _Cor;

            struct Entrada { float3 pos : POSITION; float2 uv : TEXCOORD0; };
            struct Saida { float4 cs : SV_Position; float2 uv : TEXCOORD0; };

            Saida Vert(Entrada i)
            {
                Saida o;
                o.cs = TransformWorldToHClip(TransformObjectToWorld(i.pos) * 0.998);
                o.uv = i.uv * _Mapa_ST.xy + _Mapa_ST.zw;
                return o;
            }

            // Legendas e marcacoes claras acendem; o resto do painel fica so visivel.
            float4 Frag(Saida i) : SV_Target
            {
                float3 c = SAMPLE_TEXTURE2D(_Mapa, sampler_Mapa, i.uv).rgb * _Cor.rgb;
                float legenda = smoothstep(0.04, 0.16, dot(c, float3(0.3, 0.59, 0.11)));
                return float4(min(c * (0.9 + 2.6 * legenda), 0.55) * float3(0.85, 1, 0.82), 0);
            }
            ENDHLSL
        }
    }
}
