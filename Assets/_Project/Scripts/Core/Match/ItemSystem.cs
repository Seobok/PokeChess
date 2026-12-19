using System;
using System.Collections.Generic;
using System.Linq;
using PokeChess.Core.Battle;
using PokeChess.Core.Pokemon;
using PokeChess.Core.Random;

namespace PokeChess.Core.Match
{
    public sealed class ItemDefinition
    {
        public string Id { get; }
        public string Name { get; }
        public string Description { get; }
        public string Role { get; }
        public bool IsComponent { get; }
        public string FirstComponent { get; }
        public string SecondComponent { get; }
        public bool IsCombinedGear => FirstComponent != null && SecondComponent != null &&
            !Id.StartsWith("emblem-", StringComparison.Ordinal);
        public string EmblemOrigin => Id.StartsWith("emblem-", StringComparison.Ordinal) ? Id.Substring(7) : null;
        public const string EmblemGuide = "계열 시너지가 비활성 상태여도 고유 효과는 적용됩니다.\n같은 진화 계열은 한 번만 집계됩니다.";
        private readonly string effectText;
        public string BasicEffect
        {
            get
            {
                var values = new List<string>();
                if (Stats.attack != 0) values.Add("공격력 +" + Stats.attack + "%");
                if (Stats.armor != 0) values.Add("방어력 +" + Stats.armor);
                if (Stats.power != 0) values.Add("주문력 +" + Stats.power);
                if (Stats.resistance != 0) values.Add((IsComponent || IsCombinedGear || EmblemOrigin != null ? "특수 방어력 +" : "마법 저항력 +") + Stats.resistance);
                if (Stats.speed != 0) values.Add((IsComponent || IsCombinedGear || EmblemOrigin != null ? "공격 속도 +" : "공격속도 +") + Stats.speed + "%");
                int crit = Stats.crit + (Id == "crafted-wide-lens" ? 15 : 0);
                if (crit != 0) values.Add("치명타 확률 +" + crit + "%p");
                if (Stats.hp != 0) values.Add((IsComponent || IsCombinedGear || EmblemOrigin != null ? "최대 체력 +" : "최대 HP +") + Stats.hp);
                if (Stats.energy != 0) values.Add("시작 에너지 +" + Stats.energy);
                return values.Count == 0 ? "없음" : string.Join(" · ", values);
            }
        }

        // Keep proc conditions with their effect; a duration alone is not a cooldown.
        public string CooldownAbility => Id switch
        {
            LeftoversId => Description,
            "exp-share" => Description,
            _ => "없음"
        };
        private const string LeftoversId = "leftovers";

        public string AdditionalEffect
        {
            get
            {
                if (IsComponent) return Id == ItemCatalog.Everstone ? Description : "없음";
                string effect = effectText;
                if (CooldownAbility != "없음") effect = effect.Replace(CooldownAbility, "").Trim();
                return effect.Length == 0 ? "없음" : effect;
            }
        }
        internal (int attack, int armor, int power, int resistance, int speed, int crit, int hp, int energy) Stats { get; }

        internal ItemDefinition(string id, string name, string description, string role,
            (int attack, int armor, int power, int resistance, int speed, int crit, int hp, int energy) stats = default,
            string firstComponent = null, string secondComponent = null, bool isComponent = false)
        {
            Id = id;
            Name = name;
            effectText = description;
            Role = role;
            Stats = stats;
            FirstComponent = firstComponent;
            SecondComponent = secondComponent;
            IsComponent = isComponent;
            Description = IsCombinedGear && BasicEffect != "없음"
                ? (description.Length == 0 ? BasicEffect : BasicEffect + "\n" + description)
                : description;
        }
    }

    // Instance IDs carry an immutable definition key so frozen battles and public snapshots
    // can resolve tools without consulting another player's private inventory.
    public static class ItemCatalog
    {
        public const string Everstone = "everstone", Moonstone = "moonstone";
        public const string Leftovers="leftovers",SitrusBerry="sitrus-berry",AssaultVest="assault-vest",
            FocusSash="focus-sash",WiseGlasses="wise-glasses",RockyHelmet="rocky-helmet",
            ChoiceScarf="choice-scarf",ExpShare="exp-share";
        public static IReadOnlyList<ItemDefinition> Components { get; } = Array.AsReadOnly(new[]
        {
            new ItemDefinition(Everstone, "변함없는돌", "단독 장착 효과 없음\n다른 재료와 조합하면 그 재료의 능력치를 가진 계열 상징을 만듭니다.\n변함없는돌 2개로 달의돌을 만듭니다.", "상징 조합 재료", isComponent: true),
            new ItemDefinition("x-attack", "플러스파워", "공격력 +10%", "조합 재료", (10, 0, 0, 0, 0, 0, 0, 0), isComponent: true),
            new ItemDefinition("x-defense", "디펜드업", "방어력 +20", "조합 재료", (0, 20, 0, 0, 0, 0, 0, 0), isComponent: true),
            new ItemDefinition("x-special", "스페셜업", "주문력 +10", "조합 재료", (0, 0, 10, 0, 0, 0, 0, 0), isComponent: true),
            new ItemDefinition("x-sp-def", "스페셜가드", "특수 방어력 +20", "조합 재료", (0, 0, 0, 20, 0, 0, 0, 0), isComponent: true),
            new ItemDefinition("x-speed", "스피드업", "공격 속도 +10%\n아이템 적용 시 공격 속도는 최대 초당 5회입니다.", "조합 재료", (0, 0, 0, 0, 10, 0, 0, 0), isComponent: true),
            new ItemDefinition("dire-hit", "크리티컬커터", "치명타 확률 +20%p\n치명타 확률이 100%를 넘으면 초과분의 50%가 치명타 피해량으로 전환됩니다.", "조합 재료", (0, 0, 0, 0, 0, 20, 0, 0), isComponent: true),
            new ItemDefinition("guard-spec", "이펙트가드", "최대 체력 +150", "조합 재료", (0, 0, 0, 0, 0, 0, 150, 0), isComponent: true),
            new ItemDefinition("pp-ether", "PP에이더", "시작 에너지 +15\n시작 에너지는 최대 에너지를 넘지 않습니다.", "조합 재료", (0, 0, 0, 0, 0, 0, 0, 15), isComponent: true),
        });

        private static readonly IReadOnlyList<ItemDefinition> Legacy =Array.AsReadOnly(new[]{
            new ItemDefinition(Leftovers,"먹다남은음식","3초마다 최대 HP의 4% 회복","앞줄 / 장기전"),
            new ItemDefinition(SitrusBerry,"자뭉열매","HP 40% 이하에서 최대 HP의 25% 회복 (전투당 1회)","생존"),
            new ItemDefinition(AssaultVest,"돌격조끼","특수(마법) 피해 25% 감소","특수 피해 대응"),
            new ItemDefinition(FocusSash,"기합의띠","첫 치명적 피해를 HP 1로 견디고 1초간 피해 차단","핵심 유닛 보호"),
            new ItemDefinition(WiseGlasses,"박식안경","직접 기술 피해 20% 증가","기술 딜러"),
            new ItemDefinition(RockyHelmet,"울퉁불퉁멧","실제로 받은 직접 피해의 20%를 반사 (지속/반사 제외)","앞줄 / 반격"),
            new ItemDefinition(ChoiceScarf,"구애스카프","공격 속도 25% 증가, 직접 기술 피해 15% 감소","기본 공격 딜러"),
            new ItemDefinition(ExpShare,"학습장치","인접 아군의 기술 발동 시 에너지 10 획득 (2초 쿨다운)","배치 / 기술 지원")} .Concat(SynergyTraits.Origins.Select(CreateStoneEmblem)).ToArray());
        public static IReadOnlyList<ItemDefinition> Completed { get; } = Array.AsReadOnly(new[]
        {
            new ItemDefinition(Moonstone, "달의돌", "보유 효과  달의돌 1개당 필드 배치 한도가 1 늘어납니다. 보관함에 있어도 적용됩니다.\n\n달빛의 행운  플레이어 전투에서 착용자가 피해를 준 적이 쓰러지면 10% 확률로 1골드를 얻습니다.\n소환수 제외 · 전투당 획득 제한 없음\n여러 개를 장착해도 착용자마다 같은 적에게 한 번만 판정합니다.", "배치 한도 · 달빛의 행운", firstComponent: Everstone, secondComponent: Everstone),
            new ItemDefinition("crafted-kings-rock", "왕의징표석", "", "AD 전사·AD 원거리", (50, 0, 0, 0, 0, 0, 0, 0), "x-attack", "x-attack"),
            new ItemDefinition("crafted-punching-glove", "펀치글러브", "기본 공격이 3회 적중할 때마다 최대 체력의 5%만큼 보호막을 더합니다.\n\n보호막 한도  아이템당 최대 체력의 25%\n지속시간  4초 · 보호막을 더하면 갱신", "AD 전사·AD 탱커", (15, 15, 0, 0, 0, 0, 0, 0), "x-attack", "x-defense"),
            new ItemDefinition("crafted-weakness-policy", "약점보험", "체력이 처음 60% 이하가 되면 1.25초간 은신해 적의 공격 대상에서 벗어납니다.\n은신이 끝나면 전투 종료까지 공격력 +20%, 주문력 +20을 얻습니다.\n\n전투당 1회 · 추가 장착 시 개당 은신 +0.25초", "AD 전사·AP 전사", (12, 0, 12, 0, 0, 0, 0, 0), "x-attack", "x-special"),
            new ItemDefinition("crafted-muscle-band", "힘의머리띠", "기본 공격 적중 시 공격력의 12%만큼 추가 물리 피해를 줍니다.\n직접 특수 피해를 받을 때마다 추가 피해 계수가 4%p 증가합니다.\n\n최대 5중첩 · 공격력의 32%\n지속시간  4초 · 직접 특수 피해를 받으면 갱신", "AD 전사·AD 원거리", (18, 0, 0, 15, 0, 0, 0, 0), "x-attack", "x-sp-def"),
            new ItemDefinition("crafted-metronome", "메트로놈", "기본 공격을 할 때마다 공격 속도가 4% 증가합니다.\n\n아이템당 최대 8중첩 · 공격 속도 +32%\n대상이 바뀌어도 전투 종료까지 유지됩니다.", "AD 전사·AD 원거리", (10, 0, 0, 0, 15, 0, 0, 0), "x-attack", "x-speed"),
            new ItemDefinition("crafted-expert-belt", "달인의띠", "직접 피해가 치명타로 적중할 때마다 대상이 받는 직접 피해와 지속 피해가 4% 증가합니다.\n\n대상별로 아이템당 최대 5중첩 · 피해 +20%\n지속시간  4초 · 치명타 적중 시 갱신", "AD 전사·AD 원거리", (15, 0, 0, 0, 0, 25, 0, 0), "x-attack", "dire-hit"),
            new ItemDefinition("crafted-shell-bell", "조개껍질방울", "기본 공격과 스킬로 적에게 입힌 실제 체력 피해의 일부를 회복합니다.\n\n단일 대상 피해  12% 회복\n광역·지속 피해  4% 회복\n보호막에 흡수된 피해는 제외합니다.", "AD 전사", (15, 0, 0, 0, 0, 0, 150, 0), "x-attack", "guard-spec"),
            new ItemDefinition("crafted-choice-band", "구애머리띠", "스킬 사용 시 5초간 기본 공격 피해가 25% 증가합니다.\n스킬을 다시 사용하면 지속시간이 갱신됩니다.", "AD 전사·AD 원거리", (15, 0, 0, 0, 0, 0, 0, 10), "x-attack", "pp-ether"),
            new ItemDefinition("crafted-rocky-helmet", "울퉁불퉁멧", "근접 기본 공격을 받을 때마다 공격자에게 자신의 최대 체력의 2.5%만큼 물리 피해를 반사합니다.", "AD 탱커·AP 탱커", (0, 35, 0, 0, 0, 0, 150, 0), "x-defense", "x-defense"),
            new ItemDefinition("crafted-wise-glasses", "박식안경", "현재 방어력의 30%만큼 추가 주문력을 얻습니다. 전투 중 방어력이 변하면 주문력도 함께 변합니다.\n\n추가 주문력  아이템당 최대 +30", "AP 탱커·AP 전사", (0, 15, 15, 0, 0, 0, 0, 0), "x-defense", "x-special"),
            new ItemDefinition("crafted-eviolite", "진화의휘석", "방어력과 특수 방어력이 각각 15% 증가합니다.\n아직 진화할 수 있는 포켓몬은 대신 두 방어력이 각각 30% 증가합니다.", "AD 탱커·AP 탱커", (0, 25, 0, 25, 0, 0, 0, 0), "x-defense", "x-sp-def"),
            new ItemDefinition("crafted-protective-pads", "방호패드", "기본 공격이 3회 적중할 때마다 3초간 받는 피해가 12% 감소합니다.\n그동안 반사 피해는 추가로 50% 감소합니다.\n\n고정 피해는 감소하지 않습니다.", "AD 전사·AD 탱커", (0, 20, 0, 0, 15, 0, 0, 0), "x-defense", "x-speed"),
            new ItemDefinition("crafted-focus-band", "기합의머리띠", "직접 피해를 4회 받을 때마다 보호막과 확정 치명타를 얻습니다. 보호막으로 막은 공격도 포함됩니다.\n\n보호막  최대 체력의 4%씩 더해 아이템당 20%까지 쌓입니다. 얻을 때마다 4초로 갱신됩니다.\n확정 치명타  기본 공격 1회분을 충전합니다. 아이템당 최대 3회까지 저장합니다.", "AD 탱커·AD 전사", (0, 20, 0, 0, 0, 20, 0, 0), "x-defense", "dire-hit"),
            new ItemDefinition("crafted-focus-sash", "기합의띠", "치명적인 피해를 무효화하고 1초간 피해에 면역이 됩니다. 이때는 행동할 수 없습니다.\n면역이 끝나면 최대 체력의 10%를 회복합니다.\n\n아이템당 전투 1회", "AD 탱커·AP 탱커", (0, 15, 0, 0, 0, 0, 200, 0), "x-defense", "guard-spec"),
            new ItemDefinition("crafted-lucky-egg", "행복의알", "기본 공격이 적중하거나 피해를 받을 때 얻는 에너지가 25% 증가합니다.", "AD 탱커·AP 탱커", (0, 15, 0, 0, 0, 0, 0, 20), "x-defense", "pp-ether"),
            new ItemDefinition("crafted-life-orb", "생명의구슬", "스킬 피해가 35% 증가합니다.\n스킬 사용을 완료할 때마다 최대 체력의 3%를 소모합니다. 이 효과로 체력이 1 미만으로 떨어지지 않습니다.", "AP 원거리·AP 전사", (0, 0, 25, 0, 0, 0, 0, 0), "x-special", "x-special"),
            new ItemDefinition("crafted-covert-cloak", "은밀망토", "충전을 1회 소모해 적이 부여하는 해로운 상태 효과를 하나 차단합니다.\n\n전투 시작  1회 충전\n스킬 사용  1회 추가 충전 · 아이템당 최대 2회", "AP 탱커·AP 원거리", (0, 0, 15, 20, 0, 0, 0, 0), "x-special", "x-sp-def"),
            new ItemDefinition("crafted-blunder-policy", "허탕보험", "스킬 사용 시 4초간 공격 속도가 25% 증가하고, 빗나갈 기본 공격 1회를 명중시킵니다.\n\n스킬을 다시 사용하면 지속시간이 갱신되고 명중 보정은 1회로 초기화됩니다.", "AP 전사·AP 원거리", (0, 0, 15, 0, 15, 0, 0, 0), "x-special", "x-speed"),
            new ItemDefinition("crafted-loaded-dice", "속임수주사위", "스킬 피해에도 치명타가 적용되고 스킬 치명타 피해 배율이 10%p 증가합니다.\n\n고정 피해에는 치명타가 적용되지 않습니다.", "AP 원거리·AP 전사", (0, 0, 25, 0, 0, 25, 0, 0), "x-special", "dire-hit"),
            new ItemDefinition("crafted-light-clay", "빛의점토", "자신이 생성하는 보호막의 흡수량이 25% 증가합니다.\n전투 시작 시 자신과 가장 가까운 아군 1명에게 5초간 자신의 최대 체력의 8%만큼 보호막을 부여합니다.\n\n1개 장착 시  자체 증가 효과를 포함해 10%", "AP 탱커·AP 원거리", (0, 0, 15, 0, 0, 0, 200, 0), "x-special", "guard-spec"),
            new ItemDefinition("crafted-choice-specs", "구애안경", "전투 중 첫 번째 스킬의 피해량, 보호막, 회복량과 주문력에 비례하는 강화·약화 효과가 45% 증가합니다.\n\n고정된 군중 제어 지속시간은 늘어나지 않습니다.", "AP 원거리·AP 탱커", (0, 0, 20, 0, 0, 0, 0, 10), "x-special", "pp-ether"),
            new ItemDefinition("crafted-assault-vest", "돌격조끼", "받는 스킬 피해가 20% 감소합니다.\n\n물리·특수 피해에 적용되며 고정 피해는 제외합니다.", "AD 탱커·AP 탱커", (0, 0, 0, 40, 0, 0, 150, 0), "x-sp-def", "x-sp-def"),
            new ItemDefinition("crafted-adrenaline-orb", "주눅구슬", "직접 특수 피해를 받을 때마다 공격 속도가 5% 증가합니다.\n\n아이템당 최대 8중첩 · 공격 속도 +40%\n지속시간  5초 · 직접 특수 피해를 받으면 갱신", "AD 전사·AP 탱커", (0, 0, 0, 15, 15, 0, 0, 0), "x-sp-def", "x-speed"),
            new ItemDefinition("crafted-wide-lens", "광각렌즈", "치명타로 판정된 기본 공격은 실명과 회피를 무시합니다.", "AD 전사·AD 원거리", (0, 0, 0, 15, 0, 20, 0, 0), "x-sp-def", "dire-hit"),
            new ItemDefinition("crafted-safety-goggles", "방진고글", "받는 광역 스킬 피해가 30% 감소합니다.\n가루와 포자 계열 스킬로 인한 상태이상에 면역이 됩니다.\n\n고정 피해는 감소하지 않습니다.", "AD 탱커·AP 탱커", (0, 0, 0, 25, 0, 0, 150, 0), "x-sp-def", "guard-spec"),
            new ItemDefinition("crafted-mental-herb", "멘탈허브", "기절, 수면, 혼란, 속박 중 처음 받는 효과를 차단하고 에너지 20을 얻습니다.\n\n아이템당 전투 1회", "AP 탱커·AP 원거리", (0, 0, 0, 25, 0, 0, 0, 20), "x-sp-def", "pp-ether"),
            new ItemDefinition("crafted-quick-claw", "선제공격손톱", "전투 시작 후 5초간 공격 속도가 25% 증가합니다.\n처음 기본 공격이 가능한 순간에 스킬보다 기본 공격을 우선합니다.", "AD 전사·AD 원거리", (0, 0, 0, 0, 30, 0, 0, 0), "x-speed", "x-speed"),
            new ItemDefinition("crafted-scope-lens", "초점렌즈", "기본 공격을 할 때마다 치명타 확률이 5%p 증가합니다.\n\n아이템당 최대 5중첩 · 치명타 확률 +25%p\n대상이 바뀌어도 전투 종료까지 유지됩니다.", "AD 전사·AD 원거리", (0, 0, 0, 0, 15, 25, 0, 0), "x-speed", "dire-hit"),
            new ItemDefinition("crafted-red-card", "레드카드", "체력이 처음 50% 이하가 되면 2칸 안에서 가장 가까운 적을 1칸 밀쳐내고 1초간 기절시킵니다.\n\n주변에 적이 없으면  대신 3초간 최대 체력의 5%만큼 보호막을 얻습니다.\n아이템당 전투 1회", "AD 전사·AP 탱커", (0, 0, 0, 0, 15, 0, 200, 0), "x-speed", "guard-spec"),
            new ItemDefinition("crafted-choice-scarf", "구애스카프", "기본 공격이 적중할 때마다 에너지 2를 추가로 얻습니다.", "AD 원거리·AD 전사", (0, 0, 0, 0, 20, 0, 0, 15), "x-speed", "pp-ether"),
            new ItemDefinition("crafted-razor-claw", "예리한손톱", "치명타 피해 배율이 15%p 증가합니다.", "AD 전사·AD 원거리", (0, 0, 0, 0, 0, 45, 0, 0), "dire-hit", "dire-hit"),
            new ItemDefinition("crafted-salac-berry", "랑사열매", "체력이 처음 50% 이하가 되면 치명타 확률이 30%p 증가합니다. 체력을 회복해도 전투 종료까지 유지됩니다.", "AD 전사·AD 원거리", (0, 0, 0, 0, 0, 20, 200, 0), "dire-hit", "guard-spec"),
            new ItemDefinition("crafted-clear-amulet", "클리어참", "적이 부여하는 능력치 감소 상태 효과를 차단합니다.\n스킬을 사용할 때마다 기본 공격 확정 치명타를 1회 충전합니다.\n\n아이템당 최대 3회 충전", "AD 전사·AD 원거리", (0, 0, 0, 0, 0, 25, 0, 20), "dire-hit", "pp-ether"),
            new ItemDefinition("crafted-leftovers", "먹다남은음식", "전투 중 매초 최대 체력의 1.2%를 회복합니다.", "AD 탱커·AP 탱커", (0, 0, 0, 0, 0, 0, 450, 0), "guard-spec", "guard-spec"),
            new ItemDefinition("crafted-big-root", "큰뿌리", "자신의 스킬 회복량과 흡혈량이 25% 증가합니다.\n스킬을 사용할 때마다 자신의 최대 체력의 3%를 회복합니다.", "AP 탱커·AP 전사", (0, 0, 0, 0, 0, 0, 250, 10), "guard-spec", "pp-ether"),
            new ItemDefinition("crafted-pp-max", "PP맥스", "전투 중 매초 에너지 2를 회복합니다.", "AP 원거리·AP 탱커", (0, 0, 10, 0, 0, 0, 0, 25), "pp-ether", "pp-ether"),
        }.Concat(Legacy.Where(item => item.Id.StartsWith("emblem-", StringComparison.Ordinal))).ToArray());

        private static ItemDefinition CreateStoneEmblem(string origin)
        {
            var stone = origin switch
            {
                SynergyTraits.Flame => ("불꽃의돌", "x-attack"),
                SynergyTraits.Torrent => ("물의돌", "x-defense"),
                SynergyTraits.Storm => ("천둥의돌", "x-special"),
                SynergyTraits.Nature => ("리프의돌", "guard-spec"),
                SynergyTraits.Earth => ("대지의돌", "x-sp-def"),
                SynergyTraits.Venom => ("맹독의돌", "pp-ether"),
                SynergyTraits.Mystic => ("신비의돌", "x-speed"),
                SynergyTraits.Adversity => ("격투의돌", "dire-hit"),
                _ => throw new ArgumentOutOfRangeException(nameof(origin))
            };
            var passive = origin switch
            {
                SynergyTraits.Flame => "연소\n기본 공격 적중 시 3초간 화상을 부여합니다.\n이미 화상 상태라면 공격력의 20%만큼 추가 특수 피해를 입힙니다.\n\n이 효과는 화상 중첩을 늘리지 않고 지속시간만 갱신합니다.",
                SynergyTraits.Torrent => "파도타기\n보호막이 있는 동안 공격 속도가 25% 증가합니다.\n기본 공격 적중 시 자신의 남은 보호막의 10%만큼 추가 특수 피해를 입힙니다.\n\n추가 피해는 보호막을 소모하지 않습니다.",
                SynergyTraits.Storm => "전류 순환\n스킬 사용을 완료하면 소모한 에너지의 15%를 돌려받습니다.\n동시에 가장 가까운 적 1명에게 낙뢰를 떨어뜨려 주문력의 70%만큼 특수 피해를 입힙니다.",
                SynergyTraits.Nature => "생명 성장\n전투 중 실제로 회복한 체력이 최대 체력의 10%씩 쌓일 때마다 최대 체력과 현재 체력이 각각 3% 증가합니다.\n\n전투 시작 시 최대 체력 기준 · 초과 회복 제외\n최대 10회 · 최대 체력 +30%",
                SynergyTraits.Earth => "지각변동\n직접 피해를 5회 받을 때마다 주변 1칸의 모든 적에게 자신의 방어력과 특수 방어력 합계의 80%만큼 특수 피해를 입힙니다.\n\n보호막으로 막은 직접 피해도 포함됩니다.",
                SynergyTraits.Venom => "독성 증폭\n기본 공격이나 스킬로 직접 피해를 입히면 5초간 독성을 1중첩 부여합니다.\n중첩당 매초 대상 최대 체력의 0.6%만큼 특수 피해를 입힙니다.\n5중첩 시 대상이 받는 회복량이 30% 감소합니다.\n\n최대 5중첩 · 다시 부여하면 지속시간 갱신\n같은 대상의 독성 중첩은 아군과 공유합니다.",
                SynergyTraits.Mystic => "신비한 공명\n전투 시작 시 아군의 활성화된 계열 시너지 하나당 다음 능력치를 얻습니다.\n공격력 +5%  ·  주문력 +5  ·  공격 속도 +3%\n\n최대 6계열 · 직업 및 고유 시너지 제외",
                SynergyTraits.Adversity => "불굴의 투지\n현재 잃은 체력이 최대 체력의 10%에 해당할 때마다 다음 효과를 얻습니다.\n가하는 피해 +4%  ·  모든 피해 흡혈 +2%\n체력을 회복하면 효과가 줄어듭니다.\n\n최대 8중첩 · 피해 +32% · 모든 피해 흡혈 +16%",
                _ => throw new ArgumentOutOfRangeException(nameof(origin))
            };
            var material = Components.Single(item => item.Id == stone.Item2);
            return new ItemDefinition("emblem-" + origin, stone.Item1,
                SynergyTraits.Name(origin) + " 계열 획득\n" + passive + "\n\n" + ItemDefinition.EmblemGuide,
                "계열 상징", material.Stats, firstComponent: Everstone, secondComponent: stone.Item2);
        }
        // Keep legacy definitions first for existing instance IDs and serialized icon indices.
        public const string Duplicator = "ditto-duplicator";
        public static IReadOnlyList<ItemDefinition> All { get; } =
            Array.AsReadOnly(Legacy.Concat(Components.Where(item => item.Id != Everstone))
                .Concat(Completed.Where(item => !item.Id.StartsWith("emblem-", StringComparison.Ordinal) && item.Id != Moonstone))
                .Concat(Components.Where(item => item.Id == Everstone)).Concat(Completed.Where(item => item.Id == Moonstone))
                .Append(new ItemDefinition(Duplicator, "메타몽 복제기",
                    "1~3코스트 포켓몬에게 사용하면 같은 진화 단계의 1성 포켓몬 1마리를 얻습니다. 장착 아이템은 복사되지 않습니다.", "소모품")).ToArray());

        private static readonly Dictionary<string, ItemDefinition> ById =
            All.ToDictionary(definition => definition.Id, StringComparer.Ordinal);

        public static int DeploymentBonus(IEnumerable<string> items) =>
            items.Count(id => DefinitionId(id) == Moonstone);

        public static bool IsComponent(string instanceId)
        {
            string id = DefinitionId(instanceId);
            return id != null && ById[id].IsComponent;
        }

        public static ItemDefinition Recipe(string firstComponent, string secondComponent)
            => Completed.FirstOrDefault(item =>
                (item.FirstComponent == firstComponent && item.SecondComponent == secondComponent) ||
                (item.FirstComponent == secondComponent && item.SecondComponent == firstComponent));

        public static ItemDefinition Get(string id)=>(id != null && ById.TryGetValue(id, out var definition) ? definition : null)
            ??throw new ArgumentException("Unknown item definition.",nameof(id));
        public static string DefinitionId(string instanceId)
        {
            if(instanceId==null)return null;
            var parts=instanceId.Split(':');
            return parts.Length>=4&&parts[0]=="item"&&ById.ContainsKey(parts[1])?parts[1]:null;
        }
        public static string DisplayName(string instanceId)=>All.FirstOrDefault(d=>d.Id==DefinitionId(instanceId))?.Name??instanceId;
        public static bool Has(IEnumerable<string> ids,string definition)=>ids.Any(id=>DefinitionId(id)==definition);
    }
    public sealed class ItemSystem
    {
        internal static Dictionary<string, List<string>> PlanWildDrops(MatchState match, PlayerState player, BattleState battle)
        {
            int round = match.RoundNumber;
            int count = WildRoundSystem.ItemRewardCount(round);
            int playerIndex = match.Players.ToList().IndexOf(player);
            ulong seed = unchecked(match.MatchSeed ^ 0x4954454D52455744UL
                ^ (ulong)round * 0x9E3779B97F4A7C15UL
                ^ (ulong)(playerIndex + 1) * 0xD1B54A32D192ED03UL);
            var random = new DeterministicRandom(seed);
            var monsters = battle.Units.Where(unit => unit.TeamId == 2 && !unit.IsSynergySummon)
                .Select(unit => unit.UnitInstanceId).ToArray();
            var drops = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            if (monsters.Length == 0) return drops;

            int first = 0;
            var components = ItemCatalog.Components;
            for (int i = 0; i < count; i++)
            {
                // Give each monster at most one drop before allocating any additional items.
                int pick = first + random.NextInt(monsters.Length - first);
                string monster = monsters[pick];
                monsters[pick] = monsters[first];
                monsters[first] = monster;
                first = (first + 1) % monsters.Length;

                if (!drops.TryGetValue(monster, out var items))
                    drops.Add(monster, items = new List<string>());
                string definition = components[random.NextInt(components.Count)].Id;
                items.Add($"item:{definition}:{round}-{i}:{player.PlayerId}");
            }
            int chance = WildRoundSystem.DuplicatorChancePercent(round);
            if (chance > 0 && random.NextInt(100) < chance)
                drops[monsters[0]].Add($"item:{ItemCatalog.Duplicator}:{round}-{count}:{player.PlayerId}");
            return drops;
        }

        private static PlayerState Validate(MatchState match,string playerId,long revision)
        {
            var p=match.GetPlayer(playerId);
            if(p.HP==0||p.IsEliminated)throw new InvalidOperationException("Player is eliminated.");
            if(match.Phase!=MatchPhase.Preparation && !match.Phase.IsBattlePhase())throw new InvalidOperationException("준비 또는 전투 단계에서 아이템을 조작할 수 있습니다.");
            if(p.ItemRevision!=revision)throw new InvalidOperationException("Stale item revision.");
            return p;
        }
        public ItemDefinition Combine(MatchState match, string playerId, string sourceId, string targetId, long revision)
        {
            var player = Validate(match, playerId, revision);
            if (sourceId == targetId || !player.ItemInventory.Contains(sourceId) || !player.ItemInventory.Contains(targetId))
                throw new InvalidOperationException("Both items must be available in the inventory.");

            var recipe = ItemCatalog.Recipe(ItemCatalog.DefinitionId(sourceId), ItemCatalog.DefinitionId(targetId));
            if (recipe == null) throw new InvalidOperationException("조합할 수 없는 재료입니다.");

            player.CombineInventoryItems(sourceId, targetId, recipe);
            return recipe;
        }

        public void Equip(MatchState match,string playerId,string unitId,string itemId,long revision)
        {
            var p=Validate(match,playerId,revision);var unit=p.GetUnit(unitId);
            if(unit.Placement.Kind==PlacementKind.Unplaced||!p.ItemInventory.Contains(itemId)||ItemCatalog.DefinitionId(itemId)==null)
                throw new InvalidOperationException("Item is not available for this unit.");
            string resultId = ItemCatalog.DefinitionId(itemId);
            if (resultId == ItemCatalog.Duplicator)
            {
                var pool = match.Pool;
                if (pool == null || unit.PoolOriginDefinitionId == null)
                    throw new InvalidOperationException("공동 풀에 등록된 포켓몬만 복제할 수 있습니다.");
                int cost = pool.Definition(unit.DefinitionId).Cost;
                if (cost < 1 || cost > 3)
                    throw new InvalidOperationException("1~3코스트 포켓몬만 복제할 수 있습니다.");
                if (pool.GetStock(unit.PoolOriginDefinitionId).Available == 0)
                    throw new InvalidOperationException("공동 풀에 남은 포켓몬이 없습니다.");

                string id = match.NextUnitId(out long sequence);
                var copy = pool.Catalog.CreateUnit(id, unit.DefinitionId, playerId, UnitRank.One,
                    unit.EvolutionStage, UnitPlacement.OnBench(p.Rules.BenchCapacity));
                var holding = pool.ValidateAcquire(copy, unit.PoolOriginDefinitionId);
                var plan = RankUpPlan.Build(p, pool.Catalog, new[] { copy }, match.Phase.IsBattlePhase());
                RankUpSystem.Commit(match, p, plan, new[] { holding });
                match.CommitUnitSequence(sequence);
                p.ConsumeInventoryItem(itemId);
                return;
            }
            var equippedComponent = ItemCatalog.IsComponent(itemId)
                ? unit.ItemInstanceIds.FirstOrDefault(ItemCatalog.IsComponent) : null;
            if (equippedComponent != null)
                resultId = ItemCatalog.Recipe(ItemCatalog.DefinitionId(equippedComponent), resultId)?.Id;
            if (resultId != null && resultId.StartsWith("emblem-", StringComparison.Ordinal))
            {
                string trait = resultId.Substring(7);
                if (match.Pool?.Definition(unit.DefinitionId).TraitIds.Contains(trait) == true ||
                    unit.ItemInstanceIds.Any(id => ItemCatalog.DefinitionId(id) == resultId))
                    throw new InvalidOperationException("이미 해당 시너지를 가진 포켓몬에게는 같은 상징을 장착할 수 없습니다.");
            }
            p.EquipInventoryItem(unit,itemId);
            match.RefreshCombatUnit(unit);
        }
    }
}
