using System;
using System.Linq;
using PokeChess.Client.Data;
using PokeChess.Content;
using PokeChess.Core.Match;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace PokeChess.Client.UI
{
    public sealed partial class PlacementSandboxView
    {
        private static readonly Color[] DraftColors =
        {
            new Color32(164, 36, 39, 255), new Color32(183, 75, 23, 255),
            new Color32(155, 107, 14, 255), new Color32(18, 110, 64, 255),
            new Color32(37, 100, 162, 255), new Color32(83, 40, 167, 255),
            new Color32(150, 30, 98, 255), new Color32(82, 56, 49, 255)
        };
        private static readonly Color DraftInk = new Color32(27, 36, 55, 255);
        private const int DraftPlayerCount = 8;
        private const int DraftCardCount = 10;

        private sealed class DraftCardUI
        {
            internal Button Button;
            internal Text Name;
            internal Image Pokemon, Item, Cost, Check;
            internal readonly Image[] Pings = new Image[DraftPlayerCount];
        }

        private RectTransform draftPanel;
        private Button draftToggle;
        private Image draftTimerFrame;
        private Text draftTimer, draftSelfMarker;
        private readonly Image[] draftOrderBadges = new Image[DraftPlayerCount];
        private readonly Image[] draftOrderAvatars = new Image[DraftPlayerCount];
        private readonly Outline[] draftOrderRings = new Outline[DraftPlayerCount];
        private readonly Sprite[] draftPlayerBadges = new Sprite[DraftPlayerCount];
        private readonly DraftCardUI[] draftCards = new DraftCardUI[DraftCardCount];
        private Sprite draftNeutral, draftActive, draftClaimed, draftOwnTimer, draftOtherTimer;
        private SharedDraftView displayedDraft;
        private PokemonAnimationLibrary draftAnimations;
        private double draftClockEnd;
        private int draftRound;
        private bool draftCollapsed;

        private static Sprite DraftSprite(string name) => Resources.Load<Sprite>("SharedDraft/" + name);

        private Image DraftImage(string name, Transform parent, Vector2 size, Vector2 position, Sprite sprite = null)
        {
            var image = Rect(name, parent, size, position).gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.preserveAspect = true;
            image.raycastTarget = false;
            return image;
        }

        private void CreateDraftUI()
        {
            draftAnimations = PokemonAnimationLibrary.Load();
            draftNeutral = DraftSprite("card-neutral");
            draftActive = DraftSprite("card-active");
            draftClaimed = DraftSprite("card-claimed");
            draftOwnTimer = DraftSprite("timer-neutral-template");
            draftOtherTimer = DraftSprite("timer-opponent-template");
            draftPanel = Panel("SharedDraft", new Vector2(924, 334), Vector2.zero);
            var backdrop = draftPanel.GetComponent<Image>();
            backdrop.sprite = DraftSprite("panel-frame");
            backdrop.color = Color.white;

            for (int i = 0; i < DraftPlayerCount; i++)
            {
                draftPlayerBadges[i] = DraftSprite($"player-{i + 1}");
                var badge = DraftImage($"Order{i + 1}", draftPanel, new Vector2(31, 31), new Vector2(-370 + i * 96, 120));
                var ring = badge.gameObject.AddComponent<Outline>();
                ring.effectDistance = new Vector2(3, 3);
                ring.enabled = false;
                draftOrderBadges[i] = badge;
                draftOrderRings[i] = ring;
                draftOrderAvatars[i] = DraftImage("Avatar", badge.transform, new Vector2(31, 31), new Vector2(34, 0));
            }
            draftSelfMarker = Label("SelfMarker", draftPanel, "◆", 12, new Vector2(20, 18), Vector2.zero);
            draftTimerFrame = DraftImage("CountdownFrame", draftPanel, new Vector2(76, 42), new Vector2(389, 120),
                draftOwnTimer);
            draftTimer = Label("Countdown", draftTimerFrame.transform, "", 23, new Vector2(74, 40), Vector2.zero);

            draftToggle = ActionButton("DraftBoardToggle", new Vector2(42, 42), new Vector2(300, 120), () =>
                draftCollapsed = !draftCollapsed);
            draftToggle.transform.SetParent(draftPanel, false);
            draftToggle.image.sprite = DraftSprite("board-toggle-icon");
            draftToggle.image.color = Color.white;
            draftToggle.image.preserveAspect = true;
            ButtonText(draftToggle, "");

            for (int id = 0; id < draftCards.Length; id++)
                draftCards[id] = CreateDraftCard(id);

            var reopen = ActionButton("후보 보기", new Vector2(112, 34), new Vector2(0, -250), () => draftCollapsed = false);
            draftReopen = reopen.gameObject;
        }

        private GameObject draftReopen;

        private DraftCardUI CreateDraftCard(int id)
        {
            var button = ActionButton("DraftCard" + id, new Vector2(169, 94),
                new Vector2((id % 5 - 2) * 177, 36 - id / 5 * 103), () => SelectDraftCard(id));
            button.transform.SetParent(draftPanel, false);
            button.transition = Selectable.Transition.None;
            button.image.color = Color.white;
            var view = new DraftCardUI
            {
                Button = button,
                Name = button.GetComponentInChildren<Text>(),
                Pokemon = DraftImage("Pokemon", button.transform, new Vector2(59, 54), new Vector2(-43, 6)),
                Item = DraftImage("Item", button.transform, new Vector2(27, 27), new Vector2(50, -7)),
                Cost = DraftImage("Cost", button.transform, new Vector2(25, 25), new Vector2(50, 22)),
                Check = DraftImage("Claimed", button.transform, new Vector2(43, 28), new Vector2(49, -19), DraftSprite("claimed-check"))
            };
            view.Name.rectTransform.sizeDelta = new Vector2(143, 22);
            view.Name.rectTransform.anchoredPosition = new Vector2(0, -32);
            view.Name.color = DraftInk;
            for (int i = 0; i < view.Pings.Length; i++)
                view.Pings[i] = DraftImage($"Ping{i + 1}", button.transform, new Vector2(17, 17),
                    new Vector2(69 - 18 * i, 44));
            return view;
        }

        private void SelectDraftCard(int id)
        {
            if (displayedDraft == null) return;
            string self = IsOnlineMatch ? onlineService.LocalMatchState?.playerId : Player.PlayerId;
            bool pick = displayedDraft.currentPlayer == self;
            if (IsOnlineMatch)
                SendOnlineCommand(pick ? MatchCommandKind.PickSharedDraft : MatchCommandKind.PingSharedDraft,
                    command => command.slot = id);
            else if (pick) RoundLoop?.PickSharedDraft(self, draftRound, id);
            else RoundLoop?.PingSharedDraft(self, draftRound, id);
        }

        private void UpdateSharedDraftUI()
        {
            var publicState = IsOnlineMatch ? onlineService.PublicState : null;
            var draft = IsOnlineMatch ? publicState?.sharedDraft : Match?.SharedDraft;
            if (draft == null)
            {
                if (draftPanel != null) draftPanel.gameObject.SetActive(false);
                if (draftReopen != null) draftReopen.SetActive(false);
                displayedDraft = null;
                return;
            }
            if (draftPanel == null) CreateDraftUI();
            int round = IsOnlineMatch ? publicState.round : Match.RoundNumber;
            var owner = IsOnlineMatch ? onlineService.LocalMatchState : null;
            string self = IsOnlineMatch ? owner?.playerId : Player.PlayerId;
            var roster = IsOnlineMatch ? publicState.players.Select(player => player.id).ToArray() :
                Match.Players.Select(player => player.PlayerId).ToArray();
            if (displayedDraft == null || draftRound != round)
            {
                draftCollapsed = false;
                draftRound = round;
                draftPanel.SetAsLastSibling();
                draftReopen.transform.SetAsLastSibling();
            }
            if (displayedDraft?.currentPlayer != draft.currentPlayer && draft.currentPlayer == self)
                draftCollapsed = false;
            if (!ReferenceEquals(displayedDraft, draft))
            {
                displayedDraft = draft;
                draftClockEnd = Time.unscaledTimeAsDouble + draft.remainingSeconds;
            }
            draftPanel.gameObject.SetActive(!draftCollapsed);
            draftReopen.SetActive(draftCollapsed);
            if (draftCollapsed) return;

            int activeIndex = Array.IndexOf(roster, draft.currentPlayer);
            Color turnColor = activeIndex >= 0 ? DraftColors[activeIndex] : DraftInk;
            int seconds = Mathf.CeilToInt((float)Math.Max(0, draftClockEnd - Time.unscaledTimeAsDouble));
            draftTimer.text = seconds.ToString("00");
            draftTimer.color = turnColor;
            draftTimerFrame.sprite = activeIndex >= 0 && draft.currentPlayer != self ? draftOtherTimer : draftOwnTimer;
            draftTimerFrame.color = Color.Lerp(Color.white, turnColor, .24f);
            draftSelfMarker.gameObject.SetActive(false);
            for (int i = 0; i < draftOrderBadges.Length; i++)
            {
                var badge = draftOrderBadges[i];
                int index = i < draft.order.Length ? Array.IndexOf(roster, draft.order[i]) : -1;
                badge.gameObject.SetActive(index >= 0);
                if (index < 0) continue;
                badge.sprite = draftPlayerBadges[index];
                var avatar = draftOrderAvatars[i];
                avatar.sprite = spectatorAvatars[index];
                avatar.enabled = avatar.sprite != null;
                draftOrderRings[i].enabled = index == activeIndex;
                draftOrderRings[i].effectColor = turnColor;
                if (draft.order[i] != self) continue;
                draftSelfMarker.rectTransform.anchoredPosition = badge.rectTransform.anchoredPosition + new Vector2(0, -22);
                draftSelfMarker.color = DraftColors[index];
                draftSelfMarker.gameObject.SetActive(true);
            }

            bool alreadyPicked = draft.cards.Any(card => card.pickedBy != null && card.pickedBy == self);
            bool canInteract = !draft.revealing && !alreadyPicked && self != null && draft.order.Contains(self) &&
                (IsOnlineMatch ? OnlineInputReady : !Player.IsEliminated);
            for (int i = 0; i < draftCards.Length; i++)
                if (i >= draft.cards.Length) draftCards[i].Button.gameObject.SetActive(false);
            foreach (var card in draft.cards)
            {
                if (card.id < 0 || card.id >= draftCards.Length) continue;
                string definitionId = IsOnlineMatch ?
                    owner?.shopEvolutions?.FirstOrDefault(entry => entry.rootDefinitionId == card.definitionId)?.definitionId :
                    Player.ShopEvolutions.TryGetValue(card.definitionId, out var evolution) ? evolution.DefinitionId : null;
                DrawDraftCard(draftCards[card.id], card, definitionId ?? card.definitionId, roster,
                    canInteract, draft.currentPlayer == self, draft.revealing, turnColor);
            }
        }

        private void DrawDraftCard(DraftCardUI view, SharedDraftCard card, string definitionId, string[] roster,
            bool canInteract, bool myTurn, bool revealing, Color turnColor)
        {
            var button = view.Button;
            bool claimed = card.pickedBy != null;
            button.gameObject.SetActive(true);
            button.interactable = canInteract && !claimed;
            bool hovered = button.interactable && myTurn && Mouse.current != null &&
                RectTransformUtility.RectangleContainsScreenPoint((RectTransform)button.transform,
                    Mouse.current.position.ReadValue());
            button.image.sprite = claimed ? draftClaimed : hovered ? draftActive : draftNeutral;
            button.image.color = hovered ? Color.Lerp(Color.white, turnColor, .35f) : Color.white;
            float reveal = revealing ? Mathf.Clamp01(1 - (float)(draftClockEnd - Time.unscaledTimeAsDouble)) : 1;
            view.Pokemon.sprite = draftAnimations?.Find(definitionId, "Idle")?.Frames?.FirstOrDefault();
            view.Pokemon.enabled = view.Pokemon.sprite != null;
            view.Pokemon.color = claimed ? new Color(.53f, .53f, .53f) : new Color(1, 1, 1, reveal);
            view.Item.sprite = itemIcons?.Get(card.itemId);
            view.Item.enabled = !claimed && view.Item.sprite != null;
            view.Item.color = new Color(1, 1, 1, reveal);
            view.Cost.sprite = synergyPanelIcons?.FindCostBallIcon(card.cost);
            view.Cost.enabled = view.Cost.sprite != null;
            view.Cost.color = view.Pokemon.color;
            view.Check.enabled = claimed && view.Check.sprite != null;
            view.Name.text = revealing ? "" : GameContent.DisplayName(definitionId) ?? catalog.Get(definitionId).DisplayName;
            for (int i = 0; i < view.Pings.Length; i++)
            {
                int index = !claimed && i < (card.interestedPlayers?.Length ?? 0)
                    ? Array.IndexOf(roster, card.interestedPlayers[i]) : -1;
                view.Pings[i].enabled = index >= 0;
                if (index >= 0) view.Pings[i].sprite = draftPlayerBadges[index];
            }
        }
    }
}
