using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Round=AceTargeting.SelectionRound<string>;
using Contact=AceTargeting.SelectionRound<string>.Option;

namespace AceTargeting
{
    internal sealed partial class TargetMenu
    {
        private readonly string[] names={"Fighter","Attacker","Truck","Rear fighter"};
        private readonly bool[] visited=new bool[4];
        private readonly RectTransform[] marks=new RectTransform[4];
        private readonly Image[] frames=new Image[4];
        private readonly TMP_Text[] planes=new TMP_Text[4];
        private readonly TMP_Text[] taps=new TMP_Text[4],why=new TMP_Text[4];
        private MenuSection main,guide,order,settings,practice;
        private Button step,scene,tryIt,editOrder,back;
        private TMP_Text outcome,reason,masterHelp,attackerHelp,multiHelp;
        private bool emptyView,editingOrder;
        private int selected=-1;

        private void BuildTargetSheet()
        {
            panel.Panel("Missile settings",28,0,750,778);
            panel.Panel("Missile guide",796,0,776,778);
            var m=main=panel.Group("Missile modes",52,0,702,778);
            m.Text("Multi-lock missiles",0,14,702,52,31,MenuKit.Accent);
            Pair(m,0,"Nuclear Option","Off","AceTargeting","On",73);
            masterHelp=m.Text("",0,141,702,84,28,MenuKit.Muted);
            MenuKit.Bar(m.Root,"Mode divider",0,237,702,2,MenuKit.Control);
            m.Text("When you enter an aircraft",0,248,702,60,29,Color.white);
            Pair(m,7,"Multi off","Single lock","Multi on","Multi-lock",317);
            multiHelp=m.Text("",0,389,702,82,28,MenuKit.Muted);
            MenuKit.Bar(m.Root,"Order divider",0,485,702,2,MenuKit.Control);
            m.Text("Primary target",0,504,702,56,29,Color.white);
            m.Text("Choose which enemy comes next when you\ntap Select again in multi-lock mode.",0,566,702,80,28,MenuKit.Muted);
            editOrder=m.Button("Edit order","Primary target order",0,678,702,70,()=>Order(true));

            var g=guide=panel.Group("How to use multi-lock",820,0,728,778);
            g.Text("AAM-29   /   AGM-48   /   ATP-1",0,14,728,52,31,MenuKit.Accent);
            string[] actions={"Tap Select","Check the locks","Press Fire"};
            string[] tips={
                "The enemy nearest the center of your view\nbecomes your primary target.",
                "Spare missiles can lock onto other targets\nin view and in range.",
                "Ready missiles fire in one salvo. A lock\ncan stay on a target as you turn away."
            };
            for(int i=0;i<3;i++){
                int y=86+i*158;
                MenuKit.Bar(g.Root,"Step "+i,0,y+2,48,48,MenuKit.Control);
                g.Text((i+1).ToString(),0,y+2,48,48,28,MenuKit.Accent,TextAlignmentOptions.Center);
                g.Text(actions[i],66,y,655,52,29,Color.white);
                g.Text(tips[i],66,y+52,662,82,27,MenuKit.Muted);
            }
            MenuKit.Bar(g.Root,"Native divider",0,572,728,2,MenuKit.Control);
            g.Text("Nuclear Option",0,592,728,51,29,MenuKit.Accent);
            g.Text("The game handles single lock and every other\nweapon, including AGRs, bombs and guns.",0,649,728,104,28,Color.white);

            BuildOrder();
            BuildPractice();
            practice.Root.gameObject.SetActive(false);
        }

        private void BuildOrder()
        {
            var s=order=panel.Group("Select rules",52,0,702,778);
            s.Text("Primary target order",0,14,428,58,30,MenuKit.Accent);
            back=s.Button("End order","Back",462,14,240,58,()=>Order(false));
            s.Text("The first tap picks the enemy nearest the\ncenter. These rules apply to later taps.",0,96,702,88,28,MenuKit.Muted);
            MenuKit.Bar(s.Root,"Rule divider",0,202,702,2,MenuKit.Control);
            s.Text("Aircraft outside your view",0,221,702,60,29,Color.white);
            string[] ids={"Adaptive","If none on screen","On-screen only"};
            string[] modes={"If closer","If none in view","Never"};
            for(int i=0;i<3;i++){
                int index=i;
                targetChoice[2+i]=s.Button(ids[i],modes[i],i==2?536:268*i,286,i==2?166:256,60,()=>{
                    targetingDraft.Offscreen=(OffscreenRule)index;SyncTargetChoices();
                });
            }
            offscreenHelp=s.Text("",0,364,702,82,28,MenuKit.Muted);
            MenuKit.Bar(s.Root,"Priority divider",0,464,702,2,MenuKit.Control);
            s.Text("Prefer aircraft targeting you",0,486,484,60,29,Color.white);
            Pair(s,5,"Attackers off","Off","Attackers on","On",486,496);
            attackerHelp=s.Text("",0,562,702,82,28,MenuKit.Muted);
            MenuKit.Bar(s.Root,"Assignment divider",0,660,702,2,MenuKit.Control);
            s.Text("Extra locks still start on targets in view.",0,677,702,78,27,MenuKit.Accent);

            var m=settings=panel.Group("Order example",820,0,728,778);
            m.Text("Example with an AGM-48",0,14,728,58,30,MenuKit.Accent);
            m.Text("A fighter, a truck and an attacker are ahead.\nA closer fighter is behind you.",0,96,728,88,28,MenuKit.Muted);
            string[] rows={"First tap","Next tap","Third tap","Empty view"};
            for(int i=0;i<4;i++){
                int y=202+i*101;
                MenuKit.Bar(m.Root,"Tap rule "+i,0,y,728,2,MenuKit.Control);
                m.Text(rows[i],0,y+17,166,56,26,MenuKit.Accent);
                taps[i]=m.Text("",174,y+17,219,56,27,Color.white);
                why[i]=m.Text("",399,y+17,329,56,26,MenuKit.Muted);
            }
            tryIt=m.Button("Try targeting","Practice targeting",0,678,728,70,()=>Practice(true),true);
        }

        private void Order(bool open)
        {
            editingOrder=open;
            Practice(false);
            SyncTargetChoices();
            if(open)back.Select();else editOrder.Select();
        }

        private void Pair(MenuSection p,int start,string id1,string label1,string id2,string label2,int y,int x=0)
        {
            float width=(p.Root.sizeDelta.x-x-12)/2;
            for(int i=0;i<2;i++){
                bool right=i==1;
                targetChoice[start+i]=p.Button(right?id2:id1,right?label2:label1,x+(width+12)*i,y,width,60,()=>{
                    if(start==0)targetingDraft.Enabled=right;
                    else if(start==5)targetingDraft.PreferAttackers=right;
                    else targetingDraft.StartMulti=right;
                    SyncTargetChoices();
                });
            }
        }
        private void SyncTargetChoices()
        {
            bool enabled=targetingDraft.Enabled;
            MenuKit.Choose(targetChoice[0],!enabled);MenuKit.Choose(targetChoice[1],enabled);
            for(int i=0;i<3;i++)MenuKit.Choose(targetChoice[2+i],i==(int)targetingDraft.Offscreen,enabled);
            for(int i=5;i<9;i++){
                bool value=i<7?targetingDraft.PreferAttackers:targetingDraft.StartMulti;
                MenuKit.Choose(targetChoice[i],enabled && value==(i%2==0),enabled);
            }
            if(!enabled)editingOrder=false;
            editOrder.interactable=enabled;
            masterHelp.text=enabled?"One tap can lock several targets with the\nmissiles listed here.":
                "Nuclear Option handles all targeting.\nTurn this on to use multi-lock.";
            multiHelp.text=enabled?"This applies to your next aircraft. Hold\nNext Weapon to switch modes in flight.":
                "Turn on multi-lock above to choose a\nstarting mode.";
            offscreenHelp.text=targetingDraft.Offscreen==OffscreenRule.VisibleOnly?"Only pick targets on screen.":
                targetingDraft.Offscreen==OffscreenRule.EmptyView?"Only pick a plane behind you when there’s\nno target in view.":
                "A plane behind you can come next if it’s\ncloser than the target nearest the center.";
            attackerHelp.text=targetingDraft.PreferAttackers?
                "Move attackers ahead of closer\ntargets. Your aim still takes priority.":
                "Keep the usual order even if an enemy\nplane is targeting you.";
            main.Root.gameObject.SetActive(!editingOrder);
            guide.Root.gameObject.SetActive(!editingOrder);
            order.Root.gameObject.SetActive(editingOrder);
            if(!editingOrder)practice.Root.gameObject.SetActive(false);
            settings.Root.gameObject.SetActive(editingOrder && !practice.Root.gameObject.activeSelf);
            ShowSample();
            ResetPreview();panel.Changed();
        }
        private void ShowSample()
        {
            int current=-1;
            var sample=new bool[4];
            for(int i=0;i<4;i++){
                bool empty=i==3;
                if(empty){current=-1;Array.Clear(sample,0,sample.Length);}
                var pick=Next(ref current,sample,empty);
                taps[i].text=pick.Unit??"No target";
                why[i].text=empty?(current<0?"Off-screen blocked":"Nothing ahead"):
                    current==0?"Closest to center":current==1 && pick.TargetingUs?"Targeting you":
                    current==3?"Closer behind you":"Next in view";
            }
        }
        private void BuildPractice()
        {
            var s=practice=panel.Group("Contact exercise",820,0,728,778);
            s.Text("Practice with Select",0,13,405,57,30,MenuKit.Accent);
            s.Button("End practice","Back to example",422,13,306,57,()=>Practice(false));
            MenuKit.Bar(s.Root,"Airspace",0,86,728,416,MenuKit.Ink);
            MenuKit.Bar(s.Root,"Horizon",12,357,704,2,MenuKit.Control);
            s.Text("IN VIEW",18,98,197,39,27,MenuKit.Muted);
            s.Text("BEHIND YOU",18,367,218,39,27,MenuKit.Muted);
            ContactLabel(0,257,136,"5.2 km");
            ContactLabel(1,497,236,"6.0 km");
            ContactLabel(2,17,236,"3.4 km");
            ContactLabel(3,257,384,"2.1 km");
            outcome=s.Text("",6,512,716,54,30,Color.white,TextAlignmentOptions.Center);
            reason=s.Text("",6,570,716,78,28,MenuKit.Muted,TextAlignmentOptions.Center);
            step=s.Button("Try select","Select next",0,673,340,73,Pick,true);
            scene=s.Button("Change scene","",356,673,372,73,()=>{emptyView=!emptyView;ResetPreview();});
        }
        private void Practice(bool open)
        {
            bool wasOpen=practice.Root.gameObject.activeSelf;
            settings.Root.gameObject.SetActive(!open);
            practice.Root.gameObject.SetActive(open);
            emptyView=false;
            if(open){ResetPreview();step.Select();}
            else if(wasOpen && targetingDraft.Enabled)tryIt.Select();
        }
        private void ContactLabel(int index,int x,int y,string distance)
        {
            var group=practice.Group("Contact "+index,x,y,213,98);
            marks[index]=group.Root;
            frames[index]=MenuKit.Bar(group.Root,"Selection",0,0,213,98,MenuKit.Control);
            MenuKit.Bar(group.Root,"Fill",3,3,207,92,MenuKit.Surface);
            planes[index]=group.Text(names[index],7,8,199,42,25,Color.white,TextAlignmentOptions.Center);
            group.Text(distance,7,49,199,40,23,MenuKit.Muted,TextAlignmentOptions.Center);
        }
        private void ResetPreview()
        {
            Array.Clear(visited,0,visited.Length);selected=-1;
            step.interactable=scene.interactable=targetingDraft.Enabled;
            MenuKit.Caption(scene).text=emptyView?"Show targets ahead":"Hide targets ahead";
            outcome.text="Which target comes next?";
            reason.text="Choose Select next to try these rules.\nYour target in flight stays the same.";
            Mark();
        }
        private void Mark()
        {
            for(int i=0;i<marks.Length;i++){
                marks[i].gameObject.SetActive(i==3 || !emptyView);
                bool active=i==selected;
                frames[i].color=active?MenuKit.Good:MenuKit.Control;
                planes[i].color=active?MenuKit.Good:i==1?MenuKit.Warning:Color.white;
            }
        }
        private Contact Next(ref int current,bool[] seen,bool empty)
        {
            var fresh=new Round();var others=new Round();
            Contact center=new Contact(),present=new Contact();
            float[] meters={5200,6000,3400,2100};
            var rule=targetingDraft.Offscreen;
            // A fixed view and a compatible store. There is no camera turn,
            // aircraft, active weapon or target manager in this preview.
            for(int i=0;i<4;i++){
                bool rear=i==3;
                if(rear?rule==OffscreenRule.VisibleOnly:empty)continue;
                var item=new Contact{Index=i,StableId=i,Unit=names[i],Alignment=0,Offscreen=rear,Armed=i!=2,
                    TargetingUs=i==1 && targetingDraft.PreferAttackers,Distance=meters[i],Offset=i==1?20:i==2?10:0};
                if(!rear && item.MoreCentered(center))center=item;
                if(i==current){present=item;continue;}
                others.Offer(item);
                if(!seen[i])fresh.Offer(item);
            }
            bool restart;
            var pick=Round.Pick(rule,current>=0,center,new Contact(),present,fresh,others,
                false,center.Unit!=null && !seen[center.Index],false,out restart);
            if(restart)Array.Clear(seen,0,seen.Length);
            current=pick.Unit==null?-1:pick.Index;
            if(current>=0)seen[current]=true;
            return pick;
        }
        private void Pick()
        {
            if(!targetingDraft.Enabled)return;
            var pick=Next(ref selected,visited,emptyView);
            outcome.text=selected<0?"No targets available":"Selected    /    "+pick.Unit;
            reason.text=selected<0?"Only off-screen targets remain.\nYou’ve turned those off.":
                selected==0?"Closest to the center of the view.":
                selected==1 && pick.TargetingUs?"This aircraft is targeting you.":
                selected==3?(emptyView?"No targets available ahead.":"This target is closer than the fighter ahead."):
                "Next available target in view.";
            Mark();
        }
    }
}
