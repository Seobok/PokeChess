using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using PokeChess.Core.Pokemon;

namespace PokeChess.Client.UI
{
    public sealed class EarthPreparationShieldView : MonoBehaviour
    {
        private UnityEngine.UI.Image image;
        private EarthVisuals art;
        private bool protectedNow;
        private double started;
        public void SetProtected(bool value, bool animate, float width)
        {
            if (image == null) image = transform.Find("Earth_PreparationShield")?.GetComponent<UnityEngine.UI.Image>()
                ?? EarthVisuals.Create(transform, "PreparationShield");
            if (art == null) art = Resources.Load<EarthVisuals>("EarthVisuals");
            if (value && (!protectedNow || !animate))
                started = animate ? Time.unscaledTimeAsDouble : double.NegativeInfinity;
            protectedNow = value;
            image.rectTransform.sizeDelta = Vector2.one * width * 1.2f;
            image.rectTransform.anchoredPosition = Vector2.up * width * .25f;
            Tick();
        }
        private void Update() => Tick();
        private void Tick()
        {
            if (image == null) return;
            if (!protectedNow || art == null) { image.enabled = false; return; }
            double age = Time.unscaledTimeAsDouble - started;
            bool entering = age < .3;
            EarthVisuals.Draw(image, entering ? art.shieldEnter : art.shieldHold,
                entering ? age * (art.shieldEnter?.Length ?? 0) / (12d * .3) : Time.unscaledTimeAsDouble, !entering);
            image.color = Color.white;
        }
    }
    public sealed partial class PlacementSandboxView
    {
        private readonly Dictionary<string, EarthPreparationShieldView> preparationShields =
            new Dictionary<string, EarthPreparationShieldView>();
        private string preparationShieldScope;
        private void RenderEarthPreparationShields(bool preparation, string playerId, IEnumerable<BoardPosition> rocks)
        {
            if (!preparation)
            {
                foreach (var fx in preparationShields.Values)
                    if (fx != null) fx.SetProtected(false, false, 1);
                return;
            }
            int round = IsOnlineMatch ? onlineService.PublicState.round : Match.RoundNumber;
            string scope = playerId + ":" + round;
            bool animate = preparationShieldScope == scope;
            preparationShieldScope = scope;
            var covered = new HashSet<BoardPosition>(rocks.SelectMany(tile => EarthVisuals.Cells(tile, true)));
            var recipients = new HashSet<string>();
            if (IsOnlineMatch)
            {
                var board = onlineService.PublicState.players.FirstOrDefault(p => p.id == onlineService.WatchingPlayerId);
                if (board?.board != null)
                    foreach (var unit in board.board)
                        if (covered.Contains(new BoardPosition(unit.column, unit.row))) recipients.Add(unit.id);
            }
            else
                foreach (var unit in ViewedPlayer.Units)
                    if (unit.Placement.Kind == PlacementKind.Board && covered.Contains(unit.Placement.Position.Value))
                        recipients.Add(unit.InstanceId);
            if (natureGuardianTile.HasValue && covered.Contains(natureGuardianTile.Value))
                recipients.Add(NatureGuardianPreviewId);
            float width = Vector2.Distance(FindSlot(UnitPlacement.OnBoard(new BoardPosition(0,0))).Rect.anchoredPosition,
                FindSlot(UnitPlacement.OnBoard(new BoardPosition(1,0))).Rect.anchoredPosition);
            foreach (var id in recipients)
            {
                Transform token = id == NatureGuardianPreviewId ? natureGuardianPreview :
                    tokens.TryGetValue(id, out var rect) ? rect : null;
                if (token == null) continue;
                if (!preparationShields.TryGetValue(id, out var fx) || fx == null)
                    preparationShields[id] = fx = token.GetComponent<EarthPreparationShieldView>() ??
                        token.gameObject.AddComponent<EarthPreparationShieldView>();
                fx.SetProtected(true, animate, width);
            }
            foreach (var entry in preparationShields)
                if (!recipients.Contains(entry.Key) && entry.Value != null)
                    entry.Value.SetProtected(false, false, width);
        }
    }
}
