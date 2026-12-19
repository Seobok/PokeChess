using System;
using System.Linq;
using PokeChess.Core.Match;
using UnityEngine;
using UnityEngine.UI;

namespace PokeChess.Client.UI
{
    public sealed partial class PlacementSandboxView
    {
        private bool protectSale, preparationAlert;
        private Text saleQuestion;
        private Action pendingSale;
        private Func<bool> validateSale;
        private RectTransform alertBanner;
        private float hideAlertAt;
        private object alertedMatch;
        private int alertedRound = -1;

        private void BuildGameplayTab(RectTransform page)
        {
            SettingToggle(page,"ConfirmSale","고등급 판매 확인",148,false,v=>protectSale=v);
            SettingToggle(page,"RoundAlert","준비 종료 알림",-64,true,v=>preparationAlert=v);
            void Note(string message,float y,float height=70)
            {
                HudImage("Paper",page,new Vector2(660,height),new Vector2(0,y),new Color32(239,245,251,255));
                HudImage("Accent",page,new Vector2(4,height),new Vector2(-328,y),settingsBlue);
                var note=Label("Note",page,message,15,new Vector2(624,62),new Vector2(0,y+height/2-35));
                note.color=settingsBlue;
                note.alignment=TextAnchor.MiddleLeft;
            }
            Note("2성 이상 또는 4코스트 이상이면 판매 전에 한 번 더 확인합니다.\n판매 버튼, 드래그, 단축키에 모두 적용됩니다.",58,124);
            Note("준비 종료 5초 전에 화면과 소리로 알려 줍니다.\n알림 소리는 사운드 탭의 조작 및 알림음으로 조절할 수 있습니다.",-128);
            SettingsButton(page,"판매 확인 예시",new Vector2(-235,29),new Vector2(154,42),()=>{
                saleQuestion.text="예시  ·  2성  ·  1코스트\n3G에 판매할까요? (실제 판매되지 않습니다)";
                validateSale=()=>true;
                PlayCue(Cue.Open);
                salePanel.gameObject.SetActive(true);
            });
            salePanel=SettingsOverlay("ConfirmSalePanel");
            var card=SettingsFrame(salePanel,new Vector2(444,240),"판매 확인");
            saleQuestion=Label("Question",card,"",18,new Vector2(400,88),new Vector2(0,8));
            saleQuestion.color=settingsInk;
            SettingsButton(card,"취소",new Vector2(-92,-72),new Vector2(146,42),CancelSale);
            SettingsButton(card,"판매",new Vector2(92,-72),new Vector2(146,42),()=>{
                var execute=SaleStillValid()?pendingSale:null;
                CancelSale();
                execute?.Invoke();
            },"Primary");
            alertBanner=HudImage("RoundAlert",MatchLayer(MatchUiLayer.Settings),new Vector2(238,34),
                new Vector2(0,265),settingsInk).rectTransform;
            Label("Alert",alertBanner,"곧 전투가 시작됩니다!",17,alertBanner.sizeDelta,Vector2.zero).color=new Color(1,.85f,.3f);
            alertBanner.gameObject.SetActive(false);
        }

        private void CheckPreparationAlert(object matchId,int round,double? remaining)
        {
            if(preparationAlert && remaining.HasValue) CountdownCue(matchId,round,remaining.Value);
            if (alertBanner==null || !preparationAlert || !remaining.HasValue || remaining<=0 || remaining>5 ||
                (Equals(alertedMatch,matchId) && alertedRound==round) || !isActiveAndEnabled ||
                !canvasRect.gameObject.activeInHierarchy || Simulation?.Status==SimulationStatus.Running) return;
            alertedMatch=matchId;
            alertedRound=round;
            hideAlertAt=Time.unscaledTime+Mathf.Min(2f,(float)remaining.Value);
            alertBanner.anchoredPosition = new Vector2(0,settingsPanel.gameObject.activeSelf ? 258 : 265);
            alertBanner.gameObject.SetActive(true);
            if(remaining>3)PlayCue(Cue.Alert);
        }

        private bool SaleStillValid() => validateSale?.Invoke()==true;

        private void CancelSale()
        {
            pendingSale=null;
            validateSale=null;
            if(salePanel.gameObject.activeSelf)PlayCue(Cue.Close);
            salePanel.gameObject.SetActive(false);
        }

        private void RequestSale(string id,long revision)
        {
            if(salePanel.gameObject.activeSelf)return;
            bool online=IsOnlineMatch;
            void Execute()
            {
                if(online) SendOnlineCommand(MatchCommandKind.Sell,c=>c.unitId=id);
                else Perform(()=>commands.Sell(id,revision),playSaleSound:true);
            }
            if(!protectSale){Execute();return;}
            var match=Match;
            var owner=online ? onlineService.LocalMatchState : null;
            var remote=owner?.units.FirstOrDefault(u=>u.id==id);
            var local=online ? null : Player.Units.FirstOrDefault(u=>u.InstanceId==id);
            if(online ? !CanOnlineSell(remote) : local==null || !commands.CanSell(id))return;
            string definition=online ? remote.definitionId : local.DefinitionId;
            int rank=online ? remote.rank : (int)local.Rank;
            var species=catalog.Get(definition);
            if(rank<2 && species.Cost<4){Execute();return;}
            int price=online ? remote.saleGold : new ShopTransactionSystem(catalog).SalePrice(local);
            var phase=online ? owner.phase : match.Phase;
            bool Valid()
            {
                if(IsOnlineMatch!=online)return false;
                if(!online)
                    return Match==match && Match.Phase==phase && localViewedPlayerId=="p1" &&
                        Player.PlacementRevision==revision && local.DefinitionId==definition &&
                        (int)local.Rank==rank && commands.CanSell(id);
                var state=onlineService?.LocalMatchState;
                var unit=state?.units.FirstOrDefault(u=>u.id==id);
                return unit!=null && state.matchId==owner.matchId && state.phase==phase &&
                    state.placementRevision==revision && unit.definitionId==definition &&
                    unit.rank==rank && unit.saleGold==price && CanOnlineSell(unit);
            }
            ClearDragState();
            if(!Valid()){Feedback("상태가 변경되어 판매를 취소했습니다.");return;}
            pendingSale=Execute;
            validateSale=Valid;
            var displayName=PokeChess.Content.GameContent.DisplayName(definition) ?? species.DisplayName;
            saleQuestion.text=$"{displayName}  ·  {rank}성  ·  {species.Cost}코스트\n{price}G에 판매할까요?";
            PlayCue(Cue.Open);
            salePanel.gameObject.SetActive(true);
        }
    }
}
