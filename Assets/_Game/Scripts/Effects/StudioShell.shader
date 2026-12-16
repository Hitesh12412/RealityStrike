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
                float3 surface : TEXCOORD3;
            };

            Varyings vert(float3 positionOS : POSITION, float3 normalOS : NORMAL, half4 paint : COLOR)
            {
                Varyings o;
                float3 positionWS = TransformObjectToWorld(positionOS);
                o.positionCS = TransformWorldToHClip(positionWS);
                o.toEye = -TransformWorldToView(positionWS);
                o.normalVS = TransformWorldToViewDir(TransformObjectToWorldNormal(normalOS));
                o.paint = paint;
                o.surface = positionOS;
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
                // The middle alpha bands encode brushed metal and walnut.
                if (i.paint.a > .2h && i.paint.a < .6h)
                {
                    float3 p = i.surface;
                    float grain = p.y * 915 + 9*sin(p.z*23 + p.x*52) + 2*sin(p.y*165);
                    half wood = step(.4h,i.paint.a);
                    float3 seed = frac(floor(p*560)*float3(.1031,.1030,.0973));
                    seed += dot(seed,seed.yzx+33.33);
                    half fleck = frac((seed.x+seed.y)*seed.z);
                    half brushed = sin(1100*p.y+3*sin(p.z*36));
                    half streaks = .27h*sin(grain) + .17h*sin(grain*2.7);
                    paint *= lerp(half3(.78,.81,.86),half3(.54,.48,.51),wood)
                           * (.71h + .40h*fleck + .065h*brushed + wood*streaks);
                    half falloff = saturate((p.y+.055)*9);
                    half bevel = saturate(3.5h*abs(n.y)) * saturate(4*(1-abs(n.y)));
                    half wear = smoothstep(.76h,.99h,fleck)*bevel;
                    half soft = pow(saturate(dot(n,normalize(eye+half3(.65,.72,.24)))),12);
                    half3 metal = paint * (.32h + .79h*diffuse + .16h*n.y + .42h*falloff)
                        + (.36h*highlight + .09h*soft + .07h*edge*edge + .063h*wear
                        + .032h*bevel*saturate(n.y)) * (1-.75h*wood);
                    return half4(metal,1);
                }
                // Other values select the painted or luminous drone and flash surfaces.
                half3 shell = paint * (0.33h + 0.91h * diffuse + 0.12h * n.y)
                            + 0.26h * highlight + half3(0.10h, 0.36h, 0.42h) * edge * edge;
                return half4(lerp(shell, paint, i.paint.a), 1.0h);
            }
            ENDHLSL
        }
    }
}
