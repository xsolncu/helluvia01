// FIXED Isotropic World-Pixel Holographic Tech Triangle Zone (Prism-Halo Chakram v92_5 — Tier 9).
// Uses uQuadSize to compute exact pixel distances: perfect circular sonar rings, uniform 54x54px square grid,
// identical glow thickness on all 3 edges, anti-aliased radar sweep (ZERO jagged seam), and vivid RED alert!
// Standard MainPS signature, ZERO uMode, ZERO pow().
// Compile target: fx_2_0, pixel shader: ps_3_0 (CompileMeleeShaders.ps1).
sampler uImage0 : register(s0);

float uTime;
float uOpacity;
float uTargetLocked01;
float uTriSign;
float2 uQuadSize;
float2 uTriA;
float2 uTriB;
float2 uTriC;

float3 uTechDark;
float3 uSciGreen;
float3 uExoCyan;
float3 uAlertDark;
float3 uAlertRed;
float3 uAlertHot;
float3 uPrismWhite;

float SignedEdgeDistPx(float2 p, float2 a, float2 b)
{
    float2 e = b - a;
    float elen = length(e) + 0.001;
    return ((p.x - a.x) * e.y - (p.y - a.y) * e.x) / elen;
}

float4 MainPS(float4 sampleColor : COLOR0, float2 coords : TEXCOORD0) : COLOR0
{
    float texA = tex2D(uImage0, coords).a;
    float op = saturate(uOpacity) * texA;
    if (op <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float t = fmod(uTime, 240.0);
    float locked = saturate(uTargetLocked01);
    float sgn = (uTriSign >= 0.0) ? -1.0 : 1.0;

    float2 qSize = max(float2(64.0, 64.0), uQuadSize);
    float2 pPx = coords * qSize;
    float2 aPx = uTriA * qSize;
    float2 bPx = uTriB * qSize;
    float2 cPx = uTriC * qSize;

    float d0 = SignedEdgeDistPx(pPx, aPx, bPx) * sgn;
    float d1 = SignedEdgeDistPx(pPx, bPx, cPx) * sgn;
    float d2 = SignedEdgeDistPx(pPx, cPx, aPx) * sgn;
    float minD = min(min(d0, d1), d2);
    if (minD < -16.0)
        return float4(0.0, 0.0, 0.0, 0.0);

    float inTri = smoothstep(-2.0, 4.0, minD);
    float dEdge = minD / 9.0;
    float edgeGlow = exp(-(dEdge * dEdge)) * smoothstep(-10.0, 1.5, minD);

    // Exact isotropic centroid polar coords (perfect circles even on wide/tall triangles!)
    float2 centPx = (aPx + bPx + cPx) * 0.3333333;
    float2 relPx = pPx - centPx;
    float tr = length(relPx);
    float ta = atan2(relPx.y, relPx.x);

    // Uniform 54x54px world-proportional tactical square grid!
    float gx = smoothstep(0.90, 0.98, abs(frac(pPx.x * 0.0185185) - 0.5) * 2.0);
    float gy = smoothstep(0.90, 0.98, abs(frac(pPx.y * 0.0185185) - 0.5) * 2.0);
    float triGrid = max(gx, gy) * inTri;

    // Anti-aliased radar wedge (smooth leading edge -> ZERO jagged diagonal stair-step!)
    float sweepD = frac((ta - t * (2.2 + locked * 1.6)) * 0.159154943);
    float radarWedge = smoothstep(0.0, 0.018, sweepD) * smoothstep(0.32, 0.02, sweepD) * inTri;
    float dLine = min(sweepD, 1.0 - sweepD) / 0.010;
    float radarLine = exp(-(dLine * dLine)) * inTri;

    float maxSonarR = min(qSize.x, qSize.y) * 0.52;
    float dRing = (tr - frac(t * (0.58 + locked * 0.38)) * maxSonarR) / 6.5;
    float sonarRing = exp(-(dRing * dRing)) * inTri;
    float dCore = (tr - 26.0) / 3.8;
    float coreReticle = exp(-(dCore * dCore)) * inTri;

    float perimChev = smoothstep(24.0, 3.0, minD) * inTri * smoothstep(0.20, 0.72, sin((pPx.x + pPx.y) * 0.10 - t * 14.0));
    float scan = 0.88 + 0.12 * sin(pPx.y * 0.42 - t * 20.0);

    float3 darkHue = lerp(uTechDark, uAlertDark, locked);
    float3 mainHue = lerp(uSciGreen, uAlertRed, locked);
    float3 subHue = lerp(uExoCyan, uAlertHot, locked);
    float3 hotWhite = lerp(uPrismWhite, float3(1.0, 0.86, 0.88), locked);

    float3 col = darkHue * (0.26 * inTri);
    col += mainHue * (triGrid * 0.48 + radarWedge * 0.40 + edgeGlow * 0.85 + sonarRing * 0.96 + perimChev * 0.56);
    col += subHue * (radarLine * 1.15 + coreReticle * 1.10 + edgeGlow * 0.36);
    col += hotWhite * (radarLine * 0.60 + (edgeGlow * edgeGlow) * 0.52);

    float bodyA = inTri * (0.14 + 0.38 * triGrid + 0.32 * radarWedge + 0.42 * sonarRing);
    float alpha = saturate(max(bodyA, max(edgeGlow * 0.78, radarLine * 0.85))) * scan * op;
    if (alpha <= 0.004)
        return float4(0.0, 0.0, 0.0, 0.0);

    return float4(saturate(col) * alpha, alpha);
}

technique ExoChakramPrismZone
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
