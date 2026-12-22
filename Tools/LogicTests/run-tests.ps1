# Compiles the pure combat core + test harness with the .NET Framework C# compiler that ships with Windows
# (no Unity or .NET SDK needed) and runs it. Exit code 0 = all tests passed.
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$core = Join-Path $root '..\..\Assets\Game\Scripts\Core'
$bin = Join-Path $root 'bin'
New-Item -ItemType Directory -Force $bin | Out-Null

$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe' }

$sources = @(Get-ChildItem $core -Filter *.cs | ForEach-Object { $_.FullName }) + (Join-Path $root 'LogicTests.cs')
& $csc /nologo /langversion:5 /target:exe /out:"$bin\LogicTests.exe" $sources
if ($LASTEXITCODE -ne 0) { Write-Error 'Compilation failed'; exit 1 }

& "$bin\LogicTests.exe"
exit $LASTEXITCODE
