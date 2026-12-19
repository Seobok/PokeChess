using PokeChess.Core.Match;
using System.Text.RegularExpressions;
using UnityEngine;

namespace PokeChess.Client.UI
{
    public sealed partial class PlacementSandboxView
    {
        private readonly UnityEngine.UI.Text[] itemEffectLabels = new UnityEngine.UI.Text[3];
        private RectTransform itemCraftingSection;
        private UnityEngine.UI.Image itemFirstMaterial, itemSecondMaterial;
        private RectTransform gearPanel;
        private UnityEngine.UI.Text gearName, gearRecipe;
        private UnityEngine.UI.Image gearIcon;
        private readonly UnityEngine.UI.Text[] gearLabels = new UnityEngine.UI.Text[4];
        private UnityEngine.UI.Image originBadge;
        private UnityEngine.UI.Text originCaption;
        private readonly UnityEngine.UI.Image[] gearMaterials = new UnityEngine.UI.Image[2];
        private ItemDefinition lastDetail;
        private const float GearWidth = 324;

        private void BuildItemDetailSections()
        {
            FrameTooltip(itemTooltip);
            itemTooltipLabel.color = TooltipInk;
            FrameTooltip(itemRecipePreview);
            itemRecipeName.color = TooltipInk;
            itemRecipeDescription.gameObject.SetActive(false);
            var oldBackground = itemRecipePreview.Find("DescriptionBackground");
            if (oldBackground != null) oldBackground.gameObject.SetActive(false);
            for (int i = 0; i < itemEffectLabels.Length; i++)
            {
                var background = HudImage("EffectSection_" + i, itemRecipePreview,
                    new Vector2(264, 40), Vector2.zero, Color.white);
                background.color = i == 0 ? TooltipBlue : RecipeBackground;
                var label = RecipeListText("Content", background.transform, 12, new Vector2(240, 30), Vector2.zero);
                label.supportRichText = true;
                label.horizontalOverflow = HorizontalWrapMode.Wrap;
                label.verticalOverflow = VerticalWrapMode.Overflow;
                itemEffectLabels[i] = label;
            }
            itemCraftingSection = HudImage("Crafting", itemRecipePreview, new Vector2(264, 80), Vector2.zero, Color.white).rectTransform;
            itemCraftingSection.GetComponent<UnityEngine.UI.Image>().color = RecipeBackground;
            itemFirstMaterial = HudImage("FirstMaterial", itemCraftingSection, new Vector2(25, 25), new Vector2(-32, -23), Color.white);
            itemSecondMaterial = HudImage("SecondMaterial", itemCraftingSection, new Vector2(25, 25), new Vector2(32, -23), Color.white);
            itemFirstMaterial.preserveAspect = itemSecondMaterial.preserveAspect = true;
            var plus = RecipeListText("Plus", itemCraftingSection, 14, new Vector2(20, 25), new Vector2(0, -23));
            plus.text = "+";
            plus.alignment = TextAnchor.MiddleCenter;
            BuildGearPanel();
        }

        private void BuildGearPanel()
        {
            gearPanel = HudImage("GearPanel", itemRecipePreview, Vector2.zero, Vector2.zero,
                Color.clear).rectTransform;
            gearPanel.anchorMin = Vector2.zero;
            gearPanel.anchorMax = Vector2.one;
            var header = HudImage("GearHeader", gearPanel, new Vector2(GearWidth - 16, 44),
                new Vector2(0, -30), Color.clear).rectTransform;
            header.anchorMin = header.anchorMax = new Vector2(.5f, 1);
            TooltipRule(header);
            gearIcon = HudImage("GearIcon", header, new Vector2(34, 34), new Vector2(-128, 0), Color.white);
            gearIcon.preserveAspect = true;
            gearName = RecipeListText("GearName", header, 17, new Vector2(240, 34), new Vector2(20, 0));
            gearName.color = TooltipInk;
            originBadge = HudImage("OriginBadge", gearPanel, new Vector2(24, 24), Vector2.zero, Color.white);
            originBadge.preserveAspect = true;
            originBadge.rectTransform.anchorMin = originBadge.rectTransform.anchorMax = new Vector2(.5f, 1);
            originCaption = RecipeListText("OriginCaption", gearPanel, 15, new Vector2(246, 30), Vector2.zero);
            originCaption.rectTransform.anchorMin = originCaption.rectTransform.anchorMax = new Vector2(.5f, 1);
            for (int i = 0; i < gearLabels.Length; i++)
            {
                var strip = HudImage("GearEffect_" + i, gearPanel, Vector2.zero, Vector2.zero,
                    i == 1 ? Color.clear : i == 0 ? TooltipBlue : TooltipLilac);
                strip.rectTransform.anchorMin = strip.rectTransform.anchorMax = strip.rectTransform.pivot = new Vector2(.5f, 1);
                var label = RecipeListText("Content", strip.transform, 14, new Vector2(GearWidth - 40, 30), Vector2.zero);
                label.color = i == 2 ? TooltipPurple : TooltipInk;
                label.supportRichText = true;
                label.horizontalOverflow = HorizontalWrapMode.Wrap;
                label.verticalOverflow = VerticalWrapMode.Overflow;
                if (i == 3)
                {
                    strip.color = Color.clear;
                    label.fontSize = 12;
                    label.color = TooltipMuted;
                }
                gearLabels[i] = label;
            }
            var recipe = HudImage("Recipe", gearPanel, new Vector2(GearWidth - 16, 42),
                new Vector2(0, 29), RecipeBackground).rectTransform;
            recipe.anchorMin = recipe.anchorMax = new Vector2(.5f, 0);
            gearRecipe = RecipeListText("RecipeLabel", recipe, 13, new Vector2(60, 26), new Vector2(-112, 0));
            gearRecipe.text = "조합식";
            gearRecipe.color = TooltipMuted;
            ItemLabel("Plus", recipe, "+", 16, new Vector2(22, 28), Vector2.zero).color = TooltipInk;
            for (int i = 0; i < 2; i++)
            {
                gearMaterials[i] = HudImage("Material_" + i, recipe, new Vector2(30, 30),
                    new Vector2(i == 0 ? -34 : 34, 0), Color.white);
                gearMaterials[i].preserveAspect = true;
            }
            gearPanel.gameObject.SetActive(false);
        }

        private static readonly Regex GearHighlight = new Regex(
            @"보유 효과|달빛의 행운|[+]?\d+(?:\.\d+)?(?:%p?|초|회|중첩|골드|칸)?|확정 치명타|보호막|회복|추가 물리 피해|피해 면역|소모합니다");

        private static string HighlightGear(string value) => GearHighlight.Replace(value, match =>
        {
            string color = match.Value switch
            {
                "보유 효과" or "달빛의 행운" => "164B90",
                "보호막" or "회복" => "096944",
                "확정 치명타" or "추가 물리 피해" => "A33D0D",
                "소모합니다" => "AB203B",
                _ => "70219C"
            };
            return $"<color=#{color}>{match.Value}</color>";
        });

        private void LayoutGear(ItemDefinition item)
        {
            gearName.text = item.Name;
            gearIcon.sprite = itemIcons.Get(item.Id);
            gearMaterials[0].sprite = itemIcons.Get(item.FirstComponent);
            gearMaterials[1].sprite = itemIcons.Get(item.SecondComponent);
            string origin = item.EmblemOrigin;
            originCaption.gameObject.SetActive(origin != null);
            originBadge.gameObject.SetActive(origin != null);
            string body = item.AdditionalEffect;
            string title = "";
            if (origin != null)
            {
                var parts = body.Split(new[] { '\n' }, 3);
                originCaption.text = parts[0];
                originCaption.color = TraitAccent(origin);
                originBadge.sprite = synergyPanelIcons?.Find(origin);
                originBadge.enabled = originBadge.sprite != null;
                title = "<color=#70219C><b>" + parts[1] + "</b></color>\n";
                body = parts[2];
            }
            var effect = body.Split(new[] { "\n\n" }, System.StringSplitOptions.None);
            string[] contents = { item.BasicEffect, effect[0], "", "" };
            for (int j = 1; j < effect.Length; j++)
            {
                if (effect[j] == ItemDefinition.EmblemGuide) contents[3] = effect[j];
                else contents[2] += (contents[2].Length == 0 ? "" : "\n\n") + effect[j];
            }
            float top = 56;
            for (int i = 0; i < contents.Length; i++)
            {
                var label = gearLabels[i];
                var strip = (RectTransform)label.transform.parent;
                bool visible = contents[i].Length > 0 && contents[i] != "없음";
                strip.gameObject.SetActive(visible);
                if (!visible) continue;
                label.text = i == 0 || i == 3 ? contents[i] : (i == 1 ? title : "") + HighlightGear(contents[i]);
                float height = Mathf.Ceil(label.preferredHeight) + 5;
                label.rectTransform.sizeDelta = new Vector2(GearWidth - 40, height);
                strip.sizeDelta = new Vector2(GearWidth - 16, height + 12);
                strip.anchoredPosition = new Vector2(0, -top);
                top += height + 16;
                if (i == 0 && origin != null)
                {
                    originBadge.rectTransform.anchoredPosition = new Vector2(-130, -top - 16);
                    originCaption.rectTransform.anchoredPosition = new Vector2(14, -top - 16);
                    top += 32;
                }
            }
            itemRecipePreview.sizeDelta = new Vector2(GearWidth, top + 50);
        }

        private void LayoutItemDetailSections(ItemDefinition item)
        {
            if (lastDetail == item) return;
            lastDetail = item;
            bool gear = item.IsCombinedGear || item.EmblemOrigin != null;
            gearPanel.gameObject.SetActive(gear);
            itemRecipePreview.Find("Header").gameObject.SetActive(!gear);
            itemRecipeIcon.gameObject.SetActive(!gear);
            itemRecipeName.gameObject.SetActive(!gear);
            if (gear)
            {
                foreach (var label in itemEffectLabels) label.transform.parent.gameObject.SetActive(false);
                itemCraftingSection.gameObject.SetActive(false);
                LayoutGear(item);
                return;
            }
            itemRecipePreview.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 280);
            string[] contents = { item.BasicEffect, item.AdditionalEffect, item.CooldownAbility };
            float top = 54;
            for (int i = 0; i < itemEffectLabels.Length; i++)
            {
                var label = itemEffectLabels[i];
                label.text = contents[i];
                bool visible = !string.IsNullOrWhiteSpace(contents[i]) && contents[i].Trim() != "없음";
                label.transform.parent.gameObject.SetActive(visible);
                if (!visible) continue;
                // Allow for fractional canvas scaling after the preview becomes visible.
                float height = Mathf.Ceil(label.preferredHeight) + 20;
                var section = (RectTransform)label.transform.parent;
                section.anchorMin = section.anchorMax = new Vector2(.5f, 1);
                section.pivot = new Vector2(.5f, 1);
                section.sizeDelta = new Vector2(264, height);
                section.anchoredPosition = new Vector2(0, -top);
                label.rectTransform.sizeDelta = new Vector2(240, height - 16);
                top += height + 5;
            }
            bool hasRecipe = item.FirstComponent != null && item.SecondComponent != null;
            itemCraftingSection.gameObject.SetActive(hasRecipe);
            float craftingHeight = hasRecipe ? 43 : 0;
            itemCraftingSection.anchorMin = itemCraftingSection.anchorMax = new Vector2(.5f, 1);
            itemCraftingSection.pivot = new Vector2(.5f, 1);
            itemCraftingSection.sizeDelta = new Vector2(264, craftingHeight);
            itemCraftingSection.anchoredPosition = new Vector2(0, -top);
            itemFirstMaterial.gameObject.SetActive(hasRecipe);
            itemSecondMaterial.gameObject.SetActive(hasRecipe);
            itemCraftingSection.Find("Plus").gameObject.SetActive(hasRecipe);
            if (hasRecipe)
            {
                itemFirstMaterial.sprite = itemIcons.Get(item.FirstComponent);
                itemSecondMaterial.sprite = itemIcons.Get(item.SecondComponent);
                itemFirstMaterial.rectTransform.anchoredPosition = new Vector2(-32, 0);
                itemSecondMaterial.rectTransform.anchoredPosition = new Vector2(32, 0);
                ((RectTransform)itemCraftingSection.Find("Plus")).anchoredPosition = new Vector2(0, 0);
            }
            itemRecipePreview.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, top + craftingHeight + 8);
        }
    }
}

