$ErrorActionPreference = "Stop"

$shaders = @(
    "Content\Effects\DimensionalRiftSlash.fx",
    "Content\Effects\LiquidFlameArc.fx",
    "Content\Effects\VoltaicChainArc.fx",
    "Content\Effects\ArcanePrismSlash.fx",
    "Content\Effects\ShadowBladeEruption.fx",
    "Content\Effects\CrimsonShadowRibbon.fx",
    "Content\Effects\ToxicAcidGlob.fx",
    "Content\Effects\PrismaticCrescent.fx",
    "Content\Effects\HellfireCrescent.fx",
    "Content\Effects\PrismaticCrescentBlade.fx",
    "Content\Effects\PhylacterySoulReap.fx",
    "Content\Effects\SoulChainBeam.fx",
    "Content\Effects\AshenCalamitySlash.fx",
    "Content\Effects\RailgunPlasmaBeam.fx",
    "Content\Effects\ThornbloomPetalSlash.fx",
    "Content\Effects\ShadowStepSlash.fx",
    "Content\Effects\ShadowStepAura.fx",
    "Content\Effects\ShadowStepBlinkRift.fx",
    "Content\Effects\PlagueConeStrike.fx",
    "Content\Effects\PlagueCyberDash.fx",
    "Content\Effects\PlagueTeleportMatrix.fx",
    "Content\Effects\PlagueSciScanGrid.fx",
    "Content\Effects\TectonicSlash25D.fx",
    "Content\Effects\TectonicQuakeSlam.fx",
    "Content\Effects\SanguineSlash25D.fx",
    "Content\Effects\SanguineBloodCanopy.fx",
    "Content\Effects\SanguineBloodShield.fx",
    "Content\Effects\SanguineBloodCocoon.fx",
    "Content\Effects\SanguineBloodCone.fx",
    "Content\Effects\AstralScytheSlash.fx",
    "Content\Effects\AstralRiftPortal.fx",
    "Content\Effects\CelestialArsenalTrail.fx",
    "Content\Effects\CelestialArsenalCone.fx",
    "Content\Effects\BloodstoneVortexPortal.fx",
    "Content\Effects\BloodstonePentagram.fx",
    "Content\Effects\BloodstoneScytheSlash.fx",
    "Content\Effects\WeaponGlowRays.fx",
    "Content\Effects\ProfanedHolySlash.fx",
    "Content\Effects\ProfanedAegisBarrier.fx",
    "Content\Effects\ElysianGreataxeSlash.fx",
    "Content\Effects\ElysianCrescent3D.fx",
    "Content\Effects\CeaselessVoidSlash.fx",
    "Content\Effects\CeaselessSingularityHole.fx",
    "Content\Effects\CeaselessNebulaRift.fx",
    "Content\Effects\CeaselessCosmicEjection.fx",
    "Content\Effects\CeaselessVoidSlashDissolve.fx",
    "Content\Effects\CeaselessBladeNebula.fx",
    "Content\Effects\StormLightningSlash.fx",
    "Content\Effects\StormLightningSlashDissolve.fx",
    "Content\Effects\StormMistCloud.fx",
    "Content\Effects\GodsplitterRiftSlash.fx",
    "Content\Effects\GodsplitterRiftSlashDissolve.fx",
    "Content\Effects\GodsplitterPortalRift.fx",
    "Content\Effects\PoltergeistFlameSlash.fx",
    "Content\Effects\PoltergeistFlameSlashDissolve.fx",
    "Content\Effects\PoltergeistWraithAura.fx",
    "Content\Effects\SignusEclipseSlash.fx",
    "Content\Effects\SignusEclipseSlashDissolve.fx",
    "Content\Effects\SignusShadowVeil.fx",
    "Content\Effects\SignusNocturneDomain.fx",
    "Content\Effects\YharonPhoenixSlash.fx",
    "Content\Effects\YharonPhoenixSlashDissolve.fx",
    "Content\Effects\YharonSolarAura.fx",
    "Content\Effects\YharonFlarenado.fx",
    "Content\Effects\ExoChakramSlash.fx",
    "Content\Effects\ExoChakramSlashDissolve.fx",
    "Content\Effects\ExoChakramTechField.fx",
    "Content\Effects\ExoChakramWarpGlitch.fx",
    "Content\Effects\ExoChakramHoloPortal.fx",
    "Content\Effects\ExoChakramSciGrid.fx",
    "Content\Effects\ExoChakramLaserBeam.fx",
    "Content\Effects\ExoChakramPrismZone.fx",
    "Content\Effects\ExoChakramBinaryTrail.fx",
    "Content\Effects\ExoChakramSoftSciGrid.fx",
    "Content\Effects\ExoChakramOrbitalPortal.fx",
    "Content\Effects\ExoChakramApolloScan.fx",
    "Content\Effects\BrimstoneRequiemSlash.fx",
    "Content\Effects\BrimstoneRequiemTollWave.fx",
    "Content\Effects\BrimstoneRequiemShroud.fx",
    "Content\Effects\BrimstoneBellOfDoomDomain.fx",
    "Content\Effects\BrimstoneCigaretteSmoke.fx",
    "Content\Effects\ExoGauntletPunchArc.fx",
    "Content\Effects\ExoGauntletShockCone.fx",
    "Content\Effects\ExoGauntletReverseRing.fx",
    "Content\Effects\ExoGauntletTwinBeam.fx",
    "Content\Effects\CalamityScytheSlash3D.fx",
    "Content\Effects\CalamityScytheSlashDissolve.fx",
    "Content\Effects\CalamityScytheShadowVeil.fx",
    "Content\Effects\CalamityScytheVolumetricSmoke.fx",
    "Content\Effects\CalamityScythePixelSortFlash.fx",
    "Content\Effects\HelluviaFlagshipSlash3D.fx",
    "Content\Effects\HelluviaFlagshipSlashDissolve.fx",
    "Content\Effects\HelluviaFlagshipDenseSmoke.fx",
    "Content\Effects\HelluviaFlagshipContourMist.fx",
    "Content\Effects\HelluviaFlagshipHorizonRift.fx",
    "Content\Effects\HelluviaFlagshipPlungePressure.fx",
    "Content\Effects\HelluviaFlagshipWhiteStarfield.fx",
    "Content\Effects\HelluviaFlagshipGothicCross.fx",
    "Content\Effects\HelluviaFlagshipDimensionCut.fx",
    "Content\Effects\HelluviaFlagshipAbyssBeam.fx",
    "Content\Effects\HelluviaFlagshipAlchemyCircle.fx"
)

$cs = @"
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

public static class HelluviaMeleeD3DCompiler
{
    [DllImport("d3dcompiler_47.dll", CharSet = CharSet.Unicode, CallingConvention = CallingConvention.StdCall)]
    private static extern int D3DCompileFromFile(
        string pFileName,
        IntPtr pDefines,
        IntPtr pInclude,
        [MarshalAs(UnmanagedType.LPStr)] string pEntrypoint,
        [MarshalAs(UnmanagedType.LPStr)] string pTarget,
        uint Flags1,
        uint Flags2,
        out IntPtr ppCode,
        out IntPtr ppErrorMsgs
    );

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate uint ReleaseDelegate(IntPtr self);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate IntPtr GetBufferPointerDelegate(IntPtr self);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate UIntPtr GetBufferSizeDelegate(IntPtr self);

    private static byte[] ReadBlobAndRelease(IntPtr blob)
    {
        if (blob == IntPtr.Zero) return null;
        try
        {
            IntPtr vtable = Marshal.ReadIntPtr(blob);
            var getPtr = Marshal.GetDelegateForFunctionPointer<GetBufferPointerDelegate>(Marshal.ReadIntPtr(vtable, 3 * IntPtr.Size));
            var getSize = Marshal.GetDelegateForFunctionPointer<GetBufferSizeDelegate>(Marshal.ReadIntPtr(vtable, 4 * IntPtr.Size));

            IntPtr dataPtr = getPtr(blob);
            int size = checked((int)getSize(blob).ToUInt64());
            byte[] buffer = new byte[size];
            if (size > 0)
                Marshal.Copy(dataPtr, buffer, 0, size);
            return buffer;
        }
        finally
        {
            IntPtr vtable = Marshal.ReadIntPtr(blob);
            var release = Marshal.GetDelegateForFunctionPointer<ReleaseDelegate>(Marshal.ReadIntPtr(vtable, 2 * IntPtr.Size));
            release(blob);
        }
    }

    public static void CompileFxToFxb(string fxPath, string fxbPath)
    {
        IntPtr codeBlob;
        IntPtr errBlob;
        int hr = D3DCompileFromFile(
            fxPath,
            IntPtr.Zero,
            new IntPtr(1),
            null,
            "fx_2_0",
            1u << 15,
            0u,
            out codeBlob,
            out errBlob
        );

        byte[] errBytes = ReadBlobAndRelease(errBlob);
        string errText = errBytes != null ? Encoding.ASCII.GetString(errBytes).Trim() : string.Empty;

        if (hr < 0 || codeBlob == IntPtr.Zero)
        {
            ReadBlobAndRelease(codeBlob);
            throw new Exception("D3DCompileFromFile failed (HR=0x" + hr.ToString("X8") + "): " + errText);
        }

        if (!string.IsNullOrEmpty(errText))
            Console.WriteLine("[WARN] " + errText);

        byte[] bytecode = ReadBlobAndRelease(codeBlob);
        File.WriteAllBytes(fxbPath, bytecode);
    }
}
"@

if (-not ("HelluviaMeleeD3DCompiler" -as [type])) {
    Add-Type -TypeDefinition $cs -Language CSharp
}

$root = (Get-Location).Path
foreach ($rel in $shaders) {
    $fxFull = Join-Path $root $rel
    if (-not (Test-Path $fxFull)) {
        throw "Shader source not found: $fxFull"
    }
    $fxbFull = [System.IO.Path]::ChangeExtension($fxFull, ".fxb")
    Write-Host "[CompileMeleeShaders] Compiling $rel -> $([System.IO.Path]::GetFileName($fxbFull)) ..." -ForegroundColor Cyan
    [HelluviaMeleeD3DCompiler]::CompileFxToFxb($fxFull, $fxbFull)
    $size = (Get-Item $fxbFull).Length
    Write-Host "[CompileMeleeShaders] OK ($size bytes): $fxbFull" -ForegroundColor Green
}

Write-Host "[CompileMeleeShaders] All melee shaders compiled successfully!" -ForegroundColor Green
