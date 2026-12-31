// ULTIMATE Cosmic Nebula Singularity Black Hole Shader (Ceaseless Maw — Tier 8 Visual Overhaul).
// Abyssal pitch-black event horizon, deep royal-blue & ruby-crimson nebula accretion disk passing
// behind and in front of the sphere, razor-sharp incandescent photon ring, and orbiting 4-point stars!
// Compile target: fx_2_0, pixel shader: ps_3_0 (CompileMeleeShaders.ps1).
// Premultiplied alpha output for Terraria AlphaBlend.
sampler uImage0 : register(s0);

float uTime;
float uOpacity;
float uTiltAngle;
float uPulse01;
float uSeed;

float3 uAbyssBlack;
float3 uRoyalBlue;
float3 uNebulaCrimson;
float3 uUltraViolet;
float3 uHotMagenta;
float3 uEventWhite;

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

float Fbm3(float2 p)
{
    float v = 0.54 * Noise2D(p);
    p = float2(0.80 * p.x - 0.60 * p.y, 0.60 * p.x + 0.80 * p.y) * 2.06 + float2(15.3, 27.9);
    v += 0.30 * Noise2D(p);
    p = float2(0.80 * p.x - 0.60 * p.y, 0.60 * p.x + 0.80 * p.y) * 2.06 + float2(39.1, 12.7);
    v += 0.16 * Noise2D(p);
    return v;
}

float Star4Field(float2 uv, float scale, float thresh, float t, float seed)
{
    float2 g = uv * scale;
    float2 cell = floor(g);
    float2 loc = frac(g) - 0.5;
    float h = Hash21(cell + seed);
    if (h <= thresh)
        return 0.0;
    float2 d = abs(loc);
    float tw = 0.62 + 0.38 * sin(t * 8.0 + h * 28.0);
    float sz = (0.18 + 0.16 * frac(h * 13.7)) * tw;
    float2 a = d / max(0.01, sz);
    float sp = max(exp(-a.y * 9.0) * exp(-a.x * 1.5), exp(-a.x * 9.0) * exp(-a.y * 1.5));
    return saturate(max(sp, exp(-(a.x + a.y) * 3.8))) * tw;
}

float4 MainPS(float4 sampleColor : COLOR0, float2 coords : TEXCOORD0) : COLOR0
{
    float texA = tex2D(uImage0, coords).a;
    float op = saturate(uOpacity) * texA;
    if (op <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float t = fmod(uTime, 240.0);
    float pulse = saturate(uPulse01);
    float2 p = coords * 2.0 - 1.0;
    float r = length(p);
    if (r >= 0.995)
        return float4(0.0, 0.0, 0.0, 0.0);

    float ang = atan2(p.y, p.x);

    float sT, cT;
    sincos(uTiltAngle, sT, cT);
    float2 lp = float2(p.x * cT - p.y * sT, p.x * sT + p.y * cT);
    float2 diskP = float2(lp.x, lp.y / 0.36);
    float diskR = length(diskP);
    float diskAng = atan2(diskP.y, diskP.x);

    float nD = Fbm3(float2(diskR * 4.8 - t * 2.2 + uSeed, diskAng * 2.4 - t * 3.8));
    float diskSwirl = 0.5 + 0.5 * sin(diskAng * 3.0 + diskR * 8.2 - t * 6.4 + nD * 3.2);
    float diskBand = smoothstep(0.24, 0.42, diskR) * (1.0 - smoothstep(0.72, 0.98, diskR)) * (0.48 + 0.52 * diskSwirl) * (0.55 + 0.45 * nD);

    float nV = Fbm3(p * 4.0 + float2(t * 0.65 + uSeed, -t * 0.75));
    float nV2 = Fbm3(p * 7.2 - float2(nV * 1.8, -nV * 1.6));
    float swirlV = ang + pow(max(0.03, r), 0.68) * 4.8 - t * 4.8 + (nV - 0.5) * 0.70;
    float armB = saturate(0.5 + 0.5 * sin(swirlV * 4.0 + uSeed));
    float arms = (armB * armB) * smoothstep(0.97, 0.28, r) * smoothstep(0.18, 0.36, r);

    // Pitch-black event horizon + razor-thin blazing photon ring (zero fat donut!)
    float ehR = 0.28 + (nV - 0.5) * 0.020;
    float ehCore = 1.0 - smoothstep(ehR - 0.015, ehR + 0.025, r);
    float phD = (r - (ehR + 0.022)) / lerp(0.018, 0.028, pulse);
    float photon = exp(-(phD * phD));

    float frontSplit = smoothstep(-0.04, 0.06, lp.y);
    float frontDisk = diskBand * frontSplit;
    float backDisk  = diskBand * (1.0 - frontSplit) * (1.0 - ehCore);
    float bhStars   = Star4Field(p * 1.2 + float2(t * 0.05, -t * 0.04), 5.6, 0.84, t, uSeed + 8.8) * (1.0 - ehCore) * smoothstep(0.96, 0.34, r);

    float3 col = lerp(uRoyalBlue * 1.35, uNebulaCrimson, saturate(0.22 + smoothstep(0.34, 0.78, nV2) * 0.95 + backDisk * 0.45));
    col = lerp(col, uUltraViolet, saturate(arms * 0.85 + backDisk * 0.90));
    col = lerp(col, uAbyssBlack, saturate(ehCore * 0.99));
    col += uHotMagenta * (frontDisk * 1.15 + photon * (0.95 + 0.35 * pulse) + backDisk * 0.55);
    col += uEventWhite * ((photon * photon) * (1.35 + 0.45 * pulse) + (frontDisk * frontDisk) * 0.85 + bhStars * 1.60);

    float edgeFade = 1.0 - smoothstep(0.86, 0.99, r);
    float alpha = saturate(max(ehCore * 0.99, max(photon * 0.96, max(frontDisk * 0.92, max(backDisk * 0.84, max(arms * 0.78, bhStars * 0.96)))))) * edgeFade * op;
    return float4(saturate(col) * alpha, alpha);
}

technique CeaselessSingularityHole
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
