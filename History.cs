using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Runtime.InteropServices;

internal sealed class History
{
    public bool? Use,Generate;
    public string UseInfo="无法从本机记录确认是否使用记忆", GenerateInfo="无法从本机记录确认生成设置";
    public string ThreadId;
    const string Sqlite="winsqlite3.dll";
    [DllImport(Sqlite,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_open_v2(byte[] filename,out IntPtr db,int flags,IntPtr vfs);
    [DllImport(Sqlite,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_close(IntPtr db);
    [DllImport(Sqlite,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_prepare16_v2(IntPtr db,[MarshalAs(UnmanagedType.LPWStr)]string query,int length,out IntPtr stmt,IntPtr tail);
    [DllImport(Sqlite,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_bind_text16(IntPtr stmt,int index,[MarshalAs(UnmanagedType.LPWStr)]string value,int length,IntPtr lifetime);
    [DllImport(Sqlite,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_step(IntPtr stmt);
    [DllImport(Sqlite,CallingConvention=CallingConvention.Cdecl)] static extern IntPtr sqlite3_column_text16(IntPtr stmt,int column);
    [DllImport(Sqlite,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_finalize(IntPtr stmt);
    static string Column(IntPtr stmt,int n)=>Marshal.PtrToStringUni(sqlite3_column_text16(stmt,n));
    // Inspect only the initial developer-instruction metadata. Stop before the first user turn.
    internal static bool? Injected(TextReader input) {
        int count=0;
        for(int i=0;i<32 && count<1024*1024;i++) {
            var line=input.ReadLine();
            if(line==null)break;
            count+=line.Length;
            if(line.Contains("\"type\":\"turn_context\"") || line.Contains("\"role\":\"user\""))break;
            if(!line.Contains("\"role\":\"developer\""))continue;
            var kinds=Regex.Match(line, @"""content_item_kinds""\s*:\s*\[([^\]]*)\]");
            if(kinds.Success && kinds.Groups[1].Value.Contains("\"memories.instructions\""))return true;
            if(line.Contains("========= MEMORY_SUMMARY BEGINS ========="))return true;
        }
        // An absent memory block does not prove that the switch was off.
        return null;
    }
    static bool? InitialContext(string file,string id) {
        if(string.IsNullOrWhiteSpace(file))return null;
        if(file.StartsWith(@"\\?\"))file=file.Substring(4);
        var path=Path.GetFullPath(file);
        var root=Path.GetFullPath(Path.Combine(Settings.Home,"sessions"))+Path.DirectorySeparatorChar;
        if(!path.StartsWith(root,StringComparison.OrdinalIgnoreCase) || !path.EndsWith(id+".jsonl",StringComparison.OrdinalIgnoreCase))return null;
        using var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
        using var reader=new StreamReader(stream,Encoding.UTF8,true,4096);
        return Injected(reader);
    }
    public static History Read(string title) {
        var result=new History();
        if(string.IsNullOrWhiteSpace(title))return result;
        IntPtr db=IntPtr.Zero,stmt=IntPtr.Zero;
        try {
            var file=Path.Combine(Settings.Home,"state_5.sqlite");
            if(!File.Exists(file) || sqlite3_open_v2(Encoding.UTF8.GetBytes(file+"\0"),out db,1,IntPtr.Zero)!=0)return result;
            const string query="SELECT id,memory_mode,rollout_path FROM threads WHERE name=?1 OR ((name IS NULL OR name='') AND title=?1) LIMIT 2";
            if(sqlite3_prepare16_v2(db,query,-1,out stmt,IntPtr.Zero)!=0 ||
               sqlite3_bind_text16(stmt,1,title,-1,new IntPtr(-1))!=0 || sqlite3_step(stmt)!=100)return result;
            var id=Column(stmt,0);var mode=Column(stmt,1);var log=Column(stmt,2);
            if(!Guid.TryParseExact(id,"D",out _) || sqlite3_step(stmt)!=101)return result;
            result.ThreadId=id;
            if(mode=="enabled" || mode=="disabled") {
                result.Generate=mode=="enabled";
                result.GenerateInfo="来自本机保存的会话生成设置";
            }
            result.Use=InitialContext(log,id);
            if(result.Use==true)result.UseInfo="本次聊天开始时已载入记忆";
        } catch (Exception) { /* A missing or incompatible local store is not an OFF setting. */ }
        finally {
            if(stmt!=IntPtr.Zero)sqlite3_finalize(stmt);
            if(db!=IntPtr.Zero)sqlite3_close(db);
        }
        return result;
    }
}
