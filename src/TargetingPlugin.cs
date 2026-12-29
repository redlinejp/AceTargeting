using System;
using System.Reflection;
using BepInEx;
using HarmonyLib;
using UnityEngine;

[assembly: AssemblyTitle("AceTargeting")]
[assembly: AssemblyProduct("AceTargeting")]
[assembly: AssemblyDescription("Nuclear Option target selection and guided store assignments")]
[assembly: AssemblyVersion("0.4.5.0")]
[assembly: AssemblyFileVersion("0.4.5.0")]
[assembly: AssemblyInformationalVersion("0.4.5")]

namespace AceTargeting
{
    [BepInPlugin(Id,"AceTargeting","0.4.5")]
    [BepInDependency("local.flightview",BepInDependency.DependencyFlags.SoftDependency)]
    [BepInIncompatibility("local.flightview.targeting")]
    public sealed class TargetingPlugin : BaseUnityPlugin
    {
        public const string Id="local.acetargeting";
        private Harmony patches,menu;
        private bool previouslyEnabled,focused=true;
        internal static ITargetingSettings Options {get;private set;}

        private void OnEnable()
        {
            if(Options!=null)return;
            try{
                var file=Config;
                var initial=PortableSettings.Read(file.ConfigFilePath,Paths.ConfigPath);
                Options=new TargetSettings(file,Apply,initial);
                if(Options.Current.Enabled)Attach(Options.Current,previouslyEnabled);
                previouslyEnabled=true;
                // Keep the menu live even when using the stock selector.
                menu=new Harmony(Id+".options");
                menu.Patch(AccessTools.Method(typeof(SettingsMenu),"Start"),
                    postfix:new HarmonyMethod(typeof(TargetMenu),"AddTab"));
                try{FlightviewLink.Connect();}
                catch(Exception error){Logger.LogWarning("Using native HUD controls. "+error.Message);}
                Logger.LogInfo("AceTargeting 0.4.5 ready.");
            }catch(Exception error){
                OnDisable();
                Logger.LogError("Could not enable AceTargeting. Nuclear Option retains selection. "+error);
            }
        }

        private void Apply(TargetChoices choices)
        {
            if(Options==null)throw new InvalidOperationException("AceTargeting is inactive.");
            if(!choices.Enabled)Detach();
            else if(ArcadeTargeting.Current==null)Attach(choices,true);
            else ArcadeTargeting.Current.Choices=choices;
        }
        private void Attach(TargetChoices choices,bool inFlight)
        {
            var next=new ArcadeTargeting{Enabled=true,Choices=choices};
            if(inFlight)next.PreserveNativeQueue();
            var harmony=new Harmony(Id);
            try{
                harmony.PatchAll(typeof(TargetingPlugin).Assembly);
                patches=harmony;
                ArcadeTargeting.Current=next;
            }catch{harmony.UnpatchSelf();throw;}
        }
        private void Detach()
        {
            var active=ArcadeTargeting.Current;
            if(active==null)return;
            ArcadeTargeting.Current=null;
            active.Enabled=false;
            try{active.Reset();LegacyLockDisplay.Restore();}
            finally{
                if(patches!=null)patches.UnpatchSelf();
                patches=null;
            }
        }

        private void OnApplicationFocus(bool value){focused=value;}
        private void Update()
        {
            var mode=ArcadeTargeting.Current;
            if(mode==null || TargetMenu.Active || FlightviewLink.DrivesInput)return;
            // Flightview owns its own Update order and its optional alternative
            // bindings. In a native-only cockpit read the game's rebound action.
            mode.Tick();
            if(!focused || BootHandler.IsBooting || !GameManager.flightControlsEnabled ||
                DynamicMap.mapMaximized || Time.timeScale<=0 || (CameraControlUI.i && CameraControlUI.i.isOpen))return;
            var input=GameManager.playerInput;
            var view=CameraStateManager.i;
            if(view && view.followingUnit && GameManager.IsLocalAircraft(view.followingUnit) &&
                input!=null && input.GetButtonTimedPressDown("Next Weapon",PlayerSettings.pressDelay))mode.ToggleMulti();
        }

        private void OnDisable()
        {
            if(Options==null)return;
            Options=null;
            try{FlightviewLink.Disconnect();}
            finally{
                try{Detach();}
                finally{
                    if(menu!=null)menu.UnpatchSelf();
                    menu=null;
                    TargetMenu.RemoveTab();
                }
            }
        }
    }
}
