using System;
using System.Drawing;
using System.Linq;
using System.IO;
using System.Text;

static class Tests
{
    static int count;
    static void Check(bool ok,string name) {
        if(!ok) throw new Exception(name);
        count++;
    }
    // Opt-in only. Use an independent, uniquely named task with the installed executable.
    static void StartupTest(){
        string exe=Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"..","MemoryBar.exe"));
        Check(File.Exists(exe),"build MemoryBar first");
        string name="CodexMemoryBar-Test-"+Guid.NewGuid().ToString("N");
        var service=new Scheduler.TaskScheduler();
        service.Connect();
        var folder=service.GetFolder(@"\");
        var first=new FollowStartup(name,exe);
        Check(!first.Enabled,"no previous task");
        try{
            Check(first.EnsureFirstRun() && first.Enabled,"first launch enables");
            Check(!new FollowStartup(name,exe).EnsureFirstRun(),"already installed");
            Check(first.Set(false) && !first.Enabled,"disabled");
            var second=new FollowStartup(name,exe);
            Check(!second.EnsureFirstRun() && !second.Enabled,"manual launch preserves opt-out");
            bool refused=false;
            try{new FollowStartup(name).Set(true);}catch(InvalidOperationException){refused=true;}
            Check(refused && !second.Enabled,"reject another executable");
            Check(second.Set(true) && new FollowStartup(name,exe).Enabled,"re-enable");
            Console.WriteLine("First launch, repeated launch, opt-out, conflict protection and re-enable passed.");
        }finally{
            try{
                var task=folder.GetTask(name);
                if(task.Definition.Actions.Count==1 && task.Definition.Actions[1] is Scheduler.IExecAction a &&
                   a.Path==exe)folder.DeleteTask(name,0);
            } catch(Exception e) when(e.HResult==unchecked((int)0x80070002)){}
        }
        Check(!first.Enabled,"temporary task removed");
    }
    [STAThread]
    public static void Main(string[] args) {
        if(args.Contains("--startup"))StartupTest();
        var body=new Rectangle(1563,1917,1105,147);
        var controls=new[]{new Rectangle(1575,2010,43,42),new Rectangle(1617,2010,105,42),
            new Rectangle(2360,2010,188,42),new Rectangle(2559,2010,43,42),new Rectangle(2613,2010,43,42)};
        var fit=Location.Fit(body,controls);
        Check(fit.Box==new Rectangle(1731,2010,309,42) && !fit.Small,"150% placement");
        Check(Location.Fit(body,controls.Reverse().ToArray()).Box==fit.Box,"button order");
        Check(Location.Fit(body,controls.Take(2).ToArray())==null,"missing model");
        Check(Location.Fit(body,controls.Append(new Rectangle(1733,2005,630,40)).ToArray())==null,"busy row");
        for(int width=330;width<1400;width+=5){
            var row=new[]{new Rectangle(8,62,28,28),new Rectangle(36,62,70,28),new Rectangle(width-204,62,125,28),
                new Rectangle(width-73,62,28,28),new Rectangle(width-36,62,28,28)};
            var place=Location.Fit(new Rectangle(0,0,width,98),row);
            Check(place==null || !row.Any(button=>button.IntersectsWith(place.Box)),"overlap at "+width);
            if(width<468)Check(place==null,"hidden at "+width);
            if(width>=468 && width<528)Check(place?.Small==true,"compact at "+width);
            if(width>=528)Check(place?.Small==false,"full at "+width);
        }
        var settings=Pair.Parse(new[]{"[features]","memories = true","[memories]"," use_memories = false # user","generate_memories = true","[unrelated]","use_memories = true"});
        Check(!settings.Use && settings.Generate,"read config");
        Check(Pair.Parse(Array.Empty<string>()).Equals(new Pair(true,true)),"defaults");
        Check(Bridge.Empty("\n") && !Bridge.Empty(" ") && !Bridge.Empty("文字"),"empty detection");
        string toml="[features]\r\nmemories = true\r\n[memories]\r\n  use_memories  = true   # existing\r\n[other]\r\nuse_memories = true\r\n";
        string edit=Settings.Edit(toml,0,false);
        Check(edit==toml.Replace("true   #","false   #"),"single key and comments");
        Check(Settings.Edit(edit,0,true)==toml,"restore exact original");
        Check(Settings.Edit(edit,1,false).Contains("[memories]\r\ngenerate_memories = false\r\n"),"insert missing field");
        Check(Settings.Edit("[other]\na=1\n",0,false).EndsWith("[memories]\nuse_memories = false\n"),"missing section");
        Check(Settings.Edit("memories.use_memories=true\n",0,false)=="memories.use_memories=false\n","dotted key");
        bool refused=false;
        try{Settings.Edit("[memories]\nuse_memories=true\nuse_memories=false",0,false);}catch(InvalidOperationException){refused=true;}
        Check(refused,"refuse duplicate keys");
        var scratch=Path.GetTempFileName();
        try{
            foreach(bool bom in new[]{true,false}) {
                File.WriteAllText(scratch,toml,new UTF8Encoding(bom));
                var bytes=File.ReadAllBytes(scratch);
                Settings.Save(scratch,0,false);
                Check(!Pair.Parse(File.ReadLines(scratch)).Use,"file use toggle");
                Settings.Save(scratch,0,true);
                Check(File.ReadAllBytes(scratch).SequenceEqual(bytes),"round trip UTF8");
                Settings.Save(scratch,1,false);
                Check(Pair.Parse(File.ReadLines(scratch)).Equals(new Pair(true,false)),"file generation toggle");
            }
        } finally{File.Delete(scratch);}
        string metadata="{\"role\":\"developer\",\"content_item_kinds\":[\"memories.instructions\"]}";
        Check(History.Injected(new StringReader(metadata))==true,"historical evidence");
        Check(History.Injected(new StringReader("{\"type\":\"turn_context\"}\n"+metadata))==null,"ignore later mentions");
        Check(History.Injected(new StringReader("{\"role\":\"user\"}\n"+metadata))==null,"ignore user mentions");
        Check(History.Injected(new StringReader(""))==null,"no evidence is unknown");
        int missed=Bar.ClientMisses(0,false);
        missed=Bar.ClientMisses(missed,false);
        Check(missed<3 && Bar.ClientMisses(missed,true)==0,"short restart");
        Check(Bar.ClientMisses(missed,false)==3,"client exit");
        Console.WriteLine($"{count} checks passed.");
    }
}
