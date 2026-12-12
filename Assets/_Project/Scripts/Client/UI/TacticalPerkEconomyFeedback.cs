using UnityEngine;
using PokeChess.Core.Match;

namespace PokeChess.Client.UI
{
    public sealed partial class PlacementSandboxView
    {
        private sealed class PerkGrantToast
        {
            public UnityEngine.UI.Text Label;
            public CanvasGroup Group;
            public int Amount;
            public float Started;
        }

        private object perkGrantOwner;
        private int seenPerkRerolls, seenShopPlanGold, seenAllowanceGold, seenTrainingXP, seenRefundGold, seenRefitRound;
        private int seenResearchSamples, seenSupplyGrants;
        private string supplyArrivalItem;
        private UnityEngine.UI.Image supplyArrival;
        private readonly PerkGrantToast perkResearchToast = new PerkGrantToast();
        private readonly PerkGrantToast perkSupplyToast = new PerkGrantToast();
        private readonly PerkGrantToast perkRefundToast = new PerkGrantToast();
        private UnityEngine.UI.Image refitEffect, refitEffectIcon;
        private Sprite refitOldSprite, refitNewSprite;
        private string refitEffectItem;
        private float refitEffectStarted;
        private readonly PerkGrantToast perkRerollToast = new PerkGrantToast();
        private readonly PerkGrantToast perkGoldToast = new PerkGrantToast();

        private readonly PerkGrantToast perkAllowanceToast = new PerkGrantToast();
        private readonly PerkGrantToast perkTrainingToast = new PerkGrantToast();

        private void LateUpdate()
        {
            if (Match == null || rerollButton == null || economyGold == null || economyXPText == null) return;
            var owner = IsOnlineMatch ? onlineService?.LocalMatchState : null;
            if (IsOnlineMatch && owner?.perks == null) return;
            if (!IsOnlineMatch && Player == null) return;
            object key = IsOnlineMatch ? (object)(owner.matchId, owner.playerId) : Match;
            int rerolls = IsOnlineMatch ? owner.perks.freeRerollsGranted : Player.Perks.FreeRerollsGranted;
            int gold = IsOnlineMatch ? owner.perks.shopPlanGoldGranted : Player.Perks.ShopPlanGoldGranted;
            int allowance = IsOnlineMatch ? owner.perks.allowanceGoldGranted : Player.Perks.AllowanceGoldGranted;
            int training = IsOnlineMatch ? owner.perks.trainingXPGranted : Player.Perks.TrainingXPGranted;
            int refund = IsOnlineMatch ? owner.perks.plannedRefundGoldGranted : Player.Perks.PlannedRefundGoldGranted;
            int refitRound = IsOnlineMatch ? owner.perks.refitRound : Player.Perks.RefitRound;
            int samples = IsOnlineMatch ? owner.perks.researchSamplesGranted : Player.Perks.ResearchSamplesGranted;
            var supplies = IsOnlineMatch ? (System.Collections.Generic.IReadOnlyList<string>)owner.perks.supplyGrants : Player.Perks.SupplyGrants;
            int supplyCount = supplies?.Count ?? 0;
            if (!Equals(perkGrantOwner, key) || rerolls < seenPerkRerolls || gold < seenShopPlanGold ||
                allowance < seenAllowanceGold || training < seenTrainingXP || refund < seenRefundGold ||
                refitRound < seenRefitRound || samples < seenResearchSamples || supplyCount < seenSupplyGrants)
            {
                perkGrantOwner = key;
                seenPerkRerolls = rerolls;
                seenShopPlanGold = gold;
                HidePerkGrant(perkRerollToast);
                HidePerkGrant(perkGoldToast);
                seenAllowanceGold = allowance;
                seenTrainingXP = training;
                HidePerkGrant(perkAllowanceToast);
                HidePerkGrant(perkTrainingToast);
                seenRefundGold = refund;
                seenRefitRound = refitRound;
                HidePerkGrant(perkRefundToast);
                HideRefitEffect();
                seenResearchSamples = samples;
                seenSupplyGrants = supplyCount;
                HidePerkGrant(perkResearchToast);
                HidePerkGrant(perkSupplyToast);
                if (supplyArrival != null) supplyArrival.gameObject.SetActive(false);
                return;
            }

            var rerollAnchor = (RectTransform)rerollButton.transform;
            if (rerolls > seenPerkRerolls)
                ShowPerkGrant(perkRerollToast, "PerkFreeRerollGrant", "무료 리롤", rerolls - seenPerkRerolls,
                    new Color32(151, 242, 255, 255));
            if (gold > seenShopPlanGold)
                ShowPerkGrant(perkGoldToast, "PerkShopPlanGoldGrant", "골드", gold - seenShopPlanGold,
                    new Color32(255, 222, 108, 255));
            if (allowance > seenAllowanceGold)
                ShowPerkGrant(perkAllowanceToast, "PerkAllowanceGoldGrant", "골드", allowance - seenAllowanceGold,
                    new Color32(255, 222, 108, 255));
            if (training > seenTrainingXP)
                ShowPerkGrant(perkTrainingToast, "PerkTrainingXPGrant", "XP", training - seenTrainingXP,
                    new Color32(174, 209, 255, 255));

            if (refund > seenRefundGold)
                ShowPerkGrant(perkRefundToast, "PerkPlannedRefundGrant", "환급", refund - seenRefundGold,
                    new Color32(255, 222, 108, 255));
            if (refitRound > seenRefitRound)
                BeginRefitEffect(IsOnlineMatch ? owner.perks.refitFromItem : Player.Perks.RefitFromItem,
                    IsOnlineMatch ? owner.perks.refitToItem : Player.Perks.RefitToItem);

            if (samples > seenResearchSamples)
                ShowPerkGrant(perkResearchToast, "PerkResearchSampleGrant", "표본", samples - seenResearchSamples,
                    new Color32(211, 166, 255, 255));
            if (supplyCount > seenSupplyGrants)
            {
                supplyArrivalItem = supplies[supplyCount - 1];
                ShowPerkGrant(perkSupplyToast, "PerkSupplyItemGrant", "보급 재료", supplyCount - seenSupplyGrants,
                    new Color32(151, 242, 255, 255));
            }

            seenResearchSamples = samples;
            seenSupplyGrants = supplyCount;
            seenRefundGold = refund;
            seenRefitRound = refitRound;
            seenPerkRerolls = rerolls;
            seenShopPlanGold = gold;
            seenAllowanceGold = allowance;
            seenTrainingXP = training;
            PositionPerkGrant(perkRerollToast, rerollAnchor, new Vector2(0, 33));
            PositionPerkGrant(perkGoldToast, economyGold.rectTransform, new Vector2(65, 21));
            float allowanceHeight = perkGoldToast.Group != null && perkGoldToast.Group.gameObject.activeSelf ? 52 : 21;
            PositionPerkGrant(perkAllowanceToast, economyGold.rectTransform, new Vector2(65, allowanceHeight));
            float refundHeight = perkAllowanceToast.Group != null && perkAllowanceToast.Group.gameObject.activeSelf
                ? allowanceHeight + 31 : allowanceHeight;
            PositionPerkGrant(perkRefundToast, economyGold.rectTransform, new Vector2(65, refundHeight));
            PositionPerkGrant(perkTrainingToast, economyXPText.rectTransform, new Vector2(0, 28));
            bool viewingOwnBoard = IsOnlineMatch
                ? onlineService.WatchingPlayerId == owner.playerId
                : localViewedPlayerId == Player.PlayerId;
            bool showSampleRow = viewingOwnBoard && venomStack.gameObject.activeInHierarchy;
            PositionPerkGrant(perkResearchToast, showSampleRow ? venomStack : economyXPText.rectTransform,
                showSampleRow ? new Vector2(79, 0) : new Vector2(0, 90));
            UpdateSupplyArrival();
            UpdateRefitEffect();
        }

        private void UpdateSupplyArrival()
        {
            if (perkSupplyToast.Group == null || !perkSupplyToast.Group.gameObject.activeSelf)
            {
                if (supplyArrival != null) supplyArrival.gameObject.SetActive(false);
                return;
            }

            int index = System.Array.IndexOf(visibleInventory, supplyArrivalItem);
            int slot = 1 + index - inventoryPage * ToolsPerPage;
            bool inventoryVisible = itemInventoryPanel.gameObject.activeInHierarchy;
            RectTransform slotAnchor = inventoryVisible && index >= 0 && slot > 0 && slot < inventoryChoices.Length
                ? (RectTransform)inventoryChoices[slot].transform : null;
            var anchor = slotAnchor ?? (inventoryVisible ? inventoryPageText.rectTransform : economyXPText.rectTransform);
            PositionPerkGrant(perkSupplyToast, anchor, new Vector2(0, inventoryVisible ? 32 : 59));

            var frames = itemIcons?.rewardArrival;
            float progress = (Time.unscaledTime - perkSupplyToast.Started) / .45f;
            if (slotAnchor == null || frames == null || frames.Length == 0 || progress >= 1)
            {
                if (supplyArrival != null) supplyArrival.gameObject.SetActive(false);
                return;
            }

            if (supplyArrival == null)
            {
                supplyArrival = InventoryImage("PerkSupplyArrival", MatchLayer(MatchUiLayer.Modal),
                    new Vector2(64, 64), Vector2.zero, null);
                supplyArrival.raycastTarget = false;
                supplyArrival.preserveAspect = true;
            }
            supplyArrival.sprite = frames[Mathf.Min(frames.Length - 1, (int)(progress * frames.Length))];
            var rect = supplyArrival.rectTransform;
            rect.anchoredPosition = rect.parent.InverseTransformPoint(slotAnchor.TransformPoint(slotAnchor.rect.center));
            supplyArrival.gameObject.SetActive(true);
            perkSupplyToast.Group.transform.SetAsLastSibling();
        }

        private void BeginRefitEffect(string oldItem, string newItem)
        {
            HideRefitEffect();
            refitOldSprite = itemIcons?.Get(ItemCatalog.DefinitionId(oldItem));
            refitNewSprite = itemIcons?.Get(ItemCatalog.DefinitionId(newItem));
            if (refitOldSprite == null || refitNewSprite == null) return;
            refitEffectItem = newItem;
            refitEffectStarted = Time.unscaledTime;
        }

        private void UpdateRefitEffect()
        {
            if (refitEffectItem == null) return;
            float age = Time.unscaledTime - refitEffectStarted;
            int index = System.Array.IndexOf(visibleInventory, refitEffectItem);
            int slot = 1 + index - inventoryPage * ToolsPerPage;
            if (age >= .42f || index < 0 || slot < 1 || slot >= inventoryChoices.Length ||
                !itemInventoryPanel.gameObject.activeInHierarchy)
            {
                HideRefitEffect();
                return;
            }

            var button = inventoryChoices[slot];
            var source = (RectTransform)button.transform;
            var icon = (RectTransform)button.transform.Find("Icon");
            if (refitEffect == null)
            {
                refitEffect = InventoryImage("PerkRefitEffect", MatchLayer(MatchUiLayer.Modal), source.rect.size,
                    Vector2.zero, inventoryToolSlot);
                refitEffect.raycastTarget = false;
                refitEffectIcon = InventoryImage("Icon", refitEffect.transform, icon.rect.size, Vector2.zero, null);
                refitEffectIcon.type = UnityEngine.UI.Image.Type.Simple;
                refitEffectIcon.preserveAspect = true;
                refitEffectIcon.raycastTarget = false;
            }

            var overlay = refitEffect.rectTransform;
            overlay.anchoredPosition = overlay.parent.InverseTransformPoint(source.TransformPoint(source.rect.center));
            refitEffectIcon.rectTransform.anchoredPosition = source.InverseTransformPoint(icon.TransformPoint(icon.rect.center))
                - (Vector3)source.rect.center;
            float progress = age / .42f;
            bool replacing = progress >= .4f;
            refitEffectIcon.sprite = replacing ? refitNewSprite : refitOldSprite;
            float scale = replacing
                ? Mathf.Lerp(.15f, 1, Mathf.SmoothStep(0, 1, (progress - .4f) / .6f))
                : Mathf.Lerp(1, .15f, progress / .4f);
            refitEffectIcon.rectTransform.localScale = new Vector3(scale, scale, 1);
            refitEffect.color = Color.Lerp(Color.white, new Color32(151, 242, 255, 255), Mathf.Sin(progress * Mathf.PI) * .6f);
            refitEffect.gameObject.SetActive(true);
        }

        private void HideRefitEffect()
        {
            refitEffectItem = null;
            if (refitEffect != null) refitEffect.gameObject.SetActive(false);
        }

        private void ShowPerkGrant(PerkGrantToast toast, string name, string caption, int amount, Color tint)
        {
            if (toast.Group == null)
            {
                var rect = Rect(name, MatchLayer(MatchUiLayer.Modal), new Vector2(108, 25), Vector2.zero);
                var frame = rect.gameObject.AddComponent<UnityEngine.UI.Image>();
                frame.color = new Color32(15, 31, 56, 242);
                frame.raycastTarget = false;
                var outline = rect.gameObject.AddComponent<UnityEngine.UI.Outline>();
                outline.effectColor = tint;
                outline.effectDistance = Vector2.one;
                toast.Group = rect.gameObject.AddComponent<CanvasGroup>();
                toast.Group.blocksRaycasts = toast.Group.interactable = false;
                toast.Label = Label("Grant", rect, "", 14, rect.sizeDelta, Vector2.zero);
                toast.Label.fontStyle = FontStyle.Bold;
                toast.Label.color = tint;
            }
            toast.Amount = amount;
            toast.Started = Time.unscaledTime;
            toast.Label.text = $"{caption} +{toast.Amount}";
            toast.Group.transform.SetAsLastSibling();
            toast.Group.gameObject.SetActive(true);
        }

        private static void HidePerkGrant(PerkGrantToast toast)
        {
            if (toast.Group != null) toast.Group.gameObject.SetActive(false);
        }

        private static void PositionPerkGrant(PerkGrantToast toast, RectTransform anchor, Vector2 offset)
        {
            if (toast.Group == null || !toast.Group.gameObject.activeSelf) return;
            float age = Time.unscaledTime - toast.Started;
            if (age >= 1.15f || !anchor.gameObject.activeInHierarchy)
            {
                HidePerkGrant(toast);
                return;
            }
            var rect = (RectTransform)toast.Group.transform;
            rect.anchoredPosition = (Vector2)rect.parent.InverseTransformPoint(anchor.TransformPoint(anchor.rect.center))
                + offset + Vector2.up * (7 * age);
            float pop = 1 + .12f * Mathf.Sin(Mathf.Clamp01(age / .22f) * Mathf.PI);
            rect.localScale = new Vector3(pop, pop, 1);
            toast.Group.alpha = Mathf.Clamp01((1.15f - age) / .36f);
        }
    }
}
