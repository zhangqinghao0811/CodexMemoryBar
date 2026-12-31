using System.Collections.Generic;
using System.Linq;

// Exact accessible names used by the desktop client. Never match a translated
// command by position or infer the meaning of a switch from its current state.
internal sealed class NativeNames
{
    readonly string[] row;
    internal NativeNames(string[] values){row=values;}
    internal string Use=>row[1];
    internal string Generate=>row[2];
    internal string Dialog=>row[3];
    internal string Done=>row[4];
    internal string Option=>row[5];
    internal string Permissions=>row[6];
    internal string AddFiles=>row[7];
    internal bool IsComposerButton(string name)=>name==row[6] || name==row[7] || name==row[8];

    internal static bool ComposerButton(string name)=>TrayStrings.Languages.Any(x=>x.Native.IsComposerButton(name));
    internal static bool MemoryOption(string name)=>TrayStrings.Languages.Any(x=>x.Native.Option==name);
    internal static IEnumerable<NativeNames> Candidates(string title)=>
        TrayStrings.Languages.Select(x=>x.Native).Where(n=>n.Dialog==title);

    // Some regional variants share the title but use different completion buttons.
    internal bool Matches(string[] switches,string[] actions)=>
        Use!=Generate && switches.Count(x=>x==Use)==1 && switches.Count(x=>x==Generate)==1 && actions.Count(x=>x==Done)==1;
}

internal sealed class ComposerStrings
{
    readonly string[] row;
    readonly NativeNames native;
    internal ComposerStrings(string[] values,NativeNames names){row=values;native=names;}
    internal string Title(int index){
        // The Latin Hindi client exposes English accessibility names.
        if(row[0]=="hi-Latn")return index==0?"Memories use karein":"Memories banayein";
        return index==0?native.Use:native.Generate;
    }
    internal string Short(int index)=>row[1+index];
    internal string Status(bool? value)=>row[value==true?3:value==false?4:5];
    internal string ReadOnly=>row[6];
    internal string Defaults=>row[7];
    internal string Check=>row[8];
    internal string Hint(int index)=>row[9+index];
    internal string Evidence(History.Source source){
        switch(source){
            case History.Source.Native:return row[11];
            case History.Source.Local:return row[12];
            case History.Source.Injected:return row[13];
            default:return row[14];
        }
    }
    internal string CheckDraft=>row[15];
    internal string BeforeTyping=>row[16];
}
