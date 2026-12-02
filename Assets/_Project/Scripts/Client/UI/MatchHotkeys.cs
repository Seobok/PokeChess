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

        private void UpdateMatchHotkeys()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null || canvasRect == null || !canvasRect.gameObject.activeInHierarchy ||
                IsDragging || IsItemDragging || IsEarthRockDragging || draggingNatureGuardian ||
                keyboard.ctrlKey.isPressed || keyboard.altKey.isPressed || keyboard.shiftKey.isPressed ||
                keyboard.leftMetaKey.isPressed || keyboard.rightMetaKey.isPressed) return;
            var field = EventSystem.current?.currentSelectedGameObject?.GetComponentInParent<UnityEngine.UI.InputField>();
            if (field != null && field.isFocused) return;

            if (keyboard.eKey.wasPressedThisFrame && Mouse.current != null)
                SellHoveredUnit(Mouse.current.position.ReadValue());
            else if (keyboard.dKey.wasPressedThisFrame && rerollButton != null && rerollButton.interactable)
                rerollButton.onClick.Invoke();
            else if (keyboard.fKey.wasPressedThisFrame && xpButton != null && xpButton.interactable)
                xpButton.onClick.Invoke();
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
                if (CanOnlineSell(unit)) SendOnlineCommand(MatchCommandKind.Sell, command => command.unitId = id);
                return;
            }
            if (localViewedPlayerId != "p1" || busy || RoundLoop == null || RoundLoop.NextPreparationPending ||
                Simulation?.Status == SimulationStatus.Running || commands == null || !commands.CanSell(id)) return;
            long revision = displayedPlacementRevision;
            Perform(() => commands.Sell(id, revision), playSaleSound: true);
        }
    }
}
