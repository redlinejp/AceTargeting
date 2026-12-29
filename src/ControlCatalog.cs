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

        // Read only the old Flightview settings for these two actions. Do not
        // change its config. Saved AceTargeting entries take precedence on load.
        internal static Shortcut FromFlightview(ConfigFile config,int i)
        {
            var seed=new Shortcut{Keyboard=Default(i)};
            if(config==null)return seed;
            ConfigEntry<KeyboardShortcut> key;
            if(config.TryGetEntry("Controls",Names[i],out key))seed.Keyboard=key.Value;
            for(int slot=1;slot<=2;slot++){
                ConfigEntry<string> entry;
                if(config.TryGetEntry(slot==1?Primary:Secondary,Names[i],out entry))
                    seed.SetDevice(slot,ControllerButton.Read(entry.Value));
            }
            return seed;
        }
    }
}
