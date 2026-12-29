using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AceTargeting
{
    internal sealed partial class TargetMenu
    {
        private RectTransform RectNode(Transform parent,string objectName,float x,float y,float w,float h)
        {
            var r=(RectTransform)new GameObject(objectName,typeof(RectTransform)).transform;
            r.SetParent(parent,false);
            r.anchorMin=r.anchorMax=r.pivot=Vector2.up;
            r.anchoredPosition=new Vector2(x,-y);
            r.sizeDelta=new Vector2(w,h);return r;
        }
        private Image Paint(RectTransform node,Color shade,bool input=false)
        {
            var image=node.gameObject.AddComponent<Image>();image.color=shade;image.raycastTarget=input;
            return image;
        }
        private TMP_Text Label(Transform parent,string caption,float x,float y,float w,float h,float size,
            TextAlignmentOptions align=TextAlignmentOptions.Left)
        {
            var label=RectNode(parent,"Label",x,y,w,h).gameObject.AddComponent<TextMeshProUGUI>();
            if(Face)label.font=Face;
            label.fontSize=size;label.enableAutoSizing=true;label.fontSizeMin=Mathf.Min(15,size);label.fontSizeMax=size;
            label.textWrappingMode=TextWrappingModes.NoWrap;
            label.alignment=align;label.color=Color.white;label.raycastTarget=false;
            label.text=caption;return label;
        }
        private Button Action(string name,float x,float y,float w,float h,Action click,bool active=false)
        {
            var r=RectNode(sheet,name,x,y,w,h);
            var face=Paint(r,Color.white,true);
            var b=r.gameObject.AddComponent<Button>();
            b.targetGraphic=face;
            var palette=b.colors;
            palette.normalColor=active?new Color(.055f,.40f,.57f,1):Bar;
            palette.selectedColor=palette.highlightedColor=new Color(.17f,.46f,.62f,1);
            palette.pressedColor=new Color(.055f,.30f,.41f,1);
            palette.disabledColor=Cloth;palette.fadeDuration=.07f;b.colors=palette;
            b.onClick.AddListener(()=>click());
            Label(r,name,5,1,w-10,h-2,24,TextAlignmentOptions.Center);
            return b;
        }
        private void BuildTargetSheet()
        {
            Paint(sheet,Field,true);
            Label(sheet,back==null?"AceTargeting":"Flightview    /    AceTargeting",28,17,940,55,32);
            Button controls=null;
            controls=Action("Controls",back==null?1371:1158,20,201,50,()=>FlightviewLink.Controls(sheet,Face,controls),true);
            if(back!=null)
                Action("Back from targeting",1371,20,201,50,()=>back(!targetingDraft.Same(targetingSettings.Current)))
                    .GetComponentInChildren<TMP_Text>().text="HUD layout";
            Label(sheet,back==null?"Tap Select to pick a target. Tap again to cycle or aim at another contact and tap to select it.":
                "Tap Select to designate or cycle. Hold Select to follow the current target until you release.",28,78,1544,42,24).color=Subtle;
            TargetRow(146,"Targeting mode","Choose who handles Select and assigns weapons.");
            targetChoice[0]=Action("Nuclear Option",928,184,300,60,()=>{targetingDraft.Enabled=false;SyncTargetChoices();});
            targetChoice[1]=Action("AceTargeting",1240,184,300,60,()=>{targetingDraft.Enabled=true;SyncTargetChoices();});
            offscreenHelp=TargetRow(297,"Off-screen contacts","");
            for(int i=0;i<3;i++)
            {
                int index=i;
                targetChoice[2+i]=Action(new[]{"Adaptive","If view is clear","On-screen only"}[i],842+236*i,335,226,60,
                    ()=>{targetingDraft.Offscreen=(OffscreenRule)index;SyncTargetChoices();});
            }
            TargetRow(448,"Prefer attackers","After you aim, favor aircraft targeting you on later taps.");
            targetChoice[5]=Action("Attackers off",928,486,300,60,()=>{targetingDraft.PreferAttackers=false;SyncTargetChoices();});
            targetChoice[6]=Action("Attackers on",1240,486,300,60,()=>{targetingDraft.PreferAttackers=true;SyncTargetChoices();});
            TargetRow(599,"Start with multi-lock","Applies on your next aircraft. Hold Next Weapon to switch in flight.");
            targetChoice[7]=Action("Multi off",928,637,300,60,()=>{targetingDraft.StartMulti=false;SyncTargetChoices();});
            targetChoice[8]=Action("Multi on",1240,637,300,60,()=>{targetingDraft.StartMulti=true;SyncTargetChoices();});
            for(int j=5;j<=8;j++)targetChoice[j].GetComponentInChildren<TMP_Text>().text=j%2==0?"On":"Off";
            Label(sheet,"Map selections take priority until cleared. For guided rockets, mark one target per tap and fire the ready rounds together.",30,768,1540,63,24).color=Subtle;
            targetingStatus=Label(sheet,"",28,878,819,62,24);
            resetTargeting=Action("Reset targeting",861,880,220,60,()=>{targetingDraft=TargetChoices.Defaults;SyncTargetChoices();});
            resetTargeting.GetComponentInChildren<TMP_Text>().text="Use defaults";
            revertTargeting=Action("Revert targeting",1093,880,210,60,()=>{targetingDraft=targetingSettings.Current;SyncTargetChoices();});
            revertTargeting.GetComponentInChildren<TMP_Text>().text="Revert";
            saveTargeting=Action("Save targeting",1315,880,257,60,()=>{
                try
                {
                    targetingSettings.Save(targetingDraft);
                    SyncTargetChoices();
                    targetingStatus.text="Targeting settings saved.";
                }
                catch(Exception e){targetingStatus.text="Could not save targeting settings.";Debug.LogWarning("AceTargeting save failed. "+e.Message);}
            },true);
            saveTargeting.GetComponentInChildren<TMP_Text>().text="Save changes";
        }
        private TMP_Text TargetRow(int y,string title,string caption)
        {
            Paint(RectNode(sheet,title+" row",28,y,1544,136),Cloth);
            Label(sheet,title,55,y+16,761,51,27).color=Accent;
            var text=Label(sheet,caption,55,y+68,761,48,23);
            text.color=Subtle;
            return text;
        }
        private static void ShowChoice(Button button,bool selected,bool available)
        {
            var colors=button.colors;
            colors.normalColor=selected?new Color(.055f,.40f,.57f,1):Bar;
            colors.selectedColor=colors.highlightedColor=selected?new Color(.07f,.48f,.64f,1):new Color(.2f,.31f,.38f,1);
            colors.disabledColor=selected?Bar:Field;
            button.colors=colors;
            button.interactable=available;
            button.GetComponentInChildren<TMP_Text>().color=available&&selected?Color.white:Subtle;
        }
        private void SyncTargetChoices()
        {
            bool enabled=targetingDraft.Enabled;
            ShowChoice(targetChoice[0],!enabled,true);
            ShowChoice(targetChoice[1],enabled,true);
            for(int i=0;i<3;i++)ShowChoice(targetChoice[2+i],i==(int)targetingDraft.Offscreen,enabled);
            ShowChoice(targetChoice[5],!targetingDraft.PreferAttackers,enabled);
            ShowChoice(targetChoice[6],targetingDraft.PreferAttackers,enabled);
            ShowChoice(targetChoice[7],!targetingDraft.StartMulti,enabled);
            ShowChoice(targetChoice[8],targetingDraft.StartMulti,enabled);
            offscreenHelp.text=targetingDraft.Offscreen==OffscreenRule.VisibleOnly?"Only cycle through contacts visible in the current view.":
                targetingDraft.Offscreen==OffscreenRule.EmptyView?"Look behind only when the view has no eligible contacts.":
                "A nearby rear threat can take priority during a cycle.";
            bool dirty=!targetingDraft.Same(targetingSettings.Current);
            saveTargeting.interactable=revertTargeting.interactable=dirty;
            resetTargeting.interactable=!targetingDraft.Same(TargetChoices.Defaults);
            targetingStatus.text=dirty?"Unsaved changes. Save before leaving Options.":
                enabled?"AceTargeting is active.":"Nuclear Option handles targeting.";
            targetingStatus.color=dirty?Accent:Subtle;
        }
    }
}
