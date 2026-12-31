// OVERHAULED Soft Organic Dual-Contrast V-Flame & Counter-Smoke Shader (Helluvia Sovereign Blade v100_6 — Skill 3).
// Eliminates the harsh geometric arrowhead/triangle outline: replaces it with turbulent, feathered,
// billowing crimson flames over dense pitch-black smoke AND pitch-black flames over deep scarlet smoke,
// converging naturally toward a sharp fiery tip with ZERO bottom oval!
// Standard MainPS signature, ZERO uMode, ZERO pow().
// Compile target: fx_2_0, pixel shader: ps_3_0 (CompileMeleeShaders.ps1).
sampler uImage0 : register(s0);

float uTime;
float uOpacity;
float uIntensity01;
float uSeed;

float3 uVoidBlack;
float3 uDeepCrimson;
float3 uPureScarlet;
float3 uRubyFlash;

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
    float op = saturate(uOpacity) * texA;
    if (op <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float t = fmod(uTime, 240.0);
    float pwr = saturate(uIntensity01);

    float x = coords.x * 2.0 - 1.0; // -1..+1 across V-wings
    float ax = abs(x);
    float y = coords.y;             // 0 = rear/hilt -> 1 = leading sharp flame tip

    float tipY = 0.935;
    float vFloorY = tipY - ax * 0.82;
    float aboveV = vFloorY - y;
    if (aboveV < -0.18)
        return float4(0.0, 0.0, 0.0, 0.0);

    // Organic continuous streamlines roaring backward along the V-wings
    float flowAlong = (tipY - y) * 1.25 + ax * 1.05;
    float flowAcross = x * 1.55;

    float2 q;
    q.x = Fbm2(float2(flowAcross * 2.4 + uSeed, flowAlong * 2.3 - t * 6.5)) - 0.5;
    q.y = Fbm2(float2(flowAcross * 2.4 + 5.7 - uSeed, flowAlong * 2.3 - t * 6.5 + 2.3)) - 0.5;

    // Strong turbulent flame displacement + soft feathered V-envelope (NO rigid laser triangle!)
    float vJitter = (q.x * 0.16 + q.y * 0.08) * smoothstep(0.02, 0.22, ax);
    float vSoftClip = smoothstep(-0.08, 0.13, aboveV + vJitter) * (1.0 - smoothstep(0.89, 0.985, y + q.y * 0.04));
    if (vSoftClip <= 0.003)
        return float4(0.0, 0.0, 0.0, 0.0);

    float tipProg = saturate(y / tipY);
    float pressure = (0.26 + 0.74 * tipProg * tipProg) * (0.72 + 0.44 * pwr);

    // Soft billowing blade sheath + wide ragged V flame-smoke tongues
    float bladeEnv = (1.0 - smoothstep(lerp(0.09, 0.26, tipProg), lerp(0.28, 0.62, tipProg), ax + q.x * 0.10)) * smoothstep(0.02, 0.16, y);
    float dWing = (aboveV - lerp(0.05, 0.22, ax) + q.y * 0.09) / lerp(0.085, 0.27, ax);
    float vWing = exp(-(dWing * dWing)) * (1.0 - smoothstep(0.62, 0.97, ax + q.x * 0.12));

    float envTotal = saturate(max(bladeEnv * 0.86, vWing * (1.06 + 0.20 * pwr))) * vSoftClip * smoothstep(0.02, 0.14, y);
    if (envTotal <= 0.003)
        return float4(0.0, 0.0, 0.0, 0.0);

    // Dual-contrast flames (red flame over black smoke + black flame over scarlet smoke)
    float flameRedN = Fbm3(float2(flowAcross * 3.6 + q.x * 2.5, flowAlong * 3.2 - t * 11.8 + q.y * 1.8));
    float flameBlkN = Fbm3(float2(flowAcross * 3.6 - q.x * 2.4 + 8.3, flowAlong * 3.2 - t * 10.8 - q.y * 1.6 + 4.1));

    float smokeUnderRed = Fbm2(float2(flowAcross * 2.6 + q.x * 2.1 + 0.36, flowAlong * 2.4 - t * 8.0 - 0.30));
    float smokeUnderBlk = Fbm2(float2(flowAcross * 2.6 - q.x * 2.1 + 8.66, flowAlong * 2.4 - t * 7.4 - 0.30 + 4.1));

    float redRidge = 1.0 - abs(flameRedN * 2.0 - 1.0);
    float blkRidge = 1.0 - abs(flameBlkN * 2.0 - 1.0);

    float redFlame = smoothstep(0.32, 0.86, flameRedN * 0.56 + redRidge * redRidge * 0.64) * envTotal * (0.42 + 0.78 * pressure);
    float blkFlame = smoothstep(0.30, 0.85, flameBlkN * 0.56 + blkRidge * blkRidge * 0.64) * envTotal * (0.54 + 0.68 * pressure);

    float blkSmokeBase = smoothstep(0.20, 0.74, smokeUnderRed) * envTotal * 0.96;
    float redSmokeBase = smoothstep(0.24, 0.76, smokeUnderBlk) * envTotal * (0.48 + 0.56 * pressure);

    // Subtle tapered central blade energy vein ONLY (NO hard geometric V-border lines!)
    float coreW = max(0.008, lerp(0.036, 0.012, smoothstep(0.60, 0.94, y)));
    float dCore = ax / coreW;
    float bladeCore = exp(-(dCore * dCore)) * smoothstep(0.08, 0.28, y) * vSoftClip * (0.55 + 0.45 * flameRedN);

    float3 col = lerp(uVoidBlack, uDeepCrimson, saturate(redSmokeBase * 0.86));
    col = lerp(col, uPureScarlet * 0.84, saturate(redSmokeBase * (1.0 - blkSmokeBase * 0.55) * 0.74));
    col = lerp(col, uVoidBlack, saturate(blkSmokeBase * 0.88));

    col += lerp(uPureScarlet, uRubyFlash, saturate(redFlame * pressure)) * (redFlame * 1.15);
    col = lerp(col, uVoidBlack, saturate(blkFlame * (1.0 - redFlame * 0.42) * 0.95));

    col += uPureScarlet * (bladeCore * 0.65);
    col += uRubyFlash * ((bladeCore * bladeCore) * 0.55);

    float alpha = saturate(max(max(blkSmokeBase * 0.92, redSmokeBase * 0.80), max(max(redFlame * 0.96, blkFlame * 0.96), bladeCore * 0.82))) * op;
    if (alpha <= 0.004)
        return float4(0.0, 0.0, 0.0, 0.0);

    return float4(saturate(col) * alpha, alpha);
}

technique HelluviaFlagshipPlungePressure
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
