$out=Join-Path $PSScriptRoot "../src/bin/test-output"
$exe=Join-Path $PSScriptRoot "../../Lunos.exe"
$p=Start-Process -WindowStyle Hidden -FilePath $exe -Wait -PassThru -ArgumentList "--test `"$out`""
$report=Get-Content "$out/results.txt" -Raw
$report
if($p.ExitCode -ne 0 -or !$report.EndsWith('COMPLETE')){throw "Checks did not pass"}
