using System;
using System.Linq;
using PokeChess.Core.Battle;
using PokeChess.Core.Match;
using UnityEngine;
using UnityEngine.EventSystems;

namespace PokeChess.Client.UI
{
    public sealed partial class PlacementSandboxView
    {
        private const float RecipeRowHeight = 31;
        private UnityEngine.UI.Text recipeNote, recipeGroup, specialGroup, recipeFooter;
        private static readonly Color RecipeBackground = new Color32(236, 235, 241, 255);
        private RectTransform componentRecipes;
        private UnityEngine.UI.Text componentRecipeTitle;
        private UnityEngine.UI.Text componentRecipeStats;
        private UnityEngine.UI.Image componentRecipeIcon;
        private RectTransform componentRecipeHeader;
        private ComponentRecipeRow highlightedRecipe;
        private ComponentRecipeRow[] componentRecipeRows;
        private int hoveredComponentSlot;
        private string hoveredComponentItem;
        private RectTransform equippedRecipeSource;

        private sealed class ComponentRecipeRow
        {
            public RectTransform Rect;
            public UnityEngine.UI.Image Ingredient, Result, Badge;
            public UnityEngine.UI.Text Trait;
            public UnityEngine.UI.Text Name;
            public ItemDefinition Recipe;
        }

        private static readonly Color TooltipInk = new Color32(21, 28, 64, 255);
        private static readonly Color TooltipMuted = new Color32(75, 83, 111, 255);
        private static readonly Color TooltipBlue = new Color32(206, 237, 253, 255);
        private static readonly Color TooltipLilac = new Color32(237, 224, 250, 255);
        private static readonly Color TooltipPurple = new Color32(100, 31, 146, 255);
        private static Sprite tooltipFrame;

        // Share one point-filtered nine-slice across all tooltip sizes.
        private static void FrameTooltip(RectTransform panel)
        {
            if (tooltipFrame == null)
            {
                const int size = 25;
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
                {
                    filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp,
                    hideFlags = HideFlags.HideAndDontSave
                };
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    int dx = Mathf.Min(x, size - 1 - x), dy = Mathf.Min(y, size - 1 - y);
                    int edge = Mathf.Min(Mathf.Min(dx, dy), (dx + dy - 7) / 2);
                    tex.SetPixel(x, y, dx + dy < 7 ? Color.clear : edge < 2 ? TooltipInk :
                        edge == 2 ? new Color32(174, 174, 205, 255) : edge == 3 ? Color.white :
                        new Color32(255, 251, 245, 255));
                }
                tex.Apply(false, true);
                tooltipFrame = Sprite.Create(tex, new Rect(0, 0, size, size), Vector2.one * .5f,
                    100, 0, SpriteMeshType.FullRect, new Vector4(12, 12, 12, 12));
                tooltipFrame.hideFlags = HideFlags.HideAndDontSave;
            }
            var image = panel.GetComponent<UnityEngine.UI.Image>();
            image.sprite = tooltipFrame;
            image.color = Color.white;
            image.type = UnityEngine.UI.Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 1;
        }

        private void TooltipRule(RectTransform header)
        {
            var rule = HudImage("Divider", header, new Vector2(-10, 2), Vector2.zero, TooltipInk).rectTransform;
            rule.anchorMin = Vector2.zero;
            rule.anchorMax = Vector2.right;
        }

        private void HighlightRecipe(ComponentRecipeRow row)
        {
            if (highlightedRecipe != null)
                highlightedRecipe.Rect.GetComponent<UnityEngine.UI.Image>().color = RecipeBackground;
            highlightedRecipe = row;
            if (row != null)
                row.Rect.GetComponent<UnityEngine.UI.Image>().color = TooltipLilac;
        }

        private void BuildComponentRecipeHint()
        {
            componentRecipes = HudImage("ComponentRecipes", MatchLayer(MatchUiLayer.Tooltip), new Vector2(310, 0), Vector2.zero,
                new Color32(19, 29, 51, 255)).rectTransform;
            FrameTooltip(componentRecipes);
            componentRecipes.GetComponent<UnityEngine.UI.Image>().raycastTarget = true;
            componentRecipeHeader = HudImage("Header", componentRecipes, new Vector2(294, 42), Vector2.zero, Color.clear).rectTransform;
            TooltipRule(componentRecipeHeader);
            componentRecipeIcon = HudImage("ComponentIcon", componentRecipes, new Vector2(32, 32), Vector2.zero, Color.white);
            componentRecipeIcon.preserveAspect = true;
            componentRecipeTitle = RecipeListText("Component", componentRecipes, 17, new Vector2(230, 34), Vector2.zero);
            componentRecipeTitle.color = TooltipInk;
            componentRecipeStats = RecipeListText("Stats", componentRecipes, 15, new Vector2(278, 26), Vector2.zero);
            componentRecipeStats.color = new Color32(15, 83, 137, 255);
            UnityEngine.UI.Text Line(string name, int size, Color color)
            {
                var line = RecipeListText(name, componentRecipes, size, new Vector2(278, 26), Vector2.zero);
                line.color = color;
                line.horizontalOverflow = HorizontalWrapMode.Wrap;
                line.verticalOverflow = VerticalWrapMode.Overflow;
                return line;
            }
            recipeNote = Line("Rule", 13, TooltipMuted);
            recipeGroup = Line("Group", 13, TooltipPurple);
            specialGroup = Line("Special", 13, recipeGroup.color);
            recipeFooter = Line("AutoCombine", 12, TooltipMuted);
            recipeFooter.text = "재료를 장착한 포켓몬에게 다른 재료를 주면 자동으로 조합됩니다.";

            componentRecipeRows = new ComponentRecipeRow[ItemCatalog.Components.Count];
            for (int i = 0; i < componentRecipeRows.Length; i++)
            {
                var image = HudImage("Recipe_" + i, componentRecipes, new Vector2(294, RecipeRowHeight - 2),
                    Vector2.zero, RecipeBackground);
                image.raycastTarget = true;
                var row = componentRecipeRows[i] = new ComponentRecipeRow { Rect = image.rectTransform };
                row.Ingredient = HudImage("Ingredient", row.Rect, new Vector2(23, 23), new Vector2(-112, 0), Color.white);
                row.Result = HudImage("Result", row.Rect, new Vector2(23, 23), new Vector2(-66, 0), Color.white);
                row.Badge = HudImage("Badge", row.Rect, new Vector2(19, 19), new Vector2(86, 0), Color.white);
                row.Badge.preserveAspect = row.Ingredient.preserveAspect = row.Result.preserveAspect = true;
                ItemLabel("Plus", row.Rect, "+", 13, new Vector2(16, 23), new Vector2(-135, 0)).color = recipeFooter.color;
                ItemLabel("Arrow", row.Rect, "→", 13, new Vector2(18, 23), new Vector2(-89, 0)).color = recipeFooter.color;
                row.Name = RecipeListText("Name", row.Rect, 14, new Vector2(180, 26), new Vector2(42, 0));
                row.Name.color = TooltipInk;
                row.Trait = RecipeListText("Trait", row.Rect, 13, new Vector2(100, 25), new Vector2(88, 0));
                row.Trait.alignment = TextAnchor.MiddleRight;
                var events = row.Rect.gameObject.AddComponent<EventTrigger>();
                AddSynergyRowEvent(events, EventTriggerType.PointerEnter, _ => ShowHoveredRecipe(row));
                AddSynergyRowEvent(events, EventTriggerType.PointerExit, data => EndRecipeRowHover((PointerEventData)data));
            }

            itemInventoryPanel.GetComponent<UnityEngine.UI.Image>().raycastTarget = true;
            AddSynergyRowEvent(itemInventoryPanel.gameObject.AddComponent<EventTrigger>(),
                EventTriggerType.PointerExit, data => EndItemHint((PointerEventData)data));
            AddSynergyRowEvent(componentRecipes.gameObject.AddComponent<EventTrigger>(),
                EventTriggerType.PointerExit, data => EndItemHint((PointerEventData)data));
            AddSynergyRowEvent(itemRecipePreview.gameObject.AddComponent<EventTrigger>(),
                EventTriggerType.PointerExit, data => EndRecipeDetailHover((PointerEventData)data));
            componentRecipes.gameObject.SetActive(false);
        }

        private UnityEngine.UI.Text RecipeListText(string name, Transform parent, int size, Vector2 bounds, Vector2 position)
        {
            var label = ItemLabel(name, parent, "", size, bounds, position);
            label.alignment = TextAnchor.MiddleLeft;
            label.color = new Color(.08f, .12f, .23f);
            return label;
        }

        private void ShowComponentRecipeHint(ItemDefinition component, int slot, string instanceId, RectTransform equippedIcon = null)
        {
            HighlightRecipe(null);
            componentRecipes.gameObject.SetActive(true);
            componentRecipeTitle.text = component.Name;
            var lines = component.Description.Split(new[] { '\n' }, 2);
            componentRecipeStats.text = lines[0];
            recipeNote.text = lines.Length > 1 ? lines[1] : "";
            recipeNote.gameObject.SetActive(lines.Length > 1);
            bool stone = component.Id == ItemCatalog.Everstone;
            recipeGroup.text = stone ? "계열 상징" : "조합 가능한 아이템";
            specialGroup.text = stone ? "특수 조합" : "계열 상징";
            componentRecipeIcon.sprite = itemIcons?.Get(component.Id);
            componentRecipeIcon.enabled = componentRecipeIcon.sprite != null;
            int count = 0;
            foreach (var other in ItemCatalog.Components.OrderBy(x => x.Id == ItemCatalog.Everstone))
            {
                var result = ItemCatalog.Recipe(component.Id, other.Id);
                if (result == null) continue;
                var row = componentRecipeRows[count];
                row.Recipe = result;
                row.Rect.gameObject.SetActive(true);
                row.Name.text = result.Name;
                string origin = result.EmblemOrigin;
                bool moon = result.Id == ItemCatalog.Moonstone;
                row.Badge.enabled = origin != null;
                row.Badge.sprite = origin == null ? null : synergyPanelIcons?.Find(origin);
                row.Trait.gameObject.SetActive(origin != null || moon);
                row.Trait.text = origin != null ? SynergyTraits.Name(origin) : moon ? "배치 한도 +1" : "";
                row.Trait.color = origin != null ? TraitAccent(origin) : recipeGroup.color;
                row.Trait.rectTransform.sizeDelta = new Vector2(moon ? 100 : 40, 25);
                row.Trait.rectTransform.anchoredPosition = new Vector2(moon ? 88 : 118, 0);
                float nameWidth = origin != null ? 120 : moon ? 82 : 184;
                row.Name.rectTransform.sizeDelta = new Vector2(nameWidth, 26);
                row.Name.rectTransform.anchoredPosition = new Vector2(-48 + nameWidth / 2, 0);
                row.Ingredient.sprite = itemIcons?.Get(other.Id);
                row.Result.sprite = itemIcons?.Get(result.Id);
                row.Ingredient.enabled = row.Ingredient.sprite != null;
                row.Result.enabled = row.Result.sprite != null;
                count++;
            }
            for (int i = count; i < componentRecipeRows.Length; i++)
                componentRecipeRows[i].Rect.gameObject.SetActive(false);

            if (count == 0)
            {
                itemTooltipLabel.text = component.Name + "\n" + component.Description;
                itemTooltip.gameObject.SetActive(true);
                itemTooltip.SetAsLastSibling();
                return;
            }
            float noteHeight = lines.Length > 1 ? Mathf.Ceil(recipeNote.preferredHeight) + 6 : 0;
            float footerHeight = Mathf.Ceil(recipeFooter.preferredHeight) + 6;
            float height = 82 + noteHeight + 56 + count * RecipeRowHeight + footerHeight + 12;
            componentRecipes.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
            float y = height * .5f;
            componentRecipeHeader.anchoredPosition = new Vector2(0, y - 29);
            componentRecipeTitle.rectTransform.anchoredPosition = new Vector2(19, y - 29);
            componentRecipeIcon.rectTransform.anchoredPosition = new Vector2(-122, y - 29);
            componentRecipeStats.rectTransform.anchoredPosition = new Vector2(0, y - 67);
            y -= 82;
            void Place(RectTransform rect, float h)
            {
                rect.anchoredPosition = new Vector2(0, y - h / 2);
                y -= h;
            }
            recipeNote.rectTransform.sizeDelta = new Vector2(278, noteHeight);
            Place(recipeNote.rectTransform, noteHeight);
            Place(recipeGroup.rectTransform, 28);
            for (int i = 0; i < count; i++)
            {
                if (i == count - 1) Place(specialGroup.rectTransform, 28);
                Place(componentRecipeRows[i].Rect, RecipeRowHeight);
            }
            y -= 4;
            recipeFooter.rectTransform.sizeDelta = new Vector2(278, footerHeight);
            Place(recipeFooter.rectTransform, footerHeight);

            var bounds = canvasRect.rect;
            var sourcePanel = equippedIcon != null && equippedIcon == draftItemSource ? equippedIcon : equippedIcon != null ? unitInfoRoot : itemInventoryPanel;
            var sourceIcon = equippedIcon != null ? equippedIcon : (RectTransform)inventoryChoices[slot].transform;
            var left = canvasRect.InverseTransformPoint(sourcePanel.TransformPoint(
                new Vector2(sourcePanel.rect.xMin, sourcePanel.rect.yMax)));
            var right = canvasRect.InverseTransformPoint(sourcePanel.TransformPoint(
                new Vector2(sourcePanel.rect.xMax, sourcePanel.rect.yMax)));
            var slotCenter = sourcePanel.InverseTransformPoint(sourceIcon.position);
            float width = componentRecipes.rect.width;
            float leftSpace = left.x - bounds.xMin - 4;
            bool openLeft = (equippedIcon != null || slotCenter.x < sourcePanel.rect.center.x) && leftSpace >= width * .7f;
            float scale = Mathf.Min(bounds.height / height, openLeft ? Mathf.Min(1, leftSpace / width) : 1);
            componentRecipes.localScale = new Vector3(scale, scale, 1);
            float x = openLeft ? left.x - width * scale : Mathf.Min(right.x, bounds.xMax - width);
            float slotY = canvasRect.InverseTransformPoint(sourceIcon.position).y;
            float top = Mathf.Clamp(slotY + height * scale * .5f, bounds.yMin + height * scale, bounds.yMax);
            componentRecipes.localPosition = new Vector3(x - componentRecipes.rect.xMin * scale,
                top - componentRecipes.rect.yMax * scale, 0);
            equippedRecipeSource = equippedIcon == draftItemSource ? null : equippedIcon;
            hoveredComponentSlot = slot;
            hoveredComponentItem = instanceId;
            componentRecipes.SetAsLastSibling();
        }

        private void ShowHoveredRecipe(ComponentRecipeRow row)
        {
            HighlightRecipe(row);
            var point = canvasRect.InverseTransformPoint(componentRecipes.TransformPoint(
                new Vector2(componentRecipes.rect.xMax, row.Rect.anchoredPosition.y + row.Rect.rect.yMax)));
            UpdateItemRecipePreview(row.Recipe, point, besideRecipeList: true);
        }

        internal void EndItemHint(PointerEventData data)
        {
            var hit = data.pointerCurrentRaycast.gameObject;
            if (hoveredComponentItem != null && hit != null &&
                (hit.transform.IsChildOf(equippedRecipeSource != null ? unitInfoRoot : itemInventoryPanel) || hit.transform.IsChildOf(componentRecipes) ||
                    hit.transform.IsChildOf(itemRecipePreview))) return;
            HideItemHint();
        }

        private void EndRecipeRowHover(PointerEventData data)
        {
            var hit = data.pointerCurrentRaycast.gameObject;
            if (hit == null || !hit.transform.IsChildOf(itemRecipePreview))
            {
                HighlightRecipe(null);
                UpdateItemRecipePreview(null, Vector2.zero);
            }
        }

        private void EndRecipeDetailHover(PointerEventData data)
        {
            if (hoveredComponentItem == null) return;
            UpdateItemRecipePreview(null, Vector2.zero);
            EndItemHint(data);
        }

        private void ValidateComponentRecipeHint()
        {
            if (hoveredComponentItem == null || equippedRecipeSource != null || draftItemSource != null) return;
            int index = InventoryIndex(hoveredComponentSlot);
            if (!itemInventoryPanel.gameObject.activeInHierarchy || index >= visibleInventory.Length ||
                !string.Equals(visibleInventory[index], hoveredComponentItem, StringComparison.Ordinal))
                HideItemHint();
        }
    }
}
