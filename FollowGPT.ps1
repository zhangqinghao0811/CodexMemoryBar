param([ValidateSet("Install","Status","Remove")][string]$Action="Status")
$ErrorActionPreference="Stop"
$name="CodexMemoryBar"
$exe=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot "MemoryBar.exe"))
$identity=[Security.Principal.WindowsIdentity]::GetCurrent()
$sid=$identity.User.Value
$channel="Microsoft-Windows-AppModel-Runtime/Admin"
$appId="OpenAI.Codex_2p2nqsd0c76g0!App"
$xpath="*[System[EventID=201] and EventData[Data[@Name='ApplicationName']='$appId']]"
$existing=Get-ScheduledTask -TaskPath "\" -TaskName $name -ErrorAction SilentlyContinue
if($Action -eq "Status"){
    if(!$existing) { "Not installed";return }
    $existing | Select-Object TaskName,State,@{n="Executable";e={$_.Actions[0].Execute}},@{n="Subscription";e={$_.Triggers[0].Subscription}}
    return
}
if($existing -and ($existing.Actions.Count -ne 1 -or $existing.Actions[0].Execute -ne $exe)){
    throw "A task with this name already points elsewhere. Refusing to overwrite it."
}
if($Action -eq "Remove"){
    if($existing){Unregister-ScheduledTask -TaskPath "\" -TaskName $name -Confirm:$false}
    return
}
if(!(Test-Path -LiteralPath $exe -PathType Leaf)){throw "Build MemoryBar.exe first."}
if(!(Get-WinEvent -ListLog $channel).IsEnabled){throw "Package activation logging is unavailable."}
$subscription=[Security.SecurityElement]::Escape("<QueryList><Query Id='0' Path='$channel'><Select Path='$channel'>$xpath</Select></Query></QueryList>")
$cmd=[Security.SecurityElement]::Escape($exe)
$xml=@"
<Task version="1.4" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
  <RegistrationInfo><Description>Start the Codex memory controls only when the installed ChatGPT desktop app is activated.</Description></RegistrationInfo>
  <Triggers><EventTrigger><Enabled>true</Enabled><Subscription>$subscription</Subscription></EventTrigger></Triggers>
  <Principals><Principal id="User"><UserId>$sid</UserId><LogonType>InteractiveToken</LogonType><RunLevel>LeastPrivilege</RunLevel></Principal></Principals>
  <Settings>
    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
    <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>
  </Settings>
  <Actions Context="User"><Exec><Command>$cmd</Command></Exec></Actions>
</Task>
"@
Register-ScheduledTask -TaskPath "\" -TaskName $name -Xml $xml -Force | Select-Object TaskName,State
