using System;
using System.Collections.Generic;
using System.Linq;
using PokeChess.Client.Data;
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
        private const float DraftRevealDuration = 1f;
        private const float DraftJumpStart = .48f;
        private const float DraftJumpDuration = .44f;
        private const float DraftGrassFadeDuration = .26f;
        private const float DraftPokemonScale = .6f;
        private const float DraftCaptureFlight = .24f;
        private const float DraftCapturePull = .22f;
        private const float DraftCaptureDuration = .78f;
        private static readonly Vector2 DraftPokemonPosition = new Vector2(-12, 6);
        private static readonly Vector2 DraftGroundPosition = DraftPokemonPosition + new Vector2(0, -9);
        private static float DraftIdleLift(string animationId) => animationId switch
        {
            "aerodactyl" or "butterfree" or "beedrill" or "zubat" or "golbat" or "crobat" or
            "gastly" or "haunter" => 10f,
            _ => 0f
        };
        private static readonly int[] DraftGrassShake = { 0, 1, 0, 2, 0 };
        // Atlas UVs use a bottom-left origin. Poses are neutral, left, right.
        private static readonly UnityEngine.Rect[] DraftGrassFrames =
        {
            new UnityEngine.Rect(0, .5f, .5f, .5f),
            new UnityEngine.Rect(.5f, .5f, .5f, .5f),
            new UnityEngine.Rect(0, 0, .5f, .5f)
        };

        private sealed class DraftCardUI
        {
            internal Button Button;
            internal readonly Image[] Edges = new Image[4];
            internal Image Pokemon, Shadow, Cost, Check, CaptureBall, CaptureGlow, CaptureLid, CaptureBase;
            internal double CaptureStart = double.NegativeInfinity;
            internal CanvasGroup Equipment;
            internal string EquipmentId;
            internal float EquipmentHeight;
            internal RectTransform Synergies;
            internal string SynergyDefinition;
            internal readonly List<(Image Icon, string Name)> SynergyIcons = new();
            internal UnityEngine.UI.RawImage Grass;
            internal readonly Image[] Pings = new Image[DraftPlayerCount];
            internal Image[] PingRays;
        }

        private RectTransform draftPanel;
        private RectTransform draftSynergyTooltip;
        private Text draftSynergyTooltipLabel;
        private (Image Icon, string Name) draftHoveredSynergy;
        private Button draftToggle;
        private Image draftTimerFrame;
        private Text draftTimer, draftSelfMarker;
        private Text draftHeadline;
        private Image draftProgress;
        private float draftTurnStart;
        private static readonly Color DraftGold = new Color32(255, 220, 66, 255);
        private readonly Image[] draftOrderBadges = new Image[DraftPlayerCount];
        private readonly int[] lastPing = new int[DraftPlayerCount];
        private readonly double[] pingStarted = new double[DraftPlayerCount];
        private readonly Image[] draftOrderAvatars = new Image[DraftPlayerCount];
        private readonly Outline[] draftOrderRings = new Outline[DraftPlayerCount];
        private readonly Sprite[] draftPlayerBadges = new Sprite[DraftPlayerCount];
        private readonly DraftCardUI[] draftCards = new DraftCardUI[DraftCardCount];
        private Sprite draftOwnTimer, draftOtherTimer, draftShadow, draftCaptureGlow;
        private SharedDraftView displayedDraft;
        private PokemonAnimationLibrary draftAnimations;
        private Texture2D draftGrassTexture;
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
            draftGrassTexture = Resources.Load<Texture2D>("SharedDraft/encounter-grass");
            draftOwnTimer = DraftSprite("timer-neutral-template");
            draftOtherTimer = DraftSprite("timer-opponent-template");
            draftShadow = DraftSprite("encounter-shadow");
            draftCaptureGlow = DraftSprite("capture-glow");
            draftPanel = Panel("SharedDraft", new Vector2(924, 434), Vector2.zero);
            draftPanel.SetParent(MatchLayer(MatchUiLayer.Popup), false);
            draftPanel.localScale = Vector3.one * 1.25f;
            var backdrop = draftPanel.GetComponent<Image>();
            backdrop.sprite = DraftSprite("panel-frame");
            backdrop.color = Color.white;

            var forest = DraftSprite("forest-panel");
            if (forest != null)
            {
                var fieldSize = new Vector2(882, 312);
                var fieldMask = DraftSprite("forest-panel-mask");
                var fieldParent = draftPanel;
                var fieldPosition = new Vector2(0, -16);
                if (fieldMask != null)
                {
                    var maskImage = DraftImage("EncounterFieldMask", draftPanel, fieldSize, fieldPosition, fieldMask);
                    maskImage.preserveAspect = false;
                    maskImage.gameObject.AddComponent<UnityEngine.UI.Mask>().showMaskGraphic = false;
                    fieldParent = maskImage.rectTransform;
                    fieldPosition = Vector2.zero;
                }
                var encounterField = DraftImage("EncounterField", fieldParent, fieldSize, fieldPosition, forest);
                encounterField.preserveAspect = false;
            }

            for (int i = 0; i < DraftPlayerCount; i++)
            {
                draftPlayerBadges[i] = DraftSprite($"player-{i + 1}");
                var badge = DraftImage($"Order{i + 1}", draftPanel, new Vector2(31, 31), new Vector2(-392 + i * 86, 170));
                var ring = badge.gameObject.AddComponent<Outline>();
                ring.effectDistance = new Vector2(3, 3);
                ring.enabled = false;
                draftOrderBadges[i] = badge;
                draftOrderRings[i] = ring;
                draftOrderAvatars[i] = DraftImage("Avatar", badge.transform, new Vector2(31, 31), new Vector2(34, 0));
            }
            draftSelfMarker = Label("SelfMarker", draftPanel, "◆", 12, new Vector2(20, 18), Vector2.zero);
            draftTimerFrame = DraftImage("CountdownFrame", draftPanel, new Vector2(76, 42), new Vector2(389, 170),
                draftOwnTimer);
            draftTimer = Label("Countdown", draftTimerFrame.transform, "", 23, new Vector2(74, 40), Vector2.zero);
            var banner = DraftImage("PhaseBanner", draftPanel, new Vector2(340, 44), new Vector2(0, 101));
            banner.rectTransform.localScale = Vector3.one / draftPanel.localScale.x;
            banner.color = DraftInk;
            draftHeadline = Label("Phase", banner.transform, "", 22, new Vector2(320, 34), new Vector2(0, 2));
            draftProgress = DraftImage("TimeLeft", banner.transform, new Vector2(340, 4), new Vector2(-170, -20));
            draftProgress.rectTransform.pivot = new Vector2(0, .5f);

            draftToggle = ActionButton("DraftBoardToggle", new Vector2(42, 42), new Vector2(300, 170), () =>
                draftCollapsed = !draftCollapsed);
            draftToggle.transform.SetParent(draftPanel, false);
            draftToggle.image.sprite = DraftSprite("board-toggle-icon");
            draftToggle.image.color = Color.white;
            draftToggle.image.preserveAspect = true;
            ButtonText(draftToggle, "");

            for (int id = 0; id < draftCards.Length; id++)
                draftCards[id] = CreateDraftCard(id);

            draftSynergyTooltip = Panel("DraftSynergyTooltip", new Vector2(160, 27), Vector2.zero);
            draftSynergyTooltip.SetParent(MatchLayer(MatchUiLayer.Tooltip), false);
            draftSynergyTooltip.GetComponent<Image>().raycastTarget = false;
            draftSynergyTooltipLabel = Label("SynergyName", draftSynergyTooltip, "", 14,
                new Vector2(152, 25), Vector2.zero);
            draftSynergyTooltip.gameObject.SetActive(false);

            var reopen = ActionButton("후보 보기", new Vector2(112, 34), new Vector2(0, -250), () => draftCollapsed = false);
            reopen.transform.SetParent(MatchLayer(MatchUiLayer.Popup), false);
            draftReopen = reopen.gameObject;
        }

        private GameObject draftReopen;

        private DraftCardUI CreateDraftCard(int id)
        {
            var button = ActionButton("DraftCard" + id, new Vector2(137, 82),
                new Vector2((id % 5 - 2) * 140, 2 - id / 5 * 87), () => SelectDraftCard(id));
            button.transform.SetParent(draftPanel, false);
            button.transition = Selectable.Transition.None;
            button.image.sprite = null;
            // Keep the invisible hit area so picks and pings still work across the slot.
            button.image.color = Color.clear;
            var view = new DraftCardUI
            {
                Button = button,
                Shadow = DraftImage("Shadow", button.transform, new Vector2(32, 12),
                    DraftGroundPosition, draftShadow),
                Pokemon = DraftImage("Pokemon", button.transform, Vector2.zero, DraftPokemonPosition),
                Cost = DraftImage("Cost", button.transform, new Vector2(25, 25), new Vector2(32, 22)),
                Check = DraftImage("Claimed", button.transform, new Vector2(43, 28), new Vector2(32, -17), DraftSprite("claimed-check"))
            };
            view.Synergies = Rect("SynergyIcons", view.Cost.transform, Vector2.zero, new Vector2(0, -22));
            for (int i = 0; i < 4; i++)
            {
                float side = i % 2 == 0 ? -1 : 1;
                view.Edges[i] = DraftImage("Highlight", button.transform,
                    i < 2 ? new Vector2(136, 2) : new Vector2(2, 82),
                    i < 2 ? new Vector2(0, side * 40) : new Vector2(side * 67, 0));
            }
            view.Grass = Rect("EncounterGrass", button.transform, new Vector2(72, 72),
                DraftPokemonPosition + new Vector2(0, -18)).gameObject.AddComponent<UnityEngine.UI.RawImage>();
            view.Grass.texture = draftGrassTexture;
            view.Grass.raycastTarget = false;
            view.Grass.enabled = false;
            button.GetComponentInChildren<Text>().gameObject.SetActive(false);
            view.Equipment = Rect("EquipmentAnchor", button.transform, Vector2.zero, DraftGroundPosition)
                .gameObject.AddComponent<CanvasGroup>();
            view.Equipment.blocksRaycasts = false;
            for (int i = 0; i < view.Pings.Length; i++)
                view.Pings[i] = DraftImage($"Ping{i + 1}", button.transform, new Vector2(17, 17),
                    new Vector2(69 - 18 * i, 44));
            view.CaptureGlow = DraftImage("CaptureGlow", button.transform, new Vector2(62, 56),
                DraftGroundPosition, draftCaptureGlow);
            view.CaptureGlow.preserveAspect = false;
            view.CaptureGlow.enabled = false;
            view.CaptureBall = DraftImage("CaptureBall", button.transform, new Vector2(26, 26), DraftGroundPosition);
            view.CaptureBall.enabled = false;
            view.CaptureLid = CreateCaptureBallHalf(view.CaptureBall.transform, "Lid", 1);
            view.CaptureBase = CreateCaptureBallHalf(view.CaptureBall.transform, "Base", -1);
            view.Check.transform.SetAsLastSibling();
            return view;
        }

        private Image CreateCaptureBallHalf(Transform parent, string name, float side)
        {
            var clip = Rect(name + "Clip", parent, new Vector2(26, 13), new Vector2(0, side * 6.5f));
            clip.gameObject.AddComponent<UnityEngine.UI.RectMask2D>();
            var half = DraftImage(name, clip, new Vector2(26, 26), new Vector2(0, -side * 6.5f));
            clip.gameObject.SetActive(false);
            return half;
        }

        private void SelectDraftCard(int id)
        {
            if (displayedDraft == null) return;
            string self = IsOnlineMatch ? onlineService.LocalMatchState?.playerId : Player.PlayerId;
            bool pick = displayedDraft.currentPlayer == self && !displayedDraft.cards.Any(card => card.pickedBy == self);
            if (IsOnlineMatch)
                SendOnlineCommand(pick ? MatchCommandKind.PickSharedDraft : MatchCommandKind.PingSharedDraft,
                    command => command.slot = id);
            else if (pick) RoundLoop?.PickSharedDraft(self, draftRound, id);
            else RoundLoop?.PingSharedDraft(self, draftRound, id);
        }

        private RectTransform draftItemSource;
        private RectTransform draftItemHit;

        private void UpdateDraftItemHint()
        {
            if (draftItemHit == null && draftItemSource != null && draftPanel.gameObject.activeInHierarchy &&
                draftItemSource.gameObject.activeInHierarchy && Mouse.current != null)
            {
                var point = Mouse.current.position.ReadValue();
                if ((componentRecipes.gameObject.activeSelf && RectTransformUtility.RectangleContainsScreenPoint(componentRecipes, point)) ||
                    (itemRecipePreview.gameObject.activeSelf && RectTransformUtility.RectangleContainsScreenPoint(itemRecipePreview, point))) return;
            }
            if (draftItemSource == draftItemHit) return;
            if (draftItemSource != null) HideItemHint();
            draftItemSource = draftItemHit;
            if (draftItemSource == null) return;
            var card = draftCards.First(v => draftItemSource.IsChildOf(v.Equipment.transform));
            var item = ItemCatalog.Get(card.EquipmentId);
            if (item.IsComponent)
                ShowComponentRecipeHint(item, -1, item.Id, draftItemSource);
            else
            {
                hoveredComponentItem = item.Id;
                UpdateItemRecipePreview(item, canvasRect.InverseTransformPoint(draftItemSource.position));
            }
        }

        private void UpdateSharedDraftUI()
        {
            var publicState = IsOnlineMatch ? onlineService.PublicState : null;
            var draft = IsOnlineMatch ? publicState?.sharedDraft : Match?.SharedDraft;
            draftItemHit = null;
            if (draft == null)
            {
                if (draftPanel != null) draftPanel.gameObject.SetActive(false);
                if (draftSynergyTooltip != null) draftSynergyTooltip.gameObject.SetActive(false);
                if (draftReopen != null) draftReopen.SetActive(false);
                UpdateDraftItemHint();
                displayedDraft = null;
                return;
            }
            if (draftPanel == null) CreateDraftUI();
            int round = IsOnlineMatch ? publicState.round : Match.RoundNumber;
            var owner = IsOnlineMatch ? onlineService.LocalMatchState : null;
            string self = IsOnlineMatch ? owner?.playerId : Player.PlayerId;
            var roster = IsOnlineMatch ? publicState.players.Select(player => player.id).ToArray() :
                Match.Players.Select(player => player.PlayerId).ToArray();
            bool newDraft = displayedDraft == null || draftRound != round;
            if (newDraft)
            {
                Array.Clear(lastPing, 0, lastPing.Length);
                foreach (var view in draftCards) view.CaptureStart = double.NegativeInfinity;
                draftCollapsed = false;
                draftRound = round;
                draftPanel.SetAsLastSibling();
                draftReopen.transform.SetAsLastSibling();
            }
            bool alreadyPicked = self != null && draft.cards.Any(card => card.pickedBy == self);
            bool myTurn = self != null && draft.currentPlayer == self && !alreadyPicked;
            if (myTurn && (newDraft || displayedDraft.currentPlayer != self))
            {
                draftCollapsed = false;
                draftTurnStart = Time.unscaledTime;
                if (actionSoundPlayer == null) actionSoundPlayer = gameObject.AddComponent<ActionSoundPlayer>();
                actionSoundPlayer.PlayDraftChime();
            }
            if (!ReferenceEquals(displayedDraft, draft))
            {
                if (!newDraft)
                {
                    foreach (var card in draft.cards)
                    {
                        if (card.pickedBy == null || card.id < 0 || card.id >= draftCards.Length) continue;
                        var previous = displayedDraft.cards.FirstOrDefault(entry => entry.id == card.id);
                        if (previous != null && previous.pickedBy == null)
                            draftCards[card.id].CaptureStart = Time.unscaledTimeAsDouble;
                    }
                }
                displayedDraft = draft;
                draftClockEnd = Time.unscaledTimeAsDouble + draft.remainingSeconds;
            }
            if (!draftCollapsed && (newDraft || !draftPanel.gameObject.activeSelf))
            {
                HideItemHint();
                HideUnitInfoHint();
            }
            draftPanel.gameObject.SetActive(!draftCollapsed);
            draftReopen.SetActive(draftCollapsed);
            if (draftCollapsed)
            {
                UpdateDraftItemHint();
                draftSynergyTooltip.gameObject.SetActive(false);
                return;
            }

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

            DrawDraftPhase(draft, alreadyPicked, myTurn, seconds);
            bool finishedDraft = draft.currentPlayer == null && draft.cards.Any(card => card.pickedBy != null);
            bool canInteract = !draft.revealing && !finishedDraft && self != null && draft.order.Contains(self) &&
                (IsOnlineMatch ? OnlineInputReady : !Player.IsEliminated);
            float revealElapsed = draft.revealing
                ? Mathf.Clamp(DraftRevealDuration - (float)(draftClockEnd - Time.unscaledTimeAsDouble), 0, DraftRevealDuration)
                : DraftRevealDuration;
            for (int i = 0; i < draftCards.Length; i++)
                if (i >= draft.cards.Length) draftCards[i].Button.gameObject.SetActive(false);
            draftHoveredSynergy = default;
            foreach (var card in draft.cards)
            {
                if (card.id < 0 || card.id >= draftCards.Length) continue;
                string definitionId = IsOnlineMatch ?
                    owner?.shopEvolutions?.FirstOrDefault(entry => entry.rootDefinitionId == card.definitionId)?.definitionId :
                    Player.ShopEvolutions.TryGetValue(card.definitionId, out var evolution) ? evolution.DefinitionId : null;
                DrawDraftCard(draftCards[card.id], card, definitionId ?? card.definitionId, roster,
                    canInteract, myTurn, turnColor, revealElapsed);
            }
            UpdateDraftItemHint();
            var (icon, name) = draftHoveredSynergy;
            draftSynergyTooltip.gameObject.SetActive(icon != null);
            if (icon != null)
            {
                draftSynergyTooltipLabel.text = name;
                draftSynergyTooltip.anchoredPosition =
                    (Vector2)canvasRect.InverseTransformPoint(icon.rectTransform.position) + Vector2.up * 24;
            }
        }

        private void DrawDraftPhase(SharedDraftView draft, bool picked, bool mine, int seconds)
        {
            int active = Array.IndexOf(draft.order, draft.currentPlayer);
            bool finished = active < 0 && draft.cards.Any(c => c.pickedBy != null);
            bool inspecting = !draft.revealing && !finished && active < 0;
            Color accent = new Color32(206, 215, 228, 255);
            string title;
            if (draft.revealing || inspecting)
            {
                accent = new Color32(125, 217, 255, 255);
                title = draft.revealing ? "포켓몬 등장!" : "포켓몬 확인 시간";
            }
            else if (picked || finished)
            {
                accent = new Color32(83, 236, 207, 255);
                title = picked ? "선택 완료" : "공동 선택 종료";
            }
            else if (mine)
            {
                accent = DraftGold;
                title = "내 차례입니다!";
            }
            else
            {
                title = draft.cards.Any(card => card.pickedBy == draft.currentPlayer) ? "다음 차례 대기 중" : "다른 트레이너 선택 중";
            }
            draftHeadline.text = title;
            draftHeadline.color = accent;
            float pop = Mathf.Clamp01((Time.unscaledTime - draftTurnStart) / .36f);
            draftHeadline.transform.localScale = Vector3.one * (mine ? 1 + .16f * Mathf.Sin(pop * Mathf.PI) : 1);
            Color clock = mine && seconds <= 2 ? new Color32(255, 92, 88, 255) : accent;
            draftProgress.color = clock;
            float duration = inspecting ? SharedDraftRules.InspectionSeconds : SharedDraftRules.TurnSeconds;
            float ratio = Mathf.Clamp01((float)(draftClockEnd - Time.unscaledTimeAsDouble) / duration);
            draftProgress.rectTransform.sizeDelta = new Vector2(finished || draft.revealing ? 0 : 340 * ratio, 4);
            if (mine)
            {
                draftTimerFrame.color = DraftInk;
                draftTimer.color = clock;
            }
            if (finished || draft.revealing) draftTimer.text = "–";
        }

        private void DrawDraftCard(DraftCardUI view, SharedDraftCard card, string definitionId, string[] roster,
            bool canInteract, bool myTurn, Color turnColor, float revealElapsed)
        {
            var button = view.Button;
            bool claimed = card.pickedBy != null;
            button.gameObject.SetActive(true);
            button.interactable = canInteract && !claimed;
            bool hovered = myTurn && button.interactable && Mouse.current != null &&
                RectTransformUtility.RectangleContainsScreenPoint((RectTransform)button.transform,
                    Mouse.current.position.ReadValue());
            Color edgeColor = DraftGold;
            edgeColor.a = hovered ? 1 : .55f + .24f * Mathf.Sin(Time.unscaledTime * 7);
            foreach (var edge in view.Edges)
            {
                edge.enabled = myTurn && button.interactable;
                edge.color = edgeColor;
            }
            float cardReveal = Mathf.InverseLerp(DraftJumpStart + DraftJumpDuration, DraftRevealDuration, revealElapsed);
            float jumpElapsed = revealElapsed - DraftJumpStart;
            bool grassEncounter = draftGrassTexture != null;
            float grassAlpha = 1 - Mathf.Clamp01(jumpElapsed / DraftGrassFadeDuration);
            view.Grass.enabled = grassEncounter && grassAlpha > 0;
            if (view.Grass.enabled)
            {
                int shakeIndex = Mathf.Min(Mathf.FloorToInt(revealElapsed * 12), DraftGrassShake.Length - 1);
                view.Grass.uvRect = DraftGrassFrames[DraftGrassShake[shakeIndex]];
                view.Grass.color = new Color(1, 1, 1, grassAlpha);
            }
            float jumpProgress = Mathf.Clamp01(jumpElapsed / DraftJumpDuration);
            float jumpOffset = grassEncounter
                ? 4 * 38 * jumpProgress * (1 - jumpProgress) - 20 * (1 - jumpProgress)
                : 0;
            float pokemonAlpha = grassEncounter ? Mathf.Clamp01(jumpElapsed / .07f) : cardReveal;
            var idle = draftAnimations?.Find(definitionId, "Idle");
            var pokemonSprite = idle?.Frames?.FirstOrDefault();
            if (view.Pokemon.sprite != pokemonSprite)
            {
                view.Pokemon.sprite = pokemonSprite;
                view.Pokemon.SetNativeSize();
                view.Pokemon.rectTransform.sizeDelta *= DraftPokemonScale;
            }
            var groundOffset = idle?.GroundOffsets?.FirstOrDefault() ?? Vector2.zero;
            float spriteScale = DraftPokemonScale / view.Pokemon.pixelsPerUnit;
            float idleLift = DraftIdleLift(idle?.PokemonId);
            view.Pokemon.rectTransform.anchoredPosition = DraftGroundPosition + groundOffset * spriteScale +
                Vector2.up * (jumpOffset + idleLift);
            view.Pokemon.enabled = view.Pokemon.sprite != null;
            view.Pokemon.color = claimed ? new Color(.53f, .53f, .53f) : new Color(1, 1, 1, pokemonAlpha);
            float jumpHeight = Mathf.Clamp01((jumpOffset + idleLift) / 30f);
            view.Shadow.enabled = draftShadow != null && view.Pokemon.enabled && pokemonAlpha > 0;
            view.Shadow.rectTransform.localScale = Vector3.one * Mathf.Lerp(1f, .68f, jumpHeight);
            view.Shadow.color = new Color(1, 1, 1, pokemonAlpha * Mathf.Lerp(1f, .5f, jumpHeight));
            float spriteTop = pokemonSprite != null
                ? (groundOffset.y + pokemonSprite.bounds.max.y * pokemonSprite.pixelsPerUnit) * spriteScale + idleLift
                : 0;
            float equipmentHeight = Mathf.Ceil(Mathf.Max(UnitHealthHeight, spriteTop + 29));
            if (view.EquipmentId != card.itemId || view.EquipmentHeight != equipmentHeight)
            {
                view.EquipmentId = card.itemId;
                view.EquipmentHeight = equipmentHeight;
                RenderEquippedItemIcon(view.Equipment.transform, new[] { card.itemId },
                    !string.IsNullOrEmpty(card.itemId), equipmentHeight, usesDefinitionIds: true);
            }
            view.Equipment.alpha = claimed ? 0 : cardReveal;
            if (view.Equipment.alpha > 0 && Mouse.current != null && !string.IsNullOrEmpty(card.itemId) &&
                CombatDepthAnchor.HudFor(view.Equipment.transform).Find("EquippedItems/ItemSlot_0") is RectTransform slot &&
                RectTransformUtility.RectangleContainsScreenPoint(slot, Mouse.current.position.ReadValue()))
                draftItemHit = slot;
            view.Cost.sprite = synergyPanelIcons?.FindCostBallIcon(card.cost);
            view.Cost.enabled = view.Cost.sprite != null;
            var costColor = hovered ? Color.Lerp(Color.white, turnColor, .4f) : Color.white;
            costColor.a = cardReveal;
            view.Cost.color = claimed ? view.Pokemon.color : costColor;
            view.Check.enabled = claimed && view.Check.sprite != null;
            DrawDraftPings(view, card, roster);
            DrawDraftCapture(view, claimed);
            DrawDraftSynergies(view, definitionId, !claimed ? cardReveal : 0);
        }

        private void DrawDraftPings(DraftCardUI view, SharedDraftCard card, string[] roster)
        {
            int count = 0;
            float youngest = float.MaxValue;
            Color tint = Color.white;
            double now = Time.unscaledTimeAsDouble;
            foreach (var ping in card.pings ?? Array.Empty<SharedDraftPing>())
            {
                int sender = Array.IndexOf(roster, ping.playerId);
                if (sender < 0 || sender >= lastPing.Length || card.pickedBy != null) continue;
                if (ping.sequence > lastPing[sender])
                {
                    lastPing[sender] = ping.sequence;
                    pingStarted[sender] = now - (SharedDraftRules.PingSeconds - ping.remainingSeconds);
                    if (actionSoundPlayer == null) actionSoundPlayer = gameObject.AddComponent<ActionSoundPlayer>();
                    actionSoundPlayer.PlayDraftPing();
                }
                float age = (float)(now - pingStarted[sender]);
                if (age >= SharedDraftRules.PingSeconds) continue;
                var badge = view.Pings[count++];
                badge.enabled = true;
                badge.sprite = draftPlayerBadges[sender];
                badge.color = new Color(1, 1, 1, Mathf.Clamp01(((float)SharedDraftRules.PingSeconds - age) / .3f));
                badge.rectTransform.localScale = Vector3.one * (1 + .5f * Mathf.Clamp01(1 - age / .22f));
                if (age >= youngest) continue;
                youngest = age;
                tint = Color.Lerp(DraftColors[sender], Color.white, .55f);
            }
            for (int i = count; i < view.Pings.Length; i++) view.Pings[i].enabled = false;

            float t = Mathf.Clamp01(youngest / .45f);
            if (t < 1 && view.PingRays == null)
            {
                view.PingRays = new Image[8];
                for (int i = 0; i < view.PingRays.Length; i++)
                {
                    var ray = DraftImage("PingRay", view.Button.transform, new Vector2(3, 10), Vector2.zero);
                    ray.rectTransform.localRotation = Quaternion.Euler(0, 0, i * 45);
                    view.PingRays[i] = ray;
                }
            }
            if (view.PingRays == null) return;
            tint.a = 1 - t * t;
            foreach (var ray in view.PingRays)
            {
                ray.enabled = t < 1;
                if (!ray.enabled) continue;
                ray.color = tint;
                var rect = ray.rectTransform;
                rect.anchoredPosition = DraftPokemonPosition +
                    (Vector2)(rect.localRotation * Vector3.up) * (16 + 22 * t * (2 - t));
                rect.localScale = new Vector3(1, 1 - t, 1);
            }
        }

        private void DrawDraftSynergies(DraftCardUI view, string definitionId, float alpha)
        {
            if (view.SynergyDefinition != definitionId)
            {
                view.SynergyDefinition = definitionId;
                foreach (var entry in view.SynergyIcons)
                {
                    entry.Icon.gameObject.SetActive(false);
                    Destroy(entry.Icon.gameObject);
                }
                view.SynergyIcons.Clear();
                if (catalog.TryGet(definitionId, out var definition))
                    foreach (var (id, name) in UnitSynergyEntries(definition))
                    {
                        var sprite = synergyPanelIcons?.Find(id);
                        if (sprite == null) continue;
                        var icon = DraftImage(id, view.Synergies, new Vector2(20, 20), Vector2.zero, sprite);
                        view.SynergyIcons.Add((icon, name));
                    }
                for (int i = 0; i < view.SynergyIcons.Count; i++)
                    view.SynergyIcons[i].Icon.rectTransform.anchoredPosition =
                        new Vector2((i - (view.SynergyIcons.Count - 1) * .5f) * 23, 0);
            }

            view.Synergies.gameObject.SetActive(alpha > 0 && view.SynergyIcons.Count > 0);
            if (!view.Synergies.gameObject.activeSelf) return;
            var canvas = canvasRect.GetComponent<Canvas>();
            var camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            foreach (var entry in view.SynergyIcons)
            {
                entry.Icon.color = new Color(1, 1, 1, alpha);
                if (Mouse.current != null && RectTransformUtility.RectangleContainsScreenPoint(
                    entry.Icon.rectTransform, Mouse.current.position.ReadValue(), camera))
                    draftHoveredSynergy = entry;
            }
        }

        private void DrawDraftCapture(DraftCardUI view, bool claimed)
        {
            var ball = view.CaptureBall;
            ball.sprite = view.Cost.sprite;
            ball.enabled = claimed && ball.sprite != null;
            float elapsed = (float)(Time.unscaledTimeAsDouble - view.CaptureStart);
            bool ballOpen = ball.enabled && elapsed >= DraftCaptureFlight &&
                elapsed < DraftCaptureFlight + DraftCapturePull;
            var lid = (RectTransform)view.CaptureLid.transform.parent;
            var lower = (RectTransform)view.CaptureBase.transform.parent;
            lid.gameObject.SetActive(ballOpen);
            lower.gameObject.SetActive(ballOpen);
            view.CaptureGlow.enabled = ballOpen && draftCaptureGlow != null;
            view.Pokemon.rectTransform.localScale = Vector3.one;
            if (!ball.enabled) return;

            float flight = Mathf.Clamp01(elapsed / DraftCaptureFlight);
            float pull = Mathf.Clamp01((elapsed - DraftCaptureFlight) / DraftCapturePull);
            float settle = Mathf.Clamp01((elapsed - DraftCaptureFlight - DraftCapturePull) /
                (DraftCaptureDuration - DraftCaptureFlight - DraftCapturePull));
            Vector2 target = view.Pokemon.rectTransform.anchoredPosition;
            Vector2 opening = target + Vector2.down * 11f;
            Vector2 ground = DraftGroundPosition + Vector2.up * 8f;

            var ballRect = ball.rectTransform;
            ballRect.anchoredPosition = flight < 1
                ? Vector2.Lerp(DraftGroundPosition + new Vector2(59, 47), opening, flight) +
                    Vector2.up * (72f * flight * (1 - flight))
                : Vector2.Lerp(opening, ground, settle) + Vector2.up * (36f * settle * (1 - settle));
            float wobble = Mathf.Sin(settle * Mathf.PI * 4) * (1 - settle) * 29f;
            ballRect.localRotation = Quaternion.Euler(0, 0, flight < 1 ? -360f * flight : wobble);
            ballRect.localScale = Vector3.one * Mathf.Lerp(.72f, 1f, flight);

            if (ballOpen)
            {
                float spread = Mathf.SmoothStep(0, 1, Mathf.Clamp01(pull * 8)) *
                    (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.68f, 1, pull)));
                ball.enabled = false;
                view.CaptureLid.sprite = view.CaptureBase.sprite = ball.sprite;
                lid.anchoredPosition = Vector2.up * (6.5f + 8f * spread);
                lower.anchoredPosition = Vector2.down * (6.5f + 3f * spread);
                view.CaptureGlow.rectTransform.anchoredPosition = opening + Vector2.up * (7f * (1 - pull));
                view.CaptureGlow.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.22f, .36f, pull);
                view.CaptureGlow.color = new Color(1f, .93f, .54f,
                    1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.35f, 1, pull)));
            }

            view.Pokemon.rectTransform.anchoredPosition = Vector2.Lerp(target, opening, pull * pull);
            view.Pokemon.rectTransform.localScale = Vector3.one * (1 - pull * pull);
            view.Pokemon.color = new Color(1f, 1f - .25f * pull, 1f - .65f * pull, 1 - pull * pull);
            view.Shadow.color *= new Color(1, 1, 1, 1 - pull);
            view.Cost.enabled = false;
            view.Check.enabled = elapsed >= DraftCaptureDuration && view.Check.sprite != null;
        }
    }
}
