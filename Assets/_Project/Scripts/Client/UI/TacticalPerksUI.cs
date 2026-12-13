using System;
using System.Linq;
using System.Text.RegularExpressions;
using PokeChess.Core.Match;
using UnityEngine;

namespace PokeChess.Client.UI
{
    public sealed partial class PlacementSandboxView
    {
        private RectTransform perksPanel;
        private UnityEngine.UI.Button perksToggle, refitPerkButton;
        private UnityEngine.UI.Text perksTitle, perksOwned, perksHelp, perksHint, perksTimer;
        private RectTransform perksShade, perksTimerFrame;
        private UnityEngine.UI.Image perksTimerFill;
        private readonly UnityEngine.UI.Text[] perkCategories = new UnityEngine.UI.Text[3];
        private readonly UnityEngine.UI.Image[] perkIcons = new UnityEngine.UI.Image[3];
        private readonly UnityEngine.UI.Button[] perkSelectButtons = new UnityEngine.UI.Button[3];
        [SerializeField] private TacticalPerkCardStyle tacticalPerkCardStyle = new TacticalPerkCardStyle();
        private readonly TacticalPerkCardStyle[] perkCardStyleOverrides = new TacticalPerkCardStyle[3];
        private readonly TacticalPerkCardGraphic[] perkCardFrames = new TacticalPerkCardGraphic[3];
        private readonly TacticalPerkCardGraphic[] perkCardBadges = new TacticalPerkCardGraphic[3];
        private int hoveredPerk = -1;

        public void SetTacticalPerkCardStyle(int slot, TacticalPerkCardStyle style)
        {
            if (slot < 0 || slot >= perkCardStyleOverrides.Length) throw new ArgumentOutOfRangeException(nameof(slot));
            perkCardStyleOverrides[slot] = style ?? throw new ArgumentNullException(nameof(style));
        }

        private TacticalPerkCardStyle PerkStyle(int slot) => perkCardStyleOverrides[slot]
            ?? (tacticalPerkCardStyle ?? (tacticalPerkCardStyle = new TacticalPerkCardStyle()));
        private readonly UnityEngine.UI.Button[] perkChoices = new UnityEngine.UI.Button[3];
        private readonly UnityEngine.UI.Text[] perkChoiceTitles = new UnityEngine.UI.Text[3];
        private readonly UnityEngine.UI.Text[] perkChoiceDescriptions = new UnityEngine.UI.Text[3];
        private TacticalPerkView displayedPerks;
        private readonly CanvasGroup[] perkRevealGroups = new CanvasGroup[3];
        private string perkRevealRoundKey;
        private float perkRevealStarted = float.NegativeInfinity;
        private string[] previousPerkOffers = Array.Empty<string>();
        private int foldingPerkSlot = -1;
        private string foldingPerkOutgoing;
        private float perkFoldStarted;
        private const float PerkFoldHalfSeconds = .16f;

        private void TrackPerkReplacement(string roundKey, string[] offers, bool replaced, bool visible)
        {
            if (!visible || roundKey != perkRevealRoundKey || offers.Length == 0)
            {
                previousPerkOffers = Array.Empty<string>();
                foldingPerkSlot = -1;
            }
            if (!visible || previousPerkOffers.SequenceEqual(offers)) return;

            if (Application.isPlaying && replaced && previousPerkOffers.Length == offers.Length)
            {
                int slot = -1;
                for (int i = 0; i < offers.Length; i++)
                {
                    if (previousPerkOffers[i] == offers[i]) continue;
                    if (slot >= 0) { slot = -1; break; }
                    slot = i;
                }
                if (slot >= 0)
                {
                    foldingPerkSlot = slot;
                    foldingPerkOutgoing = previousPerkOffers[slot];
                    perkFoldStarted = Time.unscaledTime;
                    hoveredPerk = -1;
                }
            }
            previousPerkOffers = offers.ToArray();
        }

        private bool UpdatePerkCardReveal(int slot, bool choosing, TacticalPerkTier tier)
        {
            float age = choosing ? Time.unscaledTime - perkRevealStarted - slot * .09f : float.PositiveInfinity;
            var group = perkRevealGroups[slot];
            group.alpha = Mathf.Clamp01(age / .10f);
            bool revealed = age >= .10f;
            group.blocksRaycasts = group.interactable = revealed;
            Color light = tier switch
            {
                TacticalPerkTier.Bronze => new Color32(250, 156, 87, 255),
                TacticalPerkTier.Silver => new Color32(133, 195, 255, 255),
                _ => new Color32(255, 203, 47, 255)
            };
            float sweep = age / .42f;
            perkCardFrames[slot].SetRevealSweep(sweep >= 0 && sweep < 1 ? sweep : -1, light, tier == TacticalPerkTier.Gold);
            return revealed;
        }
        private RectTransform perkComponentPicker;
        private readonly System.Collections.Generic.List<UnityEngine.UI.Button> perkComponentButtons = new();
        private UnityEngine.UI.Button claimPerkComponent;
        private string selectedPerkComponent;
        private long selectedComponentRevision;

        private bool CanClaimPerkComponent => displayedPerks?.componentChoices > 0 &&
            (ItemPhase == MatchPhase.Preparation || ItemPhase == MatchPhase.Result) &&
            (!IsOnlineMatch || OnlineInputReady && onlineService.WatchingPlayerId == onlineService.LocalMatchState.playerId);

        private void ChoosePerkComponent(string id)
        {
            if (!CanClaimPerkComponent || id == null || selectedComponentRevision != displayedPerks.revision) return;
            long revision = displayedPerks.revision;
            selectedPerkComponent = null;
            if (IsOnlineMatch)
                SendOnlineCommand(MatchCommandKind.ChooseTacticalComponent, c => { c.itemId = id; c.itemRevision = revision; });
            else
            {
                Feedback(new MatchCommandExecutor(Match, catalog, Player.PlayerId).ChooseTacticalComponent(id, revision).Message);
                Render();
                UpdateTacticalPerksUI();
            }
        }

        private readonly UnityEngine.UI.Button[] perkReplaceButtons = new UnityEngine.UI.Button[3];

        private void ReplaceDisplayedPerk(int index)
        {
            if (displayedPerks == null || displayedPerks.replaced || index >= displayedPerks.offers.Length) return;
            string id = displayedPerks.offers[index];
            long revision = displayedPerks.revision;
            if (IsOnlineMatch)
                SendOnlineCommand(MatchCommandKind.ReplaceTacticalOffer, c => { c.itemId = id; c.itemRevision = revision; });
            else
            {
                Feedback(new MatchCommandExecutor(Match, catalog, Player.PlayerId).ReplaceTacticalOffer(id, revision).Message);
                UpdateTacticalPerksUI();
            }
        }

        private bool perksExpanded;
        private string lastPerkOfferKey;
        private bool selectingRefitItem;
        private string selectedRefitItem;
        private UnityEngine.UI.Button confirmRefitItem, cancelRefitItem;

        private UnityEngine.UI.Image PerkImage(string name, Transform parent, Vector2 size, Vector2 position, Sprite sprite)
        {
            var image = HudImage(name, parent, size, position, Color.white);
            image.sprite = sprite;
            UiPrefab.ApplySlicing(image);
            return image;
        }

        private void StylePerkButton(UnityEngine.UI.Button button, bool primary = false)
        {
            button.image.sprite = ShopSprite("ActionButton");
            button.image.type = UnityEngine.UI.Image.Type.Sliced;
            button.image.pixelsPerUnitMultiplier = 1.65f;
            button.image.color = primary ? new Color(.78f, .90f, 1) : Color.white;
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(.88f, .95f, 1);
            colors.pressedColor = new Color(.67f, .81f, .94f);
            colors.selectedColor = Color.white;
            colors.disabledColor = new Color(.75f, .78f, .83f);
            colors.fadeDuration = .08f;
            button.colors = colors;
            var label = button.GetComponentInChildren<UnityEngine.UI.Text>(true);
            label.font = UiFont.Default;
            label.fontSize = 14;
            label.fontStyle = FontStyle.Bold;
            label.color = ShopInk;
        }

        private void CreateTacticalPerksUI()
        {
            perksToggle = ActionButton("전술 특전", new Vector2(110, 28), new Vector2(360, 285), () => perksExpanded = !perksExpanded);
            StylePerkButton(perksToggle);
            perksShade = Rect("TacticalPerkBackdrop", MatchLayer(MatchUiLayer.Modal), Vector2.zero, Vector2.zero);
            perksShade.anchorMin = Vector2.zero; perksShade.anchorMax = Vector2.one;
            perksShade.offsetMin = perksShade.offsetMax = Vector2.zero;
            var shade = perksShade.gameObject.AddComponent<UnityEngine.UI.Image>();
            shade.color = new Color(.015f, .025f, .06f, .58f);
            shade.raycastTarget = true;

            perksPanel = Panel("TacticalPerks", new Vector2(924, 408), Vector2.zero);
            perksPanel.SetParent(MatchLayer(MatchUiLayer.Modal), false);
            var frame = perksPanel.GetComponent<UnityEngine.UI.Image>();
            frame.sprite = ShopSprite("EconomyFrame"); frame.color = Color.white;
            frame.type = UnityEngine.UI.Image.Type.Sliced; frame.pixelsPerUnitMultiplier = 1.8f;
            perksTitle = Label("Title", perksPanel, "전술 특전", 22, new Vector2(570, 32), new Vector2(-125, 172));
            perksTitle.alignment = TextAnchor.MiddleLeft; perksTitle.fontStyle = FontStyle.Bold;
            perksHelp = Label("Help", perksPanel, "", 13, new Vector2(650, 24), new Vector2(-85, 145));
            perksHelp.alignment = TextAnchor.MiddleLeft;
            perksHelp.color = new Color(.78f, .86f, .95f);

            perksTimerFrame = PerkImage("PerkTimer", perksPanel, new Vector2(116, 36), new Vector2(245, 171), ShopSprite("ActionButton")).rectTransform;
            var clock = PerkImage("Clock", perksTimerFrame, new Vector2(18, 18), new Vector2(-36, 0), Resources.Load<Sprite>("MainGameHud/HudClock"));
            clock.preserveAspect = true;
            perksTimer = Label("Time", perksTimerFrame, "00:30", 18, new Vector2(72, 28), new Vector2(12, 0));
            perksTimer.color = ShopInk; perksTimer.fontStyle = FontStyle.Bold;
            var track = PerkImage("TimerTrack", perksTimerFrame, new Vector2(106, 5), new Vector2(0, -22), Resources.Load<Sprite>("MainGameHud/HudTimerTrack"));
            perksTimerFill = PerkImage("TimerFill", track.transform, new Vector2(102, 3), Vector2.zero, Resources.Load<Sprite>("MainGameHud/HudTimerFill"));
            perksTimerFill.type = UnityEngine.UI.Image.Type.Filled;
            perksTimerFill.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            perksTimerFill.fillOrigin = 0;

            for (int i = 0; i < 3; i++)
            {
                int index = i;
                var button = ActionButton("PerkChoice" + i, new Vector2(276, 246), new Vector2((i - 1) * 288, 0), () => ChooseDisplayedPerk(index));
                button.transform.SetParent(perksPanel, false);
                ButtonText(button, "");
                button.image.sprite = null;
                button.image.enabled = false;
                var cardFrame = Rect("CardFrame", button.transform, new Vector2(276, 246), Vector2.zero);
                cardFrame.SetAsFirstSibling();
                perkCardFrames[i] = cardFrame.gameObject.AddComponent<TacticalPerkCardGraphic>();
                button.targetGraphic = perkCardFrames[i];
                var colors = button.colors;
                colors.normalColor = colors.highlightedColor = colors.selectedColor = colors.disabledColor = Color.white;
                colors.pressedColor = new Color(.89f, .94f, 1);
                colors.fadeDuration = .08f; button.colors = colors;
                perkChoices[i] = button;
                perkRevealGroups[i] = button.gameObject.AddComponent<CanvasGroup>();
                var badge = Rect("CategoryBadge", button.transform, new Vector2(132, 24), new Vector2(-15, 100));
                perkCardBadges[i] = badge.gameObject.AddComponent<TacticalPerkCardGraphic>();
                perkCardBadges[i].BadgeOnly = true; perkCardBadges[i].raycastTarget = false;
                perkCategories[i] = Label("Category", button.transform, "", 12, new Vector2(116, 24), new Vector2(13, 100));
                perkIcons[i] = PerkImage("CategoryIcon", button.transform, new Vector2(18, 18), new Vector2(-58, 100), null);
                perkIcons[i].preserveAspect = true;
                perkChoiceTitles[i] = Label("Name", button.transform, "", 19, new Vector2(232, 32), new Vector2(0, 72));
                perkChoiceTitles[i].fontStyle = FontStyle.Bold;
                perkChoiceTitles[i].color = ShopInk;
                var divider = HudImage("Divider", button.transform, new Vector2(228, 1), new Vector2(0, 50), new Color(.71f, .77f, .85f));
                perkChoiceDescriptions[i] = Label("Description", button.transform, "", 14, new Vector2(232, 130), new Vector2(0, -17));
                perkChoiceDescriptions[i].alignment = TextAnchor.UpperLeft;
                perkChoiceDescriptions[i].color = ShopInk;
                perkChoiceDescriptions[i].supportRichText = true;
                var select = ActionButton("Select", new Vector2(228, 30), new Vector2(0, -102), () => ChooseDisplayedPerk(index));
                select.transform.SetParent(button.transform, false);
                var replace = ActionButton("교체", new Vector2(66, 25), new Vector2(101, 100), () => ReplaceDisplayedPerk(index));
                replace.transform.SetParent(button.transform, false);
                StylePerkButton(replace);
                perkReplaceButtons[i] = replace;
                StylePerkButton(select, true); ButtonText(select, "선택");
                perkSelectButtons[i] = select;
                BindPerkHover(button.gameObject, index);
                BindPerkHover(select.gameObject, index);
            }
            perkComponentPicker = Rect("PerkComponentPicker", perksPanel, new Vector2(850, 32), new Vector2(0, -148));
            for (int i = 0; i < TacticalPerks.Components.Count; i++)
            {
                string component = TacticalPerks.Components[i];
                var choice = ActionButton(ItemCatalog.Get(component).Name, new Vector2(102, 34),
                    new Vector2((i - 3.5f) * 105, 0), () =>
                    {
                        if (!CanClaimPerkComponent) return;
                        selectedPerkComponent = component;
                        selectedComponentRevision = displayedPerks.revision;
                        UpdateTacticalPerksUI();
                    });
                choice.transform.SetParent(perkComponentPicker, false);
                StylePerkButton(choice);
                perkComponentButtons.Add(choice);
                var icon = PerkImage("ComponentIcon", choice.transform, new Vector2(22, 22),
                    new Vector2(-35, 0), itemIcons?.Get(component));
                icon.raycastTarget = false;
                icon.enabled = icon.sprite != null;
                var label = choice.GetComponentInChildren<UnityEngine.UI.Text>();
                label.rectTransform.anchorMin = Vector2.zero;
                label.rectTransform.anchorMax = Vector2.one;
                label.rectTransform.offsetMin = new Vector2(28, 0);
                label.rectTransform.offsetMax = new Vector2(-3, 0);
                label.fontSize = 12;
            }
            claimPerkComponent = ActionButton("재료 받기", new Vector2(138, 26), new Vector2(348, -36),
                () => ChoosePerkComponent(selectedPerkComponent));
            claimPerkComponent.transform.SetParent(perkComponentPicker, false);
            StylePerkButton(claimPerkComponent, true);
            perkComponentPicker.gameObject.SetActive(false);
            perksOwned = Label("Owned", perksPanel, "", 13, new Vector2(850, 24), new Vector2(0, -144));
            perksOwned.color = new Color(.84f, .90f, .98f);
            perksHint = Label("Hint", perksPanel, "", 12, new Vector2(850, 24), new Vector2(0, -167));
            perksHint.color = new Color(.72f, .82f, .94f);
            refitPerkButton = ActionButton("능력치 재료 재정비", new Vector2(218, 26), new Vector2(0, -187), BeginInventoryRefit);
            refitPerkButton.transform.SetParent(perksPanel, false); StylePerkButton(refitPerkButton, true);
            var close = ActionButton("보드 보기", new Vector2(116, 30), new Vector2(376, 172), () => perksExpanded = false);
            close.transform.SetParent(perksPanel, false); StylePerkButton(close);
            perksPanel.gameObject.SetActive(false); perksShade.gameObject.SetActive(false);
        }

        private void BindPerkHover(GameObject target, int index)
        {
            var events = target.AddComponent<UnityEngine.EventSystems.EventTrigger>();
            AddSynergyRowEvent(events, UnityEngine.EventSystems.EventTriggerType.PointerEnter, _ => hoveredPerk = index);
            AddSynergyRowEvent(events, UnityEngine.EventSystems.EventTriggerType.PointerExit, _ => { if (hoveredPerk == index) hoveredPerk = -1; });
        }

        private Sprite PerkIcon(string id)
        {
            switch (id)
            {
                case TacticalPerks.Evolution: case TacticalPerks.Patience: return InventorySprite("InventoryMoonStone");
                case TacticalPerks.Regular: case TacticalPerks.Celebration: return ShopSprite("RerollIcon");
                case TacticalPerks.Supply: case TacticalPerks.Refit: return itemIcons?.Get("x-special") ?? Resources.Load<Sprite>("UnitDetail/DetailStatSpellPower");
                case TacticalPerks.Research: return Resources.Load<Sprite>("UnitDetail/DetailStatSpellPower");
                default: return Resources.Load<Sprite>("UnitDetail/DetailStatArmor");
            }
        }

        private static string PerkCardDescription(string id)
        {
            return TacticalPerks.Get(id).Description;
        }

        private void UpdateTacticalPerksUI()
        {
            if (canvasRect == null || Match == null) return;
            if (perksPanel == null) CreateTacticalPerksUI();
            var owner = IsOnlineMatch ? onlineService?.LocalMatchState : null;
            var phase = IsOnlineMatch ? onlineService?.PublicState?.phase ?? MatchPhase.Waiting : Match.Phase;
            int round = IsOnlineMatch ? owner?.round ?? 0 : Match.RoundNumber;
            bool eliminated = IsOnlineMatch ? owner == null || owner.eliminated || owner.hp == 0 : Player.IsEliminated || Player.HP == 0;
            displayedPerks = IsOnlineMatch ? owner?.perks : TacticalPerkView.From(Player.Perks);
            UpdatePerkCelebration(displayedPerks);
            if (PerkCelebrationBursting)
            {
                perksPanel.SetAsLastSibling();
                perkCelebration.rectTransform.SetAsLastSibling();
                return;
            }
            bool visible = !eliminated && phase != MatchPhase.Finished && displayedPerks != null;
            perksToggle.gameObject.SetActive(visible&&boardObjectTooltip==null);
            if (!visible) { perksPanel.gameObject.SetActive(false); perksShade.gameObject.SetActive(false); return; }
            var offers = displayedPerks.offers ?? Array.Empty<string>();
            var selected = displayedPerks.selected ?? Array.Empty<string>();
            string revealRoundKey = (IsOnlineMatch ? owner.matchId : Match.MatchId) + ":" + displayedPerks.selectionRound;
            string key = revealRoundKey + ":" + string.Join(",", offers);
            if (offers.Length > 0 && key != lastPerkOfferKey) { hoveredPerk = -1; perksExpanded = true; CancelDrag("전술 특전을 선택하세요."); }
            lastPerkOfferKey = key;
            bool open = perksExpanded && phase != MatchPhase.SharedDraft;
            if (!open || selectedComponentRevision != displayedPerks.revision) selectedPerkComponent = null;
            TrackPerkReplacement(revealRoundKey, offers, displayedPerks.replaced, open);
            perksPanel.gameObject.SetActive(open); perksShade.gameObject.SetActive(open);
            ButtonText(perksToggle, offers.Length > 0 ? "특전 선택!" : $"전술 특전 {selected.Length}/3");
            if (!perksPanel.gameObject.activeSelf) return;
            if (offers.Length > 0 && phase == MatchPhase.Preparation && perkRevealRoundKey != revealRoundKey)
            {
                perkRevealRoundKey = revealRoundKey;
                perkRevealStarted = Application.isPlaying ? Time.unscaledTime : float.NegativeInfinity;
            }
            perksShade.SetAsLastSibling(); perksPanel.SetAsLastSibling();
            
            perksTimerFrame.gameObject.SetActive(offers.Length > 0);
            double remaining = IsOnlineMatch ? onlineService.PhaseRemainingSeconds : RoundFlow?.RemainingSeconds ?? 0;
            int seconds = (int)Math.Max(0, Math.Ceiling(remaining));
            perksTimer.text = $"{seconds / 60:00}:{seconds % 60:00}";
            perksTimer.color = seconds <= 5 ? new Color(.78f, .13f, .17f) : ShopInk;
            perksTimerFill.fillAmount = HudTimerProgress;
            perksTimerFill.color = seconds <= 5 ? new Color(1, .63f, .55f) : Color.white;
            perksTitle.text = offers.Length > 0 ? $"전술 특전 선택   {selected.Length + 1} / 3" : "보유 전술 특전";
            perksHelp.text = offers.Length > 0 ? "특전 하나를 선택하세요. 이번 선택에서 후보 한 장을 교체할 수 있습니다." : "";
            var cards = offers.Length > 0 ? offers : selected;
            float foldAge = Time.unscaledTime - perkFoldStarted;
            if (foldAge >= 2 * PerkFoldHalfSeconds) foldingPerkSlot = -1;
            for (int i = 0; i < 3; i++)
            {
                perkChoices[i].gameObject.SetActive(i < cards.Length);
                if (i >= cards.Length) continue;
                bool folding = i == foldingPerkSlot;
                bool foldingOut = folding && foldAge < PerkFoldHalfSeconds;
                float unfold = folding ? Mathf.Clamp01(Mathf.Abs(foldAge - PerkFoldHalfSeconds) / PerkFoldHalfSeconds) : 1;
                float width = Mathf.SmoothStep(.06f, 1, unfold);
                perkChoices[i].transform.localScale = new Vector3(width, 1, 1);
                var definition = TacticalPerks.Get(foldingOut ? foldingPerkOutgoing : cards[i]);
                perkChoiceTitles[i].text = definition.Name;
                perkChoiceDescriptions[i].text = PerkCardDescription(definition.Id);
                perkCategories[i].text = definition.Tier == TacticalPerkTier.Bronze ? "브론즈" :
                    definition.Tier == TacticalPerkTier.Silver ? "실버" : "골드";
                perkIcons[i].sprite = PerkIcon(definition.Id);
                ((RectTransform)perkChoices[i].transform).anchoredPosition = new Vector2((i - (cards.Length - 1) * .5f) * 288, 0);
                bool choosing = offers.Length > 0 && phase == MatchPhase.Preparation;
                UpdatePerkCardReveal(i, choosing, definition.Tier);
                if (folding)
                {
                    perkRevealGroups[i].blocksRaycasts = false;
                    perkRevealGroups[i].interactable = false;
                }
                perkReplaceButtons[i].gameObject.SetActive(choosing && (displayedPerks.replaceable?.Contains(definition.Id) ?? false));
                perkChoices[i].interactable = choosing;
                perkSelectButtons[i].interactable = choosing;
                ButtonText(perkSelectButtons[i], choosing ? "선택" : "적용 중");
                bool hovered = choosing && !folding && hoveredPerk == i;
                var style = PerkStyle(i);
                Color tint = PerkTierColor(definition.Tier);
                Color border = perkCardStyleOverrides[i] != null ? style.BorderColor : tint;
                Color badge = perkCardStyleOverrides[i] != null ? style.BadgeColor : Color.Lerp(tint, style.SurfaceColor, .65f);
                perkCardFrames[i].SetColors(hovered ? Color.Lerp(border, Color.white, .2f) : border,
                    hovered ? style.HoverSurfaceColor : style.SurfaceColor);
                perkCardBadges[i].SetColors(border, badge);
                perkCategories[i].color = style.BadgeTextColor;
                perkSelectButtons[i].image.color = hovered ? new Color(.53f, .77f, 1) : choosing ? new Color(.78f, .90f, 1) : Color.white;
                var selectColors = perkSelectButtons[i].colors;
                selectColors.disabledColor = Color.white;
                perkSelectButtons[i].colors = selectColors;
            }
            bool canClaim = displayedPerks.componentChoices > 0 &&
                (phase == MatchPhase.Preparation || phase == MatchPhase.Result);
            perkComponentPicker.gameObject.SetActive(canClaim);
            for (int i = 0; i < perkComponentButtons.Count; i++)
            {
                var button = perkComponentButtons[i];
                button.interactable = CanClaimPerkComponent;
                button.image.color = TacticalPerks.Components[i] == selectedPerkComponent
                    ? new Color(.60f, .84f, 1f) : Color.white;
            }
            claimPerkComponent.interactable = CanClaimPerkComponent && selectedPerkComponent != null;
            perksOwned.text = "";
            perksHint.text = offers.Length > 0 ? "준비 시간이 끝나면 첫 번째 범용 특전이 자동 선택됩니다."
                : canClaim ? "맞춤 보급 · 받을 재료를 선택하세요." : "";
            bool refit = selected.Contains(TacticalPerks.Refit) && displayedPerks.refitPreparations <= 2;
            bool used = displayedPerks.refitRound == round;
            refitPerkButton.gameObject.SetActive(refit);
            refitPerkButton.interactable = refit && CanRefitInventory() &&
                (IsOnlineMatch ? owner.inventory : Player.ItemInventory).Any(TacticalPerksUIComponent);
            ButtonText(refitPerkButton, used ? "이번 준비 재정비 완료" : "인벤토리에서 재료 선택");
        }
        private static bool TacticalPerksUIComponent(string id) => TacticalPerks.Components.Contains(ItemCatalog.DefinitionId(id));
        private void ChooseDisplayedPerk(int index)
        {
            if (displayedPerks == null || index == foldingPerkSlot || index >= displayedPerks.offers.Length || (IsOnlineMatch && !OnlineInputReady)) return;
            string id = displayedPerks.offers[index];
            var revision = displayedPerks.revision;
            QueuePerkCelebration(id, index);
            if (IsOnlineMatch)
                SendOnlineCommand(MatchCommandKind.ChooseTacticalPerk, c => { c.itemId = id; c.itemRevision = revision; });
            else
            {
                var result = new MatchCommandExecutor(Match, catalog, Player.PlayerId).ChooseTacticalPerk(id, displayedPerks.revision);
                if (!Player.Perks.Has(id)) pendingCelebrationId = null;
                else if (!Application.isPlaying) perksExpanded = false;
                Feedback(result.Message);
                Render();
                UpdateTacticalPerksUI();
            }
        }
        private bool CanRefitInventory()
        {
            if (ItemPhase != MatchPhase.Preparation || !CanDragItems()) return false;
            var perks = IsOnlineMatch ? onlineService.LocalMatchState?.perks : TacticalPerkView.From(Player.Perks);
            int round = IsOnlineMatch ? onlineService.PublicState.round : Match.RoundNumber;
            bool wild = IsOnlineMatch ? onlineService.PublicState.wildRound : WildRoundSystem.IsWild(Match);
            return !wild && perks != null && perks.selected.Contains(TacticalPerks.Refit) &&
                perks.refitPreparations <= 2 && perks.refitRound < round;
        }

        private void BeginInventoryRefit()
        {
            if (!CanRefitInventory()) return;
            CancelItemDrag();
            selectedRefitItem = null;
            selectingRefitItem = true;
            inventoryWindowOpen = true;
            perksExpanded = false;
            UpdateTacticalPerksUI();
            Render();
        }

        private void CancelInventoryRefit()
        {
            selectingRefitItem = false;
            selectedRefitItem = null;
        }

        private void ConfirmInventoryRefit()
        {
            string item = selectedRefitItem;
            if (!selectingRefitItem || item == null || !CanRefitInventory()) return;
            var owner = IsOnlineMatch ? onlineService.LocalMatchState : null;
            if (!(IsOnlineMatch ? owner.inventory : Player.ItemInventory).Contains(item)) return;
            long revision = IsOnlineMatch ? owner.itemRevision : Player.ItemRevision;
            CancelInventoryRefit();
            if (IsOnlineMatch) SendOnlineCommand(MatchCommandKind.RefitTacticalItem, c => { c.itemId = item; c.itemRevision = revision; });
            else Feedback(new MatchCommandExecutor(Match, catalog, Player.PlayerId).RefitTacticalItem(item, revision).Message);
            Render();
        }
    }
}