using System;
using System.Collections.Generic;
using PokeChess.Core.Match;
using PokeChess.Core.Pokemon;
using UnityEngine;

namespace PokeChess.Client.UI
{
    public enum BoardObjectWindow { Inventory, Synergies, TacticalPerks }

    public sealed partial class PlacementSandboxView
    {
        private RectTransform boardObjectTooltip;
        private UnityEngine.UI.Text boardObjectTooltipText;
        private readonly UnityEngine.UI.Button[] boardObjectButtons=new UnityEngine.UI.Button[3];
        private readonly PlacementHexGraphic[] boardObjectEdges=new PlacementHexGraphic[3];
        private readonly PlacementHexGraphic[] boardObjectSurfaces=new PlacementHexGraphic[3];
        private readonly RectTransform[] boardObjectIcons=new RectTransform[3];
        private readonly PlacementHexGraphic[] boardObjectOpenRings=new PlacementHexGraphic[3];
        private bool inventoryWindowOpen, synergyWindowOpen;
        private int hoveredBoardObject=-1;
        private RectTransform boardPerkPendingBadge;
        public UnityEngine.UI.Button BoardObjectButton(BoardObjectWindow window)=>boardObjectButtons[(int)window];
        public bool InventoryWindowVisible=>itemInventoryPanel!=null&&itemInventoryPanel.gameObject.activeInHierarchy;
        public bool SynergyWindowVisible=>synergyRoot!=null&&synergyRoot.gameObject.activeInHierarchy;
        public bool TacticalPerkWindowVisible=>perksPanel!=null&&perksPanel.gameObject.activeInHierarchy;
        private bool BoardObjectWindowsAllowed
        {
            get
            {
                var phase=IsOnlineMatch?onlineService?.PublicState?.phase??MatchPhase.Waiting:Match?.Phase??MatchPhase.Waiting;
                return phase==MatchPhase.Preparation||phase.IsBattlePhase();
            }
        }

        private void BuildBoardObjectDock()
        {
            var order=new[]{BoardObjectWindow.Synergies,BoardObjectWindow.TacticalPerks,BoardObjectWindow.Inventory};
            for(int row=0;row<order.Length;row++)
            {
                var window=order[row];int index=(int)window;
                var position=TablePoint(new BoardPosition(0,3-row))-new Vector2(72,0);
                var rect=Rect(window+"Object",canvasRect,BoardCellSize,position);
                var shadow=Rect("Shadow",rect,BoardCellSize,new Vector2(0,-3)).gameObject.AddComponent<PlacementHexGraphic>();
                shadow.color=new Color(0,0,0,.4f);shadow.raycastTarget=false;
                var edge=boardObjectEdges[index]=rect.gameObject.AddComponent<PlacementHexGraphic>();
                edge.color=new Color32(151,145,136,255);
                var surface=boardObjectSurfaces[index]=Rect("Surface",rect,BoardCellSize-new Vector2(6,6),Vector2.zero).gameObject.AddComponent<PlacementHexGraphic>();
                surface.color=new Color32(69,72,91,255);surface.raycastTarget=false;
                var ring=boardObjectOpenRings[index]=Rect("OpenRing",rect,BoardCellSize-new Vector2(12,12),Vector2.zero).gameObject.AddComponent<PlacementHexGraphic>();
                ring.OutlineOnly=true;ring.LineWidth=1.5f;ring.color=new Color32(184,249,255,255);ring.raycastTarget=false;
                ring.gameObject.SetActive(false);
                var button=boardObjectButtons[index]=rect.gameObject.AddComponent<UnityEngine.UI.Button>();
                button.targetGraphic=edge;button.transition=UnityEngine.UI.Selectable.Transition.None;
                button.onClick.AddListener(()=>ToggleBoardObjectWindow(window));
                boardObjectIcons[index]=Rect("Object",rect,new Vector2(54,54),new Vector2(0,7));
                var icon=boardObjectIcons[index].gameObject.AddComponent<BoardObjectIconGraphic>();
                icon.Window=window;icon.raycastTarget=false;
                var events=rect.gameObject.AddComponent<UnityEngine.EventSystems.EventTrigger>();
                AddSynergyRowEvent(events,UnityEngine.EventSystems.EventTriggerType.PointerEnter,_=>hoveredBoardObject=index);
                AddSynergyRowEvent(events,UnityEngine.EventSystems.EventTriggerType.PointerExit,_=>{if(hoveredBoardObject==index)hoveredBoardObject=-1;});
            }
            boardPerkPendingBadge=Rect("PendingPerk",boardObjectButtons[(int)BoardObjectWindow.TacticalPerks].transform,new Vector2(18,20),new Vector2(24,18));
            var pendingFrame=boardPerkPendingBadge.gameObject.AddComponent<PlacementHexGraphic>();
            pendingFrame.color=new Color32(255,215,87,255);pendingFrame.raycastTarget=false;
            var pendingText=Label("Mark",boardPerkPendingBadge,"!",16,new Vector2(16,20),Vector2.zero);
            pendingText.fontStyle=FontStyle.Bold;pendingText.color=ShopInk;pendingText.raycastTarget=false;
            boardPerkPendingBadge.gameObject.SetActive(false);
            boardObjectTooltip=Rect("ObjectTooltip",MatchLayer(MatchUiLayer.Tooltip),new Vector2(178,30),Vector2.zero);
            var tooltip=boardObjectTooltip.gameObject.AddComponent<UnityEngine.UI.Image>();
            tooltip.sprite=ShopSprite("ActionButton");tooltip.type=UnityEngine.UI.Image.Type.Sliced;tooltip.pixelsPerUnitMultiplier=1.6f;tooltip.raycastTarget=false;
            boardObjectTooltipText=Label("Caption",boardObjectTooltip,"",13,new Vector2(166,26),Vector2.zero);
            boardObjectTooltipText.color=ShopInk;
            boardObjectTooltip.gameObject.SetActive(false);

            // Align panel tops while retaining each prefab's pivot and horizontal position.
            var inventoryPosition=itemInventoryPanel.anchoredPosition;
            float synergyTop=synergyRoot.anchoredPosition.y+synergyRoot.rect.height*(1-synergyRoot.pivot.y);
            inventoryPosition.y=synergyTop-itemInventoryPanel.rect.height*(1-itemInventoryPanel.pivot.y);
            itemInventoryPanel.anchoredPosition=inventoryPosition;
            inventoryWindowOpen=synergyWindowOpen=true;
        }

        public void ToggleBoardObjectWindow(BoardObjectWindow window)
        {
            if(!BoardObjectWindowsAllowed)return;
            if(window==BoardObjectWindow.Inventory)inventoryWindowOpen=!inventoryWindowOpen;
            else if(window==BoardObjectWindow.Synergies)synergyWindowOpen=!synergyWindowOpen;
            else perksExpanded=true;
            bool opened=window==BoardObjectWindow.Inventory?inventoryWindowOpen:
                window==BoardObjectWindow.Synergies?synergyWindowOpen:perksExpanded;
            PlayCue(opened?Cue.Open:Cue.Close);
            CancelDrag("창 전환");CancelItemDrag();HideItemHint();
            CancelEarthRockDrag();CancelNatureGuardianDrag();
            if(!synergyWindowOpen){synergyTooltip.gameObject.SetActive(false);synergySettings.gameObject.SetActive(false);CloseSynergyTarget();}
            Render();UpdateTacticalPerksUI();UpdateBoardObjectDock();
        }

        private void ResetBoardObjectWindows()
        {
            ClearObjectHint(); inventoryWindowOpen=synergyWindowOpen=true;perksExpanded=false;hoveredBoardObject=-1;ResetPerkCelebration(); }

        private IEnumerable<RectTransform> BoardObjectDepth(Transform parent)
        {
            if (!BoardObjectWindowsAllowed) yield break;
            foreach (var button in boardObjectButtons)
            {
                if (button == null) continue;
                var rect = (RectTransform)button.transform;
                if (rect.parent != parent) rect.SetParent(parent, false);
                rect.gameObject.SetActive(true);
                yield return rect;
            }
        }

        private void UpdateBoardObjectDock()
        {
            if(boardObjectTooltip==null)return;
            bool visible=BoardObjectWindowsAllowed;
            foreach(var button in boardObjectButtons)
            {
                if (visible && !combatRoot.gameObject.activeSelf && button.transform.parent != canvasRect)
                    button.transform.SetParent(canvasRect, false);
                button.gameObject.SetActive(visible);
            }
            itemInventoryPanel.gameObject.SetActive(visible&&inventoryWindowOpen);
            synergyRoot.gameObject.SetActive(visible&&synergyWindowOpen);
            boardPerkPendingBadge.gameObject.SetActive(visible && (PerkCelebrationPlaying || (displayedPerks != null && ((displayedPerks.offers?.Length ?? 0) > 0 || displayedPerks.componentChoices > 0))));
            if(!visible)
            {
                boardObjectTooltip.gameObject.SetActive(false);
                return;
            }
            for(int i=0;i<boardObjectButtons.Length;i++)
            {
                bool open=i==0?inventoryWindowOpen:i==1?synergyWindowOpen:perksExpanded;
                bool hover=hoveredBoardObject==i;
                boardObjectEdges[i].color=open?(hover?new Color32(224,255,255,255):new Color32(203,185,147,255))
                    :hover?new Color32(255,218,95,255):new Color32(151,145,136,255);
                boardObjectSurfaces[i].color=open?new Color32(75,83,103,255)
                    :hover?new Color32(105,83,40,255):new Color32(69,72,91,255);
                boardObjectSurfaces[i].rectTransform.sizeDelta=BoardCellSize-new Vector2(open||hover?10:6,open||hover?10:6);
                boardObjectOpenRings[i].gameObject.SetActive(open);
                boardObjectIcons[i].anchoredPosition=new Vector2(0,hover?10:7);
            }
            bool showHint=hoveredBoardObject>=0&&!perksExpanded;
            boardObjectTooltip.gameObject.SetActive(showHint);
            if(showHint)
            {
                boardObjectTooltip.anchoredPosition=((RectTransform)boardObjectButtons[hoveredBoardObject].transform).anchoredPosition+new Vector2(116,10);
                boardObjectTooltipText.text=hoveredBoardObject==0?"가방 · 아이템":hoveredBoardObject==1?"도감 · 시너지":"전술 특전";
            }
        }
    }
}
