param([string]$Compiler="ISCC.exe")
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
function Assert-Build { if($LASTEXITCODE -ne 0){throw "Build failed ($LASTEXITCODE)"} }
dotnet build src -c Debug
Assert-Build
dotnet publish src -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -o src/bin/portable
Assert-Build
Copy-Item src/bin/portable/Lunos.exe ../Lunos.exe -Force
& ./tests/Check.ps1
& $Compiler installer/Lunos.iss
Assert-Build
