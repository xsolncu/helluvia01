"""Compile the actual wand engine, preview and wire in a scratch console project."""
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]
WAND = ROOT / 'Content/Mechanics/TinkerWands'
PERKS = ROOT / 'Content/Mechanics/Perks'
with tempfile.TemporaryDirectory(prefix='wand-pacts-') as temporary:
    work = Path(temporary)
    sources = [HERE / 'Cases.cs', HERE / 'PactHostStubs.cs', HERE / 'StressChecks.cs',
               PERKS / 'PerkStatPipeline.cs', PERKS / 'PactSealPlayer.cs', PERKS / 'WandSynergy/WandPacts.cs',
               WAND / 'Engine/WandCastEngine.cs', WAND / 'Engine/WandGearStats.cs', WAND / 'Projectiles/WandShotWire.cs',
               *(WAND / 'Data').glob('*.cs'),
               *(ROOT / 'Content/UI' / f'WandPreview{name}.cs' for name in ('Timeline', 'Playback', 'Layout'))]
    for source in sources:
        shutil.copy(source, work)
    csproj = work / 'Checks.csproj'
    csproj.write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup>'
                      '<TargetFramework>net8.0</TargetFramework><OutputType>Exe</OutputType></PropertyGroup></Project>')
    raise SystemExit(subprocess.call(
        ['dotnet', 'run', '--configuration', 'Release', '--project', str(csproj), '--', *sys.argv[1:]], cwd=work))
