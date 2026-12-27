param([switch]$Test)
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $fx = Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319'
    $compiler = Join-Path $fx 'csc.exe'
    if (!(Test-Path $compiler)) { throw 'Install .NET Framework 4.8 on Windows x64.' }
    New-Item -ItemType Directory -Path dist -Force | Out-Null
    $refs = @('/r:System.Web.Extensions.dll', '/r:System.Xaml.dll', '/r:System.Security.dll')
    foreach ($assembly in 'WindowsBase','PresentationCore','PresentationFramework','UIAutomationClient','UIAutomationTypes') {
        $refs += "/r:$fx\WPF\$assembly.dll"
    }
    $files = (Get-ChildItem src -Filter '*.cs' -File).FullName
    $flags = @('/nologo','/codepage:65001','/optimize+','/platform:x64')
    & $compiler @flags @refs /target:winexe /out:dist\CheckToken.exe @files
    if ($LASTEXITCODE) { throw 'Build failed.' }
    if ($Test) {
        & $compiler @flags @refs /target:exe /main:SmokeTest /out:dist\SmokeTest.exe @files tests\SmokeTest.cs
        if ($LASTEXITCODE) { throw 'Test build failed.' }
        & .\dist\SmokeTest.exe
        if ($LASTEXITCODE) { throw 'Smoke test failed.' }
    }
    $sha = [Security.Cryptography.SHA256]::Create()
    $stream = [IO.File]::OpenRead((Resolve-Path 'dist\CheckToken.exe').Path)
    try {
        'SHA256 ' + [BitConverter]::ToString($sha.ComputeHash($stream)).Replace('-', '')
    } finally {
        $stream.Dispose()
        $sha.Dispose()
    }
} finally {
    Pop-Location
}
