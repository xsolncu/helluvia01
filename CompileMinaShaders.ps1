param(
    [string[]]$Targets = @(
        "Content\Effects\MinaGargantuaBlackHole.fx",
        "Content\Effects\ScreenTiltVortex.fx",
        "Content\Effects\MinaCosmicPlanet.fx"
    )
)

$ErrorActionPreference = "Stop"

Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;

public static class D3DCompilerHelper
{
    [ComImport, Guid("8BA5FB08-5195-40e2-AC58-0D989C3A0102"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ID3DBlob
    {
        [PreserveSig] IntPtr GetBufferPointer();
        [PreserveSig] UIntPtr GetBufferSize();
    }

    [DllImport("d3dcompiler_47.dll", CharSet = CharSet.Ansi, ExactSpelling = true, SetLastError = false)]
    public static extern int D3DCompile(
        [MarshalAs(UnmanagedType.LPStr)] string srcData,
        UIntPtr srcDataSize,
        [MarshalAs(UnmanagedType.LPStr)] string sourceName,
        IntPtr defines,
        IntPtr include,
        [MarshalAs(UnmanagedType.LPStr)] string entryPoint,
        [MarshalAs(UnmanagedType.LPStr)] string target,
        uint flags1,
        uint flags2,
        out ID3DBlob code,
        out ID3DBlob errorMsgs
    );

    public static byte[] CompileEffect(string sourceCode, string sourceName)
    {
        ID3DBlob codeBlob;
        ID3DBlob errBlob;
        int hr = D3DCompile(
            sourceCode,
            (UIntPtr)System.Text.Encoding.UTF8.GetByteCount(sourceCode),
            sourceName,
            IntPtr.Zero,
            IntPtr.Zero,
            null,
            "fx_2_0",
            0,
            0,
            out codeBlob,
            out errBlob
        );

        if (hr != 0)
        {
            string err = "Unknown D3DCompile error (HR=0x" + hr.ToString("X8") + ")";
            if (errBlob != null)
            {
                IntPtr ptr = errBlob.GetBufferPointer();
                int len = (int)errBlob.GetBufferSize();
                if (ptr != IntPtr.Zero && len > 0)
                    err = Marshal.PtrToStringAnsi(ptr, len);
                Marshal.ReleaseComObject(errBlob);
            }
            if (codeBlob != null) Marshal.ReleaseComObject(codeBlob);
            throw new Exception(err);
        }

        if (errBlob != null) Marshal.ReleaseComObject(errBlob);
        IntPtr dataPtr = codeBlob.GetBufferPointer();
        int dataLen = (int)codeBlob.GetBufferSize();
        byte[] result = new byte[dataLen];
        Marshal.Copy(dataPtr, result, 0, dataLen);
        Marshal.ReleaseComObject(codeBlob);
        return result;
    }
}
"@

foreach ($fxRel in $Targets) {
    if (-not (Test-Path $fxRel)) {
        Write-Host "[SKIP] Not found: $fxRel" -ForegroundColor Yellow
        continue
    }
    $fullIn = (Resolve-Path $fxRel).Path
    $fullOut = [System.IO.Path]::ChangeExtension($fullIn, ".fxb")
    $src = [System.IO.File]::ReadAllText($fullIn, [System.Text.Encoding]::UTF8)
    $bytes = [D3DCompilerHelper]::CompileEffect($src, $fxRel)
    [System.IO.File]::WriteAllBytes($fullOut, $bytes)
    Write-Host "[OK] Compiled $fxRel -> $([System.IO.Path]::GetFileName($fullOut)) ($($bytes.Length) bytes)" -ForegroundColor Green
}
