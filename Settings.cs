using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Linq;

internal static class Settings
{
    public static readonly string Home=Environment.GetEnvironmentVariable("CODEX_HOME") ??
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".codex");
    public static string Config=>Path.Combine(Home,"config.toml");
    static readonly UTF8Encoding Utf8=new UTF8Encoding(false,true);
    public static Pair Read()=>Pair.Parse(File.ReadLines(Config,Utf8));
    public static string Edit(string original,int index,bool enabled)
    {
        if(index!=0 && index!=1)throw new ArgumentOutOfRangeException(nameof(index));
        var key=index==0?"use_memories":"generate_memories";
        var val=enabled?"true":"false";
        string nl=original.Contains("\r\n")?"\r\n":"\n";
        var lines=original.Split(new[]{nl},StringSplitOptions.None);
        int section=-1,changed=-1;
        string current="";
        for(int i=0;i<lines.Length;i++){
            var content=lines[i].Split('#')[0].Trim();
            if(content.Contains("\"\"\"") || content.Contains("'''"))
                throw new InvalidOperationException("配置含多行字符串，请手动设置记忆默认值。");
            if(content.StartsWith("[")){
                current=content;
                if(current=="[memories]"){
                    if(section>=0)throw new InvalidOperationException("存在重复的记忆配置。");
                    section=i;
                }
                continue;
            }
            string prefix=current=="[memories]"?"":current==""?@"memories\.":null;
            if(prefix==null)continue;
            var m=Regex.Match(lines[i],@"^(\s*"+prefix+key+@"\s*=\s*)(true|false)(\s*(?:#.*)?)$");
            if(m.Success){
                if(changed>=0)throw new InvalidOperationException("存在重复的记忆开关。");
                lines[i]=m.Groups[1].Value+val+m.Groups[3].Value;
                changed=i;
            }else if(Regex.IsMatch(content,"^"+prefix+key+@"\s*=")){
                throw new InvalidOperationException("无法安全识别记忆配置。");
            }
        }
        if(changed>=0)return string.Join(nl,lines);
        if(section>=0){
            lines[section]+=nl+key+" = "+val;
            return string.Join(nl,lines);
        }
        if(Regex.IsMatch(original,@"(?m)^\s*memories\."))return "memories."+key+" = "+val+nl+original;
        return original.TrimEnd('\r','\n')+nl+nl+"[memories]"+nl+key+" = "+val+nl;
    }
    public static void Save(string path,int index,bool enabled)
    {
        var bytes=File.ReadAllBytes(path);
        bool bom=bytes.Take(3).SequenceEqual(new byte[]{239,187,191});
        var original=Utf8.GetString(bytes,bom?3:0,bytes.Length-(bom?3:0));
        var edited=Edit(original,index,enabled);
        if(edited==original)return;
        var temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            using(var stream=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            using(var writer=new StreamWriter(stream,new UTF8Encoding(bom,true)))writer.Write(edited);
            if(Pair.Parse(File.ReadLines(temp))[index]!=enabled || !File.ReadAllBytes(path).SequenceEqual(bytes))
                throw new InvalidOperationException("设置刚刚发生变化，请重新打开菜单。");
            File.Replace(temp,path,null);
        }finally{if(File.Exists(temp))File.Delete(temp);}
    }
}
