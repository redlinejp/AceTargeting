using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object=UnityEngine.Object;

namespace AceTargeting
{
    // SettingsMenu instantiates a fresh page under the native content root.
    // No callbacks or modified values live on the template.
    internal sealed partial class TargetMenu : MonoBehaviour
    {
        private static SettingsMenu current;
        private static SettingsMenuButton tab;
        private static GameObject template;
        internal static bool Active { get {return current && current.isActiveAndEnabled;} }
        [SerializeField] internal TMP_FontAsset Face;
        private MenuSection panel;
        private TargetChoices targetingDraft;
        private ITargetingSettings targetingSettings;
        private readonly Button[] targetChoice=new Button[9];
        private TMP_Text offscreenHelp;

        internal static void AddTab(SettingsMenu __instance)
        {
            if(!__instance || TargetingPlugin.Options==null)return;
            current=__instance;
            SettingsMenuButton reference=null,flight=null;
            foreach(var button in current.GetComponentsInChildren<SettingsMenuButton>(true)){
                if(button.name=="AceTargetingTab")return;
                if(button.name=="FlightviewTab")flight=button;
                if(button.MenuPrefab && button.MenuPrefab.GetComponent<HUDSettings>())reference=button;
            }
            // The HUD installs its tab first. If the link or its tab is
            // unavailable, preserve the standalone route.
            if(!reference || (flight && FlightviewLink.HasControls && FlightviewLink.Linked))return;
            var tabs=(RectTransform)reference.transform.parent;
            template=new GameObject("AceTargeting template");
            template.SetActive(false);
            template.transform.SetParent(current.transform,false);
            var page=new GameObject("AceTargeting",typeof(RectTransform));
            var rect=(RectTransform)page.transform;
            rect.SetParent(template.transform,false);
            rect.anchorMin=Vector2.zero;
            rect.anchorMax=Vector2.one;
            rect.sizeDelta=rect.anchoredPosition=Vector2.zero;
            var label=reference.GetComponentInChildren<TMP_Text>(true);
            page.AddComponent<TargetMenu>().Face=label?label.font:TMP_Settings.defaultFontAsset;
            tab=Object.Instantiate(reference,tabs,false);
            tab.name="AceTargetingTab";
            tab.MenuPrefab=page;
            tab.transform.SetSiblingIndex((flight?flight:reference).transform.GetSiblingIndex()+1);
            var caption=tab.GetComponentInChildren<TMP_Text>(true);
            if(caption){
                caption.enableAutoSizing=true;
                caption.fontSizeMin=Mathf.Min(14,caption.fontSize);
                caption.fontSizeMax=caption.fontSize;
                caption.textWrappingMode=TextWrappingModes.NoWrap;
                caption.text="AceTargeting";
            }
            var list=tabs.GetComponent<VerticalLayoutGroup>();
            if(list){
                list.childAlignment=TextAnchor.MiddleCenter;
                float height=list.padding.vertical+(tabs.childCount-1)*list.spacing;
                foreach(RectTransform child in tabs)height+=child.rect.height;
                tabs.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,height);
            }
            LayoutRebuilder.ForceRebuildLayoutImmediate(tabs);
        }
        internal static void RemoveTab()
        {
            if(tab)Object.Destroy(tab.gameObject);
            if(template)Object.Destroy(template);
            tab=null;template=null;current=null;
        }
        internal static void Register(object host)
        {
            OptionsHub.Register(host,(root,font,callbacks)=>{
                var page=root.gameObject.AddComponent<TargetMenu>();
                page.Attach(new MenuSection(root,font,callbacks));
            },TargetingPlugin.Shortcuts);
        }
        private void Attach(MenuSection section)
        {
            panel=section;
            targetingSettings=TargetingPlugin.Options;
            targetingDraft=targetingSettings.Current;
            panel.Bind(()=>!targetingDraft.Same(targetingSettings.Current),
                ()=>targetingSettings.Save(targetingDraft),()=>targetingDraft=targetingSettings.Current,
                ()=>targetingDraft=TargetChoices.Defaults,SyncTargetChoices);
            BuildTargetSheet();
        }
        // A pre-hub version of Flightview supplies a complete page and a
        // return callback. Use the same controls and editing session inside it.
        internal static void Embed(RectTransform parent,TMP_FontAsset font,Action<bool> back)
        {
            if(!parent || TargetingPlugin.Options==null || back==null)throw new InvalidOperationException("Targeting menu unavailable.");
            var page=parent.gameObject.AddComponent<TargetMenu>();
            page.Face=font;
            var hub=page.Open();
            MenuKit.Button(hub.transform,font,"Back from targeting","HUD layout",1300,15,270,61,()=>back(hub.Pending));
        }
        private void Start()
        {
            if(panel==null && TargetingPlugin.Options!=null)Open();
        }
        private OptionsHub Open()
        {
            var hub=OptionsHub.Create((RectTransform)transform,Face,"AceTargeting");
            Attach(hub.Add("Targeting"));
            hub.Controls(TargetingPlugin.Shortcuts);
            hub.Finish();
            return hub;
        }
    }
}
