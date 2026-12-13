$ErrorActionPreference = 'Stop'
if (!$env:BLENDER_EXE) { $env:BLENDER_EXE = 'C:/Program Files/Blender Foundation/Blender 5.3/blender.exe' }
if (!$env:UNITY_EXE) { $env:UNITY_EXE = 'C:/Program Files/Unity/Hub/Editor/6000.6.3f1/Editor/Unity.exe' }
$pythonExe = Join-Path $env:USERPROFILE '.cache/codex-runtimes/codex-primary-runtime/dependencies/python/python.exe'
foreach ($tool in @($env:BLENDER_EXE,$env:UNITY_EXE,$pythonExe)) {
    if (!(Test-Path -LiteralPath $tool)) { throw "Missing executable $tool" }
}
Push-Location (Join-Path $PSScriptRoot '../..')
try {
    & $pythonExe Tools/Verify/ref_metrics.py
    if ($LASTEXITCODE) { throw 'Reference measurement failed' }
    & $env:BLENDER_EXE --background --factory-startup --python-exit-code 1 --python Tools/Blender/build_hallway_kit.py -- --out Assets/Art/Environment/Hallway
    if ($LASTEXITCODE) { throw 'Kit export failed' }
    & $env:BLENDER_EXE --background --factory-startup --python-exit-code 1 --python Tools/Blender/build_test_scene.py
    if ($LASTEXITCODE) { throw 'FBX verification or render failed' }
    & $pythonExe Tools/Verify/compare.py Verify/phase_1.png --phase 1
    if ($LASTEXITCODE) { throw 'Image comparison failed' }
} finally {
    Pop-Location
}
