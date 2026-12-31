using System;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Runtime.InteropServices;
using System.Web.Script.Serialization;
using Microsoft.Win32;
using Map=System.Collections.Generic.Dictionary<string,object>;

// Read only the current desktop owner's appearance keys. No access to chat text.
internal sealed class TrayLook
{
    public bool Dark,Animate,Pointer;
    public double Size;
    public Color Surface,Text,Dim,Line,Hover,On,Off;
    public static SolidColorBrush Ink(Color c){var b=new SolidColorBrush(c);b.Freeze();return b;}
    static Color Hex(string s)=>(Color)ColorConverter.ConvertFromString(s);
    static string Str(Map m,string key) => m!=null && m.TryGetValue(key,out var v)? v as string:null;
    static string Accent(string name,bool dark){
        switch(name?.ToLowerInvariant()){
            case "red":return dark?"#FF7066":"#DC4239";
            case "cyan":return "#00B1FF";
            case "lime":return "#B6D80B";
            case "magenta":return "#DD6ADC";
            case "slate":return dark?"#6E8EB5":"#7C9CC3";
            case "neutral":return dark?"#F4F4F4":"#191919";
            case "orange":return "#FF8066";
            case "yellow":return "#FFCC38";
            case "green":return "#04BB9F";
            case "teal":return dark?"#26BCA8":"#008E82";
            case "purple":case "violet":return "#A25BFF";
            case "pink":return "#FA70AB";
            case "monochrome":case "black":return dark?"#E4E4E7":"#242424";
            default:return "#0084FF";
        }
    }
    internal static TrayLook Parse(string snapshot,string palette,bool systemDark,bool motion,bool high=false){
        var json=new JavaScriptSerializer{MaxJsonLength=65536};
        Map style=null,colors=null;
        try{
            if(snapshot!=null && json.DeserializeObject(snapshot) is object[] entries && entries.Length>0){
                string fingerprint=Str(entries[entries.Length-1] as Map,"fingerprint");
                if(fingerprint!=null)style=json.DeserializeObject(fingerprint) as Map;
            }
        }catch(Exception){/* The tray stays usable if the client changes its schema. */}
        try{if(palette!=null)colors=json.DeserializeObject(palette) as Map;}
        catch(Exception){/* Keep the appearance settings even when the palette is invalid. */}
        var mode=Str(style,"configuredMode")??"";
        bool dark=mode.EndsWith("_DARK") || (!mode.EndsWith("_LIGHT") && systemDark);
        var reduced=Str(style,"reducedMotion")??"";
        var contrast=Str(style,"contrastPreference")??"";
        high=high || contrast.EndsWith("_MORE") || contrast.EndsWith("_HIGH");
        double size=14;
        if(style!=null && style.TryGetValue("uiFontSizePx",out var raw) && raw is int px)size=Math.Max(11,Math.Min(22,px));
        var p=new TrayLook{
            Size=size,Dark=dark,Pointer=style!=null && style.TryGetValue("pointerCursors",out var pc) && pc is bool use && use,
            Animate=reduced.EndsWith("_OFF") || (motion && !reduced.EndsWith("_ALWAYS") && !reduced.EndsWith("_ON") && !reduced.EndsWith("_REDUCE") && !reduced.EndsWith("_ENABLED")),
            Surface=Hex(dark?"#282828":"#FFFFFF"),Text=Hex(dark?"#F4F4F4":"#191919"),
            Dim=Hex(dark?"#C9C9C9":"#424242"),Line=Hex(dark?"#494949":"#E7E7E7"),
            Hover=Hex(dark?"#3A3A3A":"#F2F2F2"),Off=Hex(dark?"#656565":"#C6C6CA"),
            On=Hex(Accent(Str(colors,dark?"dark":"light"),dark))
        };
        if(high){p.Text=p.Dim=dark?Colors.White:Colors.Black;p.Line=p.Off=dark?Hex("#898989"):Hex("#777777");}
        return p;
    }

    const string Db="winsqlite3.dll";
    [DllImport(Db,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_open_v2(byte[] file,out IntPtr db,int flags,IntPtr vfs);
    [DllImport(Db,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_prepare16_v2(IntPtr db,[MarshalAs(UnmanagedType.LPWStr)]string sql,int n,out IntPtr st,IntPtr tail);
    [DllImport(Db,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_step(IntPtr st);
    [DllImport(Db,CallingConvention=CallingConvention.Cdecl)] static extern IntPtr sqlite3_column_text16(IntPtr st,int n);
    [DllImport(Db,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_finalize(IntPtr st);
    [DllImport(Db,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_close(IntPtr db);
    public static TrayLook Read(){
        bool dark=false;
        try{ dark=Convert.ToInt32(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","AppsUseLightTheme",1))==0; }catch(Exception){}
        IntPtr db=IntPtr.Zero,st=IntPtr.Zero;
        string snapshot=null,accents=null;
        try{
            string file=Path.Combine(Settings.Home,".codex-global-state.sqlite");
            const string sql=@"SELECT key,value FROM settings
              WHERE scope='electron-owner-atoms:' || (SELECT trim(value,'""') FROM settings
                WHERE scope='global' AND key='electron-renderer-content-owner')
              AND key IN ('appearance-accents','appearance-analytics-snapshots-v1') AND length(value)<65536";
            if(File.Exists(file) && sqlite3_open_v2(Encoding.UTF8.GetBytes(file+"\0"),out db,1,IntPtr.Zero)==0 &&
                sqlite3_prepare16_v2(db,sql,-1,out st,IntPtr.Zero)==0){
                while(sqlite3_step(st)==100){
                    var key=Marshal.PtrToStringUni(sqlite3_column_text16(st,0));
                    var value=Marshal.PtrToStringUni(sqlite3_column_text16(st,1));
                    if(key=="appearance-accents")accents=value;else snapshot=value;
                }
            }
        }catch(Exception){}finally{
            if(st!=IntPtr.Zero)sqlite3_finalize(st);
            if(db!=IntPtr.Zero)sqlite3_close(db);
        }
        return Parse(snapshot,accents,dark,SystemParameters.ClientAreaAnimation,SystemParameters.HighContrast);
    }
}
