// Crisp Dual-Tone Jungle Petal & Thorn Slash Shader (Thornbloom Katanas).
// Compile target: fx_2_0, pixel shader: ps_3_0 (CompileMeleeShaders.ps1).
// Premultiplied alpha output for Terraria AlphaBlend.
sampler uImage0 : register(s0);

float uTime;
float uOpacity;       // 0..1 overall opacity
float uCurrentAngle;  // Radians: leading edge of the swing
float uSwingDir;      // +1 or -1
float uArcLength;     // Radians of trail arc (0.45..6.24)
float uEllipseRot;    // 2.5D plane rotation in radians
float uScaleY;        // 2.5D perspective squash (0.22..1.0)
float uDetailScale;   // Radius-scaled detail so slashes stay razor sharp
float uPetalBias;     // 0 = Chlorophyte-Lime dominant (right blade), 1 = Plantera-Magenta dominant (left blade)
float uSeed;

float3 uDarkColor;    // Deep jungle thorn-emerald shadow
float3 uLimeColor;    // Toxic chlorophyte neon-lime
float3 uMagentaColor; // Vivid Plantera-bloom magenta-pink
float3 uCoreColor;    // Bright white-lime/petal cutting rim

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

float Fbm2Aniso(float2 p)
{
    float v = 0.62 * Noise2D(p);
    v += 0.38 * Noise2D(p * float2(2.15, 2.05) + float2(9.1, 15.3));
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
    float bias = saturate(uPetalBias);
    float ds = clamp(uDetailScale, 1.0, 2.4);
    float2 p = coords * 2.0 - 1.0;

    // 1. Inverse 2.5D plane projection
    float2 local = Rotate2D(p, -uEllipseRot);
    float safeSy = clamp(uScaleY, 0.22, 1.0);
    float2 circleP = float2(local.x, local.y / safeSy);

    float r = length(circleP);
    if (r >= 1.03 || r <= 0.14)
        return float4(0.0, 0.0, 0.0, 0.0);

    // 2. Seamless frac() angular wrap
    float worldAng = atan2(circleP.y, circleP.x) + uEllipseRot;
    float dirSign = (uSwingDir >= 0.0) ? 1.0 : -1.0;
    float rawDelta = (uCurrentAngle - worldAng) * dirSign;
    float delta = frac(rawDelta * 0.159154943) * 6.2831853;

    float aheadDist = 6.2831853 - delta;
    float isAhead = step(6.16, delta);
    float arcLen = clamp(uArcLength, 0.45, 6.24);
    float arcFrac = (isAhead > 0.5) ? (-aheadDist / arcLen) : (delta / arcLen);
    if (arcFrac > 1.02 || arcFrac < -0.035)
        return float4(0.0, 0.0, 0.0, 0.0);

    // 3. Agile razor short-katana entry & silky tapered floral wake
    float safeFrac = max(0.0, arcFrac);
    float headEnv = smoothstep(-0.03, 0.08, arcFrac);
    float headPinch = smoothstep(-0.015, 0.15, arcFrac);
    float tailEnv = pow(saturate(1.0 - safeFrac), 1.70) * smoothstep(1.0, 0.72, arcFrac);
    float arcEnv = headEnv * tailEnv;
    if (arcEnv <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    // 4. Anisotropic floral silk ribbons + thorny vine barbs + glittering petal flecks
    float uStream = safeFrac * (4.6 * ds) - t * 7.6 + uSeed;
    float vRad = r * (9.2 * ds);

    float warp1 = Fbm2Aniso(float2(uStream * 0.90, vRad * 0.65 + t * 1.4));
    float warp2 = Noise2D(float2(uStream * 2.10 + warp1 * 2.0, vRad * 1.60 - t * 2.4));
    float fleckN = Noise2D(float2(uStream * 4.8 + uSeed, vRad * 4.2));

    // Silky petal flow bands
    float silkWave = 0.5 + 0.5 * sin(vRad * 2.6 + warp1 * 5.2 - uStream * 2.8);
    float petalSilk = smoothstep(0.24, 0.84, silkWave * 0.62 + warp2 * 0.38);

    // Sharp thorn-saw silhouette on inner edge
    float widthPinch = lerp(0.18, 1.0, headPinch) * lerp(0.28, 1.0, smoothstep(1.0, 0.32, safeFrac));
    float thornTeeth = abs(frac(safeFrac * (11.0 * ds) + uSeed) - 0.5) * 0.10;
    float innerR = lerp(0.92, 0.56, widthPinch) + (warp1 - 0.5) * 0.12 + thornTeeth;
    float outerR = 0.985 + (warp2 - 0.5) * 0.025;

    float band = smoothstep(innerR - 0.026, innerR + 0.038, r)
               * (1.0 - smoothstep(outerR - 0.028, outerR + 0.012, r));

    // Crisp vine-vein ribbon coursing through the slash
    float vineR = lerp(0.86, 0.78, widthPinch) + sin(uStream * 2.2) * 0.045;
    float vineVein = exp(-pow((r - vineR) / 0.016, 2.0)) * smoothstep(0.25, 0.78, warp2) * smoothstep(-0.01, 0.12, arcFrac);

    // Razor bright cutting rim
    float edgeEnv = smoothstep(-0.01, 0.10, arcFrac) * pow(saturate(1.0 - safeFrac), 1.35);
    float razorRim = exp(-pow((r - 0.948) / lerp(0.010, 0.022, widthPinch), 2.0)) * (0.82 + 0.18 * warp2) * edgeEnv;

    // Tiny bright magenta/lime petal flecks drifting inside the wake
    float flecks = fleckN * fleckN * fleckN * fleckN * band;

    // 5. Dual-tone color composition: Chlorophyte Lime <-> Plantera Magenta!
    float3 primaryCol = lerp(uLimeColor, uMagentaColor, bias);
    float3 accentCol  = lerp(uMagentaColor, uLimeColor, bias);

    float accentMix = saturate(silkWave * 0.55 + (1.0 - r) * 0.85 + safeFrac * 0.35 - 0.35);
    float3 bladeRgb = lerp(primaryCol, accentCol, accentMix * 0.72);

    float3 col = lerp(uDarkColor, bladeRgb, saturate(0.45 + 0.65 * petalSilk));
    col += accentCol * (vineVein * 0.95 + flecks * 1.45);
    col += primaryCol * (razorRim * 0.95);
    col += uCoreColor * (razorRim * razorRim * 1.15 + flecks * 0.95);

    // Readable, airy translucency (~0.60 body max, crisp 0.88 edge)
    float bodyA = band * lerp(0.32, 0.62, petalSilk);
    float rimA = razorRim * 0.88 + vineVein * 0.50;
    float totalAlpha = saturate(max(bodyA, rimA) + flecks * 0.55) * arcEnv * op;
    return float4(saturate(col) * totalAlpha, totalAlpha);
}

technique ThornbloomPetalSlash
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
