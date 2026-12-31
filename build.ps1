param([switch]$Probe, [switch]$Test)
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $fw = "$env:SystemRoot\Microsoft.NET\Framework64\v4.0.30319"
    $sdk = Get-ChildItem "$env:ProgramFiles\dotnet\sdk" -Directory | Where-Object { Test-Path "$($_.FullName)\Roslyn\bincore\csc.dll" } | Sort-Object { [version]($_.Name.Split('-')[0]) } -Descending | Select-Object -First 1
    if (!$sdk) { throw "Missing .NET SDK" }
    $compiler = Join-Path $sdk.FullName 'Roslyn\bincore\csc.dll'
    New-Item -ItemType Directory -Force -Path build | Out-Null
    if (!(Test-Path 'build/UIAutomationClient.dll')) {
        $tool = "${env:ProgramFiles(x86)}\Microsoft SDKs\Windows\v10.0A\bin\NETFX 4.8 Tools\x64\TlbImp.exe"
        & $tool "$env:SystemRoot/System32/UIAutomationCore.dll" /out:build/UIAutomationClient.dll /namespace:UIAutomationClient /silent
        if ($LASTEXITCODE) { throw "TlbImp failed" }
    }
    $refs = @('mscorlib','System','System.Core','System.Drawing','System.Windows.Forms','WPF/WindowsBase','WPF/PresentationFramework','WPF/PresentationCore','System.Xaml') | ForEach-Object { "/r:$fw/$_.dll" }
    $opts = @('/nologo','/noconfig','/nostdlib','/langversion:latest','/utf8output','/codepage:65001','/platform:x64','/optimize+','/link:build/UIAutomationClient.dll','Bridge.cs','Settings.cs','History.cs')
    if ($Probe) { $opts += @('/target:exe','/out:build/Probe.exe','Probe.cs') }
    elseif ($Test) { $opts += @('/target:exe','/out:build/Tests.exe','Tests.cs','/main:Tests','Bar.cs') }
    else { $opts += @('/target:winexe','/out:MemoryBar.exe','Bar.cs') }
    & dotnet $compiler @refs @opts
    if ($LASTEXITCODE) { throw "Compilation failed" }
} finally { Pop-Location }
