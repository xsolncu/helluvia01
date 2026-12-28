// Sinister Dark Organic Dripping Blood Canopy (Sanguine Monolith — Tier 6).
// Uses smooth-min (smin) SDF rivulets across 3 scales: uneven shallow ceiling pools,
// occasional long oozing blood streaks with necking & swollen rounded teardrop bulbs,
// medium rounded drips, and small hanging beads — with deep coagulated dark clots!
// Compile target: fx_2_0, pixel shader: ps_3_0 (CompileMeleeShaders.ps1).
sampler uImage0 : register(s0);

float uTime;
float uOpacity;
float uFill;       // 0..1 blood fill
float uImpact;     // 0..1 splash ripple when rising blood hits ceiling
float uAspect;     // screenWidth / canopyHeight for true 1:1 isotropic resolution
float uSeed;

float3 uClotBlack;
float3 uVenousDark;
float3 uArterialRed;
float3 uWetSpec;

float Hash11(float p)
{
    p = frac(p * 0.1031);
    p *= p + 33.33;
    p *= p + p;
    return frac(p);
}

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
    float v = 0.64 * Noise2D(p);
    p = RotOct(p) + float2(15.3, 27.9);
    v += 0.36 * Noise2D(p);
    return v;
}

float Fbm3(float2 p)
{
    float v = 0.54 * Noise2D(p);
    p = RotOct(p) + float2(15.3, 27.9);
    v += 0.30 * Noise2D(p);
    p = RotOct(p) + float2(39.1, 12.7);
    v += 0.16 * Noise2D(p);
    return v;
}

float SMin(float a, float b, float k)
{
    float h = saturate(0.5 + 0.5 * (b - a) / k);
    return lerp(b, a, h) - k * h * (1.0 - h);
}

float EvalDripCell(
    float ix, float iy, float cid, float freq,
    float minLen, float maxLen, float stemW, float bulbR,
    float existProb, float speed, float seed, float t, float fill)
{
    float h1 = Hash11(cid * 1.13 + seed * 7.1);
    float h2 = Hash11(cid * 2.71 + seed * 3.7);
    float h3 = Hash11(cid * 4.19 + seed * 11.3);
    float h4 = Hash11(cid * 5.83 + seed * 17.9);

    if (h1 >= existProb)
        return 9.0;

    float cxWorld = (cid + lerp(0.24, 0.76, h2) - seed) / freq;
    float cy = frac(t * speed * lerp(0.65, 1.35, h3) + h4);
    float ooze = smoothstep(0.0, 0.72, cy) * (1.0 - 0.34 * smoothstep(0.82, 1.0, cy));
    float dripLen = fill * lerp(minLen, maxLen, h2 * 0.55 + h3 * 0.45) * lerp(0.42, 1.0, ooze);
    if (dripLen <= 0.035)
        return 9.0;

    // Gentle organic meander as blood runs downward
    float wobble = (Noise2D(float2(iy * 4.5 + h4 * 12.0, cid * 3.1)) - 0.5) * 0.045 * smoothstep(0.05, 0.50, iy);
    float dx = (ix - cxWorld) + wobble;

    // Stem with realistic Rayleigh-Plateau neck pinch right above the hanging bulb!
    float ty = saturate(iy / max(0.02, dripLen));
    float neckPinch = 1.0 - 0.36 * exp(-pow((ty - 0.76) / 0.16, 2.0));
    float stemR = stemW * lerp(1.35, 0.78, ty) * neckPinch;
    float dyStem = max(0.0, iy - dripLen);
    float dStem = sqrt(dx * dx + dyStem * dyStem) - stemR;

    // Swollen rounded teardrop bulb at the bottom tip of the rivulet
    float dyBulb = (iy - dripLen) * 0.84;
    float dBulb = sqrt(dx * dx + dyBulb * dyBulb) - (bulbR * lerp(0.75, 1.15, ooze));

    return SMin(dStem, dBulb, 0.045);
}

float EvalDripLayer(
    float ix, float iy, float freq,
    float minLen, float maxLen, float stemW, float bulbR,
    float existProb, float speed, float seed, float t, float fill)
{
    float xScaled = ix * freq + seed;
    float cid0 = floor(xScaled);
    float fx0 = xScaled - cid0;
    float cidN = cid0 + ((fx0 < 0.5) ? -1.0 : 1.0);

    float d0 = EvalDripCell(ix, iy, cid0, freq, minLen, maxLen, stemW, bulbR, existProb, speed, seed, t, fill);
    float d1 = EvalDripCell(ix, iy, cidN, freq, minLen, maxLen, stemW, bulbR, existProb, speed, seed, t, fill);
    return SMin(d0, d1, 0.030);
}

float4 MainPS(float4 sampleColor : COLOR0, float2 coords : TEXCOORD0) : COLOR0
{
    float texA = tex2D(uImage0, coords).a;
    float fill = saturate(uFill);
    float op = saturate(uOpacity) * texA * smoothstep(0.0, 0.05, fill);
    if (op <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float t = fmod(uTime, 240.0);
    float imp = saturate(uImpact);
    float asp = clamp(uAspect, 2.0, 26.0);

    float ix = coords.x * asp + uSeed;
    float iy = coords.y;

    // 1. Shallow uneven ceiling pool (leaves most of the screen clean!)
    float poolN = Fbm2(float2(ix * 0.72 + t * 0.04, 1.2));
    float poolN2 = Noise2D(float2(ix * 2.10 - t * 0.06, 4.7));
    float ceilH = fill * (0.065 + 0.135 * poolN + 0.055 * poolN2);
    float sdf = iy - ceilH;

    // 2. Layer 1: Rare dramatic long oozing blood rivulets (стекания!)
    float dLong = EvalDripLayer(ix, iy, 0.95, 0.36, 0.86, 0.046, 0.074, 0.52, 0.055, 1.7, t, fill);
    sdf = SMin(sdf, dLong, 0.105);

    // 3. Layer 2: Medium rounded dripping tendrils
    float dMed = EvalDripLayer(ix, iy, 2.25, 0.19, 0.50, 0.035, 0.055, 0.64, 0.095, 5.3, t, fill);
    sdf = SMin(sdf, dMed, 0.072);

    // 4. Layer 3: Small frequent hanging beads along the edge
    float dSmall = EvalDripLayer(ix, iy, 4.80, 0.10, 0.27, 0.021, 0.035, 0.72, 0.150, 11.9, t, fill);
    sdf = SMin(sdf, dSmall, 0.040);

    float edge = 1.0 - smoothstep(-0.016, 0.010, sdf);
    float darkRim = exp(-pow((sdf + 0.008) / 0.018, 2.0));
    if (edge + darkRim <= 0.004)
        return float4(0.0, 0.0, 0.0, 0.0);

    // 5. Sinister dark viscous blood interior + heavy coagulated clots + dark-scarlet wet gloss!
    float2 q;
    q.x = Fbm2(float2(ix * 2.1 + t * 0.16, iy * 2.1 - t * 0.38)) - 0.5;
    q.y = Fbm2(float2(ix * 2.1 + 4.3, iy * 2.1 + 2.1 - t * 0.34)) - 0.5;
    float2 wUv = float2(ix * 2.8, iy * 2.8 - t * 0.45) + q * 1.45;

    float fluid = Fbm3(wUv);
    float fluidLit = Fbm2(wUv + float2(0.14, -0.18));
    float clots = smoothstep(0.45, 0.72, Fbm2(wUv * 1.48 + float2(9.1, 4.7)));
    float specRidge = pow(saturate((fluidLit - fluid) * 4.8), 2.8) * (1.0 - clots * 0.80);
    float bulbGloss = exp(-pow((sdf + 0.026) / 0.018, 2.0)) * (0.45 + 0.55 * fluid);

    float3 col = lerp(uVenousDark, uArterialRed, saturate(fluid * 1.15 + imp * 0.28));
    col = lerp(col, uClotBlack, clots * 0.92);
    col += uWetSpec * (specRidge * 0.95 + bulbGloss * (0.58 + 0.30 * imp));
    col += float3(1.0, 0.54, 0.56) * (pow(specRidge, 2.2) * 0.38);
    col = lerp(col, uClotBlack, darkRim * 0.84);

    float alpha = saturate(edge * (0.95 + 0.05 * clots) + darkRim * 0.58) * op;
    return float4(saturate(col) * alpha, alpha);
}

technique SanguineBloodCanopy
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
