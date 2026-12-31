// Airy Low-Density Dark Blood Scythe Slash Shader with Subtle Scarlet Outer Rim (Bloodstone Anathema — Tier 7).
// Translucent wispy dark-venous interior (keeps boss bullets readable even during 360° full-screen sweeps),
// dark suspended blood clots, and a restrained crimson-scarlet outer-edge trail (never blindingly bright).
// Compile target: fx_2_0, pixel shader: ps_3_0 (CompileMeleeShaders.ps1).
// Premultiplied alpha output for Terraria AlphaBlend.
sampler uImage0 : register(s0);

float uTime;
float uOpacity;       // 0..1 overall opacity
float uCurrentAngle;  // Radians: leading edge of the slash
float uSwingDir;      // +1 or -1
float uArcLength;     // Radians of trail arc (0.25..6.22)
float uEllipseRot;    // 2.5D plane rotation in radians
float uScaleY;        // 2.5D perspective squash (0.24..1.0)
float uDetailScale;   // Fixed per-swing detail scale (zero zoom drift!)
float uSeed;

float3 uClotDark;     // Pitch-dark blood clots
float3 uVenousDark;   // Deep muted venous burgundy body
float3 uDeepCrimson;  // Rich arterial blood wisps
float3 uScarletEdge;  // Subtle refined scarlet outer-rim trail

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
    float ds = clamp(uDetailScale, 0.9, 2.2);
    float2 p = coords * 2.0 - 1.0;

    float2 local = Rotate2D(p, -uEllipseRot);
    float safeSy = clamp(uScaleY, 0.24, 1.0);
    float2 cp = float2(local.x, local.y / safeSy);

    float r = length(cp);
    if (r >= 1.015 || r <= 0.16)
        return float4(0.0, 0.0, 0.0, 0.0);

    float worldAng = atan2(cp.y, cp.x) + uEllipseRot;
    float dirSign = (uSwingDir >= 0.0) ? 1.0 : -1.0;
    float delta = frac(((uCurrentAngle - worldAng) * dirSign) * 0.159154943) * 6.2831853;
    float aheadDist = 6.2831853 - delta;
    float isAhead = step(6.14, delta);
    float arcLen = clamp(uArcLength, 0.25, 6.22);
    float arcFrac = (isAhead > 0.5) ? (-aheadDist / arcLen) : (delta / arcLen);
    if (arcFrac > 1.03 || arcFrac < -0.035)
        return float4(0.0, 0.0, 0.0, 0.0);

    float safeFrac = max(0.0, arcFrac);
    float headEnv = smoothstep(-0.03, 0.075, arcFrac);
    float headPinch = smoothstep(-0.02, 0.16, arcFrac);
    float tailEnv = smoothstep(1.02, 0.42, safeFrac) * pow(saturate(1.0 - safeFrac * 0.58), 0.95);
    float arcEnv = headEnv * tailEnv;
    if (arcEnv <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    // Forward-flowing wispy dark blood filaments (lower density for clean visibility!)
    float uStream = safeFrac * (5.2 * ds) + t * 2.6 + uSeed;
    float vRad = r * (6.6 * ds);
    float w1 = Fbm3(float2(uStream * 0.85, vRad * 0.85));
    float w2 = Fbm3(float2(uStream * 1.55 + w1 * 1.6, vRad * 1.55 - w1 * 1.2));
    float wisps = smoothstep(0.30, 0.78, w2);
    float clots = smoothstep(0.48, 0.75, Fbm3(float2(uStream * 1.35 + 7.1, vRad * 1.35 + 3.4)));

    float widthPinch = lerp(0.18, 1.0, headPinch) * lerp(0.30, 1.0, smoothstep(1.0, 0.28, safeFrac));
    float innerR = lerp(0.92, 0.52, widthPinch) + (w1 - 0.5) * 0.16;
    float outerR = 0.985 + (w2 - 0.5) * 0.028;
    float band = smoothstep(innerR - 0.04, innerR + 0.06, r) * (1.0 - smoothstep(outerR - 0.03, outerR + 0.012, r));
    if (band <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    // Subtle, restrained scarlet trail along the outer rim & trailing edge (кромка шлейфа!)
    float edgeEnv = smoothstep(-0.01, 0.08, arcFrac) * pow(saturate(1.0 - safeFrac * 0.80), 1.15);
    float scarletRim = exp(-pow((r - 0.952 + (w1 - 0.5) * 0.016) / lerp(0.010, 0.022, widthPinch), 2.0)) * edgeEnv;
    float scarletTail = exp(-pow((r - 0.946 + (w2 - 0.5) * 0.024) / 0.032, 2.0))
                      * smoothstep(0.08, 0.45, safeFrac) * smoothstep(1.0, 0.46, safeFrac) * 0.52;

    float3 col = lerp(uVenousDark, uDeepCrimson, saturate(wisps * 0.94));
    col = lerp(col, uClotDark, clots * 0.84);
    col += uScarletEdge * (scarletRim * 0.72 + scarletTail * 0.48);

    // Balanced translucent body (+15% less transparent) + refined scarlet rim trail
    float bodyA = band * (0.40 + 0.28 * wisps + 0.14 * clots);
    float rimA = max(scarletRim * 0.86, scarletTail * 0.62);
    float alpha = saturate(max(bodyA, rimA)) * arcEnv * op;
    return float4(saturate(col) * alpha, alpha);
}

technique BloodstoneScytheSlash
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
