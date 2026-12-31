using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Runtime.InteropServices;
using System.Web.Script.Serialization;

internal sealed class History
{
    public bool? Use,Generate;
    internal enum Source {Unknown,Native,Local,Injected}
    internal Source UseInfo,GenerateInfo;
    public string ThreadId;
    internal bool Logged;
    const string Sqlite="winsqlite3.dll";
    [DllImport(Sqlite,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_open_v2(byte[] filename,out IntPtr db,int flags,IntPtr vfs);
    [DllImport(Sqlite,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_close(IntPtr db);
    [DllImport(Sqlite,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_prepare16_v2(IntPtr db,[MarshalAs(UnmanagedType.LPWStr)]string query,int length,out IntPtr stmt,IntPtr tail);
    [DllImport(Sqlite,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_bind_text16(IntPtr stmt,int index,[MarshalAs(UnmanagedType.LPWStr)]string value,int length,IntPtr lifetime);
    [DllImport(Sqlite,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_step(IntPtr stmt);
    [DllImport(Sqlite,CallingConvention=CallingConvention.Cdecl)] static extern IntPtr sqlite3_column_text16(IntPtr stmt,int column);
    [DllImport(Sqlite,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_finalize(IntPtr stmt);
    static string Column(IntPtr stmt,int n)=>Marshal.PtrToStringUni(sqlite3_column_text16(stmt,n));
    static IEnumerable<string[]> Rows(string file,string sql,int width,params string[] args){
        IntPtr db=IntPtr.Zero,stmt=IntPtr.Zero;
        try{
            if(!File.Exists(file) || sqlite3_open_v2(Encoding.UTF8.GetBytes(file+"\0"),out db,1,IntPtr.Zero)!=0)yield break;
            if(sqlite3_prepare16_v2(db,sql,-1,out stmt,IntPtr.Zero)!=0)yield break;
            for(int i=0;i<args.Length;i++)
                if(sqlite3_bind_text16(stmt,i+1,args[i],-1,new IntPtr(-1))!=0)yield break;
            int status;
            while((status=sqlite3_step(stmt))==100){
                var row=new string[width];
                for(int i=0;i<width;i++)row[i]=Column(stmt,i);
                yield return row;
            }
            // A busy result after one row must not be mistaken for a unique match.
            if(status!=101)throw new IOException("Incomplete history query");
        }finally{
            if(stmt!=IntPtr.Zero)sqlite3_finalize(stmt);
            if(db!=IntPtr.Zero)sqlite3_close(db);
        }
    }

    // The desktop records a focused route per owner, not per window. It is only a
    // disambiguator. Never accept it without matching the visible conversation title.
    internal static string ActiveRoute(string home=null){
        const string query=@"SELECT value FROM settings WHERE scope='electron-owner-atoms:' ||
          (SELECT trim(value,'""') FROM settings WHERE scope='global' AND key='electron-renderer-content-owner')
          AND key='desktop-last-route-v1' AND length(value)<8192 LIMIT 1";
        try{
            var raw=Rows(Path.Combine(home??Settings.Home,".codex-global-state.sqlite"),query,1).FirstOrDefault()?[0];
            if(raw==null)return null;
            var value=new JavaScriptSerializer{MaxJsonLength=8192}.DeserializeObject(raw);
            object route=value;
            if(value is Dictionary<string,object> obj)obj.TryGetValue("route",out route);
            if(route is string path && path.StartsWith("/local/",StringComparison.Ordinal) &&
               Guid.TryParseExact(path.Substring(7),"D",out var id))return id.ToString("D");
        }catch(Exception){/* Some versions don't persist the active route. */}
        return null;
    }

    static bool? Flag(string text){
        if(text=="true" || text=="1")return true;
        if(text=="false" || text=="0")return false;
        return null;
    }
    void ReadFlags(string home){
        // Use the indexed thread_id. Only return the two flags from structured
        // feedback metadata, never search message text for a memory preference.
        const string sql=@"WITH recent(tags) AS (
            SELECT substr(feedback_log_body,instr(feedback_log_body,'tags_json={')+10)
            FROM logs WHERE thread_id=?1 AND target='feedback_tags'
              AND instr(feedback_log_body,'tags_json={')>0
              AND (instr(feedback_log_body,'memories.use_memories')>0 OR instr(feedback_log_body,'memories.generate_memories')>0)
            ORDER BY ts DESC,ts_nanos DESC,id DESC LIMIT 4)
          SELECT json_extract(tags,'$.""memories.use_memories""'),
                 json_extract(tags,'$.""memories.generate_memories""')
          FROM recent WHERE json_valid(tags)";
        try{
            var rows=Rows(Path.Combine(home,"logs_2.sqlite"),sql,2,ThreadId).ToArray();
            bool? Confirmed(int index){
                var values=rows.Select(r=>Flag(r[index])).Where(x=>x.HasValue).Distinct().ToArray();
                return values.Length==1?values[0]:null;
            }
            Use=Confirmed(0);
            Generate=Confirmed(1);
            if(Use.HasValue)UseInfo=Source.Native;
            if(Generate.HasValue)GenerateInfo=Source.Native;
            Logged=Use.HasValue && Generate.HasValue;
        }catch(Exception){/* Log rotation or missing JSON support must not break the state fallback. */}
    }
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
    static bool? InitialContext(string home,string file,string id) {
        if(string.IsNullOrWhiteSpace(file))return null;
        if(file.StartsWith(@"\\?\"))file=file.Substring(4);
        var path=Path.GetFullPath(file);
        var root=Path.GetFullPath(Path.Combine(home,"sessions"))+Path.DirectorySeparatorChar;
        if(!path.StartsWith(root,StringComparison.OrdinalIgnoreCase) || !path.EndsWith(id+".jsonl",StringComparison.OrdinalIgnoreCase))return null;
        using var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
        using var reader=new StreamReader(stream,Encoding.UTF8,true,4096);
        return Injected(reader);
    }
    public static History Read(string title)=>Read(title,ActiveRoute());
    internal static History Read(string title,string route,string home=null) {
        var result=new History();
        if(string.IsNullOrWhiteSpace(title))return result;
        home=home??Settings.Home;
        try {
            var file=Path.Combine(home,"state_5.sqlite");
            const string query="SELECT id,memory_mode,rollout_path FROM threads WHERE (name=?1 OR ((name IS NULL OR name='') AND title=?1))";
            var row=route==null?null:Rows(file,query+" AND id=?2",3,title,route).FirstOrDefault();
            if(row==null){
                var matches=Rows(file,query+" LIMIT 2",3,title).ToArray();
                if(matches.Length!=1)return result;
                row=matches[0];
            }
            var id=row[0];var mode=row[1];var log=row[2];
            if(!Guid.TryParseExact(id,"D",out _))return result;
            result.ThreadId=id;
            result.ReadFlags(home);
            if(!result.Generate.HasValue && (mode=="enabled" || mode=="disabled")) {
                result.Generate=mode=="enabled";
                result.GenerateInfo=Source.Local;
            }
            if(!result.Use.HasValue){
                result.Use=InitialContext(home,log,id);
                if(result.Use==true)result.UseInfo=Source.Injected;
            }
        } catch (Exception) { /* A missing or incompatible local store is not an OFF setting. */ }
        return result;
    }
}
