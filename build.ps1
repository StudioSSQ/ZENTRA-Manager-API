param(
    [switch]$Test,
    [switch]$Run
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$src = Join-Path $root 'src'
$app = Join-Path $root 'app'
$runtime = Join-Path $root 'runtime\router'
$out = Join-Path $app 'ZentraManagerAPI.exe'
$routerOut = Join-Path $app 'router\zentra-router.exe'
$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { throw "csc.exe nao encontrado: $csc" }

Get-Process -Name 'ZentraManagerAPI' -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 400
New-Item -ItemType Directory -Force $app, (Join-Path $app 'router'), (Join-Path $app 'terms'), (Join-Path $app 'assets') | Out-Null
Copy-Item (Join-Path $src 'terms\*.txt') (Join-Path $app 'terms') -Force
Copy-Item (Join-Path $runtime '*') (Join-Path $app 'router') -Force
if (-not (Test-Path (Join-Path $app 'update.json'))) {
    [System.IO.File]::WriteAllText((Join-Path $app 'update.json'), "{`"manifest_url`":`"`"}`r`n", (New-Object System.Text.UTF8Encoding($false)))
}

if (Test-Path $out) { Remove-Item $out -Force }
if (Test-Path $routerOut) { Remove-Item $routerOut -Force }
$files = Get-ChildItem -Path $src -Filter '*.cs' -File | ForEach-Object { $_.FullName }
& $csc /nologo /target:winexe /optimize+ /platform:anycpu /codepage:65001 `
    /win32icon:"$app\assets\zentra.ico" `
    /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll `
    /r:System.Web.Extensions.dll /r:Microsoft.CSharp.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll /r:System.Management.dll `
    "/out:$out" $files 2>&1 | Out-String | Write-Host
if ($LASTEXITCODE -ne 0 -or -not (Test-Path $out)) { throw "Falha ao compilar $out" }

& $csc /nologo /target:winexe /optimize+ /platform:anycpu /codepage:65001 `
    /r:System.dll /r:System.Core.dll /r:System.Management.dll /r:System.Web.Extensions.dll `
    "/out:$routerOut" (Join-Path $src 'router\ZentraRouter.cs') 2>&1 | Out-String | Write-Host
if ($LASTEXITCODE -ne 0 -or -not (Test-Path $routerOut)) { throw "Falha ao compilar $routerOut" }

$f = Get-Item $out
"OK: $($f.FullName) ($([math]::Round($f.Length/1KB,1)) KB, versao $($f.VersionInfo.FileVersion))"

if ($Test) {
    $testHome = Join-Path $root 'tests\artifacts\selftest-home'
    if (Test-Path $testHome) { Remove-Item $testHome -Recurse -Force }
    New-Item -ItemType Directory -Force $testHome | Out-Null
    $oldHome = [Environment]::GetEnvironmentVariable('ZENTRA_HOME', 'Process')
    try {
        [Environment]::SetEnvironmentVariable('ZENTRA_HOME', $testHome, 'Process')
        $testProcess = Start-Process $out -ArgumentList '--selftest' -WorkingDirectory $app -WindowStyle Hidden -Wait -PassThru
        $testExit = $testProcess.ExitCode
    } finally {
        [Environment]::SetEnvironmentVariable('ZENTRA_HOME', $oldHome, 'Process')
    }
    $result = Join-Path $testHome 'selftest.txt'
    if (Test-Path $result) { Get-Content $result -Encoding UTF8 }
    if ($testExit -ne 0) { throw "Autoteste falhou com codigo $testExit" }
    $accessScript = Join-Path $root 'tests\router-access.ps1'
    if (-not (Test-Path $accessScript)) { throw "Teste de acesso ausente: $accessScript" }
    & powershell.exe -NoProfile -ExecutionPolicy Bypass -File $accessScript
    if ($LASTEXITCODE -ne 0) { throw "Teste de acesso ao roteador falhou com codigo $LASTEXITCODE" }
    $chainsScript = Join-Path $root 'tests\router-chains.ps1'
    if (-not (Test-Path $chainsScript)) { throw "Teste de cadeias ausente: $chainsScript" }
    & powershell.exe -NoProfile -ExecutionPolicy Bypass -File $chainsScript
    if ($LASTEXITCODE -ne 0) { throw "Teste de cadeias do roteador falhou com codigo $LASTEXITCODE" }
}

if ($Run) { Start-Process $out -WorkingDirectory $app }
