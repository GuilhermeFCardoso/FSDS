Shader "FAB/Chuva"
{
    SubShader
    {
        Tags { "RenderPipeline" = "HDRenderPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" }
        Pass
        {
            Tags { "LightMode" = "ForwardOnly" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
            #include "Packages/com.unity.render-pipelines.high-definition/Runtime/ShaderLibrary/ShaderVariables.hlsl"

            float3 _Desloc, _Rastro;
            float _Caixa, _Forca;

            struct Entrada { float3 pos : POSITION; float2 uv : TEXCOORD0; };
            struct Saida { float4 cs : SV_Position; float alfa : TEXCOORD0; };

            Saida Vert(Entrada i)
            {
                Saida o;
                float3 p = (frac(i.pos + _Desloc) - 0.5) * _Caixa;
                float3 ws = p - _Rastro * i.uv.y;
                float3 lado = normalize(cross(_Rastro, ws) + 1e-4);
                ws += lado * i.uv.x * 0.008;
                o.cs = TransformWorldToHClip(ws);
                o.alfa = _Forca * smoothstep(4, 9, length(p)) * (1 - i.uv.y * 0.8) * saturate(1 - length(p) * 2 / _Caixa);
                return o;
            }

            float4 Frag(Saida i) : SV_Target
            {
                return float4(0.62, 0.68, 0.75, i.alfa);
            }
            ENDHLSL
        }
    }
}
