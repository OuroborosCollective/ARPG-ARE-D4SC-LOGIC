using UnityEngine;
using UnityEngine.UI;

namespace AreArpg.UnityClient
{
    // An expedition is its own presentation lane, but all values and input continue
    // to belong to ResourceLandExpedition and PollResourceLand.
    public sealed partial class ArenaRuntime
    {
        private Canvas _resourceHudCanvas;
        private RectTransform _resourceHudRoot,_resourceStickBase,_resourceStickKnob;
        private Text _resourceRouteLabel,_resourceCombatLabel,_resourceHpLabel,_resourceStaminaLabel;
        private Image _resourceHpFill,_resourceStaminaFill,_resourceStrikeFace,_resourceDodgeFace;
        private Vector4 _resourceHudGeometry;
        private bool _resourceHudEnglish;
        private bool ResourceHudVisible => _resourceHudCanvas!=null&&_resourceHudCanvas.enabled&&_resourceHudRoot!=null;

        private static Text ResourceHudLabel(string name,Transform parent,Rect rect,int size,TextAnchor anchor)
        {
            var label=AshenUiTheme.Label(name,parent,size,AshenUiTheme.Parchment,anchor,FontStyle.Bold);
            AshenUiTheme.Place(label.rectTransform,rect);
            label.resizeTextForBestFit=true;label.resizeTextMinSize=11;label.resizeTextMaxSize=size;
            label.horizontalOverflow=HorizontalWrapMode.Wrap;
            return label;
        }

        private void BuildResourceHud(ArenaHudLayout layout,Vector4 geometry)
        {
            if(_resourceHudCanvas==null)
            {
                var go=new GameObject("ARE_ResourceHUD",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler));
                go.transform.SetParent(transform,false);go.layer=5;
                _resourceHudCanvas=go.GetComponent<Canvas>();_resourceHudCanvas.renderMode=RenderMode.ScreenSpaceOverlay;
                _resourceHudCanvas.sortingOrder=10;_resourceHudCanvas.pixelPerfect=false;
                go.GetComponent<CanvasScaler>().uiScaleMode=CanvasScaler.ScaleMode.ConstantPixelSize;
            }
            if(_resourceHudRoot!=null){_resourceHudRoot.gameObject.SetActive(false);Destroy(_resourceHudRoot.gameObject);}
            _resourceHudCanvas.GetComponent<CanvasScaler>().scaleFactor=layout.Scale;
            _resourceHudRoot=AshenUiTheme.Node("ResourceSafeRoot",_resourceHudCanvas.transform);
            _resourceHudRoot.anchorMin=_resourceHudRoot.anchorMax=new Vector2(0,1);
            _resourceHudRoot.anchoredPosition=new Vector2(layout.SafeArea.xMin/layout.Scale,-(Mathf.Max(HudScreenHeight,1f)-layout.SafeArea.yMax)/layout.Scale);
            _resourceHudRoot.sizeDelta=new Vector2(layout.Width,layout.Height);
            _resourceHudGeometry=geometry;_resourceHudEnglish=UiText.English;

            var status=AshenUiTheme.Frame("ExpeditionStatus",_resourceHudRoot,layout.StatusPanelRect);
            var title=ResourceHudLabel("ExpeditionTitle",status.transform,new Rect(9,4,layout.StatusPanelRect.width-18,23),16,TextAnchor.MiddleCenter);
            title.text=UiText.T("Ressourcenland");
            float w=layout.StatusPanelRect.width-24;
            var hpBack=AshenUiTheme.Image("ExpeditionHpBack",status.transform,AshenUiTheme.Bar,new Color(.08f,.04f,.035f,.92f));
            AshenUiTheme.Place(hpBack.rectTransform,new Rect(12,30,w,25));
            _resourceHpFill=FilledBar("ExpeditionHealthFill",hpBack.transform,AshenUiTheme.Health,2f);
            _resourceHpLabel=ResourceHudLabel("ExpeditionHealth",hpBack.transform,new Rect(0,0,w,25),13,TextAnchor.MiddleCenter);
            var staminaBack=AshenUiTheme.Image("ExpeditionStaminaBack",status.transform,AshenUiTheme.Bar,new Color(.05f,.07f,.035f,.92f));
            AshenUiTheme.Place(staminaBack.rectTransform,new Rect(12,61,w,23));
            _resourceStaminaFill=FilledBar("ExpeditionStaminaFill",staminaBack.transform,new Color(.62f,.78f,.30f,1f),2f);
            _resourceStaminaLabel=ResourceHudLabel("ExpeditionStamina",staminaBack.transform,new Rect(0,0,w,23),13,TextAnchor.MiddleCenter);

            BuildSlateRadar(layout);
            var tracker=AshenUiTheme.Frame("ExpeditionTracker",_resourceHudRoot,layout.QuestTrackerRect);
            float q=layout.QuestTrackerRect.width-18;
            _resourceRouteLabel=ResourceHudLabel("ExpeditionRoute",tracker.transform,new Rect(9,4,q,43),13,TextAnchor.UpperLeft);
            _resourceCombatLabel=ResourceHudLabel("ExpeditionEncounter",tracker.transform,new Rect(9,49,q,36),13,TextAnchor.UpperLeft);

            var area=AshenUiTheme.Image("ExpeditionStickArea",_resourceHudRoot,AshenUiTheme.Glow,new Color(0,0,0,.18f));
            AshenUiTheme.Place(area.rectTransform,layout.MoveRect);
            var b=AshenUiTheme.Image("ExpeditionStickBase",_resourceHudRoot,AshenUiTheme.Ring,Color.white);
            _resourceStickBase=b.rectTransform;_resourceStickBase.anchorMin=_resourceStickBase.anchorMax=new Vector2(0,1);
            _resourceStickBase.pivot=new Vector2(.5f,.5f);_resourceStickBase.sizeDelta=new Vector2(150,150);
            var k=AshenUiTheme.Image("ExpeditionStickKnob",_resourceStickBase,AshenUiTheme.RoundButton,Color.white);
            _resourceStickKnob=k.rectTransform;
            _resourceStickKnob.anchorMin=_resourceStickKnob.anchorMax=_resourceStickKnob.pivot=new Vector2(.5f,.5f);
            _resourceStickKnob.sizeDelta=new Vector2(66,66);
            _resourceStrikeFace=ResourceHudCombatButton("ExpeditionStrike",layout.SkillRect(0),"Schlagen");
            _resourceDodgeFace=ResourceHudCombatButton("ExpeditionDodge",layout.DodgeRect,"Rolle");
        }

        private Image ResourceHudCombatButton(string name,Rect rect,string label)
        {
            var face=AshenUiTheme.Image(name,_resourceHudRoot,AshenUiTheme.RoundButton,Color.white);
            AshenUiTheme.Place(face.rectTransform,rect);
            ResourceHudLabel("Label",face.transform,new Rect(8,8,rect.width-16,rect.height-16),15,TextAnchor.MiddleCenter).text=UiText.T(label);
            return face;
        }

        private void RefreshResourceHud(ArenaHudLayout layout)
        {
            if(_resourceLand==null){ReleaseResourceHud();return;}
            var geometry=new Vector4(HudScreenWidth,HudScreenHeight,layout.SafeArea.xMin+layout.SafeArea.width*3f,layout.SafeArea.yMin+layout.SafeArea.height*7f);
            if(_resourceHudRoot==null||geometry!=_resourceHudGeometry||_resourceHudEnglish!=UiText.English)BuildResourceHud(layout,geometry);
            _resourceHudCanvas.enabled=!_resourceBusy&&!_storageFault;
            if(!_resourceHudCanvas.enabled)return;
            int hp=_resourceLand.ExpeditionHealth,maxHp=_game.MaxPlayerHealth,stamina=_resourceLand.ExpeditionStamina;
            _resourceHpFill.fillAmount=Mathf.Clamp01((float)hp/Mathf.Max(1,maxHp));
            _resourceStaminaFill.fillAmount=Mathf.Clamp01((float)stamina/AreArpg.Core.CombatV2Rules.StaminaMax);
            _resourceHpLabel.text=UiText.T("Leben")+" "+hp+"/"+maxHp;
            _resourceStaminaLabel.text=UiText.T("Ausdauer")+" "+stamina+"/"+AreArpg.Core.CombatV2Rules.StaminaMax;
            _resourceRouteLabel.text=ResourceRouteText();
            UpdateSlateRadar();
            _resourceCombatLabel.text=PilotCliffActive ? (_slateNotice?.Invoke() ?? "") : ResourceCombatText();
            bool engaged=_resourceLand.ActiveEncounterIndex>=0;
            _resourceStrikeFace.color=_resourceDodgeFace.color=engaged?Color.white:new Color(.46f,.46f,.46f,.8f);
            Vector2 origin=_resourceTouch.IsCaptured?_resourceTouch.Origin:layout.MoveRect.center;
            _resourceStickBase.anchoredPosition=new Vector2(origin.x,-origin.y);
            Vector2 direction=_resourceTouch.IsCaptured?_resourceTouch.Direction:KeyboardDirection();
            _resourceStickKnob.anchoredPosition=direction*ArenaHudLayout.StickRadius*.62f;
            float alpha=_resourceTouch.IsCaptured||direction.sqrMagnitude>.01f?.95f:.55f;
            _resourceStickBase.GetComponent<Image>().color=_resourceStickKnob.GetComponent<Image>().color=new Color(1,1,1,alpha);
        }

        private void ReleaseResourceHud()
        {
            if(_resourceHudCanvas!=null){_resourceHudCanvas.gameObject.SetActive(false);Destroy(_resourceHudCanvas.gameObject);}
            _resourceHudRoot=null;_resourceHudCanvas=null;
        }
    }
}
