using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using BepInEx.Bootstrap;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace AceTargeting
{
    // Flightview is optional. Exchange game and framework types once. There
    // are no private HUD type references and no reflection in flight.
    internal static class FlightviewLink
    {
        private static Func<bool> running, visible, tap, hold;
        private static Action disconnect;
        private static Action<RectTransform,TMP_FontAsset,Button,Action> openControls;
        internal static bool HasControls {get{return openControls!=null;}}
        internal static void Controls(RectTransform parent,TMP_FontAsset face,Button button)
        {
            if(HasControls && DrivesInput)openControls(parent,face,button,null);
            else ControlSheet.Standalone(parent,face,button,TargetingPlugin.Shortcuts);
        }
        internal static bool DrivesInput { get { return running!=null && running(); } }
        internal static bool ShowMarkers { get { return !DrivesInput || visible(); } }
        internal static bool Tap(ArcadeTargeting mode){return DrivesInput ? tap() : mode.Cycle();}
        internal static bool BeginHold(){return DrivesInput && hold();}

        internal static void Connect()
        {
            PluginInfo host;
            if(!Chainloader.PluginInfos.TryGetValue("local.flightview",out host) || !host.Instance)return;
            var entry=host.Instance.GetType().GetMethod("ConnectAceTargetingV1",
                BindingFlags.Instance|BindingFlags.Public,null,new[]{typeof(IDictionary<string,Delegate>)},null);
            if(entry==null)throw new NotSupportedException("Update Flightview to 0.4.6 or later to link the HUD, controls and camera.");
            var connect=(Func<IDictionary<string,Delegate>,IDictionary<string,Delegate>>)Delegate.CreateDelegate(
                typeof(Func<IDictionary<string,Delegate>,IDictionary<string,Delegate>>),host.Instance,entry);
            Connect(connect);
        }

        private static ArcadeTargeting Mode { get {return ArcadeTargeting.Current;} }
        internal static void Connect(Func<IDictionary<string,Delegate>,IDictionary<string,Delegate>> connect)
        {
            if(disconnect!=null)throw new InvalidOperationException("HUD already linked.");
            var api=new Dictionary<string,Delegate>{
                {"Enabled",new Func<bool>(()=>Mode!=null && Mode.Enabled)},
                {"Multi",new Func<bool>(()=>Mode!=null && Mode.Multi)},
                {"Map",new Func<bool>(()=>Mode!=null && Mode.NativeMapActive)},
                {"Owns",new Func<Aircraft,WeaponStation,bool>((p,w)=>Mode!=null && Mode.Owns(p,w))},
                {"Cycle",new Func<bool>(()=>Mode!=null && Mode.Cycle())},
                {"Toggle",new Action(()=>{if(Mode!=null)Mode.ToggleMulti();})},
                {"Tick",new Action<bool>(force=>{if(Mode!=null)Mode.Tick(force);})},
                {"Status",new Func<List<Unit>,string>(ready=>Mode==null?null:Mode.Status(ready))},
                {"Show",new Func<WeaponManager,Unit,bool,bool>((w,u,s)=>Mode==null?s:Mode.ShowSelected(w,u,s))},
                {"Lock",new Func<Unit,bool>(u=>Mode!=null && Mode.ConfirmedLock(u))},
                {"Buildings",new Func<IEnumerable<Building>>(()=>Mode==null?null:Mode.SelectedBuildings)},
                {"Slots",new Action<Action<object,Unit,bool>>(VisitSlots)},
                {"Primary",new Func<Aircraft,WeaponStation,Unit>((p,w)=>Mode==null?ArcadeTargeting.Selected(p):Mode.HudPrimary(p,w))},
                {"Controls",new Action<RectTransform,TMP_FontAsset,Action<bool>>((r,f,b)=>
                    ControlSheet.Build(r,f,b,TargetingPlugin.Shortcuts))},
                {"ShortcutInput",new Func<bool,int>(TargetingPlugin.ReadButtons)},
                {"Menu",new Action<UnityEngine.RectTransform,TMPro.TMP_FontAsset,Action<bool>>(TargetMenu.Embed)}
            };
            var callbacks=connect(api);
            disconnect=(Action)callbacks["Disconnect"];
            try{
                tap=(Func<bool>)callbacks["Select"];
                hold=(Func<bool>)callbacks["Follow"];
                visible=(Func<bool>)callbacks["Visible"];
                running=(Func<bool>)callbacks["Running"];
                Delegate controls;
                if(callbacks.TryGetValue("Controls",out controls))openControls=(Action<RectTransform,TMP_FontAsset,Button,Action>)controls;
                if(tap==null || hold==null || visible==null || running==null)throw new InvalidOperationException("Incomplete HUD link.");
            }catch{Disconnect();throw;}
        }

        private static void VisitSlots(Action<object,Unit,bool> visit)
        {
            if(Mode==null)return;
            var slots=Mode.LockSlots;
            for(int i=0;i<slots.Count;++i){
                var slot=slots[i];
                visit(slot,slot.Unit,slot.Confirmed);
            }
        }

        internal static void Disconnect()
        {
            var unlink=disconnect;
            running=visible=tap=hold=null;openControls=null;
            disconnect=null;
            if(unlink!=null)unlink();
        }
    }
}
