using System;
using System.IO;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Collections.Generic;

internal sealed class TrayStrings
{
    static readonly Dictionary<string,TrayStrings> All=Load();
    public static IEnumerable<TrayStrings> Languages=>All.Values;
    static Dictionary<string,string[]> ReadRows(string resource,int columns){
        var table=new Dictionary<string,string[]>(StringComparer.OrdinalIgnoreCase);
        using var stream=typeof(TrayStrings).Assembly.GetManifestResourceStream(resource);
        using var reader=new StreamReader(stream);
        string line;
        while((line=reader.ReadLine())!=null){
            if(string.IsNullOrWhiteSpace(line))continue;
            string[] fields=line.Split('|');
            if(fields.Length!=columns || fields.Any(string.IsNullOrWhiteSpace))throw new FormatException("Incomplete row in "+resource);
            table.Add(fields[0],fields);
        }
        return table;
    }
    static Dictionary<string,TrayStrings> Load(){
        var tray=ReadRows("TrayStrings.txt",8);
        var composer=ReadRows("ComposerStrings.txt",17);
        var native=ReadRows("NativeNames.txt",9);
        if(tray.Count!=composer.Count || tray.Count!=native.Count)
            throw new FormatException("Language tables differ");
        return tray.ToDictionary(row=>row.Key,row=>new TrayStrings(row.Value,composer[row.Key],native[row.Key]),
            StringComparer.OrdinalIgnoreCase);
    }
    readonly string[] fields;
    TrayStrings(string[] row,string[] composer,string[] native){
        fields=row;
        Native=new NativeNames(native);
        Composer=new ComposerStrings(composer,Native);
    }
    internal NativeNames Native {get;}
    internal ComposerStrings Composer {get;}
    public string Code=>fields[0];
    public string Title=>fields[1];
    public string Label(int row)=>fields[row+2];
    public string ReadError=>fields[6];
    public string SaveError=>fields[7];
    public bool Rtl=>Code=="ar" || Code=="fa" || Code=="ur";
    internal string FontName=>Code=="zh-CN"?"Microsoft YaHei UI":
        Code.StartsWith("zh-")?"Microsoft JhengHei UI":"Segoe UI Variable Text, Global User Interface";
    internal static TrayStrings Resolve(string code) {
        var tag=(code??"").Trim().Replace('_','-');
        if(All.TryGetValue(tag,out var language))return language;
        string lower=tag.ToLowerInvariant();
        switch(lower.Split('-')[0]){
            case "zh":return All[lower.Contains("-hk") || lower.Contains("-mo")?"zh-HK":
                lower.Contains("-hant") || lower.Contains("-tw")?"zh-TW":"zh-CN"];
            case "hi":return All[lower.Contains("-latn")?"hi-Latn":"hi-IN"];
            case "es":return All["es-419"];
            case "fr":return All["fr-FR"];
            case "pt":return All["pt-BR"];
            case "fil":return All["tl"];
            case "no":return All["nb-NO"];
        }
        return All.Values.FirstOrDefault(x=>x.Code.Split('-')[0]==lower.Split('-')[0])??All["en"];
    }
    internal static TrayStrings Parse(IEnumerable<string> lines,string system){
        string section="";
        foreach(string raw in lines){
            var l=raw.Split('#')[0].Trim();
            if(l.StartsWith("[")){section=l;continue;}
            if(section!="" && section!="[desktop]")continue;
            var match=Regex.Match(l,(section==""?@"^desktop\.":"^")+@"localeOverride\s*=\s*[""']([\w-]+)[""']$");
            if(match.Success){
                var code=match.Groups[1].Value;
                if(code=="auto" || code=="system")break;
                return Resolve(code);
            }
        }
        return Resolve(system);
    }
    public static TrayStrings Read(){
        string system=CultureInfo.CurrentUICulture.Name;
        try{return Parse(File.ReadLines(Settings.Config),system);}
        catch(IOException){return Resolve(system);}
        catch(UnauthorizedAccessException){return Resolve(system);}
    }
}
