param([Parameter(Mandatory)][string]$SourceRoot,
      [Parameter(Mandatory)][string]$Editor)
$ErrorActionPreference = 'Stop'
$runtime = Join-Path (Resolve-Path $SourceRoot) 'Assets/Talo Game Services/Talo/Runtime'
$fixture = Join-Path $env:TEMP ('PludiContinuity-' + [guid]::NewGuid().ToString('N'))
foreach ($mode in 'original', 'fixed') {
    $project = Join-Path $fixture $mode
    $assets = Join-Path $project 'Assets/Editor'
    New-Item -ItemType Directory -Force $assets, "$project/Packages", "$project/ProjectSettings" | Out-Null
    Set-Content "$project/ProjectSettings/ProjectVersion.txt" 'm_EditorVersion: 6000.3.16f1'
    Set-Content "$project/Packages/manifest.json" '{"dependencies":{"com.unity.modules.unitywebrequest":"1.0.0","com.unity.modules.jsonserialize":"1.0.0"}}'
    Copy-Item "$PSScriptRoot/Probe.cs" $assets
    foreach ($name in 'BaseAPI','ContinuityAPI','ContinuityManager','HttpHeader','RequestException','ErrorResponse','ContinuityReplayException','RequestBodyEncoder','PlayerAuthException') {
        $source = Get-ChildItem $runtime -Recurse -Filter "$name.cs"
        Copy-Item -LiteralPath $source.FullName -Destination $assets
    }
    $base = Join-Path $assets 'BaseAPI.cs'
    if ($mode -eq 'original') {
        $lines = git -C $SourceRoot show '99e23e426afe8fafcd1c9263eaaf100af0231bd7:Assets/Talo Game Services/Talo/Runtime/APIs/BaseAPI.cs'
        if ($LASTEXITCODE) { throw 'Required reference commit unavailable' }
        Set-Content $base $lines
    } else {
        Copy-Item "$PSScriptRoot/../BaseAPI.cs" $base -Force
    }
    $log = Join-Path $fixture "$mode.log"
    $arguments = @('-batchmode','-nographics','-projectPath',('"' + $project + '"'),'-executeMethod','Probe.Run','-logFile',('"' + $log + '"'))
    if ($mode -eq 'fixed') { $arguments += '-expectFixed' }
    $run = Start-Process -FilePath $Editor -WorkingDirectory $project -ArgumentList $arguments -WindowStyle Hidden -PassThru
    if (!$run.WaitForExit(300000)) { $run.Kill(); throw "Unity timeout. See $log" }
    $checks = @(Select-String -LiteralPath $log -Pattern '^PROBE PASS')
    $checks.Line
    if ($run.ExitCode -ne 0 -or $checks.Count -ne 2) { throw "Unity verification failed. See $log" }
}

