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
    static Dictionary<string,TrayStrings> Load(){
        var table=new Dictionary<string,TrayStrings>(StringComparer.OrdinalIgnoreCase);
        using var stream=typeof(TrayStrings).Assembly.GetManifestResourceStream("TrayStrings.txt");
        using var reader=new StreamReader(stream);
        string line;
        while((line=reader.ReadLine())!=null){
            if(string.IsNullOrWhiteSpace(line))continue;
            string[] fields=line.Split('|');
            if(fields.Length!=8 || fields.Any(string.IsNullOrWhiteSpace))throw new FormatException("Incomplete tray translation");
            table.Add(fields[0],new TrayStrings(fields));
        }
        return table;
    }
    readonly string[] fields;
    TrayStrings(string[] row){fields=row;}
    public string Code=>fields[0];
    public string Title=>fields[1];
    public string Label(int row)=>fields[row+2];
    public string ReadError=>fields[6];
    public string SaveError=>fields[7];
    public bool Rtl=>Code=="ar" || Code=="fa" || Code=="ur";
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
