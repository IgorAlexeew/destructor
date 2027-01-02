# Run the real embedded client with an isolated WebView profile and the local fixture.
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$start = Join-Path $root 'tests/Destructor.Fixture/bin/Release/net10.0/Destructor.Fixture.dll'
$smoke = Join-Path $root 'tests/Destructor.Windows.Smoke/bin/Release/net10.0-windows10.0.17763.0/win-x64/Destructor.Windows.Smoke.exe'
if (!(Test-Path -LiteralPath $start) -or !(Test-Path -LiteralPath $smoke)) {
    throw 'Build the solution in Release before starting Windows checks.'
}
$env:DESTRUCTOR_TEST_STOP = Join-Path ([System.IO.Path]::GetTempPath()) "destructor-stop-$([guid]::NewGuid())"
$server = Start-Process -FilePath dotnet.exe -ArgumentList ('"' + $start + '" --alternate-accounts') -PassThru -WindowStyle Hidden
try {
    for ($i = 0; $i -lt 60; $i++) {
        if ($server.HasExited) { throw 'Fixture did not start. Check that port 54176 is free.' }
        try {
            $health = Invoke-RestMethod 'http://127.0.0.1:54176/health' -TimeoutSec 2
            if ($health.status -eq 'ok') { break }
        } catch { Start-Sleep -Milliseconds 250 }
    }
    if ($server.HasExited -or $health.status -ne 'ok') { throw 'Fixture health check failed.' }
    & $smoke @args
    if ($LASTEXITCODE -ne 0) { throw 'Windows client check failed.' }
} finally {
    [System.IO.File]::WriteAllText($env:DESTRUCTOR_TEST_STOP, 'stop')
    if (!$server.WaitForExit(8000)) { $server.Kill() }
    [System.IO.File]::Delete($env:DESTRUCTOR_TEST_STOP)
    Remove-Item -LiteralPath Env:DESTRUCTOR_TEST_STOP
}
