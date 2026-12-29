using System;
using BepInEx.Configuration;

namespace AceTargeting
{
    internal sealed class TargetSettings : ITargetingSettings
    {
        private readonly ConfigFile file;
        private readonly ConfigEntry<bool> enabled,multi,attackers;
        private readonly ConfigEntry<OffscreenRule> rear;
        private readonly Action<TargetChoices> apply;
        public TargetChoices Current {get;private set;}

        internal TargetSettings(ConfigFile config,Action<TargetChoices> applyChanges,TargetChoices? imported=null)
        {
            file=config;
            apply=applyChanges;
            bool auto=file.SaveOnConfigSet;
            file.SaveOnConfigSet=false;
            try
            {
                const string section="Targeting";
                enabled=file.Bind(section,"Use AceTargeting",true,
                    "Let AceTargeting handle Select. Disable for Nuclear Option controls.");
                rear=file.Bind(section,"Offscreen contacts",OffscreenRule.Adaptive,
                    "Adaptive allows eligible threats behind you. EmptyView uses them when no eligible contact is on screen. VisibleOnly stays on screen.");
                attackers=file.Bind(section,"Prefer attackers",true,
                    "After deliberate aiming, prioritize observed airborne aircraft targeting you.");
                multi=file.Bind(section,"Start with multi-lock",true,
                    "Start each new aircraft with multi-lock enabled for compatible stores. AGRs always require a tap per target.");
                if(imported.HasValue){Write(imported.Value);file.Save();}
                Current=new TargetChoices{Enabled=enabled.Value,Offscreen=rear.Value,PreferAttackers=attackers.Value,StartMulti=multi.Value};
            }
            finally{file.SaveOnConfigSet=auto;}
        }
        private void Write(TargetChoices settings)
        {
            enabled.Value=settings.Enabled;
            multi.Value=settings.StartMulti;
            attackers.Value=settings.PreferAttackers;
            rear.Value=settings.Offscreen;
        }
        public void Save(TargetChoices settings)
        {
            if(!Enum.IsDefined(typeof(OffscreenRule),settings.Offscreen))throw new ArgumentOutOfRangeException("settings");
            if(settings.Same(Current))return;
            bool auto=file.SaveOnConfigSet;
            file.SaveOnConfigSet=false;
            try
            {
                Write(settings);
                file.Save();
                try{apply(settings);}
                catch
                {
                    Write(Current);
                    file.Save();
                    throw;
                }
                Current=settings;
            }
            catch{Write(Current);throw;}
            finally{file.SaveOnConfigSet=auto;}
        }
    }
}
