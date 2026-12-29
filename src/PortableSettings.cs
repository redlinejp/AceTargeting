using System;
using System.IO;

namespace AceTargeting
{
    internal static class PortableSettings
    {
        // Never bind or save Flightview's file. BepInEx may already have
        // created a new, header-only AceTargeting config before OnEnable.
        internal static TargetChoices? Read(string destination,string configRoot)
        {
            if(File.Exists(destination)){
                foreach(string raw in File.ReadLines(destination))
                    if(String.Equals(raw.Trim(),"[Targeting]",StringComparison.OrdinalIgnoreCase))return null;
            }
            var choices=TargetChoices.Defaults;
            string legacy=Path.Combine(configRoot,"local.flightview.cfg");
            if(!File.Exists(legacy))return choices;
            bool section=false;
            foreach(string raw in File.ReadLines(legacy)){
                string line=raw.Trim();
                if(line.StartsWith("[",StringComparison.Ordinal)){
                    section=String.Equals(line,"[Targeting]",StringComparison.OrdinalIgnoreCase);
                    continue;
                }
                int p=line.IndexOf('=');
                if(!section || p<1 || line[0]=='#')continue;
                string key=line.Substring(0,p).Trim(),v=line.Substring(p+1).Trim();
                bool value;
                OffscreenRule rule;
                if(key=="Offscreen contacts" && Enum.TryParse(v,true,out rule) && Enum.IsDefined(typeof(OffscreenRule),rule))
                    choices.Offscreen=rule;
                if(!Boolean.TryParse(v,out value))continue;
                if(key=="Use Flightview targeting")choices.Enabled=value;
                else if(key=="Prefer attackers")choices.PreferAttackers=value;
                else if(key=="Start with multi-lock")choices.StartMulti=value;
            }
            return choices;
        }
    }
}
