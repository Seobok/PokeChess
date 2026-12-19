using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using PokeChess.Core.Match;
using PokeChess.Core.Pokemon;

namespace PokeChess.Client.UI
{
    public sealed partial class PlacementSandboxView
    {
        private sealed class SynergyObject
        {
            public RectTransform Root;
            public PlacementHexGraphic Edge;
            public SynergyObjectGraphic Art;
            public Text Value;
            public int Stage, Level;
            public bool Warning;
        }

        private RectTransform synergyObjectLayer;
        private SynergyObject chest, flask, hoveredObject, pinnedObject;
        private RectTransform objectHint;
        private Text objectTitle, objectBody, chestGain;
        private int objectResolve, objectLosses, objectPower, objectTier;
        private int objectSamples, objectVenomTier, objectResearch;
        private object objectMatch;
        private int lastObjectRound;
        private float chestEventAt = float.NegativeInfinity;
        private int chestDelta, previousChestStage;

        private SynergyObject BuildSynergyObject(string id)
        {
            var root = Rect(id, synergyObjectLayer, BoardCellSize, Vector2.zero);
            var edge = root.gameObject.AddComponent<PlacementHexGraphic>();
            var plate = Rect("Surface", root, BoardCellSize-new Vector2(6,6), Vector2.zero)
                .gameObject.AddComponent<PlacementHexGraphic>();
            plate.raycastTarget = false;
            plate.color = new Color32(69,72,91,255);
            var art = Rect("Object",root,new Vector2(40,36),new Vector2(0,9))
                .gameObject.AddComponent<SynergyObjectGraphic>();
            art.raycastTarget = false;
            var plateLabel = HudImage("Plate",root,new Vector2(52,17),new Vector2(0,-11),new Color32(8,24,51,255));
            var value = Label("Value",plateLabel.transform,"",12,new Vector2(52,24),Vector2.zero);
            value.fontStyle = FontStyle.Bold;
            value.resizeTextForBestFit = true;
            value.resizeTextMinSize = 9;
            value.resizeTextMaxSize = 12;
            var entry = new SynergyObject { Root=root, Edge=edge, Art=art, Value=value };
            var events = root.gameObject.AddComponent<EventTrigger>();
            AddSynergyRowEvent(events,EventTriggerType.PointerEnter,_=>hoveredObject=entry);
            AddSynergyRowEvent(events,EventTriggerType.PointerExit,_=>{ if (hoveredObject==entry) hoveredObject=null; });
            AddSynergyRowEvent(events,EventTriggerType.PointerClick,e=>{
                if (e is PointerEventData p && p.button==PointerEventData.InputButton.Left && !ObjectHintBlocked)
                {
                    pinnedObject = pinnedObject==entry ? null : entry;
                    if (pinnedObject==null) hoveredObject=null;
                }
            });
            root.gameObject.SetActive(false);
            return entry;
        }

        private void BuildSynergyObjects()
        {
            chest = BuildSynergyObject("AdversityChest");
            flask = BuildSynergyObject("VenomFlask");
            chestGain = Label("ResolveGain",chest.Root,"",15,new Vector2(112,32),new Vector2(-55,40));
            chestGain.fontStyle = FontStyle.Bold;
            chestGain.gameObject.AddComponent<Outline>().effectColor = Color.black;
            chestGain.enabled = false;
            objectHint = HudImage("SynergyObjectHint",MatchLayer(MatchUiLayer.Tooltip),new Vector2(308,238),
                Vector2.zero,Color.white).rectTransform;
            objectHint.GetComponent<Image>().sprite = SynergySprite("TooltipFrame");
            HudImage("Header",objectHint,new Vector2(288,36),new Vector2(0,90),new Color32(13,98,189,255));
            objectTitle = Label("Heading",objectHint,"",17,new Vector2(264,34),new Vector2(0,90));
            objectTitle.fontStyle = FontStyle.Bold;
            objectBody = Label("Details",objectHint,"",14,new Vector2(270,176),new Vector2(0,-22));
            objectBody.color = ShopInk;
            objectBody.alignment = TextAnchor.MiddleLeft;
            objectBody.resizeTextForBestFit = true;
            objectBody.resizeTextMinSize = 12;
            objectBody.resizeTextMaxSize = 14;
            objectHint.gameObject.SetActive(false);
        }

        private static int ChestStage(int points) =>
            points>=45 ? 5 : points>=36 ? 4 : points>=24 ? 3 : points>=14 ? 2 : points>=6 ? 1 : 0;

        private void RenderSynergyObjects(object match, int round, bool own, int tier, int resolve, int losses,
            int power, AdversitySettlement settlement, int venomTier, int samples, int research)
        {
            bool visible = own && BoardObjectWindowsAllowed;
            if (!Equals(objectMatch,match) || !visible)
            {
                ClearObjectHint();
                chestEventAt = float.NegativeInfinity;
                objectMatch = match;
                lastObjectRound = 0;
            }
            chest.Root.gameObject.SetActive(visible && (tier>0 || resolve>0));
            flask.Root.gameObject.SetActive(visible && venomTier>0);
            if (!visible) return;
            // Use the actual placement tiles. The extra hexes are never registered as drop targets.
            chest.Root.anchoredPosition = TablePoint(new BoardPosition(BoardColumns-1,0))+Vector2.right*BoardCellSize.x;
            flask.Root.anchoredPosition = TablePoint(new BoardPosition(BoardColumns-1,1))+Vector2.right*BoardCellSize.x;
            objectResolve=resolve; objectTier=tier; objectLosses=losses; objectPower=power;
            objectSamples=samples; objectVenomTier=venomTier; objectResearch=research;
            if (settlement.round==round && lastObjectRound!=round)
            {
                lastObjectRound=round;
                chestDelta=settlement.resolveDelta;
                previousChestStage=ChestStage(resolve-chestDelta);
                chestEventAt=chestDelta>0 || settlement.gold>0 || settlement.choice ? Time.unscaledTime : float.NegativeInfinity;
            }
            int next=AdversityRules.NextTarget(resolve);
            chest.Stage=ChestStage(resolve);
            chest.Warning=tier==0;
            chest.Value.text=tier==0 ? $"{resolve}→{resolve/2}" : next==0 ? $"{resolve} MAX" : $"{resolve}/{next}";
            chest.Value.color=chest.Warning ? new Color32(255,184,66,255) : Color.white;

            int target=research>=120 ? 0 : research>=40 ? 120 : research>=10 ? 40 : 10;
            int needed=target==120 ? 6 : target==40 ? 4 : 2;
            flask.Stage=research>=120 ? 3 : research>=40 ? 2 : research>=10 ? 1 : 0;
            flask.Level=target==0 ? 8 : 1+Mathf.RoundToInt(7*Mathf.InverseLerp(research,target,samples));
            flask.Warning=target>0 && samples>=target && venomTier<needed;
            flask.Value.text=target==0 ? $"{samples} MAX" : flask.Warning ? $"{samples}·맹독{needed}" :
                samples>=target ? $"{samples} 완료" : $"{samples}/{target}";
            flask.Value.color=flask.Warning ? new Color32(255,195,90,255) : Color.white;
            TickSynergyObjects();
        }

        private bool ObjectHintBlocked => IsDragging || IsItemDragging || IsEarthRockDragging ||
            draggingNatureGuardian || perksExpanded || !BoardObjectWindowsAllowed;

        private void ClearObjectHint()
        {
            pinnedObject=hoveredObject=null;
            if (objectHint!=null) objectHint.gameObject.SetActive(false);
        }

        private void TickSynergyObjects()
        {
            if (chest==null || objectHint==null) return;
            if (!BoardObjectWindowsAllowed)
            {
                chest.Root.gameObject.SetActive(false);
                flask.Root.gameObject.SetActive(false);
                ClearObjectHint();
                return;
            }
            if (ObjectHintBlocked || Keyboard.current?.escapeKey.wasPressedThisFrame==true) ClearObjectHint();
            if (pinnedObject!=null && (!pinnedObject.Root.gameObject.activeSelf ||
                (Pointer.current!=null && Pointer.current.press.wasPressedThisFrame &&
                 !PlacementHexGraphic.ContainsPoint(pinnedObject.Root,Pointer.current.position.ReadValue(),null))))
                pinnedObject=null;
            if (hoveredObject!=null && !hoveredObject.Root.gameObject.activeSelf) hoveredObject=null;
            var focus=pinnedObject??hoveredObject;
            float age=Time.unscaledTime-chestEventAt;
            void UpdateObject(SynergyObject entry)
            {
                if (!entry.Root.gameObject.activeSelf) return;
                bool hot=entry==focus;
                entry.Edge.color=hot ? new Color32(100,240,255,255) :
                    entry.Warning ? new Color32(255,162,54,255) : new Color32(151,145,136,255);
                bool opening=entry==chest && chestDelta<0 && age<.8f;
                bool collecting=entry==chest && chestDelta>0 && age<.6f;
                float bounce=entry==chest && age<1 ? 3*Mathf.Sin(age*28)*(1-age) : 0;
                entry.Art.rectTransform.anchoredPosition=new Vector2(0,(hot?12:9)+bounce);
                int grade=opening||collecting ? previousChestStage : entry.Stage;
                entry.Art.Set(entry==flask, grade, entry.Level, entry.Warning, opening, (int)(Time.unscaledTime*4)%4);
            }
            UpdateObject(chest);
            UpdateObject(flask);
            chestGain.enabled=age>=.55f && age<1.6f && chestDelta>0;
            if (chestGain.enabled) chestGain.text=previousChestStage<chest.Stage ? $"+{chestDelta} 등급 상승!" : $"+{chestDelta}";
            objectHint.gameObject.SetActive(focus!=null);
            if (focus==null) return;
            chestGain.enabled=false;
            objectHint.anchoredPosition=focus.Root.anchoredPosition+new Vector2(-200,88);
            objectHint.SetAsLastSibling();
            if (focus==chest) ShowChestDetails(); else ShowFlaskDetails();
        }

        private void ShowChestDetails()
        {
            int gain=AdversityRules.NextGain(objectTier,objectLosses);
            int next=AdversityRules.NextTarget(objectResolve);
            objectTitle.text=$"역경의 보물상자 · 투지 {objectResolve}";
            string status=chest.Warning ? $"비활성 · 승리 시 투지 {objectResolve} → {objectResolve/2}" :
                $"{objectLosses}연패 · 다음 패배 +{gain} → 투지 {objectResolve+gain}";
            string goal=next>0 ? $"다음 {next} · {AdversityRules.Preview(next)}" : "최고 보상 단계";
            string bonus=objectPower>0 ? $"\n6역경 {(objectTier==6?"적용":"저장")} · HP·공격력·주문력 +{objectPower}%" : "";
            objectBody.text=$"{status}\n\n활성 후 승리 · {AdversityRules.Grade(objectResolve)}단계\n{AdversityRules.Preview(objectResolve)}\n{goal}\n투지 {AdversityRules.ChoiceThreshold}부터 3종 선택 · 장비형 기준{bonus}";
        }

        private void ShowFlaskDetails()
        {
            int target=objectResearch>=120 ? 0 : objectResearch>=40 ? 120 : objectResearch>=10 ? 40 : 10;
            int tier=target==120 ? 6 : target==40 ? 4 : 2;
            string effect=objectResearch switch { 120=>"스킬 완료 시 주변 1칸에 120 피해",
                40=>"스킬 완료 시 50 피해",10=>"오염된 적 마나 획득량 20% 감소",_=>"연구 준비 중" };
            string goal=target==0 ? "최고 연구 단계" :
                $"다음 연구 · 맹독 {tier} + 표본 {target}\n"+(objectSamples>=target && objectVenomTier>=tier ?
                    "다음 전투부터 적용" : objectSamples>=target ? $"맹독 {tier} 활성화 필요" : $"표본 {target-objectSamples}개 더 필요");
            objectTitle.text=$"맹독 연구 플라스크 · 표본 {objectSamples}";
            objectBody.text=$"맹독 {objectVenomTier} · 연구 {flask.Stage}단계\n{effect}\n\n{goal}\n연구 효과는 전투 시작 시 결정됩니다.";
        }
    }
}
