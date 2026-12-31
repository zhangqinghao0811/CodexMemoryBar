using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using System.Runtime.InteropServices;
using System.Web.Script.Serialization;
using Point=System.Drawing.Point;
using Forms=System.Windows.Forms;

// Explicit desktop tests use only this process's own temporary windows and test configuration.
internal static class TrayTests
{
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point p);
    [DllImport("user32.dll")] static extern bool SetCursorPos(int x,int y);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr window);
    [DllImport("user32.dll")] static extern void mouse_event(uint flags,int x,int y,int data,UIntPtr extra);
    static int checks;
    static void Check(bool ok,string message){if(!ok)throw new InvalidOperationException(message);checks++;}
    static TrayLook Style(string mode,int size,bool reduced=false,bool systemDark=false){
        var json=new JavaScriptSerializer();
        string settings=json.Serialize(new{configuredMode="CODEX_APP_APPEARANCE_MODE_"+mode,uiFontSizePx=size,
            reducedMotion=reduced?"CODEX_APP_APPEARANCE_REDUCED_MOTION_ON":"CODEX_APP_APPEARANCE_REDUCED_MOTION_SYSTEM"});
        return TrayLook.Parse(json.Serialize(new[]{new{fingerprint=settings}}),"{\"light\":\"blue\",\"dark\":\"purple\"}",systemDark,true);
    }
    static StackPanel Group(TrayMenu m)=>(StackPanel)((Border)m.Surface).Child;
    static ToggleButton Row(TrayMenu m,int n)=>(ToggleButton)Group(m).Children[n];
    static Grid Layout(ToggleButton row)=>(Grid)((Border)row.Content).Child;
    static Border Track(ToggleButton row)=>(Border)Layout(row).Children[2];
    static void LayoutTests(){
        var theme=TrayLook.Read();
        Console.WriteLine($"Local {TrayStrings.Read().Code} dark={theme.Dark} accent={theme.On} size={theme.Size} animate={theme.Animate}");
        Check(TrayStrings.Languages.Count()==66,"locale count");
        Check(TrayStrings.Parse(new[]{"[desktop]","localeOverride = \"zh-CN\" # UI"},"en-US").Code=="zh-CN","override");
        Check(TrayStrings.Parse(new[]{"[other]","localeOverride = 'fr'"},"zh-Hant-HK").Code=="zh-HK","auto");
        Check(TrayStrings.Resolve("fr_CA").Code=="fr-CA" && TrayStrings.Resolve("es-MX").Code=="es-419","region");
        Check(TrayStrings.Resolve("unknown").Code=="en","language fallback");
        Check(Style("SYSTEM",16,false,true).Dark && !Style("SYSTEM",16).Dark,"system");
        Check(!Style("LIGHT",14,true,true).Dark && Style("DARK",14).Dark,"explicit");
        Check(Style("DARK",17,true).Size==17 && !Style("DARK",17,true).Animate,"motion");
        Check(Style("LIGHT",14).On!=Style("DARK",14).On,"palette");
        var area=new System.Drawing.Rectangle(-1920,0,1920,1040);
        foreach(int x in new[]{-1920,-400,-1})foreach(int y in new[]{0,500,1070}){
            var p=TrayMenu.Anchor(area,new Point(x,y),372,218,27);
            Check(area.Contains(new System.Drawing.Rectangle(p.X+27,p.Y+27,372,218)),"work area");
        }
        foreach(var s in TrayStrings.Languages)foreach(int size in new[]{14,22}){
            Check(TrayStrings.Resolve(s.Code)==s && s.Title.Length<=63,"locale "+s.Code);
            var m=new TrayMenu(Style("LIGHT",size),s,new Pair(true,false),true,(i,v)=>true,()=>{});
            m.Surface.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
            m.Surface.Arrange(new Rect(m.Surface.DesiredSize));m.Surface.UpdateLayout();
            foreach(int i in new[]{0,1,2}){
                var row=Row(m,i);
                var text=(TextBlock)Layout(row).Children[1];
                var track=Track(row);
                Check(text.FontSize==size && text.ActualWidth>80 && text.ActualHeight>8 && text.ActualHeight<=row.ActualHeight &&
                    track.ActualWidth==32 && track.FlowDirection==FlowDirection.LeftToRight && text.Text==s.Label(i),$"layout {s.Code} {size} {text.ActualWidth}x{text.ActualHeight} vs height {row.ActualHeight} track {track.ActualWidth}");
            }
            m.Close();
        }
        var language=TrayStrings.Resolve("zh-CN");
        int attempts=0;
        var startupOnly=new TrayMenu(theme,language,null,true,(index,value)=>{
            Check(index==2 && !value,"only the startup option should be saved");
            return ++attempts>1;
        },()=>{});
        var startup=Row(startupOnly,2);
        Check(!Row(startupOnly,0).IsEnabled && !Row(startupOnly,1).IsEnabled && startup.IsEnabled,
            "startup remains available with unreadable memory settings");
        var warning=(TextBlock)Group(startupOnly).Children[3];
        startup.IsChecked=false;
        Check(startup.IsChecked==true && warning.Text==language.SaveError && attempts==1,"startup failure restores original state");
        startup.IsChecked=false;
        Check(startup.IsChecked==false && warning.Text==language.ReadError && attempts==2,"startup retry preserves other warnings");
        startupOnly.Close();
        var memoryOnly=new TrayMenu(theme,language,new Pair(false,true),null,(index,value)=>true,()=>{});
        Check(Row(memoryOnly,0).IsEnabled && Row(memoryOnly,1).IsEnabled && !Row(memoryOnly,2).IsEnabled &&
            Row(memoryOnly,2).IsChecked==null && Group(memoryOnly).Children[5].IsEnabled,
            "unavailable scheduler leaves memory controls and exit available");
        memoryOnly.Close();
        Console.WriteLine("Layout and appearance checks "+checks);
    }
    static Point At(FrameworkElement e,double x=.5){
        var p=e.PointToScreen(new System.Windows.Point(e.ActualWidth*x,e.ActualHeight/2));
        return new Point((int)Math.Round(p.X),(int)Math.Round(p.Y));
    }
    static async Task Press(FrameworkElement element,double x=.5,double? end=null){
        var handle=new WindowInteropHelper(Window.GetWindow(element)).Handle;
        Point p=At(element,x);
        Check(handle!=IntPtr.Zero && WindowFromPoint(p)==handle,"target not visible");
        SetCursorPos(p.X,p.Y);await Task.Delay(60);
        Check(Forms.Cursor.Position==p && WindowFromPoint(p)==handle,"pointer changed");
        mouse_event(2,0,0,0,UIntPtr.Zero);
        try{
            await Task.Delay(50);
            if(end.HasValue)for(int i=1;i<=4;i++){
                var next=At(element,x+(end.Value-x)*i/4);
                Check(Forms.Cursor.Position==p && WindowFromPoint(next)==handle,"drag interrupted");
                SetCursorPos(next.X,next.Y);p=next;await Task.Delay(35);
            }
        }finally{mouse_event(4,0,0,0,UIntPtr.Zero);}
        await Task.Delay(250);
    }
    static void Capture(TrayMenu m,string file){
        if(file==null)return;
        var dpi=VisualTreeHelper.GetDpi(m);
        var corner=m.Surface.PointToScreen(new System.Windows.Point());
        int x=(int)corner.X,y=(int)corner.Y;
        int w=(int)Math.Ceiling(m.Surface.ActualWidth*dpi.DpiScaleX);
        int h=(int)Math.Ceiling(m.Surface.ActualHeight*dpi.DpiScaleY);
        Check(WindowFromPoint(new Point(x+w/2,y+h/2))==new WindowInteropHelper(m).Handle,"popup hidden");
        using var bmp=new System.Drawing.Bitmap(w,h);
        using var g=System.Drawing.Graphics.FromImage(bmp);
        g.CopyFromScreen(x,y,0,0,bmp.Size);
        bmp.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"tray-"+file+".png"),System.Drawing.Imaging.ImageFormat.Png);
    }
    static async Task Live(bool capture){
        var original=GetForegroundWindow();var pointer=Forms.Cursor.Position;
        var file=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"tray-test-"+Guid.NewGuid().ToString("N")+".tmp");
        Window outside=null;TrayMenu m=null;
        try{
            File.WriteAllText(file,"[memories]\nuse_memories = true\ngenerate_memories = false\n");
            int writes=0;bool exit=false,follow=true;
            bool Save(int index,bool enabled){
                if(index==2){follow=enabled;return true;}
                try{Settings.Save(file,index,enabled);writes++;return true;}catch(IOException){return false;}
            }
            var area=Forms.Screen.PrimaryScreen.WorkingArea;
            var anchor=new Point(area.X+area.Width*3/4,area.Y+area.Height*3/4);
            outside=new Window{WindowStyle=WindowStyle.None,Topmost=true,ShowInTaskbar=false,
                Width=120,Height=48,WindowStartupLocation=WindowStartupLocation.CenterScreen,
                Content=new TextBlock{Text="MemoryBar",HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center}};
            outside.Show();
            foreach(var code in new[]{"zh-CN","en","ar"}){
                var style=Style(code=="zh-CN"?"LIGHT":"DARK",code=="ar"?18:14,code=="ar");
                int initial=writes;
                m=new TrayMenu(style,TrayStrings.Resolve(code),new Pair(true,false),follow,Save,()=>exit=true);
                m.Popup(anchor);await Task.Delay(280);
                Console.WriteLine($"Opened {code} dpi={Win.GetDpiForWindow(new WindowInteropHelper(m).Handle)} scale={VisualTreeHelper.GetDpi(m).DpiScaleX} width={m.Surface.ActualWidth} height={m.Surface.ActualHeight}");
                if(capture)Capture(m,code);
                var first=Row(m,0);var second=Row(m,1);
                var track=Track(first);
                bool Right()=>At((Border)track.Child).X>At(track).X;
                Check(Right(),"initial right "+code);
                await Press(first,.45);
                Check(m.IsVisible && first.IsChecked==false && !Right() && writes==initial+1,$"row click {code}: visible={m.IsVisible} checked={first.IsChecked} writes={writes}");
                await Press(track,.31,.72);
                Check(m.IsVisible && first.IsChecked==true && Right() && writes==initial+2,"drag right "+code);
                await Press(track,.69,.25);
                Check(m.IsVisible && first.IsChecked==false && !Right() && writes==initial+3,"drag left "+code);
                await Press(track,.31);
                Check(m.IsVisible && Right() && writes==initial+4,"thumb click "+code);
                using(var locked=File.Open(file,FileMode.Open,FileAccess.Read,FileShare.None))await Press(second,.5);
                Check(m.IsVisible && second.IsChecked==false && Group(m).Children[3].IsVisible && writes==initial+4,"save rollback");
                if(capture && code=="zh-CN")Capture(m,"failed");
                await Press(second);
                Check(m.IsVisible && second.IsChecked==true && !Group(m).Children[3].IsVisible,"retry");
                await Press(second);
                Check(Pair.Parse(File.ReadLines(file)).Equals(new Pair(true,false)) && writes==initial+6,"file commit");
                var startup=Row(m,2);
                await Press(startup);
                Check(m.IsVisible && !follow && startup.IsChecked==false,"disable startup");
                await Press(Track(startup),.31,.72);
                Check(m.IsVisible && follow && startup.IsChecked==true && writes==initial+6,"enable startup without changing memory");
                if(code=="ar")await Press((Button)Group(m).Children[5]);
                else await Press(outside);
                Check(!m.IsVisible && exit==(code=="ar"),"dismiss "+code);
                Console.WriteLine(code+" click, both drags, toggle, failure, retry and close passed");
                m=null;
            }
        }finally{
            m?.Close();outside?.Close();File.Delete(file);
            SetCursorPos(pointer.X,pointer.Y);SetForegroundWindow(original);
        }
    }
    [STAThread] static int Main(string[] args) {
        Win.SetProcessDpiAwarenessContext(new IntPtr(-4));
        int result=1;
        var d=Dispatcher.CurrentDispatcher;
        d.BeginInvoke(new Action(async ()=>{
            try{LayoutTests();if(args.Contains("--live"))await Live(args.Contains("--capture"));Console.WriteLine(checks+" checks passed.");result=0;}
            catch(Exception ex){Console.WriteLine(ex);}
            finally{d.InvokeShutdown();}
        }));
        Dispatcher.Run();return result;
    }
}
