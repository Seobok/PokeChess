using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using PokeChess.Core.Match;

namespace PokeChess.Client.UI
{
    public sealed partial class PlacementSandboxView
    {
        private readonly List<RaycastResult> hotkeyHits = new List<RaycastResult>();

        private static readonly Key[] defaultKeys = { Key.E, Key.D, Key.F, Key.L, Key.Space, Key.Q, Key.R };
        private readonly Key[] matchKeys = (Key[])defaultKeys.Clone();
        private readonly UnityEngine.UI.Button[] bindingButtons = new UnityEngine.UI.Button[defaultKeys.Length];
        private UnityEngine.UI.Text bindingHint;
        private int captureKey = -1;

        private void BuildKeysTab(RectTransform page)
        {
            string[] titles = {"포켓몬 판매","상점 새로고침","경험치 구매","상점 잠금","내 전장으로","이전 플레이어","다음 플레이어"};
            for (int i=0;i<matchKeys.Length;i++)
            {
                int index=i;
                float y=147-48*i;
                HudImage("Line",page,new Vector2(660,1),new Vector2(0,y-24),new Color32(183,194,206,255));
                matchKeys[i]=(Key)PlayerPrefs.GetInt(Pref+"Key"+i,(int)defaultKeys[i]);
                SettingLabel(page,titles[i],y);
                bindingButtons[i]=SettingsButton(page,"Key"+i,new Vector2(261,y),new Vector2(138,36),()=>{
                    CancelKeyCapture();
                    captureKey=index;
                    bindingButtons[index].image.sprite=SettingsArt("Primary");
                    ButtonText(bindingButtons[index],"입력 대기");
                    bindingHint.rectTransform.anchoredPosition=new Vector2(16,y);
                    bindingHint.text="영문자, 숫자 또는 Space 입력 · ESC 취소";
                });
            }
            if (matchKeys.Distinct().Count()!=matchKeys.Length || matchKeys.Any(k=>!AllowedKey(k)))
                defaultKeys.CopyTo(matchKeys,0);
            bindingHint=Label("KeyHint",page,"",15,new Vector2(322,40),Vector2.zero);
            bindingHint.color=settingsBlue;
            resetSettings[3]=()=>{
                defaultKeys.CopyTo(matchKeys,0);
                SaveKeys();
            };
            CancelKeyCapture();
        }

        private static bool AllowedKey(Key key) => key==Key.Space ||
            ((int)key>=(int)Key.A && (int)key<=(int)Key.Z) ||
            ((int)key>=(int)Key.Digit1 && (int)key<=(int)Key.Digit0);

        private void CancelKeyCapture()
        {
            captureKey=-1;
            for(int i=0;i<matchKeys.Length;i++)
            {
                bindingButtons[i].image.sprite=SettingsArt("Button");
                ButtonText(bindingButtons[i],matchKeys[i].ToString().Replace("Digit",""));
            }
            bindingHint.text="";
        }

        private void SaveKeys()
        {
            for(int i=0;i<matchKeys.Length;i++) PlayerPrefs.SetInt(Pref+"Key"+i,(int)matchKeys[i]);
            CancelKeyCapture();
        }

        private void CaptureBinding(Keyboard keyboard)
        {
            if(keyboard==null)return;
            if(keyboard.escapeKey.wasPressedThisFrame){CancelKeyCapture();return;}
            foreach(var key in keyboard.allKeys)
            {
                if(!key.wasPressedThisFrame || !AllowedKey(key.keyCode))continue;
                int used=System.Array.IndexOf(matchKeys,key.keyCode);
                if(used>=0 && used!=captureKey){bindingHint.text="이미 사용 중인 키입니다 · 다른 키를 선택하세요";return;}
                matchKeys[captureKey]=key.keyCode;
                SaveKeys();
                return;
            }
        }

        private void CycleBoard(int direction)
        {
            if(IsOnlineMatch && onlineService?.PublicState?.players==null)return;
            var ids=IsOnlineMatch
                ? onlineService.PublicState.players.Where(p=>!p.eliminated).Select(p=>p.id).ToArray()
                : Match.Players.Where(p=>!p.IsEliminated).Select(p=>p.PlayerId).ToArray();
            if(ids.Length==0)return;
            int current=System.Array.IndexOf(ids,ViewedPlayerId);
            RequestPlayerView(ids[current<0 ? 0 : (current+direction+ids.Length)%ids.Length]);
        }

        private void UpdateMatchHotkeys()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null || canvasRect == null || !canvasRect.gameObject.activeInHierarchy ||
                IsDragging || IsItemDragging || IsEarthRockDragging || draggingNatureGuardian ||
                keyboard.ctrlKey.isPressed || keyboard.altKey.isPressed || keyboard.shiftKey.isPressed ||
                keyboard.leftMetaKey.isPressed || keyboard.rightMetaKey.isPressed) return;
            var field = EventSystem.current?.currentSelectedGameObject?.GetComponentInParent<UnityEngine.UI.InputField>();
            if (field != null && field.isFocused) return;

            if (keyboard[matchKeys[0]].wasPressedThisFrame && Mouse.current != null)
                SellHoveredUnit(Mouse.current.position.ReadValue());
            else if (keyboard[matchKeys[1]].wasPressedThisFrame && rerollButton != null && rerollButton.interactable)
                rerollButton.onClick.Invoke();
            else if (keyboard[matchKeys[2]].wasPressedThisFrame && xpButton != null && xpButton.interactable)
                xpButton.onClick.Invoke();
            else if (keyboard[matchKeys[3]].wasPressedThisFrame && lockButton != null && lockButton.interactable)
                lockButton.onClick.Invoke();
            else if (keyboard[matchKeys[4]].wasPressedThisFrame)
            {
                var id = IsOnlineMatch ? onlineService?.LocalMatchState?.playerId : "p1";
                if (id != null && id != ViewedPlayerId) RequestPlayerView(id);
            }
            else if (keyboard[matchKeys[5]].wasPressedThisFrame) CycleBoard(-1);
            else if (keyboard[matchKeys[6]].wasPressedThisFrame) CycleBoard(1);
        }

        private string UnitUnderPointer(Vector2 position)
        {
            var events = EventSystem.current;
            if (events == null) return null;
            hotkeyHits.Clear();
            events.RaycastAll(new PointerEventData(events) { position = position }, hotkeyHits);
            if (hotkeyHits.Count == 0) return null;
            var placement = hotkeyHits[0].gameObject.GetComponentInParent<PlacementDragToken>();
            if (placement != null && placement.View == this) return placement.UnitId;
            var target = hotkeyHits[0].gameObject.GetComponentInParent<UnitHoverTarget>();
            return target != null && target.View == this && target.ShopSlot < 0 ? target.UnitId : null;
        }

        private void SellHoveredUnit(Vector2 position)
        {
            string id = UnitUnderPointer(position);
            if (id == null) return;
            if (IsOnlineMatch)
            {
                var unit = onlineService.LocalMatchState?.units.FirstOrDefault(unit => unit.id == id);
                if (CanOnlineSell(unit)) RequestSale(id,onlineService.LocalMatchState.placementRevision);
                return;
            }
            if (localViewedPlayerId != "p1" || busy || RoundLoop == null || RoundLoop.NextPreparationPending ||
                Simulation?.Status == SimulationStatus.Running || commands == null || !commands.CanSell(id)) return;
            long revision = displayedPlacementRevision;
            RequestSale(id,revision);
        }
    }
}
