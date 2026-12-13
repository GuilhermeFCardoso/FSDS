Shader "FAB/Luzes"
{
    SubShader
    {
        // Na fila opaca para que as nuvens volumetricas cubram as luzes.
        Tags { "RenderPipeline" = "HDRenderPipeline" "Queue" = "AlphaTest" }
        Pass
        {
            Tags { "LightMode" = "ForwardOnly" }
            Blend One One
            ZWrite On
            Cull Off

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
            #include "Packages/com.unity.render-pipelines.high-definition/Runtime/ShaderLibrary/ShaderVariables.hlsl"

            float _FabVisibilidade;

            // tam.x: diametro em metros; tam.y: diametro minimo em pixels. dir zero: luz para todos os lados.
            struct Entrada { float3 pos : POSITION; float4 cor : COLOR; float2 canto : TEXCOORD0; float2 tam : TEXCOORD1; float3 dir : TEXCOORD2; };
            struct Saida { float4 cs : SV_Position; float3 cor : COLOR; float2 canto : TEXCOORD0; };

            Saida Vert(Entrada i)
            {
                Saida o;
                float3 ws = TransformObjectToWorld(i.pos);
                float dist = length(ws);
                float4 cs = TransformWorldToHClip(ws * 0.99);
                float px = clamp(i.tam.x * _ScreenSize.y * abs(UNITY_MATRIX_P._m11) * 0.5 / max(cs.w, 1), i.tam.y, i.tam.y * 3);
                cs.xy += i.canto * px * _ScreenSize.zw * cs.w;
                float visivel = 1;
                if (dot(i.dir, i.dir) > 0.5) visivel = saturate(dot(TransformObjectToWorldDir(i.dir), -ws / dist) * 8);
                float3 cor = i.cor.rgb;
                // PAPI: branco acima do angulo de troca, vermelho abaixo.
                if (i.cor.a > 0 && asin(dot(TransformObjectToWorldDir(float3(0, 1, 0)), -ws / dist)) < i.cor.a) cor = float3(1.6, 0.08, 0.04);
                if (i.cor.a < 0) visivel *= frac(_Time.y * 1.5 + i.cor.a) < 0.07;
                o.cs = cs;
                o.cor = cor * visivel * exp(-dist / max(_FabVisibilidade * 2.5, 1000));
                o.canto = i.canto;
                return o;
            }

            float4 Frag(Saida i) : SV_Target
            {
                float a = saturate(1 - dot(i.canto, i.canto));
                clip(a * max(i.cor.r, max(i.cor.g, i.cor.b)) - 0.03);
                return float4(i.cor * a * a * 2, 0);
            }
            ENDHLSL
        }
    }
}
