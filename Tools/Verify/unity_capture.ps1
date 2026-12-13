param([string]$Project = (Resolve-Path "$PSScriptRoot/../.."), [switch]$Rebuild)
$ErrorActionPreference = 'Stop'
$editor = $env:UNITY_EXE
if (-not $editor) {
    $version = ((Get-Content "$Project/ProjectSettings/ProjectVersion.txt" -TotalCount 1) -split ' ')[1]
    $editor = "C:/Program Files/Unity/Hub/Editor/$version/Editor/Unity.exe"
}
$method = if ($Rebuild) { 'StillHere.EditorTools.CaptureTools.BuildAndCapture' } else { 'StillHere.EditorTools.CaptureTools.CaptureReferenceStill' }
New-Item -ItemType Directory -Force "$Project/Verify" | Out-Null
$log = "$Project/Verify/unity_capture.log"
$started = Get-Date
& $editor -batchmode -projectPath $Project -executeMethod $method -quit -logFile $log | Out-Null
if ($LASTEXITCODE -ne 0) { throw "Unity capture failed. See $log" }
$capture = Get-Item "$Project/Verify/phase_5.png", "$Project/Verify/phase_4.png", "$Project/Verify/phase_3.png", "$Project/Verify/phase_2.png" -ErrorAction SilentlyContinue |
    Where-Object LastWriteTime -GE $started | Sort-Object LastWriteTime -Descending | Select-Object -First 1
if (-not $capture) { throw "Unity completed without writing a fresh hallway capture. See $log" }
$capture
