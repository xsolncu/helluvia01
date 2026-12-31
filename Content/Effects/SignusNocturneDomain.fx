// Full-Screen Atmospheric Darkness, Signus Lanterns, Eclipse Gaze Cone, Violet Sun & PixelSort Burst (v90_3 — Tier 8).
// - Nocturne Domain (uDomain01): deep obsidian-violet night carved by up to 8 Signus Lanterns;
// - Eclipse Gaze (uGaze01): total darkness + soft violet player halo + directional violet Gaze Cone;
// - Eclipse + Domain (uSolstice01): lanterns + gaze cone + Top-Left Violet Sun + crisp vertical PixelSort burst (uPixelSort01)!
// Standard MainPS signature, ZERO uMode, ZERO pow().
// Compile target: fx_2_0, pixel shader: ps_3_0 (CompileMeleeShaders.ps1).
sampler uImage0 : register(s0);

float uTime;
float uDomain01;
float uGaze01;
float uSolstice01;
float uPixelSort01;   // 0..1 short vertical pixel-sort flash when Domain pops in during Eclipse!
float uAspect;

float4 uLantern0;
float4 uLantern1;
float4 uLantern2;
float4 uLantern3;
float4 uLantern4;
float4 uLantern5;
float4 uLantern6;
float4 uLantern7;
float4 uPlayerHalo;
float4 uGazeCone;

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

float2 EvalLantern(float2 uv, float4 lan)
{
    if (lan.w <= 0.005 || lan.z <= 0.005)
        return float2(0.0, 0.0);
    float2 d = uv - lan.xy;
    d.x *= uAspect;
    float dist = length(d);
    float carve = smoothstep(lan.z, lan.z * 0.06, dist) * lan.w;
    float g = dist / max(0.02, lan.z * 0.56);
    float glow = exp(-(g * g)) * lan.w;
    return float2(carve, glow);
}

float4 MainPS(float4 sampleColor : COLOR0, float2 coords : TEXCOORD0) : COLOR0
{
    float texA = tex2D(uImage0, coords).a;
    float dom = saturate(uDomain01);
    float gaze = saturate(uGaze01);
    float sol = saturate(uSolstice01);
    float psort = saturate(uPixelSort01);
    float totalDarkFactor = saturate(max(dom, max(gaze, sol))) * texA;
    if (totalDarkFactor <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float t = fmod(uTime, 240.0);

    // Subtle vertical pixel-sort UV smear during the brief pop-in flash!
    float2 uv = coords;
    float psStreak = 0.0;
    if (psort > 0.005)
    {
        float colId = floor(coords.x * 180.0);
        float cRnd = Hash21(float2(colId, floor(t * 28.0) + 3.7));
        float cRnd2 = Hash21(float2(colId * 0.37, 19.3));
        float bandActive = step(0.46, cRnd);
        float vShift = (cRnd2 - 0.35) * 0.14 * psort * bandActive;
        uv.y = saturate(coords.y + vShift);
        psStreak = bandActive * smoothstep(0.0, 0.25, cRnd - 0.46) * psort;
    }

    // 1. Arena Lantern illumination (active in BOTH Nocturne Domain AND Eclipse+Domain!)
    float lanVis = saturate(max(dom, sol));
    float2 acc = float2(0.0, 0.0);
    if (lanVis > 0.01)
    {
        acc += EvalLantern(uv, uLantern0);
        acc += EvalLantern(uv, uLantern1);
        acc += EvalLantern(uv, uLantern2);
        acc += EvalLantern(uv, uLantern3);
        acc += EvalLantern(uv, uLantern4);
        acc += EvalLantern(uv, uLantern5);
        acc += EvalLantern(uv, uLantern6);
        acc += EvalLantern(uv, uLantern7);
        acc *= lanVis;
    }

    // 2. Player personal violet halo + Eclipse Gaze directional violet light cone
    float2 pLight = EvalLantern(uv, uPlayerHalo);
    float gazeCarve = 0.0;
    float gazeGlow = 0.0;
    if (gaze > 0.01 && uGazeCone.w > 0.02)
    {
        float2 d = uv - uPlayerHalo.xy;
        d.x *= uAspect;
        float dist = length(d) + 0.0001;
        float2 nDir = d / dist;
        float cosA = dot(nDir, uGazeCone.xy);
        float angMask = smoothstep(uGazeCone.z, min(0.995, uGazeCone.z + 0.16), cosA);
        float lenMask = smoothstep(uGazeCone.w, 0.04, dist);
        float softBeam = angMask * lenMask;
        gazeCarve = softBeam * 0.88 * gaze;
        gazeGlow = softBeam * (0.45 + 0.55 * smoothstep(uGazeCone.w * 0.85, 0.02, dist)) * gaze;
    }

    // 3. Top-Left Violet Sun (Eclipse + Domain): soft diffused violet god-rays illuminating darkness without dispelling it!
    float sunReach = 0.0;
    float sunRays = 0.0;
    float sunCorona = 0.0;
    float sunDisc = 0.0;
    if (sol > 0.01)
    {
        float2 sunUv = float2(0.105, 0.135);
        float2 sd = uv - sunUv;
        sd.x *= uAspect;
        float sDist = length(sd) + 0.0001;
        float sAng = atan2(sd.y, sd.x);

        float r1 = 0.5 + 0.5 * sin(sAng * 9.0 + t * 0.42);
        float r2 = 0.5 + 0.5 * sin(sAng * 15.0 - t * 0.34 + 1.4);
        float rayPat = (r1 * r1) * 0.64 + (r2 * r2) * 0.36;

        float dReach = sDist / 1.12;
        sunReach = exp(-(dReach * dReach)) * sol;

        float dRay = sDist / 1.42;
        sunRays = rayPat * exp(-(dRay * dRay)) * smoothstep(0.05, 0.22, sDist) * sol;

        float dCor = sDist / 0.21;
        sunCorona = exp(-(dCor * dCor)) * sol;

        float dDisc = sDist / 0.088;
        sunDisc = exp(-(dDisc * dDisc)) * sol;
    }

    float lightCarve = saturate(acc.x * 0.96 + pLight.x * lerp(0.55, 0.78, gaze) + gazeCarve);
    float softVioletGlow = saturate(acc.y * 0.70 + pLight.y * lerp(0.24, 0.42, gaze) + gazeGlow * 0.68);

    float mist = Noise2D(uv * float2(4.2 * uAspect, 4.2) + float2(t * 0.14, -t * 0.09));
    float2 centered = (uv - 0.5) * 2.0;
    float vig = smoothstep(0.28, 1.32, length(centered));

    float baseDarkMin = lerp(0.76, 0.91, saturate(gaze + sol * 0.6));
    float baseDarkMax = lerp(0.90, 0.96, saturate(gaze + sol * 0.6));
    float baseDark = lerp(baseDarkMin, baseDarkMax, vig) * (0.94 + 0.08 * mist);
    float darkAlpha = baseDark * (1.0 - lightCarve * 0.88) * totalDarkFactor;

    float3 darkCol = float3(0.020, 0.006, 0.044);
    float3 softViolet = float3(0.74, 0.44, 0.98);
    float3 sunViolet = float3(0.78, 0.46, 1.00);
    float3 sunCore = float3(0.97, 0.88, 1.00);

    float3 glowCol = softViolet * (softVioletGlow * 0.34 * totalDarkFactor)
                   + sunViolet * ((sunReach * 0.20 + sunRays * 0.27 + sunCorona * 0.42) * texA)
                   + sunCore * ((sunDisc * 0.94 + psStreak * 0.26 * (0.35 + softVioletGlow)) * texA);

    float3 finalRgb = darkCol * darkAlpha + glowCol;
    float finalAlpha = saturate(darkAlpha + softVioletGlow * 0.14 * totalDarkFactor + (sunCorona * 0.36 + sunDisc * 0.88 + psStreak * 0.16) * texA);

    return float4(finalRgb, finalAlpha);
}

technique SignusNocturneDomain
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
