param([ValidateSet("Build","Prepare","EditMode","PlayMode","Install")][string]$Action="Build")
$ErrorActionPreference = "Stop"
Set-Location $PSScriptRoot
$editor = "C:\Program Files\Unity\Hub\Editor\6000.7.0f1\Editor"
$apk = "Builds\Android\RealityStrike-dev.apk"
if ($Action -eq "Install") {
    $adb = "$editor\Data\PlaybackEngines\AndroidPlayer\SDK\platform-tools\adb.exe"
    if (!(Test-Path $apk)) { throw "Build the APK first." }
    & $adb devices -l
    if ((& $adb get-state) -ne "device") { throw "Connect one unlocked, authorized USB device." }
    & $adb install -r $apk
    if ($LASTEXITCODE) { throw "APK installation failed." }
    & $adb shell monkey -p com.hksut.realitystrike -c android.intent.category.LAUNCHER 1
    if ($LASTEXITCODE) { throw "Launch failed." }
    return
}
if (Test-Path Temp/UnityLockfile) {
    try {
        $lock = [IO.File]::Open((Resolve-Path Temp/UnityLockfile),"Open","ReadWrite","None")
        $lock.Close()
    } catch { throw "Close the Unity Editor before running M0." }
}
New-Item -ItemType Directory -Force Logs | Out-Null
$log = "Logs/M0-$Action.log"
$flags = "-batchmode -nographics -projectPath `"$PSScriptRoot`" -buildTarget Android -logFile $log"
$test = $Action -in "EditMode","PlayMode"
if ($test) {
    $result = "Logs/$Action-$([guid]::NewGuid()).xml"
    $flags += " -runTests -testPlatform $Action -assemblyNames RealityStrike.$Action -testResults $result"
} else {
    $flags += " -quit -executeMethod RealityStrike.Editor.M0.$Action"
}
$process = Start-Process "$editor\Unity.exe" -ArgumentList $flags -PassThru -WindowStyle Hidden
$process.WaitForExit()
Get-Content $log -Tail 12
if ($process.ExitCode) { throw "Unity exited with code $($process.ExitCode). See $log" }
if ($test) {
    $run = ([xml](Get-Content $result -Raw)).'test-run'
    Write-Output "$($run.passed) passed, $($run.failed) failed. See $result"
    if ($run.result -ne "Passed" -or [int]$run.passed -lt 1) { throw "Test failure or no tests." }
}
if ($Action -eq "Build") { Get-Item $apk }
