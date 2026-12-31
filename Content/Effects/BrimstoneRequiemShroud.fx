// UPGRADED Gothic Rose-Window & Pitch-Black Abyssal Vortex Shroud Shader (Bell of the Brimstone Requiem v93_5 — Tier 9).
// Deep pitch-black swirling vortex directly behind the bell/lantern that gradually turns richer & redder
// the further it radiates outward, framed by soft translucent gothic rose-window petals!
// Standard MainPS signature, ZERO uMode, ZERO pow().
// Compile target: fx_2_0, pixel shader: ps_3_0 (CompileMeleeShaders.ps1).
sampler uImage0 : register(s0);

float uTime;
float uOpacity;
float uPulse01;
float uSeed;

float3 uCharBlack;
float3 uDarkCrimson;
float3 uBrimstoneRed;
float3 uEmberOrange;
float3 uCoreWhite;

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
    return float2(0.80 * p.x - 0.60 * p.y, 0.60 * p.x + 0.80 * p.y) * 2.06;
}

float Fbm2(float2 p)
{
    float v = 0.62 * Noise2D(p);
    p = RotOct(p) + float2(15.3, 27.9);
    v += 0.38 * Noise2D(p);
    return v;
}

float4 MainPS(float4 sampleColor : COLOR0, float2 coords : TEXCOORD0) : COLOR0
{
    float texA = tex2D(uImage0, coords).a;
    float op = saturate(uOpacity) * texA;
    if (op <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float t = fmod(uTime, 240.0);
    float pul = saturate(uPulse01);

    float2 p = coords * 2.0 - 1.0;
    float r = length(p);
    if (r >= 0.994)
        return float4(0.0, 0.0, 0.0, 0.0);

    float a = atan2(p.y, p.x);

    // Tight swirling abyssal vortex (Cartesian swirl -> ZERO atan2 seam!)
    float sw = (1.0 - saturate(r)) * 3.15 - t * 1.05 + uSeed;
    float sSw, cSw;
    sincos(sw, sSw, cSw);
    float2 wp = float2(p.x * cSw - p.y * sSw, p.x * sSw + p.y * cSw);
    float mist1 = Fbm2(wp * 3.2 + float2(t * 0.42 + uSeed, -t * 0.32));
    float mist2 = Fbm2(wp * 5.4 + float2(-t * 0.36 + uSeed + 6.4, t * 0.46));
    float mist = saturate(mist1 * 0.65 + mist2 * 0.55);

    // Pitch-black abyssal core behind the bell/lantern -> progressively redder further out!
    float blackCoreMask = 1.0 - smoothstep(0.14, 0.44, r);
    float redGrad = smoothstep(0.18, 0.78, r);

    // Soft translucent Cathedral Rose-Window geometry
    float dOut = (r - 0.87) / 0.026;
    float ringOut = exp(-(dOut * dOut));

    float dMid = (r - 0.63) / 0.020;
    float ringMid = exp(-(dMid * dMid)) * smoothstep(-0.22, 0.22, sin(a * 8.0 + t * 1.65 + uSeed));

    float petalR = 0.74 + 0.115 * abs(sin(a * 4.0 - t * 1.05 + uSeed));
    float dPetal = (r - petalR) / 0.021;
    float rosePetals = exp(-(dPetal * dPetal));

    float dSpoke = abs(sin(a * 4.0 + t * 0.55 + uSeed));
    float spokes = exp(-((dSpoke / 0.040) * (dSpoke / 0.040))) * smoothstep(0.26, 0.36, r) * (1.0 - smoothstep(0.83, 0.89, r)) * 0.65;

    float dCore = (r - 0.26) / 0.024;
    float ringCore = exp(-(dCore * dCore));

    float softEnv = 1.0 - smoothstep(0.68, 0.99, r);
    float incenseBody = smoothstep(0.16, 0.76, mist) * softEnv * (0.62 + 0.16 * pul);
    float blackVortexBody = blackCoreMask * (0.74 + 0.26 * mist);

    float3 voidBlack = float3(0.012, 0.002, 0.005);
    float3 outerVortexCol = lerp(uDarkCrimson, uBrimstoneRed * 0.88, saturate(mist * 1.15));
    float3 vortexCol = lerp(voidBlack, outerVortexCol, redGrad);

    float boost = 0.88 + 0.38 * pul;
    float3 col = vortexCol * (incenseBody * 0.95 + blackVortexBody * 0.35);
    // Subtle dark crimson rim framing the pitch-black inner vortex (zero blinding white!)
    col += uDarkCrimson * (ringCore * 0.55);
    col += uBrimstoneRed * (ringOut * 0.90 * boost + rosePetals * 0.85 * boost + ringMid * 0.78 + spokes * 0.62 * redGrad);
    col += uEmberOrange * ((ringOut * ringOut) * 0.42 + rosePetals * 0.32);
    col += uCoreWhite * ((ringOut * ringOut * ringOut) * 0.22 + (rosePetals * rosePetals) * 0.16 * boost);

    // Crush center brightness strictly so the inner circle behind the bell/lantern is a true black vortex!
    col *= lerp(1.0, 0.12, blackCoreMask * (1.0 - ringCore * 0.32));

    float edgeFade = 1.0 - smoothstep(0.86, 0.994, r);
    float alpha = saturate(max(blackVortexBody * 0.92, max(incenseBody * lerp(0.54, 0.76, redGrad), max(ringOut * 0.46, max(rosePetals * 0.44, max(ringMid * 0.48, max(spokes * 0.42, ringCore * 0.54))))))) * edgeFade * op;
    if (alpha <= 0.004)
        return float4(0.0, 0.0, 0.0, 0.0);

    return float4(saturate(col) * alpha, alpha);
}

technique BrimstoneRequiemShroud
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
