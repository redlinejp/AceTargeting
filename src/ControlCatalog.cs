using System.IO;
using BepInEx.Configuration;
using UnityEngine;

namespace AceTargeting
{
    internal enum Command { Select, Multi, Count }

    internal sealed partial class FlightShortcuts
    {
        internal const string Module="AceTargeting";
        internal const int Count=(int)Command.Count;
        internal static readonly string[] Titles={"Select next target","Toggle multi-lock"};
        internal static readonly string[] Also={"Tap Target Select","Hold Next Weapon"};
        private static readonly string[] Names={"Cycle target","Toggle multi-lock"};
        internal static KeyboardShortcut Default(int i)
        {
            return i==(int)Command.Select?new KeyboardShortcut(KeyCode.F9,KeyCode.LeftControl):KeyboardShortcut.Empty;
        }
        private static bool Continuous(int i){return false;}

        // Retired HUD commands are orphaned entries in BepInEx. Import the
        // two rows from disk without registering bindings in the HUD again.
        internal static Shortcut[] FromFlightview(string root)
        {
            var path=Path.Combine(root,"local.flightview.cfg");
            if(!File.Exists(path))return null;
            var rows=new Shortcut[Count];
            for(int i=0;i<Count;i++)rows[i].Keyboard=Default(i);
            string section=null;
            foreach(string raw in File.ReadLines(path)){
                var line=raw.Trim();
                if(line.StartsWith("[")){section=line;continue;}
                if(section!="[Controls]" && section!="["+Primary+"]" && section!="["+Secondary+"]")continue;
                int p=line.IndexOf('=');
                if(p<1 || line[0]=='#')continue;
                int i=System.Array.IndexOf(Names,line.Substring(0,p).Trim());
                if(i<0)continue;
                var value=line.Substring(p+1).Trim();
                if(section=="[Controls]")rows[i].Keyboard=KeyboardShortcut.Deserialize(value);
                else rows[i].SetDevice(section=="["+Primary+"]"?1:2,ControllerButton.Read(value));
            }
            return rows;
        }
    }
}
