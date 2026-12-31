using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

// Hold one frame of the foreground client's own surface while its slash menu is up.
// No desktop capture. The layered window does not take focus or pass clicks through.
internal sealed class QuietFrame : IDisposable
{
    [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr h,out Rectangle rect);
    [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr h,ref Point p);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr h,IntPtr dc,uint flags);
    [DllImport("user32.dll")] static extern bool GetWindowDisplayAffinity(IntPtr h,out uint affinity);
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr window);
    [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr window,IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleBitmap(IntPtr dc,int width,int height);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc,IntPtr bitmap);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern uint GetPixel(IntPtr dc,int x,int y);
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point p);
    [DllImport("user32.dll")] static extern bool UpdateLayeredWindow(IntPtr h,IntPtr dst,ref Point at,ref Size size,
        IntPtr dc,ref Point origin,uint key,IntPtr blend,uint flags);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h,IntPtr order,int x,int y,int w,int height,uint flags);
    [DllImport("dwmapi.dll")] static extern int DwmFlush();

    sealed class Surface : NativeWindow,IDisposable
    {
        public Surface(){
            // WS_POPUP, WS_EX_LAYERED | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW
            CreateHandle(new CreateParams{Style=unchecked((int)0x80000000),ExStyle=0x08080080});
        }
        protected override void WndProc(ref Message m){
            if(m.Msg==0x21){m.Result=new IntPtr(4);return;} // MA_NOACTIVATEANDEAT
            base.WndProc(ref m);
        }
        public void Dispose(){if(Handle!=IntPtr.Zero)DestroyHandle();}
    }

    readonly IntPtr target,bar;
    readonly Rectangle bounds;
    readonly int timeout;
    readonly Thread thread;
    readonly TaskCompletionSource<bool> ready=new TaskCompletionSource<bool>();
    readonly Stopwatch clock=Stopwatch.StartNew();
    volatile bool stop;
    static Rectangle Bounds(IntPtr h){
        var origin=new Point();
        if(h==IntPtr.Zero || h!=Win.GetForegroundWindow() || IsIconic(h) ||
           !GetClientRect(h,out var r) || !ClientToScreen(h,ref origin) ||
           r.Width<100 || r.Height<80 || (long)r.Width*r.Height>36000000)return Rectangle.Empty;
        return new Rectangle(origin,r.Size);
    }
    QuietFrame(IntPtr h,IntPtr barHandle,int timeoutMs){
        target=h;bar=barHandle;timeout=timeoutMs;
        bounds=Bounds(h);
        thread=new Thread(Run){IsBackground=true,Name="MemoryBar temporary frame"};
        thread.SetApartmentState(ApartmentState.STA);
    }
    internal bool Active=>!stop && clock.ElapsedMilliseconds<timeout && !bounds.IsEmpty && Bounds(target)==bounds;
    internal void Check(){
        if(!Active)throw new InvalidOperationException("窗口已变化或操作超时，请核对本次聊天设置");
    }
    internal static QuietFrame Show(IntPtr target,IntPtr bar,int timeoutMs=3500){
        var frame=new QuietFrame(target,bar,timeoutMs);
        if(!frame.Active)throw new InvalidOperationException("请保持新聊天窗口位于前台");
        frame.thread.Start();
        if(frame.ready.Task.Wait(1200) && frame.ready.Task.Result && frame.Active)return frame;
        frame.Dispose();
        throw new InvalidOperationException("无法保持当前窗口画面，未打开记忆面板");
    }

    bool Present(IntPtr surface){
        if(!Active || (GetWindowDisplayAffinity(target,out var affinity) && affinity!=0))return false;
        var size=bounds.Size;
        var at=bounds.Location;
        var origin=new Point();
        IntPtr client=GetDC(target),dc=IntPtr.Zero,bitmap=IntPtr.Zero,old=IntPtr.Zero;
        if(client==IntPtr.Zero)return false;
        try{
            dc=CreateCompatibleDC(client);
            bitmap=CreateCompatibleBitmap(client,size.Width,size.Height);
            if(dc==IntPtr.Zero || bitmap==IntPtr.Zero)return false;
            old=SelectObject(dc,bitmap);
            // PW_CLIENTONLY | PW_RENDERFULLCONTENT includes Chromium's composed content.
            if(old==IntPtr.Zero || !PrintWindow(target,dc,3))return false;
            // Protected or unavailable surfaces can report success but return a blank frame.
            bool varied=false;
            uint first=GetPixel(dc,size.Width/12,size.Height/12);
            for(int x=1;x<12 && !varied;x++)
                for(int y=1;y<12;y++)
                    if(GetPixel(dc,size.Width*x/12,size.Height*y/12)!=first){varied=true;break;}
            if(!varied || !Active)return false;
            if(!UpdateLayeredWindow(surface,IntPtr.Zero,ref at,ref size,dc,ref origin,0,IntPtr.Zero,4))return false;
        }finally{
            if(old!=IntPtr.Zero)SelectObject(dc,old);
            if(bitmap!=IntPtr.Zero)DeleteObject(bitmap);
            if(dc!=IntPtr.Zero)DeleteDC(dc);
            ReleaseDC(target,client);
        }
        // Chromium may raise the host when it focuses the dialog. Keep this surface
        // in the same topmost band as the switches, directly below them.
        if(!Active || !SetWindowPos(surface,new IntPtr(-1),0,0,0,0,0x13))return false;
        if(!Active || !SetWindowPos(surface,bar!=IntPtr.Zero?bar:new IntPtr(-1),0,0,0,0,0x53) || DwmFlush()!=0)return false;
        var center=new Point(at.X+size.Width/2,at.Y+size.Height/2);
        var top=WindowFromPoint(center);
        return Active && (top==surface || (bar!=IntPtr.Zero && top==bar));
    }

    void Run(){
        try{
            using var surface=new Surface();
            if(!Present(surface.Handle))return;
            // The UI Automation provider can stall. Keep the expiry and focus guard
            // independent of both it and the application's WPF dispatcher.
            using var context=new ApplicationContext();
            using var timer=new System.Windows.Forms.Timer{Interval=15};
            timer.Tick+=(s,e)=>{
                if(!Active){stop=true;context.ExitThread();}
            };
            timer.Start();
            ready.TrySetResult(true);
            Application.Run(context);
        }catch(Exception){/* The caller refuses to type if presentation failed. */}
        finally{stop=true;ready.TrySetResult(false);}
    }
    internal void Settle(){
        var delay=Stopwatch.StartNew();
        while(Active && delay.ElapsedMilliseconds<180)Thread.Sleep(10);
        if(Active)DwmFlush();
    }
    public void Dispose(){
        stop=true;
        thread.Join(250);
    }
}
