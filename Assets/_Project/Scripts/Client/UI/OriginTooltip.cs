using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using PokeChess.Core.Battle;
using Text = UnityEngine.UI.Text;
using Image = UnityEngine.UI.Image;

namespace PokeChess.Client.UI
{
    public sealed partial class PlacementSandboxView
    {
        private RectTransform traitPanel;
        private Image traitHeadingIcon;
        private Text traitHeadingCount;
        private readonly List<(Image strip, Text badge, Text body, List<Text> cells)> traitLines = new();
        private const float TraitPanelWidth = 412;
        private int usedLines;
        private float lineTop;

        private string OriginProgress(string key)
        {
            bool local = !IsOnlineMatch || onlineService.LocalMatchState?.playerId == onlineService.WatchingPlayerId;
            if (key == SynergyTraits.Adversity && local)
                return $"투지 {objectResolve}    ·    {objectLosses}연패    ·    최고 강화 +{objectPower}%";
            if (key == SynergyTraits.Venom && local)
                return $"보유 표본 {objectSamples}    ·    " + (objectResearch == 0 ? "연구 미활성" : $"표본 {objectResearch} 연구 활성");
            return "";
        }

        private readonly RectTransform[] placementExamples = new RectTransform[3];

        private void ShowPlacementExample(int unique)
        {
            for (int i = 0; i < placementExamples.Length; i++)
                if (placementExamples[i] != null) placementExamples[i].gameObject.SetActive(i == unique);
            if (unique < 0 || unique >= placementExamples.Length) return;

            const float height = 104;
            var diagram = placementExamples[unique];
            if (diagram == null)
            {
                diagram = HudImage("Placement_" + unique, traitPanel, new Vector2(TraitPanelWidth - 16, height),
                    Vector2.zero, new Color32(239, 238, 246, 255)).rectTransform;
                placementExamples[unique] = diagram;
                diagram.anchorMin = diagram.anchorMax = new Vector2(.5f, 1);
                var green = new Color32(13, 105, 77, 255);
                var gold = new Color32(133, 77, 12, 255);
                void Tile(string id, float x, float y, bool primary = false)
                {
                    var tile = Rect("Tile", diagram, new Vector2(54, 54), new Vector2(x, y));
                    var edge = tile.gameObject.AddComponent<PlacementHexGraphic>();
                    edge.color = id == null ? new Color32(158, 166, 194, 255) : primary ? gold : green;
                    edge.raycastTarget = false;
                    var face = Rect("Face", tile, new Vector2(50, 50), Vector2.zero).gameObject.AddComponent<PlacementHexGraphic>();
                    face.color = id == null ? new Color32(231, 232, 240, 255) : primary
                        ? new Color32(255, 237, 187, 255) : new Color32(208, 245, 228, 255);
                    face.raycastTarget = false;
                    if (id == null) return;
                    var icon = HudImage(id, tile, new Vector2(37, 37), Vector2.zero, Color.white);
                    icon.preserveAspect = true;
                    SetEvolutionPortrait(icon, id);
                }

                string lead = UniqueSynergies[unique].species[0];
                bool mountain = unique == 2;
                float row = mountain ? 20 : 0;
                Tile(lead, -99, row, true);
                Tile(unique == 0 ? "charmander" : null, -155, row);
                Tile(mountain ? null : unique == 0 ? "ponyta" : "pikachu", -43, row);
                if (mountain)
                {
                    Tile("pikachu", -127, -22);
                    Tile("charmander", -71, -22);
                }
                var caption = Label("Example", diagram, "배치 예시", 14, new Vector2(186, 26), new Vector2(96, 26));
                caption.color = gold;
                var hint = unique switch
                {
                    0 => "파이리와 포니타 사이에서\n폴리곤도 화염 계열 획득",
                    1 => "라프라스 바로 오른쪽의\n피카츄가 탑승",
                    _ => "잠만보 뒤쪽의 초록색\n두 칸에 있는 아군을 보호"
                };
                var note = Label("Hint", diagram, hint, 13, new Vector2(186, 52), new Vector2(96, -16));
                note.color = green;
            }
            diagram.anchoredPosition = new Vector2(0, -lineTop - height / 2);
            lineTop += height + 4;
        }

        // Reuse the rows while hovering. Measure after assigning the final width and font.
        private void TraitLine(string value, Color ink, Color fill, int size = 14, string badge = "", int pad = 5, bool selected = false)
        {
            if (usedLines == traitLines.Count)
            {
                var strip = HudImage("Line_" + usedLines, traitPanel, Vector2.zero, Vector2.zero, fill);
                var plate = HudImage("Plate", strip.transform, new Vector2(26, 23), new Vector2(30 - TraitPanelWidth / 2, 0), Color.clear);
                var number = Label("Stage", plate.transform, "", 14, new Vector2(32, 23), Vector2.zero);
                var body = Label("Body", strip.transform, "", size, Vector2.zero, Vector2.zero);
                body.alignment = TextAnchor.MiddleLeft;
                body.horizontalOverflow = HorizontalWrapMode.Wrap;
                body.verticalOverflow = VerticalWrapMode.Overflow;
                body.resizeTextForBestFit = false;
                body.supportRichText = true;
                strip.rectTransform.anchorMin = strip.rectTransform.anchorMax = new Vector2(.5f, 1);
                traitLines.Add((strip, number, body, new List<Text>()));
            }
            var row = traitLines[usedLines++];
            row.strip.gameObject.SetActive(true);
            row.strip.color = fill;
            row.badge.text = badge;
            var plateImage = row.badge.transform.parent.GetComponent<Image>();
            plateImage.gameObject.SetActive(badge.Length > 0);
            bool numeric = int.TryParse(badge, out _);
            plateImage.color = numeric ? selected ? ink : TooltipMuted : Color.clear;
            row.badge.color = numeric ? Color.white : ink;
            float inset = badge.Length > 0 || (usedLines == 1 && traitHeadingIcon.enabled) ? 32 : 0;
            // A comparison row uses the same column widths for headings and values.
            var columns = value.Split('|');
            bool table = columns.Length > 1;
            row.body.gameObject.SetActive(!table);
            int cellCount = table ? columns.Length : 0;
            while (row.cells.Count < cellCount)
                row.cells.Add(Label("Column_" + row.cells.Count, row.strip.transform, "", size, Vector2.zero, Vector2.zero));
            for (int i = 0; i < row.cells.Count; i++)
                row.cells[i].gameObject.SetActive(i < cellCount);
            float width = (TraitPanelWidth - 40 - inset) / columns.Length;
            float height = 0;
            for (int i = 0; i < columns.Length; i++)
            {
                Text label = table ? row.cells[i] : row.body;
                label.fontSize = size;
                label.color = ink;
                label.text = columns[i];
                label.rectTransform.anchoredPosition = new Vector2(inset / 2 + (i - (columns.Length - 1) * .5f) * width, 0);
                label.rectTransform.sizeDelta = new Vector2(table ? width - 4 : width, 0);
                float measured = Mathf.Ceil(label.preferredHeight) + 4;
                label.rectTransform.sizeDelta += Vector2.up * measured;
                height = Mathf.Max(height, measured);
            }
            height += pad * 2;
            row.strip.rectTransform.sizeDelta = new Vector2(TraitPanelWidth - 16, height);
            row.strip.rectTransform.anchoredPosition = new Vector2(0, -lineTop - height / 2);
            lineTop += height + 2;
        }

        private static Color TraitAccent(string key) => key switch
            {
                SynergyTraits.Flame or SynergyTraits.Duelist => new Color32(173, 51, 23, 255),
                SynergyTraits.Torrent or SynergyTraits.Guardian => new Color32(12, 87, 153, 255),
                SynergyTraits.Nature or SynergyTraits.Supporter => new Color32(20, 107, 61, 255),
                SynergyTraits.Venom or SynergyTraits.Disruptor => new Color32(110, 24, 154, 255),
                SynergyTraits.Mystic or SynergyTraits.Sorcerer => new Color32(76, 61, 169, 255),
                SynergyTraits.Adversity or SynergyTraits.Assassin => new Color32(172, 32, 64, 255),
                SynergyTraits.Invoker or "unique-1" => new Color32(0, 97, 119, 255),
                "unique-0" => new Color32(126, 44, 148, 255),
                "unique-4" => new Color32(20, 107, 61, 255),
                _ => new Color32(131, 76, 11, 255)
            };

        private float RenderTraitTooltip(string key, string title, int count, int tier, string progress, int members, int unique)
        {
            usedLines = 0;
            lineTop = 8;
            Color bright = TooltipInk;
            Color gold = new Color32(131, 76, 11, 255);
            Color muted = TooltipMuted;
            Color prism = new Color32(0, 97, 119, 255);
            Color band = new Color32(231, 232, 240, 255);
            Color accent = TraitAccent(key);
            string Highlight(string text)
            {
                int end = text.IndexOf("  ", StringComparison.Ordinal);
                if (end <= 0 || end > 14) return text;
                return $"<color=#{ColorUtility.ToHtmlStringRGB(accent)}><b>{text.Substring(0, end)}</b></color>{text.Substring(end)}";
            }
            bool special = unique >= 0;
            string description = special ? UniqueSynergies[unique].description : SynergyDescription(key);
            string header = $"<b>{title}</b>";
            string status;
            if (special)
            {
                status = "고유";
                if (unique >= 3) status += $"   {count} / {UniqueSynergies[unique].species.Length}";
            }
            else
            {
                var thresholds = SynergyTraits.Thresholds(key);
                int next = thresholds.FirstOrDefault(n => n > count);
                status = $"{count} / {(next > 0 ? next : thresholds.Last())}";
            }
            if (traitHeadingIcon == null)
            {
                traitHeadingIcon = HudImage("TraitIcon", traitPanel, new Vector2(26, 26), Vector2.zero, Color.white);
                traitHeadingIcon.preserveAspect = true;
                traitHeadingIcon.rectTransform.anchorMin = traitHeadingIcon.rectTransform.anchorMax = new Vector2(.5f, 1);
            }
            traitHeadingIcon.sprite = synergyPanelIcons?.Find(key);
            traitHeadingIcon.enabled = traitHeadingIcon.sprite != null;
            TraitLine(header, bright, Color.clear, 18);
            var heading = traitLines[0].strip.rectTransform;
            if (traitHeadingCount == null)
            {
                TooltipRule(heading);
                traitHeadingCount = Label("Count", heading, "", 17, new Vector2(136, 30), new Vector2(118, 0));
                traitHeadingCount.alignment = TextAnchor.MiddleRight;
            }
            traitHeadingCount.text = status;
            traitHeadingCount.color = accent;
            var titleRect = traitLines[0].body.rectTransform;
            titleRect.sizeDelta -= new Vector2(144, 0);
            titleRect.anchoredPosition -= new Vector2(72, 0);
            traitHeadingIcon.rectTransform.anchoredPosition = new Vector2(31 - TraitPanelWidth / 2, heading.anchoredPosition.y);
            traitHeadingIcon.transform.SetAsLastSibling();
            if (progress.Length > 0) TraitLine(progress, gold, Color.clear, 14, pad: 2);
            var sections = description.Split(new[] { "\n\n" }, StringSplitOptions.None);
            foreach (var line in sections[0].Split('\n'))
            {
                int end = line.IndexOf(')');
                if (line.StartsWith("(") && end > 1 && int.TryParse(line.Substring(1, end - 1), out int step))
                {
                    bool active = tier == step;
                    TraitLine(line.Substring(end + 1).Trim(), active ? accent : step == 10 ? prism : step < tier ? bright : muted,
                        active ? Color.Lerp(Color.white, accent, .15f) : step == 10 ? TooltipLilac : band, 14, step.ToString(), selected: active);
                }
                else if (line.Contains('|')) TraitLine(line, accent, Color.clear, 13, "단계", 3);
                else TraitLine(Highlight(line), bright, Color.clear, 14, pad: 2);
            }
            ShowPlacementExample(unique);
            foreach (var section in sections.Skip(1))
            {
                int split = section.IndexOf('\n');
                bool final = key == SynergyTraits.Torrent || key == SynergyTraits.Nature;
                lineTop += 4;
                TraitLine("<b>" + section.Substring(0, split) + "</b>", final ? prism : accent,
                    final ? TooltipLilac : band, 15, pad: 2);
                string body = section.Substring(split + 1);
                if (body.Contains('|'))
                {
                    var rows = body.Split('\n');
                    for (int i = 0; i < rows.Length; i++)
                        TraitLine(rows[i], i == 0 ? accent : bright, i % 2 == 0 ? Color.clear : band, 14, pad: 2);
                }
                else TraitLine(string.Join("\n", body.Split('\n').Select(Highlight)), bright, Color.clear, 14, pad: 3);
            }
            TraitLine(special ? "고유 시너지 포켓몬" : SynergyTraits.CombatTraits.Contains(key) ? "직업 포켓몬" : "계열 포켓몬", accent, band, 13, pad: 2);
            for (int i = usedLines; i < traitLines.Count; i++) traitLines[i].strip.gameObject.SetActive(false);
            float height = lineTop + 14 + 34 * Mathf.CeilToInt(members / 9f);
            synergyTooltip.sizeDelta = traitPanel.sizeDelta = new Vector2(TraitPanelWidth, height);
            return height / 2 - lineTop - 20;
        }

        private void FitTraitTooltip()
        {
            var bounds = canvasRect.rect;
            var panel = synergyTooltip.rect;
            float scale = Mathf.Min(1, Mathf.Min((bounds.height - 12) / panel.height, (bounds.width - 12) / panel.width));
            synergyTooltip.localScale = Vector3.one * scale;
            var pos = synergyTooltip.localPosition;
            pos.x += (hoveredUnitTrait != null ? 1 : -1) * panel.width * (1 - scale) / 2;
            pos.x = Mathf.Clamp(pos.x, bounds.xMin + 6 - panel.xMin * scale, bounds.xMax - 6 - panel.xMax * scale);
            pos.y = Mathf.Clamp(pos.y, bounds.yMin + 6 - panel.yMin * scale, bounds.yMax - 6 - panel.yMax * scale);
            synergyTooltip.localPosition = pos;
        }
    }
}
