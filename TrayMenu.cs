using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Automation;
using System.Runtime.InteropServices;
using Forms=System.Windows.Forms;
using static TrayLook;

internal sealed class TrayMenu : Window
{
    readonly TrayLook look;
    readonly TrayStrings strings;
    readonly Control[] rows=new Control[4];
    readonly Border card;
    readonly TextBlock notice;
    bool alive;
    const double PaddingAround=18;
    double desiredWidth;
    // Open book, edit, app launch and power.
    static readonly string[] Icons={
        "M10,5 Q6,2.1 2.3,4 L2.3,16 Q6,14.1 10,17 Q14,14.1 17.7,16 L17.7,4 Q14,2.1 10,5 L10,17",
        "M9,3.1 H5 Q2.8,3.1 2.8,5.3 V14.8 Q2.8,17 5,17 H14.6 Q16.8,17 16.8,14.8 V11 M7,13 L8,9.7 L14.9,2.8 Q16.1,1.6 17.3,2.8 Q18.5,4 17.3,5.2 L10.4,12.1 Z M13.7,4 L16.1,6.4",
        "M8.8,3.5 H5 Q2.5,3.5 2.5,6 V14 Q2.5,16.5 5,16.5 H15 Q17.5,16.5 17.5,14 V10.8 M9.2,11.1 L17.2,3.1 M11.8,3.1 H17.2 V8.5",
        "M10,2.5 V9.2 M5.45,4.9 A7,7 0 1 0 14.55,4.9"
    };
    internal TrayMenu(TrayLook theme,TrayStrings language,Pair? defaults,bool? follow,Func<int,bool,bool> save,Action quit)
    {
        look=theme;strings=language;
        Title=language.Title;
        Language=System.Windows.Markup.XmlLanguage.GetLanguage(language.Code);
        WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;
        AllowsTransparency=true;ShowInTaskbar=false;Topmost=true;
        Background=Brushes.Transparent;
        SizeToContent=SizeToContent.WidthAndHeight;
        FontFamily=new FontFamily(language.Code=="zh-CN"?"Microsoft YaHei UI":
            language.Code.StartsWith("zh-")?"Microsoft JhengHei UI":"Segoe UI Variable Text, Global User Interface");
        FontSize=look.Size;
        UseLayoutRounding=true;
        TextOptions.SetTextFormattingMode(this,TextFormattingMode.Display);
        var group=new StackPanel{Margin=new Thickness(6),FlowDirection=strings.Rtl?FlowDirection.RightToLeft:FlowDirection.LeftToRight};
        string warning=!defaults.HasValue?strings.ReadError:
            !follow.HasValue?strings.Label(2)+" · "+strings.ReadError:null;
        for(int n=0;n<3;n++){
            bool? value=n==2?follow:defaults?[n];
            var toggle=new ToggleButton{IsChecked=value,IsEnabled=value.HasValue};
            var grid=Row(toggle,n);
            new SliderThumb(toggle,grid,look,n,save,msg=>ShowIssue(msg??warning),strings.SaveError);
            group.Children.Add(toggle);
        }
        notice=new TextBlock{TextWrapping=TextWrapping.Wrap,Margin=new Thickness(12,4,12,5),
            FontSize=Math.Max(11,look.Size-2),Foreground=Ink(look.Dim),Visibility=Visibility.Collapsed};
        group.Children.Add(notice);
        if(warning!=null)ShowIssue(warning);
        group.Children.Add(new Border{Height=1,Background=Ink(look.Line),Margin=new Thickness(10,5,10,5)});
        var leave=new Button();
        Row(leave,3);
        leave.Click+=(s,e)=>{Close();quit();};
        group.Children.Add(leave);
        card=new Border{
            Width=Math.Max(248+Math.Max(0,look.Size-14)*8,Math.Min(434,desiredWidth)),Background=Ink(look.Surface),
            CornerRadius=new CornerRadius(16),BorderBrush=Ink(look.Line),BorderThickness=new Thickness(1),
            Margin=new Thickness(PaddingAround),Child=group,
            Effect=new DropShadowEffect{BlurRadius=16,ShadowDepth=3,Direction=270,Color=Colors.Black,Opacity=look.Dark?.38:.15}
        };
        Content=card;
        Closing+=(s,e)=>alive=false;
        Deactivated+=(s,e)=>{if(alive){alive=false;Close();}};
        Closed+=(s,e)=>alive=false;
        PreviewKeyDown+=(s,e)=>{
            if(e.Key==Key.Escape){e.Handled=true;Close();}
            if(e.Key==Key.Up || e.Key==Key.Down){
                int pos=Array.FindIndex(rows,r=>r.IsKeyboardFocusWithin);
                int step=e.Key==Key.Up?-1:1;
                if(pos<0)pos=step==1?-1:0;
                do {pos=(pos+step+rows.Length)%rows.Length;}while(!rows[pos].IsEnabled);
                rows[pos].Focus();e.Handled=true;
            }
        };
        MouseDown+=(s,e)=>{if(!card.IsMouseOver)Close();};
        KeyboardNavigation.SetTabNavigation(this,KeyboardNavigationMode.Cycle);
    }
    void ShowIssue(string text){
        notice.Text=text;notice.Visibility=string.IsNullOrEmpty(text)?Visibility.Collapsed:Visibility.Visible;
    }

    Grid Row(ButtonBase btn,int n){
        rows[n]=btn;
        btn.FontFamily=FontFamily;
        btn.FontSize=look.Size;
        AutomationProperties.SetName(btn,strings.Label(n));
        btn.Cursor=look.Pointer?Cursors.Hand:Cursors.Arrow;
        btn.FocusVisualStyle=null;
        var root=new Border{CornerRadius=new CornerRadius(10),Background=Brushes.Transparent};
        var grid=new Grid{Margin=new Thickness(12,0,12,0),MinHeight=Math.Max(40,look.Size+24)};
        grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(31)});
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        bool isSwitch=btn is ToggleButton;
        grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(isSwitch?46:0)});
        root.Child=grid;
        var path=new System.Windows.Shapes.Path{Data=Geometry.Parse(Icons[n]),Stroke=Ink(look.Dim),
            StrokeThickness=1.55,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,
            StrokeLineJoin=PenLineJoin.Round,Width=20,Height=20,VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Left};
        grid.Children.Add(path);
        var label=new TextBlock{Text=strings.Label(n),Foreground=Ink(isSwitch?look.Text:look.Dim),
            FontFamily=FontFamily,FontSize=look.Size,Language=Language,TextWrapping=TextWrapping.Wrap,
            VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,7,0,7)};
        label.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
        desiredWidth=Math.Max(desiredWidth,Math.Ceiling(label.DesiredSize.Width)+(isSwitch?124:78));
        Grid.SetColumn(label,1);
        grid.Children.Add(label);
        var factory=new FrameworkElementFactory(typeof(ContentPresenter));
        factory.SetValue(ContentPresenter.ContentSourceProperty,"Content");
        btn.Template=new ControlTemplate(btn.GetType()){VisualTree=factory};
        btn.Content=root;
        var fill=Ink(look.Hover);
        void Highlight(){root.Background=btn.IsEnabled && (btn.IsMouseOver || btn.IsKeyboardFocusWithin && Keyboard.FocusedElement==btn && System.Windows.Input.InputManager.Current.MostRecentInputDevice is KeyboardDevice)?fill:Brushes.Transparent;}
        btn.MouseEnter+=(s,e)=>Highlight();
        btn.MouseLeave+=(s,e)=>Highlight();
        btn.GotKeyboardFocus+=(s,e)=>{root.Background=fill;};
        btn.LostKeyboardFocus+=(s,e)=>Highlight();
        if(!btn.IsEnabled)root.Opacity=.5;
        return grid;
    }

    // ToggleButton retains keyboard support and accessible Toggle state. Dragging and
    // clicking share one commit path, so a thumb release never flips the setting twice.
    sealed class SliderThumb
    {
        readonly TrayLook look;
        readonly TranslateTransform offset=new TranslateTransform();
        readonly SolidColorBrush fill=new SolidColorBrush();
        bool previous,drag,moved,applying;
        double start;
        const int Travel=12;
        public SliderThumb(ToggleButton btn,Grid row,TrayLook theme,int n,Func<int,bool,bool> save,Action<string> issue,string error){
            look=theme;previous=btn.IsChecked==true;
            var knob=new Border{Width=16,Height=16,CornerRadius=new CornerRadius(8),Background=Brushes.White,
                Margin=new Thickness(2,0,0,0),HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Center,
                RenderTransform=offset,Effect=new DropShadowEffect{BlurRadius=2,Direction=270,ShadowDepth=.7,Opacity=.2}};
            var track=new Border{Width=32,Height=20,CornerRadius=new CornerRadius(10),Background=fill,
                HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Center,Child=knob};
            track.FlowDirection=FlowDirection.LeftToRight;
            Grid.SetColumn(track,2);
            row.Children.Add(track);
            if(!btn.IsChecked.HasValue)knob.Visibility=Visibility.Hidden;
            Paint(false);
            void Apply(bool value){
                if(applying || !btn.IsEnabled)return;
                applying=true;
                try{
                    if(value!=previous){
                        if(save(n,value)){previous=value;issue(null);}
                        else issue(error);
                    }
                    btn.IsChecked=previous;Paint(true);
                }finally{applying=false;}
            }
            btn.Checked+=(s,e)=>Apply(true);
            btn.Unchecked+=(s,e)=>Apply(false);
            btn.PreviewMouseLeftButtonDown+=(s,e)=>{
                drag=track.IsMouseOver;moved=false;start=e.GetPosition(track).X;
            };
            btn.PreviewMouseMove+=(s,e)=>{
                if(!drag || e.LeftButton!=MouseButtonState.Pressed || !btn.IsMouseCaptured)return;
                double dx=e.GetPosition(track).X-start;
                if(!moved && Math.Abs(dx)<3)return;
                moved=true;
                offset.BeginAnimation(TranslateTransform.XProperty,null);
                offset.X=Math.Max(0,Math.Min(Travel,(previous?Travel:0)+dx));
            };
            btn.PreviewMouseLeftButtonUp+=(s,e)=>{
                if(!drag)return;
                drag=false;
                double dx=e.GetPosition(track).X-start;
                if(!moved && Math.Abs(dx)<3)return;
                e.Handled=true;btn.ReleaseMouseCapture();
                Apply((previous?Travel:0)+dx>=Travel/2);
            };
            btn.LostMouseCapture+=(s,e)=>{drag=false;Paint(true);};
            btn.PreviewKeyDown+=(s,e)=>{
                if(e.Key==Key.Left || e.Key==Key.Right){e.Handled=true;Apply(e.Key==Key.Right);}
            };
        }
        void Paint(bool move){
            double x=previous?Travel:0;
            var color=previous?look.On:look.Off;
            double startX=offset.X;Color startColor=fill.Color;
            offset.BeginAnimation(TranslateTransform.XProperty,null);fill.BeginAnimation(SolidColorBrush.ColorProperty,null);
            offset.X=x;fill.Color=color;
            if(!move || !look.Animate)return;
            var ease=new CubicEase{EasingMode=EasingMode.EaseOut};
            var duration=TimeSpan.FromMilliseconds(155);
            offset.BeginAnimation(TranslateTransform.XProperty,new DoubleAnimation(startX,x,duration){EasingFunction=ease,FillBehavior=FillBehavior.Stop});
            fill.BeginAnimation(SolidColorBrush.ColorProperty,new ColorAnimation(startColor,color,duration){FillBehavior=FillBehavior.Stop});
        }
    }

    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hwnd);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hwnd,IntPtr insert,int left,int top,int w,int h,int flags);
    internal static System.Drawing.Point Anchor(System.Drawing.Rectangle area,System.Drawing.Point at,int w,int h,int margin){
        int x=Math.Max(area.Left+6,Math.Min(at.X-w/2,area.Right-w-6));
        int y=at.Y-h-8;
        if(y<area.Top+6)y=at.Y+8;
        y=Math.Max(area.Top+6,Math.Min(y,area.Bottom-h-6));
        return new System.Drawing.Point(x-margin,y-margin);
    }
    internal void Popup(System.Drawing.Point? anchor=null){
        var at=anchor??Forms.Cursor.Position;
        var area=Forms.Screen.FromPoint(at).WorkingArea;
        Opacity=0;
        var handle=new WindowInteropHelper(this).EnsureHandle();
        SetWindowPos(handle,new IntPtr(-1),at.X,at.Y,0,0,0x15);
        void Place(){
            var scale=VisualTreeHelper.GetDpi(this).DpiScaleX;
            var pos=Anchor(area,at,(int)Math.Ceiling(card.ActualWidth*scale),(int)Math.Ceiling(card.ActualHeight*scale),(int)Math.Round(PaddingAround*scale));
            SetWindowPos(handle,new IntPtr(-1),pos.X,pos.Y,0,0,0x11);
        }
        card.SizeChanged+=(s,e)=>Place();
        Show();UpdateLayout();Place();
        SetForegroundWindow(handle);Activate();alive=true;
        Opacity=1;
        if(look.Animate)BeginAnimation(OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(100)){FillBehavior=FillBehavior.Stop});
    }
    internal FrameworkElement Surface=>card;
}
