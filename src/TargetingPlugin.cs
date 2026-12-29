using System;
using System.Reflection;
using BepInEx;
using HarmonyLib;
using UnityEngine;

[assembly: AssemblyTitle("AceTargeting")]
[assembly: AssemblyProduct("AceTargeting")]
[assembly: AssemblyDescription("Nuclear Option target selection and guided store assignments")]
[assembly: AssemblyVersion("0.4.6.0")]
[assembly: AssemblyFileVersion("0.4.6.0")]
[assembly: AssemblyInformationalVersion("0.4.6")]

namespace AceTargeting
{
    [BepInPlugin(Id,"AceTargeting","0.4.6")]
    [BepInDependency("local.flightview",BepInDependency.DependencyFlags.SoftDependency)]
    [BepInIncompatibility("local.flightview.targeting")]
    public sealed class TargetingPlugin : BaseUnityPlugin
    {
        public const string Id="local.acetargeting";
        private Harmony patches,menu;
        private bool previouslyEnabled,focused=true;
        internal static FlightShortcuts Shortcuts {get;private set;}
        internal static ITargetingSettings Options {get;private set;}

        private void OnEnable()
        {
            if(Options!=null)return;
            try{
                var file=Config;
                var initial=PortableSettings.Read(file.ConfigFilePath,Paths.ConfigPath);
                Options=new TargetSettings(file,Apply,initial);
                var previous=ControlPeers.Active(ControlPeers.Hud);
                Shortcuts=new FlightShortcuts(file,i=>FlightShortcuts.FromFlightview(previous,i)){
                    Reserved=(key,button)=>ControlPeers.Find(file,key,button),
                    Hint=i=>Options!=null && Options.Current.Enabled?FlightShortcuts.Also[i]:"Assisted mode only"
                };
                // Commit the first imported bindings so removing Flightview
                // later cannot silently change this pilot's targeting buttons.
                if(previous!=null && file.SaveOnConfigSet){
                    var imported=file.Bind("Migration","Read legacy controls",false,"Flightview shortcuts checked on first linked run.");
                    if(!imported.Value)imported.Value=true;
                }
                if(Options.Current.Enabled)Attach(Options.Current,previouslyEnabled);
                previouslyEnabled=true;
                // Keep the menu live even when using the stock selector.
                menu=new Harmony(Id+".options");
                menu.Patch(AccessTools.Method(typeof(SettingsMenu),"Start"),
                    postfix:new HarmonyMethod(typeof(TargetMenu),"AddTab"));
                try{FlightviewLink.Connect();}
                catch(Exception error){Logger.LogWarning("Using native HUD controls. "+error.Message);}
                Logger.LogInfo("AceTargeting 0.4.6 ready.");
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

        private void OnApplicationFocus(bool value)
        {
            focused=value;
            if(!value)ReadButtons(false);
        }
        internal static int ReadButtons(bool active)
        {
            if(Shortcuts==null)return 0;
            Shortcuts.Sample(active,Time.frameCount);
            return (Shortcuts.Pressed(Command.Select)?1:0) | (Shortcuts.Pressed(Command.Multi)?2:0);
        }
        private void Update()
        {
            // A linked HUD samples both shortcuts in its normal input pass.
            // A standalone selector needs no camera hooks or Flightview types.
            if(FlightviewLink.DrivesInput && FlightviewLink.HasControls)return;
            var mode=ArcadeTargeting.Current;
            bool available=mode!=null && !TargetMenu.Active;
            if(available && !FlightviewLink.DrivesInput)mode.Tick();
            bool active=available && focused && !BootHandler.IsBooting && GameManager.flightControlsEnabled &&
                !DynamicMap.mapMaximized && Time.timeScale>0 && !(CameraControlUI.i && CameraControlUI.i.isOpen);
            int press=ReadButtons(active);
            if(!active)return;
            var input=GameManager.playerInput;
            var view=CameraStateManager.i;
            if(!view || !view.followingUnit || !GameManager.IsLocalAircraft(view.followingUnit))return;
            if((press & 1)!=0 && !mode.NativeMapActive && (input==null || (!input.GetButton("Select") &&
                !input.GetButtonUp("Select"))))FlightviewLink.Tap(mode);
            if((!FlightviewLink.DrivesInput && input!=null && input.GetButtonTimedPressDown("Next Weapon",PlayerSettings.pressDelay)) ||
                ((press & 2)!=0 && (input==null || !input.GetButton("Next Weapon"))))mode.ToggleMulti();
        }

        private void OnDisable()
        {
            if(Options==null)return;
            Options=null;Shortcuts=null;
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
