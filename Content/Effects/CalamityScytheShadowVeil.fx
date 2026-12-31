// REBUILT Flying 3D Aerodynamic Shadow-Flame Cone Shader (Calamity Twin Scythes v95_3 — Tier 9 5/5).
// Completely replaces the old portal oval with a sleek, supersonic 3D shadow-flame Mach cone oriented along velocity:
// clean tapered nose point (u=0.94), pseudo-3D cylindrical shading, pitch-black shadow core, crimson-orange Mach ribs,
// and tattered trailing shadow wake (u=0)! Standard MainPS signature, ZERO uMode, ZERO pow().
// Compile target: fx_2_0, pixel shader: ps_3_0 (CompileMeleeShaders.ps1).
sampler uImage0 : register(s0);

float uTime;
float uOpacity;
float uDissolve01;
float uPulse01;
float uSeed;

float3 uAbyssBlack;
float3 uDeepBurgundy;
float3 uCrimsonRed;
float3 uCoreWhite; // Fiery Ember-Orange highlight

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

float4 MainPS(float4 sampleColor : COLOR0, float2 coords : TEXCOORD0) : COLOR0
{
    float texA = tex2D(uImage0, coords).a;
    float diss = saturate(uDissolve01);
    float op = saturate(uOpacity) * texA * (1.0 - diss * diss);
    if (op <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float t = fmod(uTime, 240.0);
    float u = coords.x;                 // 0 = tattered rear wake -> 0.94 = sharp aerodynamic nose tip!
    float y = (coords.y - 0.5) * 2.0;   // -1..+1
    float ay = abs(y);

    if (u >= 0.965)
        return float4(0.0, 0.0, 0.0, 0.0);

    // Smooth parabolic 3D cone envelope tapering cleanly to 0 at u=0.955 (zero right-edge spike!)
    float fromTip = saturate((0.955 - u) / 0.955);
    float coneHalfW = 0.88 * sqrt(fromTip);
    float tipFade = smoothstep(0.965, 0.88, u);

    float n1 = Fbm2(float2(u * 5.8 - t * 14.0 + uSeed, y * 3.8));
    float n2 = Fbm2(float2(u * 10.5 - t * 20.0 - uSeed, y * 6.8 + n1 * 1.5));

    float rearFade = smoothstep(0.02, 0.34, u + (n1 - 0.5) * 0.28);
    float edgeDisp = (n1 - 0.5) * lerp(0.24, 0.02, u);
    float safeW = max(0.015, coneHalfW);
    float relY = (ay + edgeDisp) / safeW;
    float coneMask = (1.0 - smoothstep(0.76, 1.04, relY)) * rearFade * tipFade;
    if (coneMask <= 0.003)
        return float4(0.0, 0.0, 0.0, 0.0);

    // Pseudo-3D cylindrical cone curvature normal
    float normY = saturate(ay / safeW);
    float nz = sqrt(max(0.01, 1.0 - normY * normY));
    float rim3D = saturate(1.0 - nz);
    float rim3D2 = rim3D * rim3D;

    // 3D curved Mach pressure ribs racing backward along the cone
    float ribPhase = u * 22.0 - t * 24.0 - nz * 2.8 + uSeed;
    float rib = smoothstep(0.66, 0.95, sin(ribPhase)) * coneMask * smoothstep(0.14, 0.84, u);

    float dRim = (relY - 0.90) / 0.11;
    float outerEdge = exp(-(dRim * dRim)) * rearFade * tipFade * smoothstep(0.15, 0.72, u);

    float dNoseU = (u - 0.87) / 0.10;
    float dNoseY = ay / 0.15;
    float noseTip = exp(-(dNoseU * dNoseU + dNoseY * dNoseY)) * tipFade;

    float3 col = lerp(uAbyssBlack, uDeepBurgundy, saturate(n2 * 0.65 * rim3D + rib * 0.35));
    col += uCrimsonRed * (outerEdge * 1.15 + rib * 0.72 + rim3D2 * 0.45 * smoothstep(0.2, 0.88, u));
    col += uCoreWhite * (noseTip * 1.32 + (outerEdge * outerEdge) * 0.82 + (rib * rib) * 0.55);

    float alpha = saturate(max(coneMask * 0.94, max(outerEdge * 0.94, noseTip * 0.96))) * op;
    if (alpha <= 0.004)
        return float4(0.0, 0.0, 0.0, 0.0);

    return float4(saturate(col) * alpha, alpha);
}

technique CalamityScytheShadowVeil
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
