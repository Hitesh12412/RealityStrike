Shader "RealityStrike/StudioShell"
{
    Properties
    {
        _FlashPosVS ("Flash Pos VS", Vector) = (0, 0.05, -0.5, 0)
        _FlashColor ("Flash Color", Color) = (1.0, 0.72, 0.28, 1)
        _FlashPower ("Flash Power", Float) = 0
        _EnvLight ("Env Light", Vector) = (1, 1, 1, 1)
    }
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

            CBUFFER_START(UnityPerMaterial)
                float4 _FlashPosVS;
                half4 _FlashColor;
                float _FlashPower;
                half4 _EnvLight;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half3 normalVS : TEXCOORD0;
                half3 toEye : TEXCOORD1;
                half4 paint : TEXCOORD2;
                float3 surface : TEXCOORD3;
                float3 posVS : TEXCOORD4;
            };

            Varyings vert(float3 positionOS : POSITION, float3 normalOS : NORMAL, half4 paint : COLOR)
            {
                Varyings o;
                float3 positionWS = TransformObjectToWorld(positionOS);
                o.positionCS = TransformWorldToHClip(positionWS);
                float3 viewPos = TransformWorldToView(positionWS);
                o.posVS = viewPos;
                o.toEye = -viewPos;
                o.normalVS = TransformWorldToViewDir(TransformObjectToWorldNormal(normalOS));
                o.paint = paint;
                o.surface = positionOS;
                return o;
            }

            // Smooth trilinear value noise (eliminates all harsh voxel/TV-static grain!)
            float Hash31(float3 p)
            {
                p = frac(p * float3(0.1031, 0.1030, 0.0973));
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            half SmoothNoise(float3 x)
            {
                float3 i = floor(x);
                float3 f = frac(x);
                f = f * f * (3.0 - 2.0 * f);

                float n000 = Hash31(i + float3(0, 0, 0));
                float n100 = Hash31(i + float3(1, 0, 0));
                float n010 = Hash31(i + float3(0, 1, 0));
                float n110 = Hash31(i + float3(1, 1, 0));
                float n001 = Hash31(i + float3(0, 0, 1));
                float n101 = Hash31(i + float3(1, 0, 1));
                float n011 = Hash31(i + float3(0, 1, 1));
                float n111 = Hash31(i + float3(1, 1, 1));

                float nx00 = lerp(n000, n100, f.x);
                float nx10 = lerp(n010, n110, f.x);
                float nx01 = lerp(n001, n101, f.x);
                float nx11 = lerp(n011, n111, f.x);
                float nxy0 = lerp(nx00, nx10, f.y);
                float nxy1 = lerp(nx01, nx11, f.y);
                return (half)lerp(nxy0, nxy1, f.z);
            }

            half Fbm2(float3 p)
            {
                return SmoothNoise(p) * 0.65h + SmoothNoise(p * 2.07 + 17.3) * 0.35h;
            }

            // Soft dual-lobe GGX-inspired specular rolloff
            half SpecLobe(half3 n, half3 l, half3 eye, half tightPow, half broadPow, half broadWeight)
            {
                half3 h = normalize(l + eye);
                half ndoth = saturate(dot(n, h));
                return pow(ndoth, tightPow) + broadWeight * pow(ndoth, broadPow);
            }

            half4 frag(Varyings i) : SV_Target
            {
                half3 n = normalize(i.normalVS);
                half3 eye = normalize(i.toEye);

                // Realistic three-point studio + hemisphere room bounce so metals & leather read sharply over any camera feed.
                half3 keyDir = normalize(half3(-0.38h, 0.80h, 0.46h));
                half3 fillDir = normalize(half3(0.70h, 0.28h, 0.56h));
                half3 backRim = normalize(half3(0.08h, 0.62h, -0.78h));

                half ndotk = saturate(dot(n, keyDir));
                half ndotf = saturate(dot(n, fillDir));
                half ndotv = saturate(dot(n, eye));
                half fresnel = pow(1.0h - ndotv, 3.2h);
                half rim = saturate(dot(n, backRim)) * (1.0h - ndotv);

                // Sky (cool overhead room ceiling) / Ground (warm indoor bounce) hemisphere irradiance
                half hemi = n.y * 0.5h + 0.5h;
                half3 envScale = clamp(_EnvLight.rgb * _EnvLight.a, 0.45h, 1.35h);
                half3 ambientEnv = lerp(half3(0.20h, 0.18h, 0.16h), half3(0.36h, 0.40h, 0.46h), hemi) * envScale;

                half3 paint = i.paint.rgb;
                #ifndef UNITY_COLORSPACE_GAMMA
                    paint *= paint;
                #endif

                float3 p = i.surface;
                half a = i.paint.a;

                // Dynamic golden/cyan muzzle-flash point light washing across leather gloves, knuckle dome & gun!
                half3 flashLight = half3(0, 0, 0);
                if (_FlashPower > 0.004)
                {
                    float3 toFlash = _FlashPosVS.xyz - i.posVS;
                    float distSq = max(0.012, dot(toFlash, toFlash));
                    half3 lDir = normalize(toFlash);
                    half atten = saturate((half)_FlashPower / (1.0h + (half)distSq * 10.5h));
                    half fDiff = saturate(dot(n, lDir)) * 0.82h + 0.18h;
                    half fSpec = SpecLobe(n, lDir, eye, 28.0h, 6.0h, 0.35h);
                    flashLight = _FlashColor.rgb * atten * (fDiff * paint * 2.0h + fSpec * 0.85h + fresnel * 0.45h);
                }

                // Band 0.90..1.00: Luminous Emissive (holo reticle, laser, tritium dots, drone eye, muzzle flash)
                if (a >= 0.90h)
                {
                    return half4(paint * (1.05h + 0.18h * ndotk), 1.0h);
                }

                // Band 0.74..0.89: Smooth Brushed Anodized Copper / Rose-Gold Metal (authentic conductor specular!)
                if (a >= 0.74h)
                {
                    half brush = (SmoothNoise(float3(p.x * 260.0, p.y * 260.0, p.z * 28.0)) - 0.5h) * 0.08h;
                    half3 cu = paint * (1.0h + brush);
                    half sKey = SpecLobe(n, keyDir, eye, 68.0h, 14.0h, 0.28h);
                    half sFill = SpecLobe(n, fillDir, eye, 26.0h, 8.0h, 0.20h);
                    half3 col = cu * (ambientEnv * 0.95h + 0.88h * ndotk + 0.28h * ndotf)
                              + lerp(cu, half3(1.0h, 0.88h, 0.76h), 0.28h) * (1.15h * sKey + 0.42h * sFill + 0.28h * fresnel)
                              + half3(0.95h, 0.72h, 0.52h) * (0.20h * rim)
                              + flashLight;
                    return half4(col, 1.0h);
                }

                // Dyed leather. Filter the grain at a distance and take derivatives
                // of the height field so creases catch light as the wrists move.
                if (a >= 0.58h)
                {
                    float footprint = max(length(ddx(p)), length(ddy(p)));
                    half nearDetail = 1.0h - smoothstep(.00065, .0027, footprint);
                    half grain = SmoothNoise(p * 420.0) - .5h;
                    half folds = SmoothNoise(p * float3(54, 95, 42)) - .5h;
                    float height = (float)grain * .00034 * nearDetail + (float)folds * .00090;
                    float3 dx = ddx(i.posVS);
                    float3 dy = ddy(i.posVS);
                    float3 tx = cross(dy, n);
                    float3 ty = cross(n, dx);
                    float determinant = dot(dx, tx);
                    float3 slope = tx * ddx(height) + ty * ddy(height);
                    n = normalize(n - slope * sign(determinant) / max(abs(determinant), 1e-10));
                    half wrapKey = saturate((dot(n, keyDir) + .24h) / 1.24h);
                    half sheen = pow(1.0h - saturate(dot(n, eye)), 4.0h);
                    half gloss = .92h + .34h * folds + .38h * grain * nearDetail;
                    half3 leather = paint * (1.0h + .18h * folds + .23h * grain * nearDetail);
                    half sKey = SpecLobe(n, keyDir, eye, 42.0h, 8.0h, .46h);
                    half sFill = SpecLobe(n, fillDir, eye, 24.0h, 6.0h, .30h);
                    half3 col = leather * (ambientEnv + .82h * wrapKey + .22h * ndotf)
                              + envScale * half3(.94h, .96h, 1.0h) * gloss * (.047h * sKey + .024h * sFill)
                              + half3(.65h, .72h, .78h) * (.063h * sheen + .050h * rim)
                              + flashLight * .64h;
                    return half4(col, 1.0h);
                }

                // Band 0.40..0.57: Rich Satin Oil-Rubbed Walnut Wood (Comet M AKM)
                if (a >= 0.40h)
                {
                    float gCoord = p.y * 280.0 + 6.5 * sin(p.z * 21.0 + p.x * 38.0) + 1.8 * sin(p.y * 85.0);
                    half grain = 0.5h + 0.5h * sin(gCoord);
                    half streak = SmoothNoise(float3(p.x * 40.0, p.y * 140.0, p.z * 16.0));
                    half3 wood = paint * lerp(half3(0.52h, 0.34h, 0.26h), half3(1.12h, 0.90h, 0.76h), grain * 0.65h + streak * 0.35h);
                    half sKey = SpecLobe(n, keyDir, eye, 30.0h, 8.0h, 0.22h);
                    half3 col = wood * (ambientEnv * 0.95h + 0.92h * ndotk + 0.28h * ndotf)
                              + half3(0.45h, 0.32h, 0.22h) * (0.26h * sKey + 0.10h * fresnel)
                              + flashLight;
                    return half4(col, 1.0h);
                }

                // Band 0.20..0.39: Silky Satin Brushed Gunmetal / Machined Steel (NO TV-static noise!)
                if (a >= 0.20h)
                {
                    half brush = (SmoothNoise(float3(p.x * 65.0, p.y * 310.0, p.z * 48.0)) - 0.5h) * 0.10h;
                    half bevelMask = saturate(2.6h * abs(n.y)) * saturate(2.8h * (1.0h - abs(n.y)));
                    half3 steel = paint * (1.0h + brush);
                    half sKey = SpecLobe(n, keyDir, eye, 56.0h, 12.0h, 0.26h);
                    half sFill = SpecLobe(n, fillDir, eye, 22.0h, 7.0h, 0.18h);
                    half skyRefl = saturate(n.y * 0.6h + 0.4h);
                    half3 envTint = lerp(half3(0.18h, 0.20h, 0.24h), half3(0.68h, 0.74h, 0.84h), skyRefl);
                    half3 col = steel * (ambientEnv * 0.88h + 0.86h * ndotk + 0.30h * ndotf)
                              + lerp(steel, envTint, 0.58h) * (0.28h * fresnel + 0.10h * bevelMask)
                              + half3(0.90h, 0.93h, 0.98h) * (0.29h * sKey + 0.10h * sFill)
                              + half3(0.65h, 0.74h, 0.88h) * (0.13h * rim)
                              + flashLight * 1.15h;
                    return half4(col, 1.0h);
                }

                // Band 0.10..0.19: Smooth Organic Triplanar Desert Blotch Camo (matches Video #2 SCAR-L cerakote!)
                if (a >= 0.10h)
                {
                    // Seamless crisp-edged matte camo blotches across receiver, handguard, stock & optic
                    half n1 = Fbm2(p * 10.5 + float3(2.3, 1.1, 4.7));
                    half n2 = Fbm2(p * 14.5 + float3(8.1, -3.4, 2.2));
                    // Rich desert blotch contrast matching Video #2 SCAR-L cerakote (cream khaki, tan, olive-brown, dark earth)
                    half3 colBase  = half3(0.46h, 0.36h, 0.22h); // warm desert tan
                    half3 colLight = half3(0.76h, 0.65h, 0.45h); // bright cream khaki
                    half3 colOlive = half3(0.22h, 0.17h, 0.11h); // rich taupe olive-brown
                    half3 colDark  = half3(0.10h, 0.08h, 0.05h); // dark earth blotches

                    half3 camo = colBase;
                    camo = lerp(camo, colLight, smoothstep(0.46h, 0.495h, n1));
                    camo = lerp(camo, colOlive, smoothstep(0.515h, 0.545h, n2));
                    camo = lerp(camo, colDark,  smoothstep(0.655h, 0.690h, n2 * 0.60h + n1 * 0.40h));

                    half wrap = saturate((dot(n, keyDir) + 0.15h) / 1.15h);
                    half sKey = SpecLobe(n, keyDir, eye, 34.0h, 9.0h, 0.20h);
                    half3 col = camo * (ambientEnv * 1.10h + 0.92h * wrap + 0.28h * ndotf)
                              + half3(0.88h, 0.80h, 0.66h) * (0.16h * sKey + 0.10h * fresnel)
                              + half3(0.60h, 0.54h, 0.44h) * (0.10h * rim)
                              + flashLight;
                    return half4(col, 1.0h);
                }

                // Band 0.00..0.09: Smooth Matte Satin Polymer / Armor / Drone Chassis
                half micro = 0.96h + 0.06h * SmoothNoise(p * 180.0);
                half sKey = SpecLobe(n, keyDir, eye, 42.0h, 10.0h, 0.20h);
                half3 shell = paint * micro * (ambientEnv * 1.05h + 0.90h * ndotk + 0.26h * ndotf)
                            + half3(0.82h, 0.86h, 0.92h) * (0.10h * sKey + 0.055h * fresnel)
                            + half3(0.45h, 0.62h, 0.74h) * (0.065h * rim)
                            + flashLight;
                return half4(shell, 1.0h);
            }
            ENDHLSL
        }
    }
}
