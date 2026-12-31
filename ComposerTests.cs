using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using Rectangle=System.Drawing.Rectangle;

// Measure the actual WPF controls without showing a window or reading local settings.
internal static class ComposerTests
{
    public static void Run(Action<bool,string> check){
        var languages=TrayStrings.Languages.ToArray();
        check(languages.Length==66,"composer locale count");
        check(!NativeNames.MemoryOption("Other") && !NativeNames.Candidates("Other").Any() &&
            !NativeNames.ComposerButton("Other"),"reject unrelated controls");
        check(TrayStrings.Parse(new[]{"desktop.localeOverride = 'auto'"},"ja-JP").Composer.Title(0)=="メモリを使用" &&
            TrayStrings.Parse(new[]{"[desktop]","localeOverride = 'system'"},"de-DE").Code=="de-DE" &&
            TrayStrings.Resolve("xx-ZZ").Composer.Title(1)=="Generate memories","composer fallback languages");
        foreach(var language in languages){
            var layout=new ComposerLayout(language);
            var strings=language.Composer;
            int full=layout.Width(false,false),shorter=layout.Width(true,false),icons=layout.Width(true,true);
            string code=language.Code;
            var native=language.Native;
            check(TrayStrings.Parse(new[]{"[desktop]","localeOverride = '"+code+"'"},"en-US")==language &&
                TrayStrings.Parse(new[]{"desktop.localeOverride = '"+code+"'"},"en-US")==language,"shared locale "+code);
            check(NativeNames.ComposerButton(native.AddFiles) && NativeNames.ComposerButton(native.Permissions)
                && NativeNames.MemoryOption(native.Option),"composer commands "+code);
            var actions=new[]{native.Done};
            var switches=new[]{native.Generate,native.Use};
            check(NativeNames.Candidates(native.Dialog).Any(n=>n.Matches(switches,actions) &&
                n.Use==native.Use && n.Generate==native.Generate),"reordered native switches "+code);
            check(!native.Matches(new[]{native.Use},actions) && !native.Matches(new[]{native.Use,native.Use,native.Generate},actions)
                && !native.Matches(switches,Array.Empty<string>()) && !native.Matches(switches,new[]{native.Done,native.Done}),
                "reject ambiguous or incomplete dialogs "+code);
            check(strings.CheckDraft.Contains("/memories") && strings.Status(true)!=strings.Status(false) &&
                strings.Status(false)!=strings.Status(null),"localized feedback "+code);
            check(full>=shorter && shorter>=icons && icons==146,"composer widths "+code);
            check(strings.Title(0)!=strings.Title(1) && strings.Short(0)!=strings.Short(1),"distinct controls "+code);

            // Exactly enough room at 150% scaling, including the padding on each side.
            Location Fit(int pixels){
                var right=new Rectangle(126+pixels,60,80,42);
                var buttons=new[]{right,new Rectangle(10,60,42,42),new Rectangle(52,60,74,42)};
                return Location.Fit(new Rectangle(0,0,right.Right+8,110),buttons,layout);
            }
            check(Fit((int)Math.Round(icons*1.5)+17)==null,"hide when one pixel short "+code);
            foreach(var mode in new[]{(small:false,icon:false),(small:true,icon:false),(small:true,icon:true)}){
                int width=layout.Width(mode.small,mode.icon);
                int pixels=(int)Math.Round(width*1.5);
                var fit=Fit(pixels+18);
                string id=$"{code} small={mode.small} icons={mode.icon}";
                check(fit!=null && fit.Box==new Rectangle(135,60,pixels,42) &&
                    fit.Small==(width<full) && fit.Icons==(width<shorter),"composer fit "+id);

                foreach(bool locked in new[]{false,true}){
                    int request=-2;
                    var history=locked?new History{Use=null,Generate=true}:null;
                    var strip=layout.Strip(mode.small,mode.icon,locked,new Pair(true,false),!locked,history,n=>request=n);
                    var size=new Size(width,28);
                    strip.Measure(size);strip.Arrange(new Rect(size));strip.UpdateLayout();
                    check(Math.Abs(strip.DesiredSize.Width-width)<.1 && strip.ActualHeight==28,"strip bounds "+id);
                    for(int i=0;i<2;i++){
                        var box=(Border)strip.Children[i*2];
                        var row=(StackPanel)box.Child;
                        var label=(FrameworkElement)row.Children[0];
                        var track=(Border)row.Children[1];
                        string key=$"{id} index={i} readOnly={locked}";
                        string title=strings.Title(i);
                        string name=AutomationProperties.GetName(box);
                        bool? state=locked?(i==0?(bool?)null:true):i==0;
                        check(!string.IsNullOrWhiteSpace(title) && name.Contains(title) && name.Contains(strings.Status(state)) &&
                            (!locked || name.Contains(strings.ReadOnly)) && box.ToolTip!=null,"accessible title and state "+key);
                        var tip=(ToolTip)box.ToolTip;
                        check(tip.Content.ToString().Contains(name) && tip.Content.ToString().Contains(locked?
                            strings.Evidence(History.Source.Unknown):strings.Check) &&
                            tip.FlowDirection==(language.Rtl?FlowDirection.RightToLeft:FlowDirection.LeftToRight),"tooltip "+key);
                        check(label.ActualWidth>0 && label.ActualHeight>0 && label.ActualHeight<=box.ActualHeight &&
                            label.DesiredSize.Width+track.DesiredSize.Width<=box.ActualWidth+.1,"label fits "+key);
                        if(mode.icon){
                            check(!(label is TextBlock glyph) || (glyph.Text!=title && glyph.Text!=strings.Short(i)),"icon "+key);
                        }else{
                            var text=(TextBlock)label;
                            check(text.Text==(mode.small?strings.Short(i):title) &&
                                text.FlowDirection==(language.Rtl?FlowDirection.RightToLeft:FlowDirection.LeftToRight),"label "+key);
                        }
                        check(track.FlowDirection==FlowDirection.LeftToRight && track.ActualWidth==27,"track direction "+key);
                        var labelX=label.TranslatePoint(new Point(label.ActualWidth/2,0),strip).X;
                        var trackX=track.TranslatePoint(new Point(track.ActualWidth/2,0),strip).X;
                        var gap=Math.Abs(trackX-labelX)-(track.ActualWidth+label.ActualWidth)/2;
                        check(gap>=5.9 && (trackX<labelX)==language.Rtl,"visual label spacing "+key);
                        if(locked && i==0)check(track.Child is TextBlock mark && mark.Text=="?","unknown "+key);
                        else {
                            var knob=(Border)track.Child;
                            var center=knob.TranslatePoint(new Point(knob.ActualWidth/2,0),strip);
                            check((center.X>trackX)==(locked || i==0),"knob position "+key);
                        }
                        // Raise only local routed events. Never synthesize system input.
                        foreach(bool left in new[]{true,false}){
                            request=-2;
                            box.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice,0,left?MouseButton.Left:MouseButton.Right){
                                RoutedEvent=left?UIElement.MouseLeftButtonUpEvent:UIElement.MouseRightButtonUpEvent});
                            check(request==(locked?-2:left?i:-1),"click routing "+key);
                        }
                    }
                }
            }
        }
    }
}
