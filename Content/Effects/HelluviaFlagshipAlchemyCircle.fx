// NEW Engraved Crimson-Black Alchemical Circle Shader (Helluvia Sovereign Blade v100_20 — Depth Recast).
// Crisp counter-rotating nested hexagram, dual octagram squares, concentric arcane bands, engraved radial
// star-runes, glowing vertex nodes, and obsidian backing disc — rendered in 2.5D perspective along the beam!
// Standard MainPS signature, ZERO uMode, ZERO pow().
// Compile target: fx_2_0, pixel shader: ps_3_0 (CompileMeleeShaders.ps1).
sampler uImage0 : register(s0);

float uTime;
float uOpacity;
float uSpinSign; // +1 or -1 for alternating counter-rotating circles
float uSeed;

float TriLines(float angIn, float radIn, float scaleR)
{
    float sec = frac(angIn * 0.47746483) * 2.0943951 - 1.04719755; // 3 sectors of 2pi/3
    float dEdge = abs(radIn * cos(sec) - scaleR * 0.5) / 0.013;
    float inCirc = 1.0 - smoothstep(scaleR - 0.01, scaleR + 0.02, radIn);
    return exp(-(dEdge * dEdge)) * inCirc;
}

float4 MainPS(float4 sampleColor : COLOR0, float2 coords : TEXCOORD0) : COLOR0
{
    float texA = tex2D(uImage0, coords).a;
    float op = saturate(uOpacity) * texA;
    if (op <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float2 p = coords * 2.0 - 1.0;
    float r = length(p) + 0.00001;
    if (r >= 0.996)
        return float4(0.0, 0.0, 0.0, 0.0);

    float t = fmod(uTime, 240.0) * ((uSpinSign >= 0.0) ? 1.0 : -1.0);
    float ang = atan2(p.y, p.x);

    float aCw  = ang + t * 1.45 + uSeed;
    float aCcw = ang - t * 2.15 - uSeed * 0.7;

    // 4 Concentric arcane rings
    float dR1 = (r - 0.90) / 0.015;
    float dR2 = (r - 0.76) / 0.013;
    float dR3 = (r - 0.50) / 0.013;
    float dR4 = (r - 0.22) / 0.012;
    float ring1 = exp(-(dR1 * dR1));
    float ring2 = exp(-(dR2 * dR2));
    float ring3 = exp(-(dR3 * dR3));
    float ring4 = exp(-(dR4 * dR4));

    // Fine engraved radial degree ticks & 12 diamond star-runes in the outer band (0.76..0.90)
    float runeBand = smoothstep(0.765, 0.785, r) * (1.0 - smoothstep(0.875, 0.895, r));
    float sec36 = (frac(aCw * 5.729578) - 0.5) / 0.09; // 36 sectors / 2pi
    float runeTick = exp(-(sec36 * sec36)) * runeBand;

    float sec12 = frac(aCw * 1.909859) - 0.5;          // 12 sectors / 2pi
    float dDia = (abs(sec12) * 0.55 + abs(r - 0.83) * 3.8) / 0.14;
    float runeDia = exp(-(dDia * dDia)) * runeBand;

    float dMid = (r - 0.83) / 0.008;
    float ringMid = exp(-(dMid * dMid)) * (0.45 + 0.55 * sin(aCw * 12.0));

    // Counter-rotating inscribed 6-pointed hexagram inside r = 0.76
    float hexagram = saturate(TriLines(aCcw, r, 0.76) + TriLines(aCcw + 1.04719755, r, 0.76));

    // Dual counter-offset inner squares (octagram) inside r = 0.50
    float sec4a = frac(aCw * 0.63661977) * 1.57079633 - 0.78539816;
    float dSqA = abs(r * cos(sec4a) - 0.354) / 0.012;
    float sec4b = frac((aCw + 0.78539816) * 0.63661977) * 1.57079633 - 0.78539816;
    float dSqB = abs(r * cos(sec4b) - 0.354) / 0.012;
    float inInner = 1.0 - smoothstep(0.49, 0.52, r);
    float octagram = (exp(-(dSqA * dSqA)) + exp(-(dSqB * dSqB))) * inInner;

    // 6 luminous alchemy vertex nodes at the hexagram corners
    float sec6 = frac(aCcw * 0.95492966) - 0.5;
    float nodeDx = r - 0.76;
    float nodeDy = sec6 * 0.7959;
    float dNode = length(float2(nodeDx, nodeDy)) / 0.042;
    float nodes = exp(-(dNode * dNode));

    float darkDisc = (1.0 - smoothstep(0.86, 0.97, r)) * 0.80;
    float sigilGlow = saturate(ring1 + ring2 + ring3 + ring4 + hexagram * 0.95 + octagram * 0.80 + runeTick * 0.72 + runeDia * 0.92 + ringMid * 0.45 + nodes * 1.15);
    float dCore = r / 0.14;
    float coreFlare = exp(-(dCore * dCore));

    float3 cVoid = float3(0.012, 0.000, 0.008);
    float3 cDark = float3(0.250, 0.008, 0.048);
    float3 cCrim = float3(0.840, 0.032, 0.102);
    float3 cRuby = float3(1.000, 0.125, 0.196);
    float3 cHot  = float3(1.000, 0.650, 0.670);

    float3 col = lerp(cVoid, cDark, saturate(darkDisc * 0.55));
    col += cCrim * (sigilGlow * 1.25);
    col += cRuby * ((sigilGlow * sigilGlow) * 0.85 + nodes * 0.78 + coreFlare * 0.85);
    col += cHot  * ((nodes * nodes) * 0.72 + (coreFlare * coreFlare) * 0.75);

    float edgeFade = 1.0 - smoothstep(0.93, 0.996, r);
    float alpha = saturate(max(darkDisc * 0.76, max(sigilGlow * 0.98, coreFlare * 0.92))) * edgeFade * op;
    if (alpha <= 0.004)
        return float4(0.0, 0.0, 0.0, 0.0);

    return float4(saturate(col) * alpha, alpha);
}

technique HelluviaFlagshipAlchemyCircle
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
