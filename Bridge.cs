using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UIAutomationClient;
using E = UIAutomationClient.IUIAutomationElement;

internal static class Win
{
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out int pid);
    [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr value);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out tagRECT rect);
    [DllImport("user32.dll")] public static extern uint GetDpiForWindow(IntPtr h);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern bool PostMessage(IntPtr h,int msg,IntPtr w,IntPtr l);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    public static bool Modified() => GetAsyncKeyState(16)<0 || GetAsyncKeyState(17)<0 || GetAsyncKeyState(18)<0 || GetAsyncKeyState(91)<0 || GetAsyncKeyState(92)<0;
    static bool IsClient(Process p) {
        try {
            if (p.ProcessName!="ChatGPT" && p.ProcessName!="Codex") return false;
            var path = p.MainModule.FileName;
            return path.StartsWith(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"WindowsApps\OpenAI.Codex_"),StringComparison.OrdinalIgnoreCase)
                && path.EndsWith(@"__2p2nqsd0c76g0\app\" + p.ProcessName + ".exe",StringComparison.OrdinalIgnoreCase);
        } catch { return false; }
    }
    public static bool IsCodex(IntPtr h)
    {
        if (h == IntPtr.Zero) return false;
        GetWindowThreadProcessId(h, out var pid);
        try {using var p=Process.GetProcessById(pid);return IsClient(p);} catch {return false;}
    }
    public static bool ClientRunning() {
        using var current=Process.GetCurrentProcess();
        int session=current.SessionId;
        bool found=false;
        foreach(var name in new[]{"ChatGPT","Codex"})
            foreach(var p in Process.GetProcessesByName(name))
                using(p)try{if(!found && p.SessionId==session && IsClient(p)) found=true;}catch(InvalidOperationException){}
        return found;
    }
}

internal readonly struct Pair
{
    public readonly bool Use,Generate;
    public Pair(bool use,bool generate) { Use=use; Generate=generate; }
    public bool this[int index] => index==0 ? Use : Generate;
    public override string ToString() => (Use?"ON":"OFF")+"/"+(Generate?"ON":"OFF");
    public static Pair Defaults() {
        try { return Settings.Read(); }
        catch(IOException) { return new Pair(true,true); }
        catch(UnauthorizedAccessException) {return new Pair(true,true);}
    }
    internal static Pair Parse(IEnumerable<string> lines) {
        bool use=true,gen=true,section=false;
        foreach(var l in lines){
            var line=l.Split('#')[0].Trim();
            if(line.StartsWith("[")){section=line=="[memories]";continue;}
            var match=Regex.Match(line, section?@"^(use_memories|generate_memories)\s*=\s*(true|false)$":@"^memories\.(use_memories|generate_memories)\s*=\s*(true|false)$");
            if(!match.Success) continue;
            if(match.Groups[1].Value=="use_memories")use=match.Groups[2].Value=="true";
            else gen=match.Groups[2].Value=="true";
        }
        return new Pair(use,gen);
    }
}

internal class MemoryDialog
{
    public E Use, Generate, Done;
    public E this[int i] => i==0?Use:Generate;
    public IUIAutomationTogglePattern Toggle(int i) => (IUIAutomationTogglePattern)(object)this[i].GetCurrentPattern(10015);
    public Pair Read() => new Pair(On(0),On(1));
    bool On(int i) {
        var state=Toggle(i).CurrentToggleState;
        if(state==ToggleState.ToggleState_Indeterminate)throw new Exception("记忆面板状态不明确");
        return state==ToggleState.ToggleState_On;
    }
}

internal sealed class Bridge
{
    internal sealed class DraftTooComplex : InvalidOperationException {
        internal DraftTooComplex():base("请在输入长文或富文本前设置记忆"){}
    }
    public readonly IUIAutomation Ui = new CUIAutomation8();
    public readonly IntPtr H;
    public readonly E Root;
    public Bridge(IntPtr h)
    {
        H=h;
        if(!Win.IsCodex(h)) throw new Exception("目标并非 Codex");
        Root=Ui.ElementFromHandle(h);
    }
    public E Parent(E e) => Ui.RawViewWalker.GetParentElement(e);
    public static string Id(E e) => string.Join(".",e.GetRuntimeId().Cast<int>());
    public bool Foreground => H==Win.GetForegroundWindow();
    public static bool Home(E body) => body?.CurrentClassName is string c && c.Contains("ComposerLayoutBody") && c.Contains("HomeDefaultSurface");
    public bool IsNew(E e) {
        if(e==null || !Home(Parent(e))) return false;
        for(int k=0;k<12 && e!=null;k++) {
            var c=e.CurrentClassName??"";
            if(c.Contains("group/home-composer-layout"))return true;
            if(c.Contains("thread-scroll-container"))return false;
            e=Parent(e);
        }
        return false;
    }
    public E Header(){
        var banner=Root.FindFirst(TreeScope.TreeScope_Descendants,Ui.CreatePropertyCondition(30101,"banner"));
        if(banner==null)return null;
        var buttons=banner.FindAll(TreeScope.TreeScope_Descendants,Ui.CreatePropertyCondition(30003,50000));
        for(int i=0;i<buttons.Length;i++) {
            var el=buttons.GetElement(i);
            var cls=el.CurrentClassName??"";
            if(cls.Contains("conversation-header-control") && cls.Contains("text-conversation-title") && el.CurrentIsOffscreen==0)return el;
        }
        return null;
    }
    public E Editor() {
        var list=Root.FindAll(TreeScope.TreeScope_Descendants,Ui.CreatePropertyCondition(30003,50004));
        for(int i=0;i<list.Length;i++) {
            var el=list.GetElement(i);
            if (el.CurrentClassName?.StartsWith("ProseMirror")==true && Parent(el)?.CurrentClassName?.Contains("ComposerLayoutBody")==true) return el;
        }
        return null;
    }
    public IEnumerable<E> Children(E e)
    {
        var list=e.FindAll(TreeScope.TreeScope_Children,Ui.CreateTrueCondition());
        for (int i=0;i<list.Length;i++) yield return list.GetElement(i);
    }
    public static IUIAutomationValuePattern Value(E e) => e.GetCurrentPattern(10002) as IUIAutomationValuePattern;
    public static void Invoke(E e) => ((IUIAutomationInvokePattern)(object)e.GetCurrentPattern(10000)).Invoke();
    public E HomeEditor() {
        var e=Editor();
        return IsNew(e) ? e : null;
    }
    public MemoryDialog Dialog() {
        var dlg=Root.FindFirst(TreeScope.TreeScope_Descendants,Ui.CreatePropertyCondition(30101,"dialog"));
        if(dlg==null)return null;
        var candidates=NativeNames.Candidates(dlg.CurrentName).ToArray();
        if(candidates.Length==0)return null;
        var list=dlg.FindAll(TreeScope.TreeScope_Descendants,Ui.CreatePropertyCondition(30003,50000));
        var buttons=new List<(E Element,string Name,bool Switch)>();
        for(int i=0;i<list.Length;i++){
            var b=list.GetElement(i);
            buttons.Add((b,b.CurrentName,b.CurrentAriaRole=="switch"));
        }
        var switches=buttons.Where(x=>x.Switch).Select(x=>x.Name).ToArray();
        var actions=buttons.Where(x=>!x.Switch).Select(x=>x.Name).ToArray();
        var names=candidates.FirstOrDefault(n=>n.Matches(switches,actions));
        if(names==null)return null;
        return new MemoryDialog{
            Use=buttons.Single(x=>x.Switch && x.Name==names.Use).Element,
            Generate=buttons.Single(x=>x.Switch && x.Name==names.Generate).Element,
            Done=buttons.Single(x=>!x.Switch && x.Name==names.Done).Element
        };
    }
    static void Require(bool ok,string why="窗口或输入已变化，操作已停止") {
        if(!ok)throw new InvalidOperationException(why);
    }
    T Await<T>(Func<T> fn,int milliseconds=1250,QuietFrame frame=null) where T:class {
        var watch=Stopwatch.StartNew();
        do {
            frame?.Check();
            if(!Foreground)return null;
            try { var value=fn();if (value!=null)return value; } catch(COMException){}
            Thread.Sleep(28);
        } while(watch.ElapsedMilliseconds<milliseconds);
        return null;
    }
    E Choice(E editor) {
        if(editor.CurrentControlType!=50003 && editor.CurrentControlType!=50004)return null;
        var list=Root.FindAll(TreeScope.TreeScope_Descendants,Ui.CreatePropertyCondition(30101,"option"));
        var box=editor.CurrentBoundingRectangle;
        E candidate=null;
        for(int i=0;i<list.Length;i++){
            var a=list.GetElement(i);
            if(!NativeNames.MemoryOption(a.CurrentName))continue;
            var r=a.CurrentBoundingRectangle;
            if(a.CurrentIsEnabled==0 || a.CurrentIsOffscreen!=0 || r.left>=box.right || r.right<=box.left ||
                Math.Min(Math.Abs(r.bottom-box.top),Math.Abs(r.top-box.bottom))>=400)continue;
            if(candidate!=null)return null;
            candidate=a;
        }
        if(candidate==null)return null;
        if(candidate.CurrentHasKeyboardFocus!=0)return candidate;
        return editor.CurrentHasKeyboardFocus!=0 && Parent(candidate).FindAll(TreeScope.TreeScope_Descendants,
            Ui.CreatePropertyCondition(30101,"option")).Length==1 ? candidate : null;
    }
    const string Command="/memories";
    const string Changed="操作中检测到输入变化，请确认草稿";
    public static bool Empty(string value)=>value=="" || value=="\n" || value=="\r\n";
    static bool Matches(string value,string expected) => value==expected || value==expected+"\n";
    static readonly TextPatternRangeEndpoint Begin=TextPatternRangeEndpoint.TextPatternRangeEndpoint_Start;
    static readonly TextPatternRangeEndpoint End=TextPatternRangeEndpoint.TextPatternRangeEndpoint_End;
    static void SelectEnd(E e,int tail=0){
        var text=(IUIAutomationTextPattern)(object)e.GetCurrentPattern(10014);
        var range=text.DocumentRange;
        range.MoveEndpointByRange(Begin,range,End);
        if(tail>0) Require(range.MoveEndpointByUnit(Begin,TextUnit.TextUnit_Character,-tail)==-tail);
        range.Select();
        Thread.Sleep(24);
        var selection=text.GetSelection();
        Require(selection.Length==1);
        var s=selection.GetElement(0);
        var before=text.DocumentRange;
        before.MoveEndpointByRange(End,s,Begin);
        Require(s.GetText(-1).Length==tail && before.GetText(-1).Length+tail==Value(e).CurrentValue.Length,"无法确定草稿末尾，请在填写前设置");
    }
    void Focus(E e) {
        Require(Foreground && Home(Parent(e)) && !Win.Modified());
        if(e.CurrentHasKeyboardFocus==0)e.SetFocus();
        Require(Await(()=>e.CurrentHasKeyboardFocus!=0 ? e:null,400)!=null,"请先点一下输入框");
    }
    void Key(E editor,int key,int scan){
        Require(editor.CurrentHasKeyboardFocus!=0 && Foreground && !Win.Modified());
        Require(Win.PostMessage(H,0x100,(IntPtr)key,(IntPtr)(scan<<16|1)));
        Win.PostMessage(H,0x101,(IntPtr)key,(IntPtr)(unchecked((int)0xc0000001)|(scan<<16)));
    }
    // Only remove a suffix we appended, after verifying both the text and selection.
    void RemoveSuffix(E e,string prefix,string suffix) {
        Focus(e);
        string raw=Value(e).CurrentValue;
        Require(Matches(raw,prefix+suffix),Changed);
        SelectEnd(e,suffix.Length);
        var text=(IUIAutomationTextPattern)(object)e.GetCurrentPattern(10014);
        Require(text.GetSelection().GetElement(0).GetText(-1)==suffix && Value(e).CurrentValue==raw,Changed);
        Key(e,8,14);
        Require(Await(()=>Matches(Value(e).CurrentValue,prefix) ? e : null,500)!=null,Changed);
    }
    public Pair Change(E original,int index,bool target,out E after,Action<string> trace=null,IntPtr bar=default) {
        after=null;
        Require(index>=-1 && index<=1 && Foreground && Win.IsCodex(H) && original!=null && Ui.CompareElements(original,HomeEditor())!=0);
        Focus(original);
        string raw=Value(original).CurrentValue;
        var prefix=Empty(raw) ? "" : raw;
        if(prefix.Length>40000 || prefix.Contains("\ufffc"))throw new DraftTooComplex();
        // Refuse to type a command if we can't hold a frame of this client.
        using var frame=QuietFrame.Show(H,bar);
        trace?.Invoke("frame ready");
        if(prefix.Length>0) SelectEnd(original);
        var sep=prefix.Length>0 && !char.IsWhiteSpace(prefix[prefix.Length-1]) ? " " : "";
        string typed=sep+Command;
        Require(Ui.CompareElements(original,HomeEditor())!=0 && original.CurrentHasKeyboardFocus!=0 &&
                raw==Value(original).CurrentValue && !Win.Modified() && Foreground);
        MemoryDialog d=null;
        Pair result=default;
        int sent=0;
        try {
            frame.Check();
            foreach(char ch in typed){
                Require(Win.PostMessage(H,0x102,(IntPtr)ch,(IntPtr)1));
                sent++;
            }
            var opt=Await(()=>Choice(original),1800,frame);
            Require(opt!=null,"没有识别到新聊天的记忆菜单，未切换。请确认输入框已就绪。");
            var value=Value(original).CurrentValue;
            Require(Matches(value,prefix+typed),Changed);
            trace?.Invoke("command");
            // Tab completes only the single verified suggestion. Never press Enter.
            frame.Check();
            Key(opt.CurrentHasKeyboardFocus!=0 ? opt : original,9,15);
            d=Await(Dialog,1250,frame);
            Require(d!=null,"未能打开原生记忆面板");
            Require(d.Use.CurrentIsEnabled!=0 && d.Generate.CurrentIsEnabled!=0 && Foreground,"当前聊天已开始，未调整");
            var before=d.Read();
            trace?.Invoke("dialog "+before);
            result=before;
            if(index>=0 && before[index]!=target) {
                frame.Check();
                Require(Foreground && !Win.Modified());
                d.Toggle(index).Toggle();
                Require(Await(()=>d.Read()[index]==target ? d:null,650,frame)!=null,"原生开关未确认变化");
                result=d.Read();
                Require(result[1-index]==before[1-index],"请在记忆面板检查两个开关");
                trace?.Invoke("toggled "+result);
            }
        } finally {
            if(d!=null && Foreground) {
                Invoke(d.Done);
                var current=Await(HomeEditor);
                if(current!=null && Foreground){
                    after=current;
                    Focus(current);
                    var now=Value(current).CurrentValue;
                    if(sep.Length>0 && (now==prefix+" " || now==prefix+"\u00a0")) RemoveSuffix(current,prefix,now.Substring(prefix.Length));
                    var final=Value(current).CurrentValue;
                    Require(Empty(raw)?Empty(final):final==raw,Changed);
                    trace?.Invoke("draft ok");
                }
            } else if (d==null && sent>0 && Foreground && original.CurrentHasKeyboardFocus!=0 &&
                    Ui.CompareElements(original,HomeEditor())!=0 && Matches(Value(original).CurrentValue,prefix+typed.Substring(0,sent))) {
                RemoveSuffix(original,prefix,typed.Substring(0,sent));
            }
            // The native closing animation can outlive the accessibility dialog.
            if(sent>0 && frame.Active)frame.Settle();
        }
        Require(after!=null,"请核对记忆面板状态");
        return result;
    }
}
