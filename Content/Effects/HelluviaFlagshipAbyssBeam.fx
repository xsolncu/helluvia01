// NEW Colossal Smooth Ultra-Detailed Black-Crimson Annihilation Beam Shader (Helluvia Sovereign Blade v100_20 — Depth Recast).
// Silky multi-octave laminar plasma currents racing at high speed along coords.x, framing a deep pitch-black
// obsidian energy sheath, blazing crimson pressure walls, fine incandescent plasma filaments, and razor-bright core!
// Supports crisp width scaling (`uWidthScale01`) for smooth ignition & razor-sharp shutoff snap.
// Standard MainPS signature, ZERO uMode, ZERO pow().
// Compile target: fx_2_0, pixel shader: ps_3_0 (CompileMeleeShaders.ps1).
sampler uImage0 : register(s0);

float uTime;
float uOpacity;
float uWidthScale01; // 0..1 smooth ramp up / sharp snap shutoff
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
    float wSc = clamp(uWidthScale01, 0.0, 1.35);
    float op = saturate(uOpacity) * texA;
    if (op <= 0.002 || wSc <= 0.02)
        return float4(0.0, 0.0, 0.0, 0.0);

    float u = coords.x;
    float y = coords.y * 2.0 - 1.0;
    float ay = abs(y);
    if (ay >= 0.994)
        return float4(0.0, 0.0, 0.0, 0.0);

    float t = fmod(uTime, 240.0);

    // Smooth muzzle flare near origin (u = 0) + crisp fade at extreme far tip (u = 1)
    float dMuz = u / 0.065;
    float muzzleFlare = 1.0 + 0.22 * exp(-(dMuz * dMuz));
    float beamEnvX = smoothstep(0.0, 0.020, u) * smoothstep(1.0, 0.94, u);
    float effAy = ay / max(0.04, wSc * muzzleFlare);

    // Silky elongated high-speed laminar plasma streams (ZERO periodic sine blobs!)
    float2 q;
    q.x = Fbm2(float2(u * 4.5 - t * 9.5 + uSeed, y * 3.0)) - 0.5;
    q.y = Fbm2(float2(u * 4.5 - t * 9.5 + 5.7 - uSeed, y * 3.0 + 2.3)) - 0.5;

    float streamCoarse = Fbm3(float2(u * 6.5 - t * 15.0 + q.x * 1.1, y * 4.8 + q.y * 0.85));
    float streamSilk   = Fbm3(float2(u * 9.5 - t * 22.0 + q.x * 0.7, y * 11.5 + q.y * 0.45));
    float streamMicro  = Fbm2(float2(u * 14.0 - t * 30.0, y * 22.0 + q.y * 0.28));

    // Fine glowing horizontal plasma filaments & dark void fractures
    float rS = saturate(1.0 - abs(streamSilk * 2.0 - 1.0));
    float rM = saturate(1.0 - abs(streamMicro * 2.0 - 1.0));
    float rD = saturate(1.0 - abs(streamCoarse * 2.0 - 1.0));
    float rSilk  = rS * rS * rS;
    float rMicro = rM * rM * rM * rM;
    float rDark  = rD * rD;

    // Smooth layered radial beam structure:
    //  1) Outer billowing obsidian-crimson mist shroud
    float outerMist = (1.0 - smoothstep(0.46, 0.96, effAy + (streamCoarse - 0.5) * 0.26)) * (0.45 + 0.55 * streamCoarse);
    //  2) Massive crimson outer pressure walls
    float dWall = (effAy - 0.40) / 0.12;
    float outerWall = exp(-(dWall * dWall)) * (0.68 + 0.52 * streamSilk);
    float dBody = effAy / (0.46 + 0.05 * streamCoarse);
    float crimsonBody = exp(-(dBody * dBody));
    //  3) Deep pitch-BLACK obsidian void sheath inside the beam (unmistakably black-crimson!)
    float dVoid = effAy / 0.28;
    float voidInner = exp(-(dVoid * dVoid)) * (0.72 + 0.28 * (1.0 - streamSilk));
    //  4) Razor-smooth glowing crimson & white-hot inner annihilation core
    float dInRed = effAy / (0.115 + 0.018 * streamSilk);
    float innerCoreRed = exp(-(dInRed * dInRed));
    float dInHot = effAy / 0.052;
    float innerCoreHot = exp(-(dInHot * dInHot)) * (0.82 + 0.24 * streamMicro);

    float dFil = effAy / 0.44;
    float filaments = (rSilk * 0.95 + rMicro * 0.85) * exp(-(dFil * dFil));
    float dCrk = effAy / 0.52;
    float darkCracks = rDark * exp(-(dCrk * dCrk));

    // Origin convergence flare right at sword muzzle
    float dMx = (u - 0.018) / 0.055;
    float dMy = y / 0.40;
    float muzzleGlow = exp(-(dMx * dMx + dMy * dMy));

    float3 cVoid = float3(0.012, 0.000, 0.008);
    float3 cDark = float3(0.250, 0.008, 0.048);
    float3 cCrim = float3(0.840, 0.032, 0.102);
    float3 cRuby = float3(1.000, 0.125, 0.196);
    float3 cHot  = float3(1.000, 0.650, 0.670);

    float3 col = lerp(cVoid, cDark, saturate(outerMist * 0.85));
    col += cCrim * (crimsonBody * 0.55 + outerWall * 1.05 + filaments * 1.15);
    col = lerp(col, cVoid, saturate(voidInner * 0.84 + darkCracks * 0.55));
    col += cCrim * (filaments * voidInner * 1.25);
    col += cRuby * (innerCoreRed * 1.20 + outerWall * outerWall * 0.65 + muzzleGlow * 0.85);
    col += cHot  * (innerCoreHot * 1.05 + (filaments * innerCoreRed) * 0.72 + (muzzleGlow * muzzleGlow) * 0.92);

    float yFade = 1.0 - smoothstep(0.84, 0.994, ay);
    float alpha = saturate(max(outerMist * 0.88, max(crimsonBody * 0.97, max(voidInner * 0.99, max(innerCoreRed, muzzleGlow))))) * beamEnvX * yFade * op;
    if (alpha <= 0.004)
        return float4(0.0, 0.0, 0.0, 0.0);

    return float4(saturate(col) * alpha, alpha);
}

technique HelluviaFlagshipAbyssBeam
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
