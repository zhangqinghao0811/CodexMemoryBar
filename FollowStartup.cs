using System;
using System.IO;
using System.Security.Principal;
using System.Reflection;
using Scheduler;

// The task itself is the preference. Missing = first launch, disabled = explicit opt-out.
// Treat unavailable or unrelated tasks as errors, never as permission to replace them.
internal sealed class FollowStartup
{
    const string Name="CodexMemoryBar";
    const string Log="Microsoft-Windows-AppModel-Runtime/Admin";
    const string Client="OpenAI.Codex_2p2nqsd0c76g0!App";
    const string Subscription="<QueryList><Query Id='0' Path='"+Log+"'><Select Path='"+Log+
        "'>*[System[EventID=201] and EventData[Data[@Name='ApplicationName']='"+Client+"']]</Select></Query></QueryList>";
    const _TASK_LOGON_TYPE Interactive=_TASK_LOGON_TYPE.TASK_LOGON_INTERACTIVE_TOKEN;
    const _TASK_RUNLEVEL Limited=_TASK_RUNLEVEL.TASK_RUNLEVEL_LUA;
    readonly ITaskService service;
    readonly ITaskFolder root;
    readonly string name,exe,sid;
    internal FollowStartup(string taskName=Name,string path=null){
        name=taskName;
        exe=Path.GetFullPath(path??Assembly.GetEntryAssembly().Location);
        using var identity=WindowsIdentity.GetCurrent();
        sid=identity.User.Value;
        service=new Scheduler.TaskScheduler();
        service.Connect();
        root=service.GetFolder(@"\");
    }
    bool IsCurrentUser(string value){
        if(value==sid)return true;
        // The COM API may resolve the stored SID to a local or domain account name.
        return new NTAccount(value).Translate(typeof(SecurityIdentifier)).Value==sid;
    }
    IRegisteredTask Find(){
        IRegisteredTask task;
        try {task=root.GetTask(name);}
        catch(Exception e) when(e.HResult==unchecked((int)0x80070002)){return null;}
        var definition=task.Definition;
        var principal=definition.Principal;
        if (definition.Actions.Count!=1 || !(definition.Actions[1] is IExecAction action) ||
            !string.Equals(action.Path,exe,StringComparison.OrdinalIgnoreCase) ||
            !string.IsNullOrWhiteSpace(action.Arguments) ||
            definition.Triggers.Count!=1 || !(definition.Triggers[1] is IEventTrigger trigger) ||
            !trigger.Enabled || trigger.Subscription!=Subscription || principal.LogonType!=Interactive ||
            principal.RunLevel!=Limited || !IsCurrentUser(principal.UserId))
            throw new InvalidOperationException("Incompatible task: "+name);
        return task;
    }
    internal bool Enabled=>Find()?.Enabled==true;
    internal bool EnsureFirstRun(){
        if(Find()!=null)return false;
        var definition=service.NewTask(0);
        definition.RegistrationInfo.Description="Start the Codex memory controls only when the installed ChatGPT desktop app is activated.";
        definition.Principal.UserId=sid;
        definition.Principal.LogonType=Interactive;
        definition.Principal.RunLevel=Limited;
        var options=definition.Settings;
        options.MultipleInstances=_TASK_INSTANCES_POLICY.TASK_INSTANCES_IGNORE_NEW;
        options.DisallowStartIfOnBatteries=false;
        options.StopIfGoingOnBatteries=false;
        options.ExecutionTimeLimit="PT0S";
        options.Enabled=true;
        var trigger=(IEventTrigger)definition.Triggers.Create(_TASK_TRIGGER_TYPE2.TASK_TRIGGER_EVENT);
        trigger.Subscription=Subscription;
        trigger.Enabled=true;
        var action=(IExecAction)definition.Actions.Create(_TASK_ACTION_TYPE.TASK_ACTION_EXEC);
        action.Path=exe;
        root.RegisterTaskDefinition(name,definition,(int)_TASK_CREATION.TASK_CREATE,sid,null,Interactive);
        if(!Enabled)throw new InvalidOperationException("The startup task could not be verified.");
        return true;
    }
    internal bool Set(bool enabled){
        var task=Find();
        if(task==null){
            if(enabled)EnsureFirstRun();
        }else if(task.Enabled!=enabled)task.Enabled=enabled;
        return Enabled==enabled;
    }
    internal static bool? Read(){
        try{return new FollowStartup().Enabled;}
        catch(Exception){return null;}
    }
}
