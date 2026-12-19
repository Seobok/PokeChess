using System;
using System.Collections.Generic;
using System.Linq;
using PokeChess.Core.Battle;
using PokeChess.Core.Board;
using PokeChess.Core.Match;
using PokeChess.Core.Pokemon;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace PokeChess.Client.UI
{
    public sealed partial class PlacementSandboxView
    {
        private const int SynergiesPerPage = 8;
        private const string RepresentativeRule = "\n\n대표 선정\n같은 진화 계열에서는 진화 단계가 높은 한 마리가 대표가 됩니다. 진화 단계가 같으면 성급이 높은 쪽이 우선입니다.";
        private static readonly (string name, string[] species, string description)[] UniqueSynergies =
        {
            ("텍스처", new[] { "porygon" },
                "폴리곤과 같은 줄의 바로 왼쪽과 오른쪽에 기본 계열이 같은 아군이 있으면 폴리곤도 그 계열을 얻습니다." +
                "\n\n복사 규칙\n신비 계열은 유지됩니다. 이미 가진 계열은 중복으로 세지 않습니다.\n직업과 상징으로 얻은 계열은 복사할 수 없습니다. 폴리곤마다 양옆의 아군을 따로 확인합니다."),
            ("승선", new[] { "lapras" },
                "전투가 시작되면 대표 라프라스의 바로 오른쪽 아군이 탑승합니다. 승객은 하선할 때까지 전투에 참여하지 않습니다." +
                "\n\n승선 보너스\n라프라스는 승객 최대 체력의 15%와 공격력의 20%를 얻습니다. 하선 후에도 전투가 끝날 때까지 유지됩니다." +
                "\n\n하선\n라프라스의 체력이 75% 미만이 되거나 군중 제어에 걸리거나 쓰러지면 승객이 내립니다. 실명과 혼란도 포함됩니다." +
                "\n승객은 라프라스 뒤쪽에 내리고, 자리가 없으면 가장 가까운 빈칸에 내립니다. 4초간 승객 최대 체력의 15%만큼 보호막을 얻습니다." + RepresentativeRule),
            ("움직이지 않는 산", new[] { "snorlax" },
                "모든 잠만보는 강제 이동에 면역입니다. 대표 잠만보는 전투 시작 시 뒤쪽에 인접한 아군을 최대 2명까지 보호합니다." +
                "\n\n아군 보호\n강제 이동 방어  보호받는 아군마다 첫 강제 이동을 한 번 막습니다. 기절이나 수면은 막지 못합니다." +
                "\n보호막  대표 잠만보가 스킬을 마치면 4초간 보호받는 아군 각자 최대 체력의 10%만큼 보호막을 얻습니다." +
                "\n전투 중 이동해도 보호 대상은 바뀌지 않습니다." + RepresentativeRule),
            ("왕가의 결속", new[] { "nidoran-f", "nidoran-m" },
                "니도란♀와 니도란♂ 계열의 대표가 모두 전장에 살아 있으면 한쪽이 스킬을 마칠 때 다른 쪽이 추가 공격을 합니다." +
                "\n\n왕의 일격 · 암컷이 스킬을 마치면\n수컷이 대상에게 물리 피해를 줍니다. 주변 1칸의 다른 적에게는 절반의 피해를 줍니다." +
                "\n\n여왕의 독지대 · 수컷이 스킬을 마치면\n암컷이 대상 주변 1칸에 3초간 독지대를 만듭니다. 안에 있는 적은 매초 특수 피해를 받고 20% 느려집니다." +
                "\n\n추가 공격자의 성급별 피해\n성급|왕의 일격|독지대 · 매초\n1성|90|30\n2성|130|45\n3성|175|60" +
                "\n\n연계 규칙\n대상  스킬 사용자가 노리는 적을 공격합니다. 대상이 없으면 가장 가까운 적을 선택합니다.\n재사용 대기시간  두 효과는 각각 6초입니다." + RepresentativeRule),
            ("스타팅", new[] { "bulbasaur", "charmander", "squirtle" },
                "이상해씨, 파이리, 꼬부기 중 서로 다른 두 진화 계열부터 발동합니다. 진화한 포켓몬도 포함됩니다." +
                "\n(2) 적 처치에 관여한 스타팅 대표가 각각 에너지 15를 얻습니다." +
                "\n(3) 에너지 효과에 더해, 스타팅 대표가 적 처치에 관여하면 살아 있는 대표 중 현재 체력이 가장 낮은 한 마리가 최대 체력의 10%를 회복합니다." +
                "\n\n회복 규칙\n처치에 관여하지 않은 대표도 회복할 수 있습니다. 여러 대표가 함께 처치해도 적 한 마리당 한 번만 회복합니다." + RepresentativeRule)
        };

        private sealed class SynergyHudRow
        {
            public UnityEngine.UI.Image Image, Icon, Gear;
            public UnityEngine.UI.Text Name, Count, Glyph;
            public string Key;
        }

        private readonly SynergyHudRow[] synergyRows = new SynergyHudRow[SynergiesPerPage];
        private readonly List<(UnityEngine.UI.Image Slot, UnityEngine.UI.Image OwnedBackground, UnityEngine.UI.Image Frame)> synergyPortraits =
            new List<(UnityEngine.UI.Image, UnityEngine.UI.Image, UnityEngine.UI.Image)>();
        private readonly List<UnityEngine.UI.Image> synergyTargetMarks = new List<UnityEngine.UI.Image>();
        private IReadOnlyList<PokemonDefinition> synergyRoster;
        private SynergyPanelIcons synergyPanelIcons;
        private (string id, string species, BoardPosition cell, string[] traits, int stage, int rank, string target)[] synergyBoard;
        private (string key, string name, int count, int next, int tier, int unique)[] synergyEntries;
        private UnityEngine.UI.Button synergyPrev, synergyNext;
        private UnityEngine.UI.Button[] mysticOriginChoices;
        private bool mysticChoiceAvailable;
        private RectTransform synergyPager, synergyTargetPanel, mysticOriginVisuals;
        private UnityEngine.UI.Text synergyPageLabel, synergyTargetTitle,
            synergyTargetSource, synergyTargetCurrent, synergyTargetEffect;
        private UnityEngine.UI.Image synergyLink, synergySourcePortrait, synergyCurrentPortrait;
        private Sprite synergyRowDefault, synergyRowInactive, synergyRowSelected, synergyPortraitSlot,
            synergyPortraitDeployed, synergyHex;
        private string synergyTargetKey, synergyTargetSourceId, synergyTooltipSignature;
        private int synergyPage;
        private PokemonDefinition hoveredSynergyPokemon;
        private string[] synergyMembers = Array.Empty<string>();
        public string SynergyDisplay => string.Join(" | ", synergyRows.Where(row => row != null && row.Image.gameObject.activeSelf)
            .Select(row => row.Name.text + " " + row.Count.text));

        private static Sprite SynergySprite(string name) => Resources.Load<Sprite>("SynergyHud/Synergy" + name);

        private UnityEngine.UI.Image SynergyImage(string name, Transform parent, Vector2 size, Vector2 position, Sprite sprite)
        {
            var image = HudImage(name, parent, size, position, Color.white);
            image.sprite = sprite;
            UiPrefab.ApplySlicing(image);
            return image;
        }

        private void BindSynergyHud()
        {
            synergyRoster = PokeChess.Content.GameContent.CreateDefinitions().ToArray();
            synergyRowDefault = SynergySprite("Row");
            synergyRowInactive = SynergySprite("RowInactive");
            synergyRowSelected = SynergySprite("RowSelected");
            synergyPortraitSlot = SynergySprite("PortraitSlot");
            synergyPortraitDeployed = SynergySprite("PortraitDeployed");
            synergyHex = SynergySprite("TargetHex");

            synergyRoot = UiPrefab.Instantiate("Synergies", MatchLayer(MatchUiLayer.Hud), itemFont);
            synergyPanelIcons = synergyRoot.GetComponent<SynergyPanelIcons>();
            for (int i = 0; i < synergyRows.Length; i++)
            {
                var image = UiPrefab.Get<UnityEngine.UI.Image>(synergyRoot, $"SynergyRow_{i}");
                var root = image.transform;
                var row = synergyRows[i] = new SynergyHudRow
                {
                    Image = image,
                    Icon = UiPrefab.Get<UnityEngine.UI.Image>(root, "Mark"),
                    Glyph = UiPrefab.Get<UnityEngine.UI.Text>(root, "Mark/Glyph"),
                    Name = UiPrefab.Get<UnityEngine.UI.Text>(root, "Name"),
                    Count = UiPrefab.Get<UnityEngine.UI.Text>(root, "Count"),
                    Gear = UiPrefab.Get<UnityEngine.UI.Image>(root, "Gear")
                };
                row.Icon.preserveAspect = true;
                var events = image.gameObject.AddComponent<EventTrigger>();
                AddSynergyRowEvent(events, EventTriggerType.PointerEnter, _ =>
                {
                    synergyHovered = row.Key;
                    RefreshSynergyRows();
                });
                AddSynergyRowEvent(events, EventTriggerType.PointerClick, data =>
                {
                    if (data is PointerEventData pointer && pointer.button == PointerEventData.InputButton.Left)
                        OpenSynergyTarget(row.Key);
                });
            }
            synergyPager = UiPrefab.Get<RectTransform>(synergyRoot, "SynergyPages");
            synergyPageLabel = UiPrefab.Get<UnityEngine.UI.Text>(synergyPager, "PageBadge/Page");
            synergyPrev = BindSynergyPageButton("PreviousPage", -1);
            synergyNext = BindSynergyPageButton("NextPage", 1);
            UiPrefab.Get<UnityEngine.UI.Text>(synergyRoot, "SynergyProgress").gameObject.SetActive(false);

            synergyTooltip = UiPrefab.Instantiate("SynergyHelp", MatchLayer(MatchUiLayer.Tooltip), itemFont);
            synergyRoot.GetComponent<UnityEngine.UI.Image>().raycastTarget = true;
            synergyTooltip.GetComponent<UnityEngine.UI.Image>().raycastTarget = true;
            AddSynergyRowEvent(synergyRoot.gameObject.AddComponent<EventTrigger>(), EventTriggerType.PointerExit, EndSynergyHover);
            AddSynergyRowEvent(synergyTooltip.gameObject.AddComponent<EventTrigger>(), EventTriggerType.PointerExit, EndSynergyHover);
            foreach (Transform child in synergyTooltip) child.gameObject.SetActive(false);
            synergyTooltip.GetComponent<UnityEngine.UI.Image>().color = Color.clear;
            traitPanel = HudImage("TraitPanel", synergyTooltip, Vector2.zero, Vector2.zero,
                new Color32(19, 29, 51, 255)).rectTransform;
            FrameTooltip(traitPanel);

            synergyTargetPanel = UiPrefab.Instantiate("SynergyTargetPanel", MatchLayer(MatchUiLayer.Popup), itemFont);
            synergyTargetTitle = UiPrefab.Get<UnityEngine.UI.Text>(synergyTargetPanel, "Header/Title");
            synergySourcePortrait = UiPrefab.Get<UnityEngine.UI.Image>(synergyTargetPanel, "SourcePortrait");
            synergyTargetSource = UiPrefab.Get<UnityEngine.UI.Text>(synergyTargetPanel, "Source");
            synergyCurrentPortrait = UiPrefab.Get<UnityEngine.UI.Image>(synergyTargetPanel, "TargetPortrait");
            synergyTargetCurrent = UiPrefab.Get<UnityEngine.UI.Text>(synergyTargetPanel, "CurrentTarget");
            synergyTargetEffect = UiPrefab.Get<UnityEngine.UI.Text>(synergyTargetPanel, "Effect");

            mysticOriginVisuals = Rect("MysticOriginVisuals", synergyTargetPanel, new Vector2(30, 30), new Vector2(-76, -43));
            mysticOriginChoices = SynergyTraits.Origins.Select((origin, index) =>
            {
                var button = ActionButton(TraitName(origin), new Vector2(44, 23),
                    new Vector2((index % 4 - 1.5f) * 47, 16 - index / 4 * 26), () => ChooseMysticOrigin(origin));
                button.transform.SetParent(synergyTargetPanel, false);
                button.GetComponentInChildren<UnityEngine.UI.Text>().font = synergyTargetEffect.font;
                button.gameObject.SetActive(false);
                return button;
            }).ToArray();
        }

        private static void AddSynergyRowEvent(EventTrigger events, EventTriggerType type, Action<BaseEventData> callback)
        {
            var entry = new EventTrigger.Entry { eventID = type };
            entry.callback.AddListener(data => callback(data));
            events.triggers.Add(entry);
        }

        private void EndSynergyHover(BaseEventData data)
        {
            var hit = (data as PointerEventData)?.pointerCurrentRaycast.gameObject;
            if (hit != null && (hit.transform.IsChildOf(synergyRoot) || hit.transform.IsChildOf(synergyTooltip)))
                return;

            synergyHovered = null;
            RefreshSynergyRows();
        }

        private void AlignSynergyTooltip()
        {
            if (hoveredUnitTrait != null && detailPopup != null)
            {
                var edge = canvasRect.InverseTransformPoint(detailPopup.TransformPoint(
                    new Vector2(detailPopup.rect.xMin, detailPopup.rect.yMax)));
                synergyTooltip.localPosition = new Vector3(edge.x - synergyTooltip.rect.xMax,
                    edge.y - synergyTooltip.rect.yMax, synergyTooltip.localPosition.z);
                return;
            }
            var corner = canvasRect.InverseTransformPoint(synergyRoot.TransformPoint(
                new Vector2(synergyRoot.rect.xMax, synergyRoot.rect.yMax)));
            synergyTooltip.localPosition = new Vector3(corner.x - synergyTooltip.rect.xMin,
                corner.y - synergyTooltip.rect.yMax, synergyTooltip.localPosition.z);
        }

        private PokemonDefinition FindSynergyPokemon(string id)
        {
            if (catalog != null && catalog.TryGet(id, out var definition)) return definition;
            return PokeChess.Content.GameContent.CreateCatalog().TryGet(id, out definition) ? definition : null;
        }

        private void ShowSynergyPokemonPreview(int index)
        {
            if (!synergyTooltip.gameObject.activeInHierarchy || index >= synergyMembers.Length) return;
            hoveredSynergyPokemon = FindSynergyPokemon(synergyMembers[index]);
            HideUnitInfoHint();
            UpdateTablePresentation();
        }

        private bool RenderSynergyPokemonInfo()
        {
            if (hoveredSynergyPokemon == null || !synergyTooltip.gameObject.activeInHierarchy) return false;
            var stats = RankRules.Default.Apply(hoveredSynergyPokemon, UnitRank.One);
            RenderUnitInfoIcons(hoveredSynergyPokemon, UnitRank.One, stats, stats.MaxHP, stats.MaxHP,
                stats.StartingEnergy, stats.MaxEnergy, 0, Array.Empty<string>(), baseStats: true);
            unitDetailHeader.text = "시너지 포켓몬";
            return true;
        }

        private void HideSynergyPokemonPreview()
        {
            if (hoveredSynergyPokemon == null) return;
            hoveredSynergyPokemon = null;
            HideUnitInfoHint();
            if (selectedUnitId != null)
            {
                if (!IsOnlineMatch) RenderUnitContext();
                else if (onlineService.LocalMatchState != null && onlineService.PublicState != null)
                    RenderOnlineContext(onlineService.LocalMatchState, onlineService.PublicState);
            }
            UpdateTablePresentation();
        }

        private UnityEngine.UI.Button BindSynergyPageButton(string name, int step)
        {
            return UiPrefab.Bind(synergyPager, name, () =>
            {
                synergyPage += step;
                synergyHovered = null;
                RefreshSynergyRows();
            });
        }

        private void RenderSynergies(IReadOnlyList<SynergyCount> counts, bool visible)
        {
            visible=visible&&synergyWindowOpen&&BoardObjectWindowsAllowed;
            synergyRoot.gameObject.SetActive(visible);
            if (!visible) ClearTraitHighlights();
            if (!visible)
            {
                synergyHovered = null;
                synergyTooltip.gameObject.SetActive(false);
                synergyTooltipSignature = null;
                HideSynergyPokemonPreview();
                CloseSynergyTarget();
                return;
            }

            if (IsOnlineMatch)
            {
                var owner = onlineService.LocalMatchState;
                var observed = onlineService.PublicState.players.FirstOrDefault(p => p.id == onlineService.WatchingPlayerId);
                synergyBoard = (observed?.board ?? Array.Empty<PublicBoardUnit>()).Select(unit =>
                    (unit.id, unit.definitionId, new BoardPosition(unit.column, unit.row), unit.synergyIds ?? SynergyTraits.ForPokemon(unit.definitionId).ToArray(),
                        unit.evolutionStage, unit.rank, owner?.playerId == observed?.id ? owner?.units.FirstOrDefault(u => u.id == unit.id)?.synergyTargetId : null)).ToArray();
            }
            else
            {
                var player = ViewedPlayer;
                synergyBoard = player.Units.Where(unit => unit.Placement.Kind == PlacementKind.Board).Select(unit =>
                    (unit.InstanceId, unit.DefinitionId, unit.Placement.Position.Value, SynergyPreparation.Traits(unit, catalog, player),
                        unit.EvolutionStage, (int)unit.Rank, unit.SynergyTargetId)).ToArray();
            }

            var families = new HashSet<string>(synergyBoard.Select(unit => SynergyTraits.Family(unit.species)));
            var unique = UniqueSynergies.Select((data, i) => (data, i))
                .Select(entry => (entry.data, entry.i, count: entry.data.species.Count(id => families.Contains(SynergyTraits.Family(id)))))
                .Where(entry => entry.count > 0)
                .Select(entry => ("unique-" + entry.i, entry.data.name, entry.count,
                    entry.i == 4 && entry.count < 2 ? 2 : entry.data.species.Length,
                    entry.i == 4 ? (entry.count >= 3 ? 3 : entry.count >= 2 ? 2 : 0) : entry.count == entry.data.species.Length ? 1 : 0, entry.i));
            var ownerState = IsOnlineMatch ? onlineService.LocalMatchState : null;
            bool viewingOwnBoard = IsOnlineMatch ? ownerState != null && onlineService.WatchingPlayerId == ownerState.playerId
                : localViewedPlayerId == "p1";
            bool earnedMysticChoice = viewingOwnBoard && (IsOnlineMatch
                ? ownerState.phase == MatchPhase.Preparation && ownerState.mysticTier >= 6 &&
                    SynergyProgress.IsFreeRerollAvailable(ownerState.freeRerollRound, ownerState.round)
                : Match.Phase == MatchPhase.Preparation && Player.Synergy.MysticTier >= 6 &&
                    SynergyProgress.IsFreeRerollAvailable(Player.Synergy.FreeRerollRound, Match.RoundNumber));
            mysticChoiceAvailable = viewingOwnBoard &&
                (earnedMysticChoice || counts.Any(c => c.TraitId == SynergyTraits.Mystic && c.Tier >= 6));
            var normal = counts.Where(c => c.Count > 0 || earnedMysticChoice && c.TraitId == SynergyTraits.Mystic)
                .OrderByDescending(c => Array.IndexOf(SynergyTraits.Thresholds(c.TraitId), c.Tier))
                .ThenByDescending(c => c.Count)
                .Select(c => (c.TraitId, TraitName(c.TraitId), c.Count, c.NextThreshold == 0 ? c.Tier : c.NextThreshold, c.Tier, -1));
            synergyEntries = unique.Where(e=>e.Item5>0).Concat(normal.Where(e=>e.Tier>0))
                .Concat(unique.Where(e=>e.Item5==0)).Concat(normal.Where(e=>e.Tier==0)).ToArray();
            TrackTierChanges();
            RefreshSynergyRows();
            RenderSynergyTarget();
        }

        private void RefreshSynergyRows()
        {
            if (synergyEntries == null) return;
            int pages = Math.Max(1, (synergyEntries.Length + SynergiesPerPage - 1) / SynergiesPerPage);
            synergyPage = Mathf.Clamp(synergyPage, 0, pages - 1);
            int offset = synergyPage * SynergiesPerPage;
            synergyRoot.sizeDelta = new Vector2(synergyRoot.sizeDelta.x, 14 + SynergiesPerPage * 37 + 28);
            synergyPager.anchoredPosition = new Vector2(0, -14 - SynergiesPerPage * 37 - 12);
            for (int i = 0; i < synergyRows.Length; i++)
            {
                var row = synergyRows[i];
                bool present = offset + i < synergyEntries.Length;
                if (row.Image.gameObject.activeSelf != present) row.Image.gameObject.SetActive(present);
                if (!present) { row.Key = null; continue; }
                var entry = synergyEntries[offset + i];
                row.Key = entry.key;
                bool selected = entry.key == synergyTargetKey || entry.key == synergyHovered;
                row.Image.sprite = selected ? synergyRowSelected : entry.tier > 0 ? synergyRowDefault : synergyRowInactive;
                row.Name.text = entry.name;
                row.Count.text = $"{entry.count} / {entry.next}";
                row.Gear.gameObject.SetActive(CanConfigureSynergyRow(entry.key, entry.unique) && CanChooseSynergyTarget());
                row.Count.rectTransform.anchoredPosition = new Vector2(row.Gear.gameObject.activeSelf ? 28 : 38, 0);
                row.Icon.sprite = synergyPanelIcons?.Find(entry.key);
                row.Icon.enabled = row.Icon.sprite != null;
                row.Glyph.gameObject.SetActive(!row.Icon.enabled);
                row.Glyph.text = SynergyMark(entry.key, entry.name);
            }
            synergyPager.gameObject.SetActive(pages > 1);
            synergyPageLabel.text = $"{synergyPage + 1} / {pages}";
            synergyPrev.interactable = synergyPage > 0;
            synergyNext.interactable = synergyPage + 1 < pages;
            string hoveredKey = hoveredUnitTrait ?? synergyHovered;
            var hovered = synergyEntries.FirstOrDefault(entry => entry.key == hoveredKey);
            if (hovered.key == null && hoveredUnitTrait != null)
            {
                if (hoveredUnitTrait.StartsWith("unique-", StringComparison.Ordinal) &&
                    int.TryParse(hoveredUnitTrait.Substring(7), out int unique) && unique >= 0 && unique < UniqueSynergies.Length)
                    hovered = (hoveredUnitTrait, UniqueSynergies[unique].name, 0, UniqueSynergies[unique].species.Length, 0, unique);
                else
                {
                    var thresholds = SynergyTraits.Thresholds(hoveredUnitTrait);
                    hovered = (hoveredUnitTrait, TraitName(hoveredUnitTrait), 0, thresholds.FirstOrDefault(), 0, -1);
                }
            }
            bool showTooltip = hovered.key != null && synergyTargetKey == null && (hoveredUnitTrait != null || synergyRows.Any(row => row.Key == hovered.key));
            synergyTooltip.gameObject.SetActive(showTooltip);
            HighlightTraitMembers(showTooltip ? synergyHovered : null);
            if (showTooltip)
            {
                RenderSynergyTooltip(hovered);
                AlignSynergyTooltip();
                FitTraitTooltip();
            }
            else
            {
                synergyTooltipSignature = null;
                HideSynergyPokemonPreview();
            }
        }

        private static string SynergyMark(string key, string name) => key switch
        {
            SynergyTraits.Storm => "⚡", SynergyTraits.Nature => "◆", SynergyTraits.Earth => "▲",
            SynergyTraits.Guardian => "⬟", SynergyTraits.Duelist => "⚔",
            SynergyTraits.Torrent => "●", SynergyTraits.Mystic => "✦", _ => name.Substring(0, 1)
        };

        private void RenderSynergyTooltip((string key, string name, int count, int next, int tier, int unique) entry)
        {
            string signature = entry.key + ":" + entry.count + ":" + string.Join(",", synergyBoard.Select(unit => unit.species + "/" + string.Join("/", unit.traits)));
            string progress = entry.unique < 0 ? OriginProgress(entry.key) : "";
            signature += "|" + progress;
            if (signature == synergyTooltipSignature) return;
            synergyTooltipSignature = signature;
            HideSynergyPokemonPreview();
            var deployed = synergyBoard.Where(unit => entry.unique >= 0
                ? UniqueSynergies[entry.unique].species.Any(species => SynergyTraits.Family(species) == SynergyTraits.Family(unit.species))
                : unit.traits.Contains(entry.key)).Select(unit => unit.species).ToArray();
            var membership = synergyRoster.Where(definition => entry.unique >= 0
                    ? UniqueSynergies[entry.unique].species.Any(species => SynergyTraits.Family(species) == SynergyTraits.Family(definition.Id))
                    : definition.TraitIds.Contains(entry.key)).Select(definition => definition.Id)
                .Concat(deployed).GroupBy(SynergyTraits.Family)
                .Select(group => deployed.FirstOrDefault(id => SynergyTraits.Family(id) == group.Key) ??
                    group.OrderBy(PokeChess.Content.GameContent.Stage).First()).ToArray();
            float firstY = RenderTraitTooltip(entry.key, entry.name, entry.count, entry.tier, progress, membership.Length, entry.unique);
            RenderSynergyPortraits(membership, deployed, firstY);
            synergyTooltip.SetAsLastSibling();
        }


        private void RenderSynergyPortraits(string[] members, string[] deployed, float firstY)
        {
            synergyMembers = members;
            const int columns = 9;
            for (int i = 0; i < members.Length; i++)
            {
                if (i == synergyPortraits.Count)
                {
                    var slot = SynergyImage("Portrait_" + i, synergyTooltip, new Vector2(32, 32), Vector2.zero, synergyPortraitSlot);
                    var ownedBackground = HudImage("OwnedBackground", slot.transform, new Vector2(26, 26),
                        Vector2.zero, new Color32(255, 235, 108, 255));
                    SynergyImage("Pokemon", slot.transform, new Vector2(26, 26), Vector2.zero, null).preserveAspect = true;
                    var costFrame = SynergyImage("CostFrame", slot.transform, slot.rectTransform.sizeDelta, Vector2.zero, null);
                    costFrame.preserveAspect = true;
                    synergyPortraits.Add((slot, ownedBackground, costFrame));
                    slot.raycastTarget = true;
                    int index = i;
                    var events = slot.gameObject.AddComponent<EventTrigger>();
                    AddSynergyRowEvent(events, EventTriggerType.PointerEnter, _ => ShowSynergyPokemonPreview(index));
                    AddSynergyRowEvent(events, EventTriggerType.PointerExit, _ => HideSynergyPokemonPreview());
                }
                var (portrait, background, frame) = synergyPortraits[i];
                portrait.gameObject.SetActive(true);
                background.gameObject.SetActive(deployed.Contains(members[i]));
                portrait.sprite = deployed.Contains(members[i]) ? synergyPortraitDeployed : synergyPortraitSlot;
                var definition = FindSynergyPokemon(members[i]);
                frame.sprite = synergyPanelIcons?.FindPortraitCostFrame(definition?.Cost ?? 0);
                frame.enabled = frame.sprite != null;
                portrait.rectTransform.anchoredPosition = new Vector2(-140 + i % columns * 35, firstY - i / columns * 34);
                SetEvolutionPortrait(portrait.transform.Find("Pokemon").GetComponent<UnityEngine.UI.Image>(), members[i]);
            }
            for (int i = members.Length; i < synergyPortraits.Count; i++) synergyPortraits[i].Slot.gameObject.SetActive(false);
        }

        private bool CanChooseSynergyTarget() => IsOnlineMatch
            ? OnlineInputReady && onlineService.LocalMatchState?.phase == MatchPhase.Preparation &&
                onlineService.WatchingPlayerId == onlineService.LocalMatchState.playerId
            : Match?.Phase == MatchPhase.Preparation && localViewedPlayerId == "p1" && !Player.IsEliminated &&
                !busy && !RoundLoop.NextPreparationPending && Simulation?.Status != SimulationStatus.Running;

        private bool CanConfigureSynergyRow(string key, int unique) =>
            key == SynergyTraits.Mystic && mysticChoiceAvailable;

        private void ChooseMysticOrigin(string origin)
        {
            if (synergyTargetKey != SynergyTraits.Mystic || !mysticChoiceAvailable || !CanChooseSynergyTarget()) return;
            if (IsOnlineMatch)
            {
                SendOnlineCommand(MatchCommandKind.ConfigureSynergy, command => { command.bench = 2; command.itemId = origin; });
                return;
            }
            var result = commands.ConfigureSynergy(2, null, origin);
            Feedback(result.Accepted ? "예언: " + TraitName(origin) : result.Message);
            Render();
        }

        private void OpenSynergyTarget(string key)
        {
            if (!CanChooseSynergyTarget() || synergyEntries == null || key == null) return;
            var entry = synergyEntries.FirstOrDefault(item => item.key == key);
            if (entry.key == null || !CanConfigureSynergyRow(entry.key, entry.unique)) return;
            if (synergyTargetKey == key)
            {
                CloseSynergyTarget();
                RefreshSynergyRows();
                return;
            }
            string sourceId = null;
            if (entry.unique >= 0)
            {
                string family = SynergyTraits.Family(UniqueSynergies[entry.unique].species[0]);
                var source = synergyBoard.Where(unit => SynergyTraits.Family(unit.species) == family)
                    .OrderByDescending(unit => unit.stage).ThenByDescending(unit => unit.rank).ThenBy(unit => unit.id, StringComparer.Ordinal).FirstOrDefault();
                if (source.id == null) return;
                sourceId = source.id;
            }
            CloseSynergyTarget();
            if (key == SynergyTraits.Mystic) synergySettings.gameObject.SetActive(false);
            DeselectUnit();
            synergyTargetKey = key;
            synergyTargetSourceId = sourceId;
            synergyHovered = null;
            RefreshSynergyRows();
            RenderSynergyTarget();
        }

        private bool IsSynergyCandidate((string id, string species, BoardPosition cell, string[] traits, int stage, int rank, string target) source,
            (string id, string species, BoardPosition cell, string[] traits, int stage, int rank, string target) candidate)
            => candidate.id != source.id && (synergyTargetKey == "unique-0" || HexCoordinates.Distance(source.cell, candidate.cell) == 1);

        private bool TrySelectSynergyTarget(string id)
        {
            if (synergyTargetSourceId == null) return false;
            var source = synergyBoard.FirstOrDefault(unit => unit.id == synergyTargetSourceId);
            var candidate = synergyBoard.FirstOrDefault(unit => unit.id == id);
            if (!CanChooseSynergyTarget() || source.id == null || candidate.id == null || !IsSynergyCandidate(source, candidate)) return true;
            if (IsOnlineMatch)
                SendOnlineCommand(MatchCommandKind.ConfigureSynergy, command => { command.bench = 0; command.unitId = source.id; command.itemId = candidate.id; });
            else
            {
                Feedback(commands.ConfigureSynergy(0, source.id, candidate.id).Message);
                Render();
            }
            return true;
        }

        private void RenderSynergyTarget()
        {
            if (synergyTargetKey == null) return;
            var source = synergyBoard.FirstOrDefault(unit => unit.id == synergyTargetSourceId);
            bool mystic = synergyTargetKey == SynergyTraits.Mystic;
            if ((mystic ? !mysticChoiceAvailable : source.id == null) ||
                IsDragging || IsItemDragging || Keyboard.current?.escapeKey.wasPressedThisFrame == true ||
                (!CanChooseSynergyTarget() && !(IsOnlineMatch && onlineService.PendingCommand != null &&
                    onlineService.LocalMatchState?.phase == MatchPhase.Preparation && onlineService.WatchingPlayerId == onlineService.LocalMatchState.playerId)))
            {
                CloseSynergyTarget();
                return;
            }
            synergyTargetPanel.gameObject.SetActive(true);
            synergyTargetPanel.SetAsLastSibling();
            synergyTargetSource.gameObject.SetActive(!mystic);
            synergyTargetCurrent.gameObject.SetActive(!mystic);
            synergySourcePortrait.gameObject.SetActive(!mystic);
            synergyCurrentPortrait.gameObject.SetActive(!mystic);
            mysticOriginVisuals.gameObject.SetActive(mystic);
            foreach (var button in mysticOriginChoices) button.gameObject.SetActive(mystic);
            if (mystic)
            {
                string prophecy = IsOnlineMatch ? onlineService.LocalMatchState.prophecyOrigin : Player.Synergy.ProphecyOrigin;
                synergyTargetTitle.text = "신비 예언 계열 설정";
                synergyTargetEffect.text = "현재 예언: " + (prophecy == null ? "없음" : TraitName(prophecy));
                for (int i = 0; i < mysticOriginChoices.Length; i++)
                    mysticOriginChoices[i].interactable = CanChooseSynergyTarget() && SynergyTraits.Origins[i] != prophecy;
                return;
            }
            var candidates = synergyBoard.Where(unit => IsSynergyCandidate(source, unit)).ToArray();
            var selected = candidates.FirstOrDefault(unit => unit.id == source.target);
            if (selected.id == null && source.target == null && synergyTargetKey == "unique-1")
                selected = candidates.OrderBy(unit => unit.id, StringComparer.Ordinal).FirstOrDefault();
            var layer = canvasRect.Find("PlacementArt");
            if (synergyLink == null)
                synergyLink = SynergyImage("SynergyLink", layer, Vector2.zero, Vector2.zero, SynergySprite("TargetLink"));
            synergyLink.gameObject.SetActive(selected.id != null);
            Vector2 origin = TablePoint(source.cell);
            if (selected.id != null)
            {
                Vector2 target = TablePoint(selected.cell);
                Vector2 delta = target - origin;
                synergyLink.rectTransform.anchoredPosition = (origin + target) * .5f;
                synergyLink.rectTransform.sizeDelta = new Vector2(delta.magnitude, 4);
                synergyLink.rectTransform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
            }
            SetSynergyTargetMark(0, origin, true, layer);
            for (int i = 0; i < candidates.Length; i++)
                SetSynergyTargetMark(i + 1, TablePoint(candidates[i].cell), candidates[i].id == selected.id, layer);
            for (int i = candidates.Length + 1; i < synergyTargetMarks.Count; i++) synergyTargetMarks[i].gameObject.SetActive(false);
            synergyTargetTitle.text = (synergyTargetKey == "unique-0" ? "텍스처" : "승선") + " 대상 설정";
            synergyTargetSource.text = KoreanInfo(source.species);
            SetEvolutionPortrait(synergySourcePortrait, source.species);
            if (selected.id != null) SetEvolutionPortrait(synergyCurrentPortrait, selected.species);
            else synergyCurrentPortrait.enabled = false;
            synergyTargetCurrent.text = "현재 대상: " + (selected.id == null ? "없음" : KoreanInfo(selected.species));
            string copied = selected.id == null ? null : catalog.Get(selected.species).TraitIds.FirstOrDefault(SynergyTraits.Origins.Contains);
            synergyTargetEffect.text = synergyTargetKey == "unique-0" && copied != null
                ? "복사 계열: " + TraitName(copied)
                : candidates.Length == 0 ? "선택 가능한 아군 없음" : "보드에서 아군을 선택하세요";
        }

        private void SetSynergyTargetMark(int index, Vector2 position, bool strong, Transform layer)
        {
            if (index == synergyTargetMarks.Count)
                synergyTargetMarks.Add(SynergyImage("SynergyTargetHex", layer, BoardCellSize, Vector2.zero, synergyHex));
            var mark = synergyTargetMarks[index];
            mark.gameObject.SetActive(true);
            mark.rectTransform.anchoredPosition = position;
            mark.color = new Color(1, 1, 1, strong ? 1 : .42f);
        }

        private void CloseSynergyTarget()
        {
            synergyTargetKey = synergyTargetSourceId = null;
            if (synergyTargetPanel != null) synergyTargetPanel.gameObject.SetActive(false);
            if (synergyLink != null) synergyLink.gameObject.SetActive(false);
            foreach (var mark in synergyTargetMarks) mark.gameObject.SetActive(false);
        }
    }
}
