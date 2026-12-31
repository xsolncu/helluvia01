// UPGRADED Concentrated Forward Kinetic Energy Stream Shader (Exo-Engineer Gauntlets v94_1 — Tier 9).
// Emerges from a tight incandescent focal blast point and shoots forward as a concentrated high-pressure
// energy stream with dispersing outer plasma filaments & supersonic acceleration pulses!
// Standard MainPS signature, ZERO uMode, ZERO pow().
// Compile target: fx_2_0, pixel shader: ps_3_0 (CompileMeleeShaders.ps1).
sampler uImage0 : register(s0);

float uTime;
float uOpacity;
float uProgress01;   // 0..1 blast lifetime
float uOverdrive01;  // 1.0 on heavy forward strikes / skills!
float uSeed;

float3 uExoDark;
float3 uExoMint;
float3 uExoCyan;
float3 uExoGold;
float3 uExoCore;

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

float4 MainPS(float4 sampleColor : COLOR0, float2 coords : TEXCOORD0) : COLOR0
{
    float texA = tex2D(uImage0, coords).a;
    float op = saturate(uOpacity) * texA;
    if (op <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float prog = saturate(uProgress01);
    float invP = 1.0 - prog;
    float lifeFade = smoothstep(0.0, 0.10, prog) * (invP * (0.40 + 0.60 * invP));
    if (lifeFade <= 0.003)
        return float4(0.0, 0.0, 0.0, 0.0);

    float t = fmod(uTime, 240.0);
    float ov = saturate(uOverdrive01);

    float u = coords.x; // 0 = focal blast center -> 1 = dispersing forward stream tip
    float by = (coords.y - 0.5) * 2.0;
    float ay = abs(by);

    // Concentrated nozzle at u=0 -> tight powerful jet -> soft dispersing sheath toward the tip!
    float n1 = Noise2D(float2(u * 8.5 - t * 14.0 + uSeed, coords.y * 6.0));
    float n2 = Noise2D(float2(u * 16.0 - t * 22.0 - uSeed, coords.y * 11.0 + n1 * 1.5));

    // Focal explosion bulb right at u=0..0.16
    float dFocU = u / 0.13;
    float dFocY = ay / 0.36;
    float focalBlast = exp(-(dFocU * dFocU + dFocY * dFocY)) * (1.0 - prog * 0.65);

    // Concentrated central forward energy beam (razor-focused in first 65%, then softly dispersing!)
    float coreHalfW = lerp(0.10, 0.18, u) * (1.0 + 0.25 * ov);
    float dCore = ay / coreHalfW;
    float coreStream = exp(-(dCore * dCore)) * (1.0 - smoothstep(0.68, 1.0, u));

    // Dispersing outer energy plumes streaming forward with kinetic turbulence
    float sheathHalfW = lerp(0.24, 0.86, sqrt(saturate(u))) * (1.0 - smoothstep(0.74, 1.0, u) * 0.40);
    float sheath = (1.0 - smoothstep(sheathHalfW - 0.22, sheathHalfW + 0.06, ay + (n1 - 0.5) * 0.18));

    // High-speed directional plasma filaments & Mach shock bands shooting forward!
    float streak1 = exp(-(((ay - (0.26 * u + 0.07 * sin(u * 18.0 - t * 20.0 + uSeed))) / 0.055) * ((ay - (0.26 * u + 0.07 * sin(u * 18.0 - t * 20.0 + uSeed))) / 0.055))) * sheath;
    float streak2 = exp(-(((ay - (0.48 * u - 0.08 * sin(u * 14.0 - t * 17.0))) / 0.065) * ((ay - (0.48 * u - 0.08 * sin(u * 14.0 - t * 17.0))) / 0.065))) * sheath * 0.78;
    float dPulse = (u - frac(prog * 1.95 + uSeed * 0.13)) / 0.065;
    float machPulse = exp(-(dPulse * dPulse)) * sheath;

    float lenFade = smoothstep(0.0, 0.03, u) * (1.0 - smoothstep(0.78, 1.0, u));

    float3 col = uExoDark * 0.22;
    col += uExoMint * (sheath * (0.42 + 0.56 * n1) + coreStream * 1.10 + streak1 * 1.24 + machPulse * 1.18 + focalBlast * 1.15);
    col += uExoCyan * (coreStream * 1.18 + streak2 * 1.15 + n2 * 0.35 * sheath + focalBlast * 0.85);
    col += uExoGold * (machPulse * (0.85 + 0.45 * ov) + streak1 * (0.60 + 0.35 * ov) + focalBlast * 0.72);
    col += uExoCore * ((coreStream * coreStream) * 1.55 + (focalBlast * focalBlast) * 1.45 + (streak1 * streak1) * 0.55);

    float alpha = saturate(max(focalBlast * 0.98, max(coreStream * 0.98, max(sheath * 0.54 * (0.6 + 0.4 * n2), max(streak1 * 0.90, max(streak2 * 0.76, machPulse * 0.88)))))) * lenFade * lifeFade * op;
    if (alpha <= 0.004)
        return float4(0.0, 0.0, 0.0, 0.0);

    return float4(saturate(col) * alpha, alpha);
}

technique ExoGauntletShockCone
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
