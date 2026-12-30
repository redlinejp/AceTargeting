using System;
using System.Reflection;
using BepInEx;
using HarmonyLib;
using UnityEngine;

[assembly: AssemblyTitle("AceTargeting")]
[assembly: AssemblyProduct("AceTargeting")]
[assembly: AssemblyDescription("Multi-lock for supported Nuclear Option missiles")]
[assembly: AssemblyVersion("0.5.6.0")]
[assembly: AssemblyFileVersion("0.5.6.0")]
[assembly: AssemblyInformationalVersion("0.5.6")]

namespace AceTargeting
{
    [BepInPlugin(Id,"AceTargeting","0.5.6")]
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
                Shortcut[] previous=null;
                try{previous=FlightShortcuts.FromFlightview(Paths.ConfigPath);}
                catch(Exception error){Logger.LogWarning("Could not import old Flightview controls. "+error.Message);}
                Shortcuts=new FlightShortcuts(file,previous==null?null:new Func<int,Shortcut>(i=>previous[i])){
                    Reserved=(key,button)=>ControlPeers.Find(file,key,button),
                    Hint=i=>Options!=null && Options.Current.Enabled?FlightShortcuts.Also[i]:"Nuclear Option selected"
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
                MenuGuard.Install(menu);
                menu.Patch(AccessTools.Method(typeof(SettingsMenu),"Start"),
                    postfix:new HarmonyMethod(typeof(TargetMenu),"AddTab"));
                try{FlightviewLink.Connect();}
                catch(Exception error){Logger.LogWarning("Using native HUD controls. "+error.Message);}
                Logger.LogInfo("AceTargeting 0.5.6 ready.");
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
            else ArcadeTargeting.Current.ApplyChoices(choices);
        }
        // Optional companions receive only an accepted, deliberate change.
        // Native taps and map clicks continue through the game's own hooks.
        private event Action<Aircraft,Unit> picked;
        public Action SubscribeTargetPicksV1(Action<Aircraft,Unit> listener)
        {
            if(listener==null)throw new ArgumentNullException("listener");
            picked+=listener;
            return delegate { picked-=listener; };
        }

        private void NotifyPick(Aircraft plane,Unit contact)
        {
            var observers=picked;
            if(observers==null)return;
            foreach(Action<Aircraft,Unit> listener in observers.GetInvocationList()){
                try{listener(plane,contact);}
                catch(Exception error){
                    picked-=listener;
                    Logger.LogWarning("Disconnected target preview. "+error.Message);
                }
            }
        }

        private void Attach(TargetChoices choices,bool inFlight)
        {
            var next=new ArcadeTargeting{Enabled=true,Choices=choices,PilotPicked=NotifyPick};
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
            if(!value && Shortcuts!=null)Shortcuts.Sample(false,Time.frameCount);
        }
        private void Update()
        {
            // TargetMenu observes the game's settings root even when Flightview
            // embeds our controls. Rendering and camera state never drive input.
            var mode=ArcadeTargeting.Current;
            bool available=mode!=null && !TargetMenu.Active;
            if(available)mode.Tick();
            var view=CameraStateManager.i;
            bool active=available && focused && !BootHandler.IsBooting && GameManager.flightControlsEnabled &&
                !DynamicMap.mapMaximized && Time.timeScale>0 && !(CameraControlUI.i && CameraControlUI.i.isOpen) &&
                view && view.followingUnit && !view.followingUnit.disabled && GameManager.IsLocalAircraft(view.followingUnit);
            if(Shortcuts==null)return;
            Shortcuts.Sample(active,Time.frameCount);
            if(active)mode.Dispatch(Shortcuts);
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
