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
        private RectTransform sheet;
        private TargetChoices targetingDraft;
        private ITargetingSettings targetingSettings;
        private readonly Button[] targetChoice=new Button[9];
        private Button saveTargeting,revertTargeting,resetTargeting;
        private TMP_Text targetingStatus,offscreenHelp;
        private const float PageHeight=974;
        private static readonly Color Field=new Color(.055f,.093f,.126f,1);
        private static readonly Color Bar=new Color(.127f,.197f,.254f,1);
        private static readonly Color Cloth=new Color(.09f,.141f,.18f,1);
        private static readonly Color Accent=new Color(.52f,.88f,1,1);
        private static readonly Color Subtle=new Color(.72f,.82f,.89f,1);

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
            if(!reference || (flight && FlightviewLink.HasControls && FlightviewLink.DrivesInput))return;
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
        private Action<bool> back;
        internal static void Embed(RectTransform panel,TMP_FontAsset font,Action<bool> returnToHud)
        {
            if(!panel || TargetingPlugin.Options==null || returnToHud==null)throw new InvalidOperationException("Targeting menu unavailable.");
            var page=panel.gameObject.AddComponent<TargetMenu>();
            page.sheet=panel;
            page.Face=font;
            page.back=returnToHud;
            page.targetingSettings=TargetingPlugin.Options;
            page.targetingDraft=page.targetingSettings.Current;
            page.BuildTargetSheet();
            page.SyncTargetChoices();
        }
        private void Start()
        {
            if(sheet)return;
            targetingSettings=TargetingPlugin.Options;
            if(targetingSettings==null)return;
            targetingDraft=targetingSettings.Current;
            sheet=RectNode(transform,"AceTargeting settings",0,0,1600,PageHeight);
            sheet.pivot=sheet.anchorMin=sheet.anchorMax=new Vector2(.5f,.5f);
            sheet.anchoredPosition=Vector2.zero;
            BuildTargetSheet();
            SyncTargetChoices();
            OnRectTransformDimensionsChange();
        }
        private void OnRectTransformDimensionsChange()
        {
            if(!sheet || back!=null)return;
            var bounds=((RectTransform)transform).rect;
            float scale=Mathf.Min(bounds.width/1600,bounds.height/PageHeight);
            if(scale>0)sheet.localScale=new Vector3(scale,scale,1);
        }
    }
}
