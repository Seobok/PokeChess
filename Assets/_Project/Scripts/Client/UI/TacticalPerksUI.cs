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
        private bool perksExpanded;
        private string lastPerkOfferKey;
        private int refitMaterialIndex;
        private UnityEngine.UI.Button refitPrevious, refitNext;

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
                var badge = Rect("CategoryBadge", button.transform, new Vector2(160, 24), new Vector2(0, 100));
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
                StylePerkButton(select, true); ButtonText(select, "선택");
                perkSelectButtons[i] = select;
                BindPerkHover(button.gameObject, index);
                BindPerkHover(select.gameObject, index);
            }
            perksOwned = Label("Owned", perksPanel, "", 13, new Vector2(850, 24), new Vector2(0, -144));
            perksOwned.color = new Color(.84f, .90f, .98f);
            perksHint = Label("Hint", perksPanel, "", 12, new Vector2(850, 24), new Vector2(0, -167));
            perksHint.color = new Color(.72f, .82f, .94f);
            refitPerkButton = ActionButton("능력치 재료 재정비", new Vector2(218, 26), new Vector2(0, -187), RefitDisplayedPerkItem);
            refitPerkButton.transform.SetParent(perksPanel, false); StylePerkButton(refitPerkButton, true);
            refitPrevious = ActionButton("이전 재료", new Vector2(86, 26), new Vector2(-166, -187), () => refitMaterialIndex--);
            refitPrevious.transform.SetParent(perksPanel, false); StylePerkButton(refitPrevious);
            refitNext = ActionButton("다음 재료", new Vector2(86, 26), new Vector2(166, -187), () => refitMaterialIndex++);
            refitNext.transform.SetParent(perksPanel, false); StylePerkButton(refitNext);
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

        private static string PerkCategory(string id)
        {
            switch (id)
            {
                case TacticalPerks.Partners: case TacticalPerks.Exiles: case TacticalPerks.Backup: return "배치 특전";
                case TacticalPerks.Regular: case TacticalPerks.Celebration: return "경제 특전";
                case TacticalPerks.Supply: case TacticalPerks.Refit: return "장비 특전";
                case TacticalPerks.Evolution: case TacticalPerks.Patience: return "진화 특전";
                default: return "계열 특전";
            }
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
            string text;
            switch (id)
            {
                case TacticalPerks.Partners: text = "전투 시작 시 서로에게만 인접한\n아군 두 마리\n\n공격속도 +10%\n방어·특수방어 +10"; break;
                case TacticalPerks.Exiles: text = "전투 시작 시 인접 아군이 없으면\n\n최대 HP 15% 보호막\n지속 8초"; break;
                case TacticalPerks.Backup: text = "전투 시작 시 후방 두 줄에\n아군 4마리 이상 배치\n\n아군 전체 공격속도 +10%"; break;
                case TacticalPerks.Regular: text = "선택 즉시 및 PvP 준비마다\n무료 리롤 1회\n\n미사용분은 다음 준비에 소멸"; break;
                case TacticalPerks.Celebration: text = "선택 이후 레벨업할 때마다\n무료 리롤 2회\n\n총 8회까지 지급 · 미사용분 보관"; break;
                case TacticalPerks.Supply: text = "능력치 재료 1개 획득\n\nPvP 시작 시 보관함이 비어 있으면\n전투 종료 후 XP +2"; break;
                case TacticalPerks.Refit: text = "능력치 재료 1개 획득\n\n준비마다 보관함 재료 1개를\n다른 능력치 재료로 변경\n변함없는돌·완성품 제외"; break;
                case TacticalPerks.Evolution: text = "선택 후 EP로 진화한 개체\n\n다음 PvP: 시작 마나 +15\n최대 HP 10% 보호막 · 6초\n전투 중 진화는 다음 PvP 적용"; break;
                case TacticalPerks.Patience: text = "진화 가능한 기본형 아군\n\n최대 HP +15% · 공격력 +10%\n주문력 +10\n진화하면 효과 종료"; break;
                case TacticalPerks.Shelter: text = "전투 시작 시 바위에 인접한 아군\n\n처음 HP 40% 이하가 되면\n최대 HP 12% 보호막 · 4초\n대지 활성화 시 적용"; break;
                case TacticalPerks.Research: text = "서로 다른 일반 적 4마리 이상 오염\n\nPvP 종료 후 표본 +2\n맹독 활성화 · 소환수 제외"; break;
                case TacticalPerks.Comeback: text = "역경 투지 정산 후 다음 PvP\n\n아군 전체 최대 HP 12% 보호막\n지속 6초 · 역경 활성화 필요"; break;
                default: text = TacticalPerks.Get(id).Description; break;
            }
            return Regex.Replace(text, @"[+]?\d+(?:%|회|초|개|마리)?", "<color=#0068AC><b>$0</b></color>");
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
            bool visible = !eliminated && phase != MatchPhase.Finished && displayedPerks != null;
            perksToggle.gameObject.SetActive(visible&&boardObjectDock==null);
            if (!visible) { perksPanel.gameObject.SetActive(false); perksShade.gameObject.SetActive(false); return; }
            var offers = displayedPerks.offers ?? Array.Empty<string>();
            var selected = displayedPerks.selected ?? Array.Empty<string>();
            string key = (IsOnlineMatch ? owner.matchId : Match.MatchId) + ":" + displayedPerks.selectionRound + ":" + string.Join(",", offers);
            if (offers.Length > 0 && key != lastPerkOfferKey) { hoveredPerk = -1; perksExpanded = true; CancelDrag("전술 특전을 선택하세요."); }
            lastPerkOfferKey = key;
            bool open = perksExpanded && phase != MatchPhase.SharedDraft;
            perksPanel.gameObject.SetActive(open); perksShade.gameObject.SetActive(open);
            ButtonText(perksToggle, offers.Length > 0 ? "특전 선택!" : $"전술 특전 {selected.Length}/3");
            if (!perksPanel.gameObject.activeSelf) return;
            perksShade.SetAsLastSibling(); perksPanel.SetAsLastSibling();
            
            perksTimerFrame.gameObject.SetActive(offers.Length > 0);
            double remaining = IsOnlineMatch ? onlineService.PhaseRemainingSeconds : RoundFlow?.RemainingSeconds ?? 0;
            int seconds = (int)Math.Max(0, Math.Ceiling(remaining));
            perksTimer.text = $"{seconds / 60:00}:{seconds % 60:00}";
            perksTimer.color = seconds <= 5 ? new Color(.78f, .13f, .17f) : ShopInk;
            perksTimerFill.fillAmount = HudTimerProgress;
            perksTimerFill.color = seconds <= 5 ? new Color(1, .63f, .55f) : Color.white;
            perksTitle.text = offers.Length > 0 ? $"전술 특전 선택   {selected.Length + 1} / 3" : "보유 전술 특전";
            perksHelp.text = offers.Length > 0 ? "이번 경기의 전략이 될 특전 하나를 선택하세요." : "";
            var cards = offers.Length > 0 ? offers : selected;
            for (int i = 0; i < 3; i++)
            {
                perkChoices[i].gameObject.SetActive(i < cards.Length);
                if (i >= cards.Length) continue;
                var definition = TacticalPerks.Get(cards[i]);
                perkChoiceTitles[i].text = definition.Name;
                perkChoiceDescriptions[i].text = PerkCardDescription(definition.Id);
                perkCategories[i].text = PerkCategory(definition.Id);
                perkIcons[i].sprite = PerkIcon(definition.Id);
                ((RectTransform)perkChoices[i].transform).anchoredPosition = new Vector2((i - (cards.Length - 1) * .5f) * 288, 0);
                bool choosing = offers.Length > 0 && phase == MatchPhase.Preparation;
                perkChoices[i].interactable = choosing;
                perkSelectButtons[i].interactable = choosing;
                ButtonText(perkSelectButtons[i], choosing ? "선택" : "적용 중");
                bool hovered = choosing && hoveredPerk == i;
                var style = PerkStyle(i);
                perkCardFrames[i].SetColors(hovered ? Color.Lerp(style.BorderColor, Color.white, .2f) : style.BorderColor,
                    hovered ? style.HoverSurfaceColor : style.SurfaceColor);
                perkCardBadges[i].SetColors(style.BorderColor, style.BadgeColor);
                perkCategories[i].color = style.BadgeTextColor;
                perkSelectButtons[i].image.color = hovered ? new Color(.53f, .77f, 1) : choosing ? new Color(.78f, .90f, 1) : Color.white;
                var selectColors = perkSelectButtons[i].colors;
                selectColors.disabledColor = Color.white;
                perkSelectButtons[i].colors = selectColors;
            }
            perksOwned.text = "";
            perksHint.text = offers.Length > 0 ? "준비 시간이 끝나면 첫 번째 특전이 자동 선택됩니다."
                : "";
            bool refit = selected.Contains(TacticalPerks.Refit);
            refitPerkButton.gameObject.SetActive(refit);
            var inventory = IsOnlineMatch ? owner.inventory : Player.ItemInventory.ToArray();
            var materials = inventory.Where(TacticalPerksUIComponent).ToArray();
            bool hasMaterial = materials.Length > 0;
            if (hasMaterial) refitMaterialIndex = ((refitMaterialIndex % materials.Length) + materials.Length) % materials.Length;
            refitPrevious.gameObject.SetActive(refit); refitNext.gameObject.SetActive(refit);
            refitPrevious.interactable = refitNext.interactable = hasMaterial && materials.Length > 1;
            refitPerkButton.interactable = refit && phase == MatchPhase.Preparation && displayedPerks.refitRound != round && hasMaterial;
            ButtonText(refitPerkButton, displayedPerks.refitRound == round ? "이번 준비 재정비 완료" : hasMaterial ? ItemCatalog.DisplayName(materials[refitMaterialIndex]) + " 재정비" : "재정비할 재료 없음");
        }
        private static bool TacticalPerksUIComponent(string id) => new[] { "x-attack", "x-defense", "x-special", "x-sp-def", "x-speed", "dire-hit", "guard-spec", "pp-ether" }.Contains(ItemCatalog.DefinitionId(id));
        private void ChooseDisplayedPerk(int index)
        {
            if (displayedPerks == null || index >= displayedPerks.offers.Length) return;
            string id = displayedPerks.offers[index];
            if (IsOnlineMatch)
                SendOnlineCommand(MatchCommandKind.ChooseTacticalPerk, c => { c.itemId = id; c.itemRevision = displayedPerks.revision; });
            else
            {
                var result = new MatchCommandExecutor(Match, catalog, Player.PlayerId).ChooseTacticalPerk(id, displayedPerks.revision);
                Feedback(result.Message); Render();
            }
            perksExpanded = false;
        }
        private void RefitDisplayedPerkItem()
        {
            var owner = IsOnlineMatch ? onlineService.LocalMatchState : null;
            var inventory = IsOnlineMatch ? owner.inventory : Player.ItemInventory.ToArray();
            var materials = inventory.Where(TacticalPerksUIComponent).ToArray();
            string item = materials.Length == 0 ? null : materials[((refitMaterialIndex % materials.Length) + materials.Length) % materials.Length];
            if (item == null) return;
            long revision = IsOnlineMatch ? owner.itemRevision : Player.ItemRevision;
            if (IsOnlineMatch) SendOnlineCommand(MatchCommandKind.RefitTacticalItem, c => { c.itemId = item; c.itemRevision = revision; });
            else { Feedback(new MatchCommandExecutor(Match, catalog, Player.PlayerId).RefitTacticalItem(item, revision).Message); Render(); }
        }
    }
}
