using System;
using System.Linq;
using UnityEngine;
using PokeChess.Core.Match;
using PokeChess.Core.Battle;
using PokeChess.Core.Pokemon;
using PokeChess.Client.Match;
namespace PokeChess.Client.UI
{
    public sealed partial class PlacementSandboxView
    {
        private sealed class ShopCardView {
            public UnityEngine.UI.Text Name,Price,Types;
            public UnityEngine.UI.Image Frame, PriceBadge, TraitBadge;
            public readonly UnityEngine.UI.Image[] TraitIcons = new UnityEngine.UI.Image[3];
            public readonly UnityEngine.UI.Text[] TraitNames = new UnityEngine.UI.Text[3];
            public readonly UnityEngine.UI.Text[] TraitGlyphs = new UnityEngine.UI.Text[3];
            public RectTransform Portrait;
            public ShopSlot PurchasedSlot;
            public int PurchasePrice, PurchaseQuantity;
            public UnityEngine.UI.Image PurchaseEffect;
            public Sprite[] PurchaseFrames;
            public Color BaseColor = Color.white;
            public float FlashStart;
            public string OfferId;
            public long OfferVersion;
            public UnitRank PreviewRank;
        }
        private ShopPurchaseEffects shopPurchaseEffects;
        private const float ShopPurchaseFramesPerSecond = 24f;
        private readonly ShopCardView[] shopViews=new ShopCardView[ShopRules.SlotCount];
        private UnityEngine.UI.Text economyGold,economyLevel,economyStreak,economyDelta;
        private RectTransform shopOddsPanel;
        private const int ShopCostCount = 5;
        private readonly UnityEngine.UI.Image[] costBalls = new UnityEngine.UI.Image[ShopCostCount];
        private readonly UnityEngine.UI.Text[] costPercentages = new UnityEngine.UI.Text[ShopCostCount];
        private RectTransform plannedRefundBadge;
        private RectTransform streakTooltip, interestTooltip;
        private ShopRules displayedOddsRules;
        private int displayedOddsLevel;
        private MatchState economyMatch;
        private int economyPreviousGold,shownIncomeRound,shownXPRound;
        private string economyMessage="";
        private float economyMessageUntil;
        public string EconomyFeedbackText=>economyDelta?.text;
        public float ShopXPProgress {get;private set;}
        public int EconomyFeedbackCount {get;private set;}
        public string ShopCardDisplay(int slot) {
            var c=shopViews[slot];return c.Name.text+" / "+c.Price.text+" / "+c.Types.text;
        }
        private static readonly Color32 ShopInk = new Color32(13, 23, 55, 255);
        private readonly Sprite[] shopCostFrames = new Sprite[ShopCostCount];
        private readonly UnityEngine.UI.Image[] shopXpSegments = new UnityEngine.UI.Image[7];
        private readonly EconomyRules shopEconomyRules = new EconomyRules();
        private UnityEngine.UI.Text economyXPText, economyInterest;
        private UnityEngine.UI.Image shopLockIcon, shopLockedIcon, shopToggleIcon;
        private Sprite shopXpEmpty, shopXpFilled, shopEmptyFrame;

        private static Sprite ShopSprite(string name) => Resources.Load<Sprite>("ShopEconomy/Shop" + name);

        private void BindShopUI()
        {
            shopFrame = UiPrefab.Instantiate("ShopFrame", canvasRect);
            shopOpenY = shopFrame.anchoredPosition.y;
            resources = UiPrefab.Get<UnityEngine.UI.Text>(shopFrame, "Resources");
            status = UiPrefab.Get<UnityEngine.UI.Text>(shopFrame, "Feedback");
            evolutionPointsLabel = UiPrefab.Get<UnityEngine.UI.Text>(shopFrame, "EvolutionPoints");
            shopToggle = UiPrefab.Bind(shopFrame, "Shop", ToggleShop, clickSound:false);
            rerollButton = UiPrefab.Bind(shopFrame, "Reroll", RequestReroll, clickSound:false);
            lockButton = UiPrefab.Bind(shopFrame, "Lock", RequestLock, clickSound:false);
            xpButton = UiPrefab.Bind(shopFrame, "Buy XP", RequestBuyXP, clickSound:false);

            shopPurchaseEffects = Resources.Load<ShopPurchaseEffects>("ShopEconomy/ShopPurchaseEffects");
            for (int i = 0; i < shopCostFrames.Length; i++)
                shopCostFrames[i] = ShopSprite($"CardCost{i + 1}");
            shopXpEmpty = ShopSprite("XpSegmentEmpty");
            shopXpFilled = ShopSprite("XpSegmentFilled");
            shopEmptyFrame = ShopSprite("ActionButton");

            var level = shopFrame.Find("ShopToolbar/LevelPanel");
            economyLevel = UiPrefab.Get<UnityEngine.UI.Text>(level, "Level");
            economyXPText = UiPrefab.Get<UnityEngine.UI.Text>(level, "Experience");
            for (int i = 0; i < shopXpSegments.Length; i++)
                shopXpSegments[i] = UiPrefab.Get<UnityEngine.UI.Image>(level, $"XPSegment_{i}");

            var gold = shopFrame.Find("ShopToolbar/GoldPanel");
            economyGold = UiPrefab.Get<UnityEngine.UI.Text>(gold, "Gold");
            economyInterest = UiPrefab.Get<UnityEngine.UI.Text>(gold, "Interest");
            economyStreak = UiPrefab.Get<UnityEngine.UI.Text>(gold, "Streak");
            economyDelta = UiPrefab.Get<UnityEngine.UI.Text>(gold, "EconomyDelta");
            BindShopOddsAndEconomyTooltips(level, gold);
            shopLockIcon = UiPrefab.Get<UnityEngine.UI.Image>(lockButton.transform, "LockIcon");
            shopLockedIcon = UiPrefab.Get<UnityEngine.UI.Image>(lockButton.transform, "LockedIcon");
            shopToggleIcon = UiPrefab.Get<UnityEngine.UI.Image>(shopToggle.transform, "CollapseIcon");

            for (int i = 0; i < shopCards.Length; i++)
            {
                int slot = i;
                var button = shopCards[i] = UiPrefab.Bind(shopFrame, $"ShopCard_{i}", () => BuySlot(slot), clickSound:false);
                var root = button.transform;
                shopViews[i] = new ShopCardView
                {
                    Frame = button.GetComponent<UnityEngine.UI.Image>(),
                    Portrait = UiPrefab.Get<RectTransform>(root, "OfferPortrait"),
                    Name = UiPrefab.Get<UnityEngine.UI.Text>(root, "PokemonName"),
                    PriceBadge = UiPrefab.Get<UnityEngine.UI.Image>(root, "PriceBadge"),
                    Price = UiPrefab.Get<UnityEngine.UI.Text>(root, "PriceBadge/Price"),
                    TraitBadge = UiPrefab.Get<UnityEngine.UI.Image>(root, "SynergyBadge"),
                    Types = UiPrefab.Get<UnityEngine.UI.Text>(root, "SynergyBadge/Types"),
                    PurchaseEffect = UiPrefab.Get<UnityEngine.UI.Image>(root, "PurchaseEffect")
                };

                // Keep the sweep behind the portrait, labels and price.
                shopViews[i].PurchaseEffect.transform.SetAsFirstSibling();

                for (int row = 0; row < shopViews[i].TraitNames.Length; row++)
                {
                    string path = $"SynergyBadge/TraitRow_{row}";
                    shopViews[i].TraitIcons[row] = UiPrefab.Get<UnityEngine.UI.Image>(root, path + "/Icon");
                    shopViews[i].TraitNames[row] = UiPrefab.Get<UnityEngine.UI.Text>(root, path + "/Name");
                    shopViews[i].TraitGlyphs[row] = UiPrefab.Get<UnityEngine.UI.Text>(root, path + "/Glyph");
                }

                var hover = button.gameObject.AddComponent<UnitHoverTarget>();
                hover.View = this;
                hover.ShopSlot = slot;
            }
        }
        private void BindShopOddsAndEconomyTooltips(Transform level, Transform gold)
        {
            // Keep the right edge just before the bench, with room for 100% in every cell.
            const float width = 60;
            const float panelWidth = ShopCostCount * width + 10;
            shopOddsPanel = HudImage("CostOdds", level, new Vector2(panelWidth, 28),
                new Vector2(105 - panelWidth / 2, 42), ShopInk).rectTransform;
            HudImage("Rim", shopOddsPanel, new Vector2(panelWidth - 4, 24), Vector2.zero, new Color32(97, 157, 211, 255));
            HudImage("Inset", shopOddsPanel, new Vector2(panelWidth - 6, 22), Vector2.zero, new Color32(13, 36, 75, 255));
            float left = -ShopCostCount * width / 2;
            for (int i = 0; i < costPercentages.Length; i++)
            {
                if (i > 0) HudImage("Separator", shopOddsPanel, new Vector2(1, 14), new Vector2(left, 0), new Color32(68, 94, 136, 255));
                costBalls[i] = HudImage("Cost" + (i+1), shopOddsPanel, new Vector2(20, 20),
                    new Vector2(left + 11, 0), Color.white);
                var percent = Label("Odds" + (i+1), shopOddsPanel, "", 13,
                    new Vector2(width - 20, 22), new Vector2(left + 10 + width / 2, 0));
                percent.fontStyle = FontStyle.Bold;
                costPercentages[i] = percent;
                left += width;
            }
            var refundSize = new Vector2(108, 17);
            var refund = HudImage("PlannedRefundBadge", level, refundSize, new Vector2(205, 31),
                new Color(.06f, .11f, .22f, .95f));
            refund.raycastTarget = false;
            var refundLabel = Label("Text", refund.transform, "3G 환급 가능", 11, refundSize, Vector2.zero);
            refundLabel.color = new Color32(255, 222, 108, 255);
            refundLabel.fontStyle = FontStyle.Bold;
            refundLabel.raycastTarget = false;
            plannedRefundBadge = refund.rectTransform;
            plannedRefundBadge.gameObject.SetActive(false);

            var rules = shopEconomyRules;
            string streakText = "연승·연패 추가 골드\n"
                + $"0–{rules.FirstStreakThreshold - 1}회  +0G\n"
                + $"{rules.FirstStreakThreshold}–{rules.SecondStreakThreshold - 1}회  +{rules.FirstStreakBonus}G\n"
                + $"{rules.SecondStreakThreshold}–{rules.ThirdStreakThreshold - 1}회  +{rules.SecondStreakBonus}G\n"
                + $"{rules.ThirdStreakThreshold}회 이상  +{rules.ThirdStreakBonus}G";
            streakTooltip = BindShopEconomyTooltip(gold, economyStreak, "StreakTooltip", streakText);

            string interestText = $"이자\n보유 골드 {rules.GoldPerInterest}G당 +1G\n최대 +{rules.MaxInterest}G";
            interestTooltip = BindShopEconomyTooltip(gold, economyInterest, "InterestTooltip", interestText);
        }

        private RectTransform BindShopEconomyTooltip(Transform parent, UnityEngine.UI.Text source, string name, string text)
        {
            var position = new Vector2(source.rectTransform.anchoredPosition.x, 76);
            var backdrop = HudImage(name, parent, new Vector2(214, 103), position,
                new Color(.06f, .11f, .22f, .98f));
            var tooltip = backdrop.rectTransform;
            var tooltipCanvas = tooltip.gameObject.AddComponent<Canvas>();
            ConfigureMatchSorting(tooltipCanvas, MatchUiLayer.Tooltip);
            var label = Label("Bonuses", tooltip, text, 13, new Vector2(198, 95), Vector2.zero);
            label.font = itemFont;
            tooltip.gameObject.SetActive(false);

            source.raycastTarget = true;
            var events = source.gameObject.AddComponent<UnityEngine.EventSystems.EventTrigger>();
            AddSynergyRowEvent(events, UnityEngine.EventSystems.EventTriggerType.PointerEnter,
                _ => tooltip.gameObject.SetActive(ShopExpanded));
            AddSynergyRowEvent(events, UnityEngine.EventSystems.EventTriggerType.PointerExit,
                _ => tooltip.gameObject.SetActive(false));
            return tooltip;
        }

        private void RenderShopOdds(int level, ShopRules rules)
        {
            bool expanded = ShopExpanded;
            shopOddsPanel.gameObject.SetActive(expanded);
            if (!expanded)
            {
                streakTooltip.gameObject.SetActive(false);
                interestTooltip.gameObject.SetActive(false);
            }
            if (level == displayedOddsLevel && ReferenceEquals(rules, displayedOddsRules)) return;

            var odds = rules.ForLevel(Mathf.Clamp(level, 1, rules.MaxLevel));
            for (int i = 0; i < costPercentages.Length; i++)
            {
                // The shared icon catalog is bound after the shop during UI construction.
                costBalls[i].sprite = synergyPanelIcons.FindCostBallIcon(i + 1);
                costBalls[i].color = odds[i] == 0 ? new Color(1, 1, 1, .48f) : Color.white;
                costPercentages[i].text = odds[i] + "%";
                costPercentages[i].color = odds[i] == 0 ? new Color32(146,166,194,255) : Color.white;
            }
            displayedOddsLevel = level;
            displayedOddsRules = rules;
        }

        private UnityEngine.UI.Text rerollCost;
        private UnityEngine.UI.Outline freeBorder;
        private RectTransform rerollIcon;
        private Vector2 normalIconSize, normalIconPosition;
        private Color normalCostColor, normalRerollColor;
        private int normalCostSize;
        private float freeSince;
        private bool showingFree;

        private void RenderFreeReroll(int count, int cost)
        {
            if (rerollCost == null)
            {
                rerollCost = rerollButton.GetComponentInChildren<UnityEngine.UI.Text>(true);
                normalCostColor = rerollCost.color;
                normalRerollColor = rerollButton.image.color;
                normalCostSize = rerollCost.fontSize;
                rerollIcon = rerollButton.transform.Find("RerollIcon") as RectTransform;
                if (rerollIcon != null)
                {
                    normalIconSize = rerollIcon.sizeDelta;
                    normalIconPosition = rerollIcon.anchoredPosition;
                }
                freeBorder = rerollButton.gameObject.AddComponent<UnityEngine.UI.Outline>();
                freeBorder.effectDistance = new Vector2(2,-2);
            }
            if (count > 0 && !showingFree) freeSince = Time.unscaledTime;
            showingFree = count > 0;
            freeBorder.enabled = showingFree;
            rerollCost.text = count > 1 ? $"무료 ×{count}" : showingFree ? "무료" : $"{cost}G";
            rerollCost.fontSize = count > 1 ? 12 : showingFree ? 17 : normalCostSize;
            rerollButton.image.color = showingFree ? new Color32(255,204,65,255) : normalRerollColor;
            rerollCost.color = showingFree ? new Color32(64,29,4,255) : normalCostColor;
            if (rerollIcon != null)
            {
                rerollIcon.anchoredPosition = normalIconPosition + (count > 1 ? Vector2.left * 5 : Vector2.zero);
                if (!showingFree) rerollIcon.sizeDelta = normalIconSize;
            }
            TickFreeReroll();
        }

        private void TickFreeReroll()
        {
            if (!showingFree || freeBorder == null || !freeBorder.isActiveAndEnabled) return;
            float age = Time.unscaledTime - freeSince;
            freeBorder.effectColor = new Color(1,.79f,.12f,.8f + .2f * Mathf.Cos(age * 4));
            if (rerollIcon != null)
                rerollIcon.sizeDelta = Vector2.one * (20 + 4 * Mathf.Sin(Mathf.Min(age,.4f) * Mathf.PI / .4f));
        }

        private void RenderShopToolbar(int gold, int level, int xp, int wins, int losses, bool locked, int freeRerolls,
            LevelRules levels, ShopRules shopRules, bool plannedRefund)
        {
            bool max = level >= levels.MaxLevel;
            int required = max ? 0 : levels.XPToNextLevel(level);
            ShopXPProgress = max ? 1 : Mathf.Clamp01(xp / (float)required);
            economyLevel.text = $"Lv. {level}";
            RenderShopOdds(level, shopRules);
            plannedRefundBadge.gameObject.SetActive(ShopExpanded && plannedRefund);
            economyXPText.text = max ? "XP MAX" : $"{xp} / {required} XP";
            int filled = Mathf.FloorToInt(ShopXPProgress * shopXpSegments.Length);
            for (int i = 0; i < shopXpSegments.Length; i++)
                shopXpSegments[i].sprite = i < filled ? shopXpFilled : shopXpEmpty;
            economyGold.text = $"{gold} G";
            bool wealth = IsOnlineMatch ? onlineService?.LocalMatchState?.perks?.selected?.Contains(TacticalPerks.Wealth) == true
                : Player.Perks.Has(TacticalPerks.Wealth);
            int cap = shopEconomyRules.MaxInterest + (wealth ? 2 : 0);
            int interest = Math.Min(gold / shopEconomyRules.GoldPerInterest, cap);
            interestTooltip.GetComponentInChildren<UnityEngine.UI.Text>(true).text =
                $"이자\n보유 골드 {shopEconomyRules.GoldPerInterest}G당 +1G\n최대 +{cap}G";
            economyInterest.text = $"+{interest}";
            economyStreak.text = wins > 0 ? $"{wins}연승" : losses > 0 ? $"{losses}연패" : "–";
            economyDelta.text = Time.unscaledTime < economyMessageUntil ? economyMessage : "";
            economyDelta.color = economyMessage.StartsWith("-") ? new Color32(255, 168, 117, 255) : new Color32(108, 255, 187, 255);
            ButtonText(xpButton, max ? "XP 최대" : $"XP 구매\n{levels.PurchaseGoldCost}G");
            RenderFreeReroll(freeRerolls, shopRules.RerollGoldCost);
            ButtonText(lockButton, "");
            lockButton.GetComponent<UnityEngine.UI.Image>().color = locked
                ? new Color32(110, 110, 110, 255) : Color.white;
            shopLockIcon.rectTransform.anchoredPosition = Vector2.zero;
            shopLockIcon.color = shopLockedIcon.color = Color.white;
            shopLockIcon.enabled = !locked;
            shopLockedIcon.enabled = locked;
            shopToggleIcon.rectTransform.localRotation = Quaternion.Euler(0, 0, ShopExpanded ? 0 : 180);
            foreach (var button in new[] { xpButton, rerollButton, lockButton })
                button.gameObject.SetActive(ShopExpanded);
        }

        private void RenderShopPortrait(int slot, string species)
        {
            if (string.IsNullOrEmpty(species))
            {
                if (shopSprites.TryGetValue(slot, out var empty)) empty.gameObject.SetActive(false);
                return;
            }
            if (!shopSprites.TryGetValue(slot, out var sprite) || sprite == null)
                shopSprites[slot] = sprite = AddSprite(shopViews[slot].Portrait, species);
            sprite.gameObject.SetActive(true);
            if (sprite.PokemonId != species) sprite.Initialize(species);
            sprite.ShowIdle(Time.unscaledTimeAsDouble);
        }

        private void RenderShopCardTraits(ShopCardView card, PokemonDefinition definition)
        {
            string family = SynergyTraits.Family(definition.Id);
            var traits = definition.TraitIds.Select(id => (key: id, name: TraitName(id), unique: -1))
                .Concat(UniqueSynergies.Select((data, index) => (data, index))
                    .Where(entry => entry.data.species.Any(id => SynergyTraits.Family(id) == family))
                    .Select(entry => (key: "unique-" + entry.index, name: entry.data.name, unique: entry.index)))
                .ToArray();
            card.Types.text = string.Join(" / ", traits.Select(trait => trait.name));
            card.TraitBadge.enabled = false;
            for (int row = 0; row < card.TraitNames.Length; row++)
            {
                bool present = row < traits.Length;
                card.TraitNames[row].transform.parent.gameObject.SetActive(present);
                if (!present) continue;
                var trait = traits[row];
                card.TraitNames[row].text = trait.name;
                var icon = card.TraitIcons[row];
                icon.sprite = synergyPanelIcons?.Find(trait.key);
                icon.enabled = icon.sprite != null;
                card.TraitGlyphs[row].gameObject.SetActive(!icon.enabled);
                card.TraitGlyphs[row].text = SynergyMark(trait.key, trait.name);
            }
        }

        private void ApplyShopCardArt(int slot, int cost)
        {
            var card = shopViews[slot];
            bool hasOffer = cost > 0;
            card.Frame.sprite = hasOffer ? shopCostFrames[Mathf.Clamp(cost, 1, 5) - 1] : shopEmptyFrame;
            card.Frame.type = hasOffer ? UnityEngine.UI.Image.Type.Sliced : UnityEngine.UI.Image.Type.Simple;
            card.BaseColor = !hasOffer || shopCards[slot].interactable ? Color.white : new Color(.81f, .85f, .9f);
            UpdateUpgradeColor(card, Time.unscaledTime);
            card.PriceBadge.gameObject.SetActive(hasOffer);
            card.TraitBadge.gameObject.SetActive(hasOffer);
        }

        private void ShowEconomyChange(string message) {
            economyMessage=message;economyMessageUntil=Time.unscaledTime+2;EconomyFeedbackCount++;
        }
        internal static string ShopPurchasePrice(int price, int quantity) =>
            quantity > 1 ? $"{quantity}장 · {price}G" : $"{price}G";

        private void SetShopPurchaseEffect(ShopCardView card, bool owned, UnitRank projectedRank, string offerId, long version)
        {
            bool gold = projectedRank == UnitRank.Three;
            bool upgrade = gold || projectedRank == UnitRank.Two;
            if (upgrade && (card.PreviewRank != projectedRank || card.OfferId != offerId || card.OfferVersion != version))
                card.FlashStart = Time.unscaledTime;
            card.PreviewRank = projectedRank;
            card.OfferId = offerId;
            card.OfferVersion = version;
            card.PurchaseFrames = projectedRank == UnitRank.Three ? shopPurchaseEffects?.UpgradeThree
                : projectedRank == UnitRank.Two ? shopPurchaseEffects?.UpgradeTwo
                : owned ? shopPurchaseEffects?.Owned : null;
            card.PurchaseEffect.enabled = card.PurchaseFrames != null && card.PurchaseFrames.Length > 0;
            if (!card.PurchaseEffect.enabled) return;
            // Upgrade sheets are authored at one pixel per canvas unit, including glow padding.
            card.PurchaseEffect.rectTransform.sizeDelta = projectedRank == UnitRank.Two || projectedRank == UnitRank.Three
                ? card.PurchaseFrames[0].rect.size
                : new Vector2(197, 124);
            AnimateShopPurchaseEffect(card, Time.unscaledTime);
        }

        private static void UpdateUpgradeColor(ShopCardView card, float now)
        {
            bool gold = card.PreviewRank == UnitRank.Three;
            if (!gold && card.PreviewRank != UnitRank.Two)
            {
                card.Frame.color = card.BaseColor;
                return;
            }
            // Tint the sliced artwork itself so the flash follows the clipped corners.
            float flash = 1f - Mathf.Clamp01((now - card.FlashStart - .08f) / .24f);
            Color tint = gold ? new Color32(255, 241, 197, 255) : new Color32(208, 239, 255, 255);
            Color peak = gold ? new Color32(255, 215, 75, 255) : new Color32(92, 224, 255, 255);
            card.Frame.color = card.BaseColor * Color.Lerp(tint, peak, flash);
        }

        private static void AnimateShopPurchaseEffect(ShopCardView card, float now)
        {
            UpdateUpgradeColor(card, now);
            float elapsed = card.PreviewRank == UnitRank.One ? now : Mathf.Max(0f, now - card.FlashStart);
            int frame = Mathf.FloorToInt(elapsed * ShopPurchaseFramesPerSecond) % card.PurchaseFrames.Length;
            card.PurchaseEffect.sprite = card.PurchaseFrames[frame];
        }
        private void RenderShopEconomyUI() {
            if(economyGold==null)return;
            if(!ReferenceEquals(economyMatch,Match)) {
                economyMatch=Match;economyPreviousGold=Player.Gold;
                shownIncomeRound=Player.LastEconomyRound;shownXPRound=Player.LastAutomaticXPRound;
                economyMessage="";economyMessageUntil=0;EconomyFeedbackCount=0;
                foreach(var c in shopViews)c.PurchasedSlot=null;
            }
            var result=RoundLoop.LastResult;
            bool income=result!=null&&result.Income.TryGetValue("p1",out _)&&result.Round>shownIncomeRound;
            bool xp=result!=null&&result.XP.TryGetValue("p1",out _)&&result.Round>shownXPRound;
            if(income||xp) {
                string text="";
                if(income){text="+"+result.Income["p1"].TotalIncome+"G";shownIncomeRound=result.Round;}
                if(xp){text+=(text.Length>0?" · ":"")+"+"+result.XP["p1"].XPGranted+"XP";shownXPRound=result.Round;}
                ShowEconomyChange(text);
            } else if(Player.Gold!=economyPreviousGold) {
                int delta=Player.Gold-economyPreviousGold;ShowEconomyChange((delta>0?"+":"")+delta+"G");
            }
            economyPreviousGold=Player.Gold;
            RenderShopToolbar(Player.Gold, Player.Level, Player.XP, Player.WinStreak, Player.LoseStreak,
                Player.Shop.IsLocked, Player.Perks.RoundRerolls + Player.Perks.StoredRerolls + (SynergyProgress.IsFreeRerollAvailable(Player.Synergy.FreeRerollRound, Match.RoundNumber) ? 1 : 0), commands.LevelRules, commands.ShopRules, Player.Perks.PlannedRefund);
            for(int i=0;i<shopCards.Length;i++) {
                var c=shopViews[i];var offer=Player.Shop.Slots[i];
                if(offer.IsEmpty) {
                    c.Name.text="";c.Price.text=c.Types.text="";
                    ApplyShopCardArt(i, 0);continue;
                }
                c.PurchasedSlot=null;var d=catalog.Get(offer.DefinitionId);
                c.Name.text=PokeChess.Content.GameContent.DisplayName(d.Id) ?? d.DisplayName;c.Price.text=ShopPurchasePrice(c.PurchasePrice, c.PurchaseQuantity);RenderShopCardTraits(c, d);
                ApplyShopCardArt(i, offer.Cost);
            }
        }
    }
}
