using System;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;
using UIAutomationClient;
using E=UIAutomationClient.IUIAutomationElement;
using Media=System.Windows.Media;
using Forms=System.Windows.Forms;
using Rect=System.Drawing.Rectangle;

// Measurements are in actual window pixels. The two switches fit only between real buttons.
internal sealed class Location
{
    public Rect Box;
    public bool Small,Icons,Dark;
    public ComposerLayout Layout;
    public static Location Fit(Rect body,Rect[] buttons,ComposerLayout layout) {
        if(buttons.Length<3)return null;
        var row=buttons.Where(x=>x.Height>=18 && x.Width>=15 && x.Bottom>=body.Bottom-x.Height*.7)
                       .OrderBy(x=>x.X).ToArray();
        if(row.Length<3)return null;
        var first=row[0];
        if(first.Height>100 || first.X>body.Left+first.Height || row.Last().Right<body.Right-first.Height)return null;
        var gaps=row.Zip(row.Skip(1),(a,b)=>new{Left=a.Right,Width=b.Left-a.Right});
        var gap=gaps.OrderByDescending(x=>x.Width).First();
        double scale=first.Height/28.0;
        int padding=(int)Math.Round(6*scale);
        int Pixels(bool compact,bool icon)=>(int)Math.Round(layout.Width(compact,icon)*scale);
        bool small=gap.Width<2*padding+Pixels(false,false);
        bool icons=small && gap.Width<2*padding+Pixels(true,false);
        int width=Pixels(small,icons);
        if(gap.Width<width+padding*2)return null;
        var rect=new Rect(gap.Left+padding,first.Top,width,first.Height);
        if(!body.Contains(rect) || buttons.Any(r=>rect.IntersectsWith(r)))return null;
        return new Location{Box=rect,Small=small,Icons=icons,Layout=layout};
    }
    static Rect Convert(tagRECT r) => Rect.FromLTRB(r.left,r.top,r.right,r.bottom);
    public static Location Read(Bridge b,E editor,ComposerLayout layout) {
        if(editor.CurrentControlType!=50004 || editor.CurrentIsOffscreen!=0 || editor.CurrentIsEnabled==0)return null;
        var body=b.Parent(editor);
        if(body==null || body.CurrentClassName?.Contains("ComposerLayoutBody")!=true)return null;
        var elements=b.Children(body).Where(x=>x.CurrentControlType==50000).ToArray();
        if(!elements.Any(x=>NativeNames.ComposerButton(x.CurrentName)))return null;
        var where=Fit(Convert(body.CurrentBoundingRectangle),elements.Select(x=>Convert(x.CurrentBoundingRectangle)).ToArray(),layout);
        if(where==null || !Win.GetWindowRect(b.H,out var win) || !Convert(win).Contains(where.Box)) return null;
        return where;
    }
}

internal sealed class Bar : IDisposable
{
    internal static int ClientMisses(int prior,bool alive) => alive?0:prior+1;
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h,IntPtr insert,int x,int y,int w,int height,int flags);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h,int mode);
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h,IntPtr dc);
    [DllImport("gdi32.dll")] static extern uint GetPixel(IntPtr dc,int x,int y);
    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);
    readonly Dispatcher dispatcher=Dispatcher.CurrentDispatcher;
    readonly HwndSource source;
    readonly IntPtr barHandle;
    readonly Viewbox view=new Viewbox{Stretch=Media.Stretch.Fill};
    readonly Forms.NotifyIcon tray;
    readonly AutoResetEvent wake=new AutoResetEvent(false);
    readonly DispatcherTimer guard=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(100)};
    volatile bool running=true;
    bool visible, busy;
    int click=-2;
    string clickedEditor;
    bool desired;
    IntPtr displayedWindow;
    string shownEditor;
    Location position;
    Pair shown;
    bool verified;
    History history;
    int configVersion;
    readonly Icon icon;
    static bool IsDark(Rect rect) {
        var dc=GetDC(IntPtr.Zero);
        if(dc==IntPtr.Zero)return false;
        try {
            // Sample one point in the unoccupied margin, never the editor.
            var pixel=GetPixel(dc,rect.Left-3,rect.Top+rect.Height/2);
            return (pixel&255)+2*((pixel>>8)&255)+((pixel>>16)&255)<512;
        } finally {ReleaseDC(IntPtr.Zero,dc);}
    }
    static Icon TrayIcon() {
        using var bmp=new Bitmap(32,32);
        using (var g=Graphics.FromImage(bmp)){
            g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using var blue=new Pen(System.Drawing.Color.FromArgb(21,128,235),12){StartCap=System.Drawing.Drawing2D.LineCap.Round,EndCap=System.Drawing.Drawing2D.LineCap.Round};
            g.DrawLine(blue,8,8,24,8);g.FillEllipse(System.Drawing.Brushes.White,20,4,8,8);
            blue.Color=System.Drawing.Color.FromArgb(130,145,165);
            g.DrawLine(blue,8,24,24,24);g.FillEllipse(System.Drawing.Brushes.White,4,20,8,8);
        }
        var handle=bmp.GetHicon();
        try{return (Icon)Icon.FromHandle(handle).Clone();} finally{DestroyIcon(handle);}
    }
    public Bar() {
        var initialLanguage=TrayStrings.Read();
        var setup=new HwndSourceParameters(initialLanguage.Title){
            WindowStyle=unchecked((int)0x80000000),ExtendedWindowStyle=0x08000088,
            Width=2,Height=2,UsesPerPixelOpacity=true
        };
        source=new HwndSource(setup);
        barHandle=source.Handle;
        source.SizeToContent=SizeToContent.Manual;
        source.RootVisual=view;
        source.AddHook((IntPtr h,int msg,IntPtr w,IntPtr l,ref bool handled)=>{
            if(msg==0x21){handled=true;return new IntPtr(3);}
            if(msg==0x10){handled=true;Exit();}
            return IntPtr.Zero;
        });
        icon=TrayIcon();
        tray=new Forms.NotifyIcon{Icon=icon,Text=initialLanguage.Title,Visible=true};
        try {
            if(new FollowStartup().EnsureFirstRun())
                tray.ShowBalloonTip(3000,initialLanguage.Title,"✓ "+initialLanguage.Label(2),Forms.ToolTipIcon.Info);
        }catch(Exception){
            tray.ShowBalloonTip(4000,initialLanguage.Title,initialLanguage.Label(2)+" · "+initialLanguage.SaveError,Forms.ToolTipIcon.Warning);
        }
        DateTime nextRefresh=DateTime.MinValue;
        tray.MouseMove+=(s,e)=>{
            if(DateTime.UtcNow<nextRefresh)return;
            nextRefresh=DateTime.UtcNow.AddSeconds(2);
            tray.Text=TrayStrings.Read().Title;
        };
        tray.MouseUp+=(s,e)=>{
            if(e.Button!=Forms.MouseButtons.Right && e.Button!=Forms.MouseButtons.Left)return;
            if(menu!=null){menu.Close();return;}
            Pair? defaults=null;
            try{defaults=Settings.Read();}catch(Exception){/* Keep exit available on configuration errors. */}
            var language=TrayStrings.Read();
            tray.Text=language.Title;
            menu=new TrayMenu(TrayLook.Read(),language,defaults,FollowStartup.Read(),SetTrayOption,Exit);
            menu.Closed+=(sender,args)=>{menu=null;wake.Set();};
            menu.Popup();
        };
        guard.Tick+=(s,e)=>{if (visible && displayedWindow!=Win.GetForegroundWindow())Hide();};
        guard.Start();
        var worker=new Thread(Watch){Name="Codex composer observer",IsBackground=true};
        worker.SetApartmentState(ApartmentState.MTA);
        worker.Start();
    }
    volatile TrayMenu menu;
    bool SetTrayOption(int index,bool value) {
        try{
            if(index==2)return new FollowStartup().Set(value);
            Settings.Save(Settings.Config,index,value);
            Interlocked.Increment(ref configVersion);
            wake.Set();
            return true;
        }catch(Exception){return false;}
    }
    void Exit(){running=false;wake.Set();dispatcher.BeginInvokeShutdown(DispatcherPriority.Background);}
    public void Dispose() {
        running=false;
        guard.Stop();
        menu?.Close();
        tray.Visible=false;
        tray.Dispose();
        icon.Dispose();
        source.Dispose();
    }
    void Request(int index) {
        if(history!=null || busy || !visible || displayedWindow!=Win.GetForegroundWindow())return;
        busy=true;
        clickedEditor=shownEditor;
        desired=index>=0 && !shown[index];
        view.Opacity=.55;
        Interlocked.Exchange(ref click,index);
        wake.Set();
    }
    void Render(IntPtr hwnd,string id,Location loc,Pair state,bool confirmed,History old=null) {
        if (hwnd!=Win.GetForegroundWindow() || busy){Hide();return;}
        loc.Dark=IsDark(loc.Box);
        bool redraw=!visible || position.Layout!=loc.Layout || position.Small!=loc.Small || position.Icons!=loc.Icons ||
            position.Dark!=loc.Dark || !shown.Equals(state) || verified!=confirmed ||
            (history==null)!=(old==null) || history?.ThreadId!=old?.ThreadId || history?.Use!=old?.Use ||
            history?.Generate!=old?.Generate || history?.UseInfo!=old?.UseInfo || history?.GenerateInfo!=old?.GenerateInfo;
        history=old;
        var moved=!visible || position.Box!=loc.Box;
        shown=state;
        displayedWindow=hwnd;
        shownEditor=id;
        verified=confirmed;
        position=loc;
        if(redraw) {
            view.Child=loc.Layout.Strip(loc.Small,loc.Icons,loc.Dark,state,confirmed,old,Request);
            view.Opacity=1;
        }
        if(moved) {
            var rect=loc.Box;
            SetWindowPos(source.Handle,new IntPtr(-1),rect.X,rect.Y,rect.Width,rect.Height,0x50);
        }
        visible=true;
    }
    void Hide() {
        if(visible){ShowWindow(source.Handle,0);visible=false;}
    }
    void OnUi(Action action) {
        if(!dispatcher.HasShutdownStarted)dispatcher.Invoke(action);
    }
    void Watch() {
        Bridge b=null;
        ComposerLayout layout=null;
        var languageRefresh=new System.Diagnostics.Stopwatch();
        E editor=null,header=null;
        string id=null,title=null,route=null;
        History snapshot=null;
        var lastLookup=new System.Diagnostics.Stopwatch();
        var threadAge=new System.Diagnostics.Stopwatch();
        var clientCheck=System.Diagnostics.Stopwatch.StartNew();
        int missing=0;
        Pair state=default;
        bool confirmed=false, nativeOpen=false, isNew=false;
        int settingsVersion=0;
        var previous=new System.Collections.Generic.Dictionary<IntPtr,(string Id,Pair State)>();
        IntPtr other=IntPtr.Zero;
        int delay=0;
        while(running) {
            wake.WaitOne(delay);
            if(!running)return;
            delay=300;
            int request=Interlocked.Exchange(ref click,-2);
            try {
                if(clientCheck.ElapsedMilliseconds>=3500) {
                    clientCheck.Restart();
                    missing=ClientMisses(missing,menu!=null || Win.ClientRunning());
                    if(missing>=3) { OnUi(Exit);return; }
                }
                var hwnd=Win.GetForegroundWindow();
                if(b?.H!=hwnd) {
                    if(other==hwnd || !Win.IsCodex(hwnd)){other=hwnd;continue;}
                    b=new Bridge(hwnd);editor=null;header=null;id=null;nativeOpen=false;
                    title=null;snapshot=null;isNew=false;
                }
                if(layout==null || languageRefresh.ElapsedMilliseconds>=1500){
                    var language=TrayStrings.Read();
                    if(layout?.Language!=language)OnUi(()=>layout=new ComposerLayout(language));
                    languageRefresh.Restart();
                }
                if(request!=-2) {
                    if(editor==null || !isNew || id!=clickedEditor || hwnd!=displayedWindow || !b.IsNew(editor)){
                        OnUi(Hide);editor=null;continue;
                    }
                    state=b.Change(editor,request,desired,out var next,bar:barHandle);
                    editor=next;id=Bridge.Id(next);confirmed=true;
                    OnUi(()=>{busy=false;view.Opacity=1;});
                }
                if(editor!=null && (editor.CurrentIsOffscreen!=0 || editor.CurrentControlType!=50004 ||
                    b.IsNew(editor)!=isNew)) {editor=null;header=null;OnUi(Hide);}
                if(editor==null) {
                    var dlg=b.Dialog();
                    if(dlg!=null) {
                        nativeOpen=dlg.Use.CurrentIsEnabled!=0;
                        if(nativeOpen){state=dlg.Read();confirmed=true;}
                        OnUi(Hide);delay=130;continue;
                    }
                    editor=b.Editor();
                    if(editor==null){OnUi(Hide);delay=520;continue;}
                    var newId=Bridge.Id(editor);
                    isNew=b.IsNew(editor);
                    header=null;title=null;snapshot=null;
                    if(isNew){
                        if(!nativeOpen && id!=newId){
                            confirmed=previous.TryGetValue(hwnd,out var item) && item.Id==newId;
                            state=confirmed?item.State:Pair.Defaults();
                        }
                    } else {
                        previous.Remove(hwnd);
                        confirmed=false;
                    }
                    id=newId;nativeOpen=false;
                }
                if(isNew) {
                    int current=Volatile.Read(ref configVersion);
                    if(settingsVersion!=current){
                        if(!confirmed)state=Pair.Defaults();
                        settingsVersion=current;
                    }
                    if(confirmed){
                        if(previous.Count>24)previous.Clear();
                        previous[hwnd]=(id,state);
                    }
                } else {
                    // No editor write, focus change, keypress or toggle on an existing chat.
                    delay=500;
                    if(header==null)header=b.Header();
                    if(header==null || header.CurrentIsOffscreen!=0){OnUi(Hide);editor=null;continue;}
                    var name=header.CurrentName;
                    var currentRoute=History.ActiveRoute();
                    bool changed=snapshot==null || name!=title || currentRoute!=route;
                    if(changed)threadAge.Restart();
                    // At first send the header, route, state and feedback records
                    // arrive separately. Retry briefly, then reduce the read rate.
                    int refresh=snapshot?.Logged!=true && threadAge.ElapsedMilliseconds<12000?900:15000;
                    if(changed || lastLookup.ElapsedMilliseconds>=refresh) {
                        title=name;route=currentRoute;
                        snapshot=History.Read(title,route);
                        lastLookup.Restart();
                    }
                }
                var location=Location.Read(b,editor,layout);
                if(location==null){OnUi(Hide);editor=null;continue;}
                OnUi(()=>Render(hwnd,id,location,state,confirmed,isNew?null:snapshot));
            } catch(Exception ex) {
                editor=null;header=null;
                if(!running)return;
                OnUi(()=>{
                    Hide();
                    if(request!=-2){
                        busy=false;
                        var language=layout?.Language??TrayStrings.Read();
                        var why=language.Code=="zh-CN" && ex is InvalidOperationException ? ex.Message :
                            ex is Bridge.DraftTooComplex ? language.Composer.BeforeTyping : language.Composer.CheckDraft;
                        tray.ShowBalloonTip(2800,language.Title,why,Forms.ToolTipIcon.Info);
                    }
                });
                if(ex is COMException && (b==null || !b.Foreground)) b=null;
                delay=250;
            } finally {
                if(request!=-2 && running)OnUi(()=>{busy=false;view.Opacity=1;});
            }
        }
    }
    [STAThread]
    static void Main() {
        using var single=new Mutex(true,@"Local\CodexMemoryBar",out bool first);
        if(!first)return;
        Win.SetProcessDpiAwarenessContext(new IntPtr(-4));
        using var bar=new Bar();
        Dispatcher.Run();
    }
}
