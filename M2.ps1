param([ValidateSet("Build","Prepare","EditMode","PlayMode","Install")][string]$Action="Build",
      [switch]$Preview, [string]$Serial)
$ErrorActionPreference = "Stop"
Set-Location $PSScriptRoot
$editor = "C:\Program Files\Unity\Hub\Editor\6000.7.0f1\Editor"
$apk = "Builds\Android\RealityStrike-M2-LAN.apk"
if ($Action -eq "Install") {
    $adb = "$editor\Data\PlaybackEngines\AndroidPlayer\SDK\platform-tools\adb.exe"
    if (!(Test-Path $apk)) { throw "Build the APK first." }
    & $adb devices -l
    $device = @()
    if ($Serial) { $device = @("-s",$Serial) }
    if ((& $adb @device get-state) -ne "device") { throw "Authorize USB debugging and select a phone with -Serial." }
    & $adb @device install -r $apk
    if ($LASTEXITCODE) { throw "APK installation failed." }
    & $adb @device shell am start -W -n com.hksut.realitystrike/com.unity3d.player.UnityPlayerGameActivity
    if ($LASTEXITCODE) { throw "Launch failed." }
    return
}
if (Test-Path Temp/UnityLockfile) {
    try {
        $lock = [IO.File]::Open((Resolve-Path Temp/UnityLockfile),"Open","ReadWrite","None")
        $lock.Close()
    } catch { throw "Close the Unity Editor before running M2." }
}
New-Item -ItemType Directory -Force Logs | Out-Null
$log = "Logs/M2-$Action.log"
$flags = "-batchmode -nographics -projectPath `"$PSScriptRoot`" -buildTarget Android -logFile $log"
if ($Preview -and $Action -eq "PlayMode") {
    $flags = $flags.Replace("-nographics","-force-d3d11 -trainingPreview")
}
$test = $Action -in "EditMode","PlayMode"
if ($test) {
    $result = "Logs/$Action-$([guid]::NewGuid()).xml"
    $assemblies = "RealityStrike.$Action"
    if ($Action -eq "EditMode") { $assemblies += ";RealityStrike.TrainingRules.Tests" }
    $flags += " -runTests -testPlatform $Action -assemblyNames $assemblies -testResults $result"
} else {
    $flags += " -quit -executeMethod RealityStrike.Editor.M1.$Action"
}
$process = Start-Process "$editor\Unity.exe" -ArgumentList $flags -PassThru -WindowStyle Hidden
$process.WaitForExit()
Get-Content $log -Tail 12 | ForEach-Object { $_.Substring(0, [Math]::Min(250, $_.Length)) }
if ($process.ExitCode) { throw "Unity exited with code $($process.ExitCode). See $log" }
if ($test) {
    $run = ([xml](Get-Content $result -Raw)).'test-run'
    Write-Output "$($run.passed) passed, $($run.failed) failed. See $result"
    if ($run.result -ne "Passed" -or [int]$run.passed -lt 1) { throw "Test failure or no tests." }
}
if ($Action -eq "Build") { Get-Item $apk }
