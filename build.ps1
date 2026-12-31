param([switch]$Probe, [switch]$Test, [switch]$TrayTest, [switch]$Candidate)
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $fw = "$env:SystemRoot\Microsoft.NET\Framework64\v4.0.30319"
    $sdk = Get-ChildItem "$env:ProgramFiles\dotnet\sdk" -Directory | Where-Object { Test-Path "$($_.FullName)\Roslyn\bincore\csc.dll" } | Sort-Object { [version]($_.Name.Split('-')[0]) } -Descending | Select-Object -First 1
    if (!$sdk) { throw "Missing .NET SDK" }
    $compiler = Join-Path $sdk.FullName 'Roslyn\bincore\csc.dll'
    New-Item -ItemType Directory -Force -Path build | Out-Null
    $tool = "${env:ProgramFiles(x86)}\Microsoft SDKs\Windows\v10.0A\bin\NETFX 4.8 Tools\x64\TlbImp.exe"
    if (!(Test-Path 'build/UIAutomationClient.dll')) {
        & $tool "$env:SystemRoot/System32/UIAutomationCore.dll" /out:build/UIAutomationClient.dll /namespace:UIAutomationClient /silent
        if ($LASTEXITCODE) { throw "TlbImp failed" }
    }
    if (!(Test-Path 'build/Scheduler.dll')) {
        & $tool "$env:SystemRoot/System32/taskschd.dll" /out:build/Scheduler.dll /namespace:Scheduler /silent
        if ($LASTEXITCODE) { throw "Task Scheduler interop build failed" }
    }
    $refs = @('mscorlib','System','System.Core','System.Drawing','System.Windows.Forms','WPF/WindowsBase','WPF/PresentationFramework','WPF/PresentationCore','System.Xaml','System.Web.Extensions') | ForEach-Object { "/r:$fw/$_.dll" }
    $opts = @('/nologo','/noconfig','/nostdlib','/langversion:latest','/utf8output','/codepage:65001','/platform:x64','/optimize+','/link:build/UIAutomationClient.dll','Bridge.cs','Settings.cs','History.cs','TrayLook.cs','TrayMenu.cs')
    $opts += @('TrayStrings.cs','/resource:TrayStrings.txt,TrayStrings.txt')
    $opts += @('ComposerStrings.cs','/resource:ComposerStrings.txt,ComposerStrings.txt','/resource:NativeNames.txt,NativeNames.txt')
    $opts += @('FollowStartup.cs','/link:build/Scheduler.dll','QuietFrame.cs')
    if ($Probe) { $opts += @('/target:exe','/out:build/Probe.exe','Probe.cs') }
    elseif ($Test) { $opts += @('/target:exe','/out:build/Tests.exe','Tests.cs','CoverTests.cs','ComposerTests.cs','/main:Tests','Bar.cs','ComposerLayout.cs') }
    elseif ($TrayTest) { $opts += @('/target:exe','/out:build/TrayTests.exe','TrayTests.cs') }
    else {
        $output = if ($Candidate) { 'build/MemoryBar.exe' } else { 'MemoryBar.exe' }
        $opts += @('/target:winexe',"/out:$output",'Bar.cs','ComposerLayout.cs','AssemblyInfo.cs','/resource:LICENSE,LICENSE')
    }
    & dotnet $compiler @refs @opts
    if ($LASTEXITCODE) { throw "Compilation failed" }
} finally { Pop-Location }
