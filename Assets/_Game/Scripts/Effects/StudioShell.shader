Shader "RealityStrike/StudioShell"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "UniversalMaterialType"="Unlit" }
        Pass
        {
            Name "StudioShell"
            Tags { "LightMode"="SRPDefaultUnlit" }
            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half3 normalVS : TEXCOORD0;
                half3 toEye : TEXCOORD1;
                half4 paint : TEXCOORD2;
            };

            Varyings vert(float3 positionOS : POSITION, float3 normalOS : NORMAL, half4 paint : COLOR)
            {
                Varyings o;
                float3 positionWS = TransformObjectToWorld(positionOS);
                o.positionCS = TransformWorldToHClip(positionWS);
                o.toEye = -TransformWorldToView(positionWS);
                o.normalVS = TransformWorldToViewDir(TransformObjectToWorldNormal(normalOS));
                o.paint = paint;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                // Fixed studio light in view space keeps the silhouette readable over a live feed.
                half3 n = normalize(i.normalVS);
                half3 eye = normalize(i.toEye);
                half3 key = half3(-0.46h, 0.76h, 0.46h);
                half diffuse = saturate(dot(n, key));
                half edge = 1.0h - saturate(dot(n, eye));
                half highlight = pow(saturate(dot(n, normalize(key + eye))), 38.0h);
                half3 paint = i.paint.rgb;
                #ifndef UNITY_COLORSPACE_GAMMA
                    paint *= paint;
                #endif
                // Vertex alpha selects a self-lit insert instead of a painted shell.
                half3 shell = paint * (0.33h + 0.91h * diffuse + 0.12h * n.y)
                            + 0.26h * highlight + half3(0.10h, 0.36h, 0.42h) * edge * edge;
                return half4(lerp(shell, paint, i.paint.a), 1.0h);
            }
            ENDHLSL
        }
    }
}
