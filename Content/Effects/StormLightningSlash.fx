// ULTIMATE Aggressive Post-Storm Weaver Cosmic Lightning Slash Shader (Astral Voltbreaker v84 — Tier 8).
// Volumetric deep-cobalt & storm-violet nebula with subtle patchy variable opacity, 3 layers of jagged
// branching white-blue lightning tendrils inside the body, AND braided jagged white-blue rim lightning
// crackling directly along the outer edge of the slash!
// Compile target: fx_2_0, pixel shader: ps_3_0 (CompileMeleeShaders.ps1).
// Premultiplied alpha output for Terraria AlphaBlend.
sampler uImage0 : register(s0);

float uTime;
float uOpacity;
float uCurrentAngle;
float uSwingDir;
float uArcLength;
float uEllipseRot;
float uScaleY;
float uSurge;
float uSeed;

float3 uAbyssNavy;     // Midnight storm abyss (#04071C)
float3 uDeepCobalt;    // Deep electric cobalt (#0C2698)
float3 uStormViolet;   // Storm Weaver violet (#581AC6)
float3 uSkyAzure;      // Vivid sky-azure blue (#38B6FF)
float3 uWhiteBlue;     // Dominant white-blue lightning (#AAE4FF)
float3 uHotWhite;      // Sharpest white-hot bolt core (#F2FAFF)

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

float Fbm3(float2 p)
{
    float v = 0.54 * Noise2D(p);
    p = RotOct(p) + float2(15.3, 27.9);
    v += 0.30 * Noise2D(p);
    p = RotOct(p) + float2(39.1, 12.7);
    v += 0.16 * Noise2D(p);
    return v;
}

float2 Rotate2D(float2 v, float a)
{
    float s, c;
    sincos(a, s, c);
    return float2(v.x * c - v.y * s, v.x * s + v.y * c);
}

float4 MainPS(float4 sampleColor : COLOR0, float2 coords : TEXCOORD0) : COLOR0
{
    float texA = tex2D(uImage0, coords).a;
    float op = saturate(uOpacity) * texA;
    if (op <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float t = fmod(uTime, 240.0);
    float surge = saturate(uSurge);

    // 1.08x padded UV space so jagged rim lightning arcs leap cleanly along & just past the outer edge!
    float2 qNorm = coords * 2.0 - 1.0;
    float quadFade = 1.0 - smoothstep(0.86, 0.99, length(qNorm));
    if (quadFade <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float2 p = qNorm * 1.08;
    float2 local = Rotate2D(p, -uEllipseRot);
    float safeSy = clamp(uScaleY, 0.22, 1.0);
    float2 cp = float2(local.x, local.y / safeSy);

    float r = length(cp);
    if (r >= 1.075 || r <= 0.11)
        return float4(0.0, 0.0, 0.0, 0.0);

    float worldAng = atan2(cp.y, cp.x) + uEllipseRot;
    float dirSign = (uSwingDir >= 0.0) ? 1.0 : -1.0;
    float delta = frac(((uCurrentAngle - worldAng) * dirSign) * 0.159154943) * 6.2831853;
    float aheadDist = 6.2831853 - delta;
    float isAhead = step(6.14, delta);
    float arcLen = clamp(uArcLength, 0.24, 6.22);
    float arcFrac = (isAhead > 0.5) ? (-aheadDist / arcLen) : (delta / arcLen);
    if (arcFrac > 1.04 || arcFrac < -0.04)
        return float4(0.0, 0.0, 0.0, 0.0);

    float safeFrac = max(0.0, arcFrac);
    float headEnv = smoothstep(-0.035, 0.08, arcFrac);
    float headPinch = smoothstep(-0.02, 0.16, arcFrac);
    float tailEnv = smoothstep(1.03, 0.34, safeFrac) * pow(max(0.0001, saturate(1.0 - safeFrac * 0.46)), 0.85);
    float arcEnv = headEnv * tailEnv;
    if (arcEnv <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float uStream = safeFrac * 4.8 + t * 2.5 + uSeed;
    float vRad = r * 5.6;
    float n1 = Fbm3(float2(uStream * 0.82, vRad * 0.82));
    float n2 = Fbm3(float2(uStream * 1.65 + n1 * 2.2, vRad * 1.65 - n1 * 1.9));

    float widthPinch = lerp(0.20, 1.0, headPinch) * lerp(0.32, 1.0, smoothstep(1.0, 0.25, safeFrac));
    float inR = lerp(0.86, 0.30, widthPinch) + (n1 - 0.5) * 0.26 + (n2 - 0.5) * 0.10;
    float outR = 0.91 + (n2 - 0.5) * 0.055;
    float band = smoothstep(inR - 0.06, inR + 0.11, r) * (1.0 - smoothstep(outR - 0.045, outR + 0.02, r));

    // 1. Subtle patchy variable opacity inside the storm nebula (gives misty volume without losing punch!)
    float patchN = Fbm2(float2(uStream * 1.35 + 4.1, vRad * 1.45 - 2.3));
    float varAlpha = lerp(0.46, 0.94, smoothstep(0.22, 0.78, patchN * 0.62 + n1 * 0.38));

    // 2. 3 layers of aggressive jagged white-blue lightning tendrils inside the slash body!
    float tSnap = floor(t * 16.0) * 1.93;
    float bmN = abs(Fbm3(float2(uStream * 1.75 + tSnap * 0.23, vRad * 2.35 + n1 * 3.0)) * 2.0 - 1.0);
    float bmS = bmN * 20.5;
    float boltMain = exp(-(bmS * bmS)) * band;

    float bfN = abs(Fbm2(float2(uStream * 3.90 - n2 * 2.6 + tSnap * 0.37, vRad * 4.80 + n1 * 2.4)) * 2.0 - 1.0);
    float bfS = bfN * 24.5;
    float boltFork = exp(-(bfS * bfS)) * band * smoothstep(0.20, 0.74, n2);

    float brN = abs(Fbm2(float2(worldAng * 9.5 + tSnap * 0.41 + uSeed, r * 6.5 - n1 * 2.8)) * 2.0 - 1.0);
    float brS = brN * 25.5;
    float boltRadial = exp(-(brS * brS)) * band * smoothstep(0.32, 0.78, patchN);

    float bi1 = bmN * 5.5;
    float bi2 = bfN * 7.0;
    float bi3 = brN * 7.4;
    float boltIllume = (exp(-(bi1 * bi1)) + exp(-(bi2 * bi2)) * 0.68 + exp(-(bi3 * bi3)) * 0.55) * band;

    // 3. CRACKLING JAGGED WHITE-BLUE LIGHTNING TRACING RIGHT ALONG THE OUTER RIM!
    float edgeEnv = smoothstep(-0.01, 0.08, arcFrac) * saturate(1.0 - safeFrac * 0.80);
    float zig1 = (Fbm2(float2(safeFrac * 16.0 + tSnap * 0.31 + uSeed, 3.7 + n1 * 1.4)) - 0.5) * 0.145;
    float zig2 = (Noise2D(float2(safeFrac * 34.0 - tSnap * 0.47, 9.1 + uSeed)) - 0.5) * 0.065;
    float rbD1 = (r - (outR + 0.014 + zig1 + zig2)) / 0.011;
    float rimBolt1 = exp(-(rbD1 * rbD1)) * edgeEnv;

    float zigB = (Fbm2(float2(safeFrac * 13.5 - tSnap * 0.29 + 5.2 + uSeed, 11.4)) - 0.5) * 0.16;
    float rbD2 = (r - (outR + 0.008 + zigB)) / 0.014;
    float rimBolt2 = exp(-(rbD2 * rbD2)) * edgeEnv * 0.85;

    float rhD = (r - (outR + 0.005 + zig1 * 0.5)) / 0.048;
    float rimHalo = exp(-(rhD * rhD)) * edgeEnv;

    float fogBillow = smoothstep(0.18, 0.84, n1 * 0.54 + n2 * 0.46);
    float violetZone = smoothstep(0.34, 0.74, n2 * 0.65 + (1.0 - n1) * 0.35);

    float3 colBlue = lerp(uAbyssNavy, uDeepCobalt, saturate(0.48 + 0.88 * n1));
    float3 colViol = lerp(uAbyssNavy, uStormViolet, saturate(0.42 + 0.82 * fogBillow));
    float3 col = lerp(colBlue, colViol, violetZone);

    // White-blue dominant lightning palette (vivid sky-azure -> icy white-blue -> hot white core peaks!)
    float allBolts = saturate(boltMain + boltFork * 0.84 + boltRadial * 0.78 + rimBolt1 * 1.15 + rimBolt2 * 0.85);
    col += uSkyAzure * (boltIllume * (0.94 + 0.24 * surge) + rimHalo * 1.08);
    col += uWhiteBlue * (allBolts * (1.35 + 0.28 * surge) + rimHalo * 0.42);
    col += uHotWhite * ((allBolts * allBolts) * (1.18 + 0.26 * surge) + (rimBolt1 * rimBolt1) * 0.92);

    float volBodyA = band * varAlpha * lerp(0.34, 0.88, fogBillow);
    float rimA = max(rimHalo * 0.86, max(rimBolt1 * 0.99, rimBolt2 * 0.92));
    float alpha = saturate(max(volBodyA, max(rimA, allBolts * 0.99))) * arcEnv * quadFade * op;
    return float4(saturate(col) * alpha, alpha);
}

technique StormLightningSlash
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
