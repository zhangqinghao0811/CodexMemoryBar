using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Shapes;

// Measure on the WPF dispatcher once per language. The observer only reads the
// resulting widths, so it can choose a layout before moving the overlay.
internal sealed class ComposerLayout
{
    internal readonly TrayStrings Language;
    readonly ComposerStrings strings;
    readonly FontFamily font;
    readonly XmlLanguage locale;
    readonly FlowDirection direction;
    readonly int[] full=new int[2],compact=new int[2];
    const int Gap=4, Minimum=71;
    internal ComposerLayout(TrayStrings language){
        Language=language;
        strings=language.Composer;
        font=new FontFamily(language.FontName);
        locale=XmlLanguage.GetLanguage(language.Code);
        direction=language.Rtl?FlowDirection.RightToLeft:FlowDirection.LeftToRight;
        for(int i=0;i<2;i++){
            compact[i]=Math.Max(Minimum,Measure(strings.Short(i)));
            full[i]=Math.Max(Math.Max(101,compact[i]),Measure(strings.Title(i)));
        }
    }
    TextBlock Label(string text)=>new TextBlock{
        Text=text,FontFamily=font,FontSize=12.7,Language=locale,FlowDirection=direction,
        VerticalAlignment=VerticalAlignment.Center
    };
    int Measure(string text){
        var label=Label(text);
        label.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
        // 27 for the track, 6 for the gap, 6 horizontal padding on either side.
        return (int)Math.Ceiling(label.DesiredSize.Width)+45;
    }
    int Width(int index,bool small,bool icons)=>icons?Minimum:small?compact[index]:full[index];
    internal int Width(bool small,bool icons)=>Width(0,small,icons)+Gap+Width(1,small,icons);

    static Brush Ink(string hex)=>(Brush)new BrushConverter().ConvertFromString(hex);
    internal StackPanel Strip(bool small,bool icons,bool dark,Pair state,bool verified,History history,Action<int> request){
        var strip=new StackPanel{Orientation=Orientation.Horizontal,Height=28};
        for(int i=0;i<2;i++){
            if(i!=0)strip.Children.Add(new Border{Width=Gap});
            strip.Children.Add(Button(i,small,icons,dark,state,verified,history,request));
        }
        return strip;
    }
    Border Button(int index,bool small,bool icons,bool dark,Pair state,bool verified,History history,Action<int> request){
        bool locked=history!=null;
        bool? observed=locked ? (index==0?history.Use:history.Generate) : state[index];
        bool on=observed==true;
        string title=strings.Title(index);
        var foreground=Ink(locked?(dark?"#A8ACB1":"#868B91"):(dark?"#EBEDF0":"#373B42"));
        var stack=new StackPanel{Orientation=Orientation.Horizontal,
            HorizontalAlignment=HorizontalAlignment.Center,FlowDirection=direction};
        if(icons){
            stack.Children.Add(new Path{Data=TrayMenu.IconGeometry(index),Stroke=foreground,
                StrokeThickness=1.5,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,
                StrokeLineJoin=PenLineJoin.Round,Width=20,Height=20,VerticalAlignment=VerticalAlignment.Center});
        }else{
            var label=Label(small?strings.Short(index):title);
            label.Foreground=foreground;
            stack.Children.Add(label);
        }
        var knob=new Border{Width=12,Height=12,Background=Brushes.White,CornerRadius=new CornerRadius(7),
            HorizontalAlignment=on?HorizontalAlignment.Right:HorizontalAlignment.Left,
            VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(2)};
        var track=new Border{Width=27,Height=16,CornerRadius=new CornerRadius(8),Child=knob,
            FlowDirection=FlowDirection.LeftToRight,
            Background=Ink(locked?(on?(dark?"#76B4F3":"#79B8F6"):(dark?"#44484F":"#DADDE1")):
                on?(dark?"#419EFF":"#1684EE"):(dark?"#656B74":"#B9BEC7")),
            // StackPanel mirrors the margin for RTL. The thumb itself stays LTR.
            Margin=new Thickness(6,0,0,0)};
        if(!observed.HasValue)track.Child=new TextBlock{Text="?",FontSize=12,
            HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,
            Foreground=Ink(dark?"#F0F0F0":"#555D68")};
        stack.Children.Add(track);
        var box=new Border{Child=stack,Height=28,Width=Width(index,small,icons),Background=Brushes.Transparent,
            Cursor=locked?Cursors.Arrow:Cursors.Hand,CornerRadius=new CornerRadius(8),Language=locale};
        string caption=title+" · "+strings.Status(observed);
        if(locked)caption+=" · "+strings.ReadOnly;
        else if(!verified)caption+=" · "+strings.Defaults;
        AutomationProperties.SetName(box,caption);
        string detail=locked?strings.Evidence(index==0?history.UseInfo:history.GenerateInfo):
            strings.Hint(index)+"\n"+strings.Check;
        AutomationProperties.SetHelpText(box,detail);
        box.ToolTip=new ToolTip{Content=caption+"\n"+detail,FlowDirection=direction,Language=locale,FontFamily=font};
        if(locked)return box;
        ToolTipService.SetInitialShowDelay(box,650);
        box.MouseEnter+=(s,e)=>box.Background=Ink(dark?"#18FFFFFF":"#0D000000");
        box.MouseLeave+=(s,e)=>box.Background=Brushes.Transparent;
        box.MouseLeftButtonUp+=(s,e)=>request(index);
        box.MouseRightButtonUp+=(s,e)=>request(-1);
        return box;
    }
}
