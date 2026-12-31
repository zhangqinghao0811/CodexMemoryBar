using System;
using System.Diagnostics;
using System.Threading;
using UIAutomationClient;

internal static class Probe
{
    static void Check(bool condition,string stage) {
        if (!condition)throw new Exception(stage);
    }
    [MTAThread]
    static int Main(string[] args) {
        Win.SetProcessDpiAwarenessContext(new IntPtr(-4));
        try {
            var b=new Bridge(Win.GetForegroundWindow());
            if(args.Length>0 && args[0]=="history"){
                var existing=b.Editor();
                Check(existing!=null && !b.IsNew(existing),"Open an existing chat first");
                var status=History.Read(b.Header()?.CurrentName);
                Console.WriteLine($"matched={status.ThreadId!=null} use={status.Use?.ToString()??"?"} generate={status.Generate?.ToString()??"?"}");
                return 0;
            }
            var e=b.HomeEditor();
            if(e==null) { Thread.Sleep(450); e=b.HomeEditor(); }
            Check(e!=null,"Open a blank new chat first.");
            string raw=Bridge.Value(e).CurrentValue;
            var sample="Test.记忆";
            Check(Bridge.Empty(raw),"Draft not empty");
            var timer=Stopwatch.StartNew();
            void Trace(string message)=>Console.WriteLine(timer.ElapsedMilliseconds+"ms "+message);
            Pair Click(int index=-1,bool target=true) {
                timer.Restart();
                var result=b.Change(e,index,target,out var after,Trace);
                Console.WriteLine("read "+result+" time="+timer.ElapsedMilliseconds);
                e=after;
                Thread.Sleep(200);
                return result;
            }
            if (args.Length==0) Click();
            else if(args[0]=="cycle") {
                Pair initial=Click();
                try {
                    var use=Click(0,!initial.Use);
                    Check(use.Use!=initial.Use && use.Generate==initial.Generate,"use mismatch");
                    var both=Click(1,!initial.Generate);
                    Check(both.Use!=initial.Use && both.Generate!=initial.Generate,"both mismatch");
                    var gen=Click(0,initial.Use);
                    Check(gen.Use==initial.Use && gen.Generate!=initial.Generate,"generate mismatch");
                    Check(Click(1,initial.Generate).Equals(initial),"reset mismatch");
                    Check(Click().Equals(initial),"verification mismatch");
                } catch {
                    if (b.Foreground && b.HomeEditor()!=null) {
                        e=b.HomeEditor();Click(0,initial.Use);Click(1,initial.Generate);
                    }
                    throw;
                }
            } else if(args[0]=="draft") {
                e.SetFocus();
                Thread.Sleep(100);
                Check(b.Foreground && e.CurrentHasKeyboardFocus!=0 && Bridge.Empty(Bridge.Value(e).CurrentValue),"focus");
                try {
                    foreach(char ch in sample) Win.PostMessage(b.H,0x102,(IntPtr)ch,(IntPtr)1);
                    Thread.Sleep(150);
                    Check(Bridge.Value(e).CurrentValue==sample,"input failed");
                    Click();
                    Check(Bridge.Value(e).CurrentValue==sample,"draft changed");
                } finally {
                    var current=b.HomeEditor();
                    if (current!=null && b.Foreground) {
                        var s=Bridge.Value(current).CurrentValue;
                        if(s==sample || s==sample+" " || s==sample+" /memories")Bridge.Value(current).SetValue("");
                    }
                }
            }
            Console.WriteLine("Passed");return 0;
        }catch(Exception ex){Console.WriteLine(ex);return 1;}
    }
}
