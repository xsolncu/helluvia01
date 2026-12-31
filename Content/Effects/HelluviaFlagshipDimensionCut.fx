// NEW Turbulent Smoky Dimensional Cut Shader (Helluvia Sovereign Blade v100_19 — Skill 5 Dimension Sever).
// Replaces straight laser lines with a dynamic, slicing spatial fissure: reveals progressively along
// coords.x (0 -> uProgress01) with a blazing cutting tip, jagged pitch-black void tear, scarlet-ruby
// crackle edges, and billowing obsidian-crimson smoke wisps streaming outward and dissipating!
// Standard MainPS signature, ZERO uMode, ZERO pow().
// Compile target: fx_2_0, pixel shader: ps_3_0 (CompileMeleeShaders.ps1).
sampler uImage0 : register(s0);

float uTime;
float uOpacity;
float uProgress01; // 0..1 advancing slice from entry screen edge -> exit screen edge
float uShatter01;  // 0..1 explosive shatter & smoke dissipation at detonation
float uFlash01;    // 0..1 flash boost on slice arrival / sword flash
float uDepth01;    // 0.35..0.72 for Z-depth background cuts, 1.0 for foreground cuts
float uSeed;

float Hash21(float2 p)
{
    p = frac(p * float2(127.1, 311.7));
    p += dot(p, p + 34.53);
    return frac(p.x * p.y);
}

float Noise2D(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    float a = Hash21(i);
    float b = Hash21(i + float2(1.0, 0.0));
    float c = Hash21(i + float2(0.0, 1.0));
    float d = Hash21(i + float2(1.0, 1.0));
    return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
}

float2 RotOct(float2 p)
{
    return float2(0.80 * p.x - 0.60 * p.y, 0.60 * p.x + 0.80 * p.y) * 2.04;
}

float Fbm2(float2 p)
{
    float v = 0.64 * Noise2D(p);
    p = RotOct(p) + float2(17.1, 31.7);
    v += 0.36 * Noise2D(p);
    return v;
}

float Fbm3(float2 p)
{
    float v = 0.54 * Noise2D(p);
    p = RotOct(p) + float2(17.1, 31.7);
    v += 0.30 * Noise2D(p);
    p = RotOct(p) + float2(43.3, 11.9);
    v += 0.16 * Noise2D(p);
    return v;
}

float4 MainPS(float4 sampleColor : COLOR0, float2 coords : TEXCOORD0) : COLOR0
{
    float texA = tex2D(uImage0, coords).a;
    float sh = saturate(uShatter01);
    float invSh = 1.0 - sh;
    float shFade = invSh * (0.35 + 0.65 * invSh);
    float op = saturate(uOpacity) * texA * shFade;
    if (op <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float u = coords.x;
    float y = coords.y * 2.0 - 1.0;
    float ay = abs(y);
    float prog = saturate(uProgress01);

    // Early clip ahead of the advancing cutting head!
    if (prog < 0.995 && u > prog + 0.025)
        return float4(0.0, 0.0, 0.0, 0.0);

    float t = fmod(uTime, 240.0);
    float fl = saturate(uFlash01);
    float dep = saturate(uDepth01);

    // Dynamic edge-to-edge reveal & razor-tapered moving head
    float isMoving = step(prog, 0.994);
    float tipZone = lerp(1.0, smoothstep(prog + 0.018, prog - 0.090, u), isMoving);
    float dHead = (u - prog) / 0.055;
    float headBoost = exp(-(dHead * dHead)) * isMoving;
    float tipWidthTaper = lerp(1.0, lerp(0.18, 1.0, smoothstep(prog + 0.012, prog - 0.110, u)), isMoving);
    float endTaper = smoothstep(0.0, 0.032, u) * smoothstep(1.0, 0.968, u);

    // Domain-warped billowing smoke streaming outward (+/-y) & trailing behind the cut!
    float outSign = (y >= 0.0) ? 1.0 : -1.0;
    float uStream = u * 11.5 - t * 2.8 + uSeed;
    float yOut = ay * 3.8 - t * 2.3 - sh * 2.6;

    float2 q;
    q.x = Fbm2(float2(uStream * 0.85, yOut * 0.85 + uSeed)) - 0.5;
    q.y = Fbm2(float2(uStream * 0.85 + 5.4, yOut * 0.85 + 2.3 - uSeed)) - 0.5;

    // Jagged torn spatial fissure wobble along the cut (breaks any flat laser geometry!)
    float tearJitter = (Fbm2(float2(u * 14.0 + uSeed, t * 1.4)) - 0.5) * (0.09 + 0.12 * sh);
    float ayT = abs(y + tearJitter);

    float smk = Fbm3(float2(uStream * 1.25 + q.x * 2.2, yOut * 1.15 + q.y * 2.0 + outSign * 3.7));
    float smkLit = Fbm2(float2(uStream * 1.25 + q.x * 2.2 + 0.28, yOut * 1.15 + q.y * 2.0 + outSign * 3.7 - 0.26));
    float fold = saturate((smkLit - smk) * 3.8 + 0.42);
    float ridge = saturate(1.0 - abs(smk * 2.0 - 1.0));
    float curl = ridge * ridge;

    // Shatter widens the fissure explosively before dissolving into ragged smoke
    float shExpand = 1.0 + 1.85 * sin(sh * 2.26);
    float tearW = (0.068 + 0.045 * smk) * tipWidthTaper * shExpand;
    float smokeReach = (0.36 + 0.44 * smk + 0.18 * sh) * tipWidthTaper;

    // 1. Pitch-black jagged void tear down the center
    float voidTear = (1.0 - smoothstep(tearW * 0.45, tearW * 1.15, ayT)) * (1.0 - sh * 0.65);

    // 2. Blazing scarlet-crimson torn fissure edges
    float dRim = (ayT - tearW * 0.96) / (0.036 + 0.025 * sh);
    float crimsonRim = exp(-(dRim * dRim)) * (0.72 + 0.45 * curl);

    // 3. Billowing outward-dissipating smoke haze flanking the entire cut!
    float smokeEnv = (1.0 - smoothstep(tearW * 0.70, smokeReach, ayT)) * smoothstep(0.20 + sh * 0.36, 0.76, smk * 0.68 + curl * 0.46);

    // 4. Incandescent advancing cutting head right at u = prog!
    float dTipY = ayT / 0.12;
    float tipSpark = headBoost * exp(-(dTipY * dTipY));

    // Shatter erosion shreds the cut into flying dark-crimson wisps
    float shKeep = lerp(1.0, smoothstep(sh * 0.88 - 0.08, sh * 0.88 + 0.14, smk * 0.72 + curl * 0.35), step(0.01, sh));

    float3 cVoid = lerp(float3(0.110, 0.016, 0.040), float3(0.016, 0.000, 0.008), dep);
    float3 cDark = lerp(float3(0.360, 0.032, 0.080), float3(0.250, 0.008, 0.048), dep);
    float3 cRed  = lerp(float3(0.770, 0.095, 0.172), float3(0.895, 0.040, 0.110), dep);
    float3 cHot  = float3(1.000, 0.220, 0.282);
    float3 cCore = float3(1.000, 0.780, 0.795);

    float3 col = lerp(cVoid, cDark, saturate(fold * 0.82));
    col = lerp(col, cRed, saturate(curl * fold * 0.72));
    col = lerp(col, cVoid, saturate(voidTear * 0.94));
    col += cRed * (crimsonRim * (1.28 + 0.35 * fl));
    col += cHot * ((crimsonRim * crimsonRim) * (0.85 + 0.45 * fl) + tipSpark * 1.15);
    col += cCore * ((tipSpark * tipSpark) * 0.95 + (crimsonRim * crimsonRim) * 0.35 * fl);

    float yFade = 1.0 - smoothstep(0.76, 0.98, ay);
    float alpha = saturate(max(smokeEnv * 0.88, max(voidTear * 0.98, max(crimsonRim * 0.96, tipSpark * 0.98))));
    alpha *= tipZone * endTaper * yFade * shKeep * lerp(0.74, 0.98, dep) * op;
    if (alpha <= 0.004)
        return float4(0.0, 0.0, 0.0, 0.0);

    return float4(saturate(col) * alpha, alpha);
}

technique HelluviaFlagshipDimensionCut
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
