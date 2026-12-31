using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

// Opt-in desktop test. Only the test form and its temporary cover may be sampled.
internal static class CoverTests
{
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr window);
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point point);
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr window);
    [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr window,IntPtr dc);
    [DllImport("gdi32.dll")] static extern uint GetPixel(IntPtr dc,int x,int y);

    static void Check(bool ok,string reason){
        if(!ok)throw new InvalidOperationException("Cover test: "+reason);
    }
    static bool Matches(IntPtr target,int pid,Point point,Color expected){
        var dc=GetDC(IntPtr.Zero);
        Check(dc!=IntPtr.Zero,"display unavailable");
        try {
            Win.GetWindowThreadProcessId(WindowFromPoint(point),out var owner);
            Check(owner==pid && Win.GetForegroundWindow()==target,"test window obscured or lost focus");
            uint pixel=GetPixel(dc,point.X,point.Y);
            Check(pixel!=uint.MaxValue,"pixel unavailable");
            return Math.Abs((int)(pixel&255)-expected.R)<10 &&
                Math.Abs((int)((pixel>>8)&255)-expected.G)<10 &&
                Math.Abs((int)((pixel>>16)&255)-expected.B)<10;
        }finally{ReleaseDC(IntPtr.Zero,dc);}
    }
    public static void Run(){
        Win.SetProcessDpiAwarenessContext(new IntPtr(-4));
        var original=Win.GetForegroundWindow();
        using var process=Process.GetCurrentProcess();
        var light=Color.FromArgb(215,235,255);
        var dark=Color.FromArgb(66,105,153);
        Form host=null;
        IntPtr target=IntPtr.Zero;
        using var ready=new ManualResetEventSlim();
        var ui=new Thread(()=>{
            using var form=new Form{Text="MemoryBar cover test",FormBorderStyle=FormBorderStyle.None,
                ShowInTaskbar=false,StartPosition=FormStartPosition.CenterScreen,
                ClientSize=new Size(520,320),BackColor=light};
            form.Controls.Add(new Panel{Dock=DockStyle.Left,Width=130,BackColor=Color.FromArgb(66,175,160)});
            form.Shown+=(s,e)=>{
                host=form;target=form.Handle;
                SetForegroundWindow(target);ready.Set();
            };
            Application.Run(form);
        }){IsBackground=true,Name="MemoryBar cover test host"};
        ui.SetApartmentState(ApartmentState.STA);
        ui.Start();
        try{
            Check(ready.Wait(3000) && SpinWait.SpinUntil(()=>Win.GetForegroundWindow()==target,1000),"host not active");
            Point Center()=>(Point)host.Invoke(new Func<Point>(()=>host.PointToScreen(
                new Point(host.ClientSize.Width/2,host.ClientSize.Height/2))));
            void Repaint(Color color)=>host.Invoke(new Action(()=>{host.BackColor=color;host.Refresh();}));
            var center=Center();
            bool Visible(Color color)=>Matches(target,process.Id,center,color);
            Check(SpinWait.SpinUntil(()=>Visible(light),1000),"initial paint");
            using(var frame=QuietFrame.Show(target,IntPtr.Zero)){
                Repaint(dark);
                // Chromium can raise the main window when focusing the native dialog.
                host.Invoke(new Action(host.BringToFront));
                for(int i=0;i<12;i++){
                    Thread.Sleep(16);
                    Check(frame.Active && Visible(light),"changed background visible through cover");
                }
            }
            Check(SpinWait.SpinUntil(()=>Visible(dark),700),"release did not reveal updated host");
            using(var frame=QuietFrame.Show(target,IntPtr.Zero)){
                Check(frame.Active,"move test did not start");
                Repaint(light);
                host.Invoke(new Action(()=>host.Left+=24));
                Check(SpinWait.SpinUntil(()=>!frame.Active,700),"move did not cancel cover");
                center=Center();
                Check(SpinWait.SpinUntil(()=>Visible(light),700),"move did not reveal updated host");
            }
            using(var frame=QuietFrame.Show(target,IntPtr.Zero,650)){
                Check(frame.Active,"timeout test did not start");
                Repaint(dark);
                Check(SpinWait.SpinUntil(()=>!frame.Active,1600),"stale cover after timeout");
                Check(SpinWait.SpinUntil(()=>Visible(dark),700),"timeout did not reveal updated host");
            }
            using(var frame=QuietFrame.Show(target,IntPtr.Zero)){
                host.Invoke(new Action(host.Hide));
                Check(SpinWait.SpinUntil(()=>!frame.Active,700),"inactive window retained cover");
                bool cancelled=false;
                try{frame.Check();}catch(InvalidOperationException){cancelled=true;}
                Check(cancelled,"operation continued after deactivation");
            }
            Console.WriteLine("Held 12 samples after raising host. Release, movement, timeout and deactivation passed.");
        }finally{
            if(Win.GetForegroundWindow()==target && original!=IntPtr.Zero)SetForegroundWindow(original);
            if(host!=null && host.IsHandleCreated)host.BeginInvoke(new Action(host.Close));
            Check(ui.Join(2000),"host failed to exit");
        }
    }
}
