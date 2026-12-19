using System;
using System.Collections.Generic;
using System.Linq;
using PokeChess.Core.Battle;
using PokeChess.Core.Pokemon;
using PokeChess.Core.Random;

namespace PokeChess.Core.Match
{
    public enum TacticalPerkTier { Bronze, Silver, Gold }

    public sealed class TacticalPerkDefinition
    {
        public string Id { get; }
        public string Name { get; }
        public string Description { get; }
        public string RequiredTrait { get; }
        public TacticalPerkTier Tier { get; }
        public bool Operational { get; }
        internal TacticalPerkDefinition(string id, string name, string description, TacticalPerkTier tier, string trait = null, bool operational = false)
        { Id = id; Name = name; Description = description; RequiredTrait = trait; Tier = tier; Operational = operational; }
    }

    public static class TacticalPerks
    {
        public const string Partners = "partners", Exiles = "exiles", Backup = "backup",
            Regular = "regular", Celebration = "celebration", Supply = "supply", Refit = "refit",
            Evolution = "evolution", Patience = "patience", Shelter = "shelter",
            Research = "research", Comeback = "comeback";
        public const string FrontDrill = "front-drill";
        public const string QuickPrep = "quick-prep";
        public const string Bandage = "bandage";
        public const string Allowance = "allowance";
        public const string BasicTraining = "basic-training";
        public const string InvokerBreath = "invoker-breath";
        public const string Relay = "relay";
        public const string SecondBeat = "second-beat";
        public const string GearMastery = "gear-mastery";
        public const string PlannedBuy = "planned-buy";
        public const string FocusTraining = "focus-training";
        public const string ForestShield = "forest-shield";
        public const string LastPlan = "last-plan";
        public const string Commander = "commander";
        public const string CustomSupply = "custom-supply";
        public const string ChainTraining = "chain-training";
        public const string ShopPlan = "shop-plan";
        public const string StormWake = "storm-wake";
        public const string Ditto = "ditto";
        public const string Junior = "junior";
        public const string Light = "light";
        public const string Opener = "opener";
        public const string Aid = "aid";
        public const string Bargain = "bargain";
        public const string Lesson = "lesson";
        public const string Collector = "collector";
        public const string Berry = "berry";
        public const string Lone = "lone";
        public const string Lab = "lab";
        public const string Pandora = "pandora";
        public const string Stars = "stars";
        public const string Middle = "middle";
        public const string Study = "study";
        public const string Drain = "drain";
        public const string PairGear = "pair-gear";
        public const string Giant = "giant";
        public const string Explorer = "explorer";
        public const string Diversity = "diversity";
        public const string Recombine = "recombine";
        public const string Swarm = "swarm";
        public const string Egg = "egg";
        public const string Expand = "expand";
        public const string Wealth = "wealth";
        public const string Ticket = "ticket";
        public const string Radiant = "radiant";
        public const string Crown = "crown";
        public const string Tools = "tools";
        public const string Stand = "stand";
        public static IReadOnlyList<TacticalPerkDefinition> All { get; } = Array.AsReadOnly(new[] {
            new TacticalPerkDefinition(Ditto, "메타몽 발견!", "메타몽 복제기 1개를 획득합니다.\n1~3코스트 포켓몬을 같은 진화 단계의 1성 포켓몬으로 복제합니다.\n\n장비 제외 · 공동 풀에 남은 수량 필요", TacticalPerkTier.Bronze, operational: true),
            new TacticalPerkDefinition(Junior, "꼬마 트레이너", "1코스트 아군이 다음 능력치를 얻습니다.\n\n최대 체력 +15%  ·  공격 속도 +10%", TacticalPerkTier.Bronze),
            new TacticalPerkDefinition(Light, "가벼운 몸놀림", "전투 시작 시 아이템을 장착하지 않은 아군의 공격 속도가 18% 증가합니다.\n\n조합 재료와 상징도 장착 아이템에 포함됩니다.", TacticalPerkTier.Bronze),
            new TacticalPerkDefinition(Opener, "선제공격", "전투 시작 후 8초간 모든 아군이 가하는 피해가 12% 증가합니다.", TacticalPerkTier.Bronze),
            new TacticalPerkDefinition(Aid, "응급처치", "모든 아군이 받는 회복량과 보호막량이 20% 증가합니다.", TacticalPerkTier.Bronze),
            new TacticalPerkDefinition(Bargain, "알뜰 구매", "매 라운드 처음 구매하는 1~2코스트 포켓몬의 가격이 1골드 감소합니다.\n\n라운드당 1회 · 총 8회\n최대 8골드 절약", TacticalPerkTier.Bronze, operational: true),
            new TacticalPerkDefinition(Lesson, "패배의 교훈", "플레이어 전투에서 패배할 때마다 무료 새로고침 1회와 경험치 1을 획득합니다.\n\n최대 5회 · 무료 새로고침은 이월됩니다.", TacticalPerkTier.Bronze, operational: true),
            new TacticalPerkDefinition(Collector, "수집가의 기쁨", "서로 다른 포켓몬을 6종 이상 배치하면 모든 아군의 최대 체력이 100 증가합니다.\n\n같은 포켓몬은 한 번만 집계합니다.\n진화 단계가 다르면 별도로 셉니다.", TacticalPerkTier.Bronze),
            new TacticalPerkDefinition(Berry, "특별한 열매", "무작위 능력치 재료 1개와 2골드를 즉시 획득합니다.\n\n변함없는돌 제외", TacticalPerkTier.Bronze, operational: true),
            new TacticalPerkDefinition(Lone, "마지막 한 마리", "아군이 1마리만 남으면 최대 체력의 20%를 즉시 회복하고 전투 종료까지 공격 속도가 45% 증가합니다.\n\n전투당 1회 · 소환수 제외", TacticalPerkTier.Bronze),
            new TacticalPerkDefinition(Lab, "메타몽 연구소", "메타몽 복제기 1개를 즉시 얻고, 플레이어 전투 5회를 마치면 1개를 더 얻습니다.\n\n1~3코스트를 같은 진화 단계의 1성으로 복제 · 공동 풀 수량 필요", TacticalPerkTier.Silver, operational: true),
            new TacticalPerkDefinition(Pandora, "판도라의 도구함", "무작위 능력치 재료 1개를 얻습니다.\n다음 준비 단계부터 매번 보관함의 조합 재료를 각각 다른 무작위 재료로 바꿉니다.\n\n변환 시 변함없는돌 포함\n장착한 재료와 완성 아이템 제외", TacticalPerkTier.Silver, operational: true),
            new TacticalPerkDefinition(Stars, "별을 모으는 자", "3성 포켓몬을 완성할 때마다 5골드와 무료 새로고침 2회를 얻습니다.\n\n최대 3회 · 총 15골드와 새로고침 6회", TacticalPerkTier.Silver, operational: true),
            new TacticalPerkDefinition(Middle, "중산층의 힘", "2~3코스트 아군의 최대 체력, 공격력, 주문력이 각각 15% 증가합니다.", TacticalPerkTier.Silver),
            new TacticalPerkDefinition(Study, "진화 연구", "진화 포인트 1개를 즉시 얻습니다.\n이후 직접 진화할 때마다 3골드를 얻습니다.\n\n동시 진화는 1회로 계산\n최대 2회 · 총 6골드", TacticalPerkTier.Silver, operational: true),
            new TacticalPerkDefinition(Drain, "흡수 공격", "아군은 적에게 입힌 실제 체력 피해의 15%만큼 자신의 체력을 회복합니다.\n\n보호막이 흡수한 피해 제외", TacticalPerkTier.Silver),
            new TacticalPerkDefinition(PairGear, "둘이면 충분해", "완성 아이템을 정확히 2개 장착한 아군은 가하는 피해가 20% 증가하고 받는 피해가 10% 감소합니다.\n\n상징과 달의돌 포함\n조합 재료 제외", TacticalPerkTier.Silver),
            new TacticalPerkDefinition(Giant, "작은 거인", "트레이너의 최대 체력과 현재 체력이 각각 20 증가합니다.", TacticalPerkTier.Silver, operational: true),
            new TacticalPerkDefinition(Explorer, "야생 탐험가", "즉시 4골드를 얻습니다.\n야생 보스 갸라도스를 처치할 때마다 무작위 조합 재료 1개를 더 얻습니다.\n\n최대 2회 · 변함없는돌 포함", TacticalPerkTier.Silver, operational: true),
            new TacticalPerkDefinition(Diversity, "다양성의 힘", "활성화된 계열 및 직업 시너지 하나당 모든 아군의 공격력과 주문력이 각각 3% 증가합니다.\n\n고유 시너지 제외 · 최대 7중첩\n공격력과 주문력 각각 최대 +21%", TacticalPerkTier.Silver),
            new TacticalPerkDefinition(Recombine, "대격변 생성기", "필드의 1~4코스트 포켓몬을 1코스트 높은 무작위 기본형으로 영구 변경합니다. 별 등급은 유지하고 장비는 돌려받습니다.\n\n진화 포인트 미반환\n개별 성장 초기화", TacticalPerkTier.Gold, operational: true),
            new TacticalPerkDefinition(Swarm, "메타몽 대량발생", "메타몽 복제기 2개를 즉시 얻고 플레이어 전투 4회를 마치면 1개를 더 얻습니다.\n\n1~3코스트 복제\n총 3개", TacticalPerkTier.Gold, operational: true),
            new TacticalPerkDefinition(Egg, "황금 알", "플레이어 전투 6회를 마치면 20골드, 서로 다른 무작위 완성 아이템 2개와 메타몽 복제기 1개를 얻습니다.\n\n상징과 달의돌 제외", TacticalPerkTier.Gold, operational: true),
            new TacticalPerkDefinition(Expand, "훈련장 확장", "필드에 포켓몬을 1마리 더 배치할 수 있습니다.\n\n배치 한도 +1", TacticalPerkTier.Gold),
            new TacticalPerkDefinition(Wealth, "부익부", "즉시 12골드를 얻습니다. 라운드마다 받는 최대 이자가 5골드에서 7골드로 증가합니다.\n\n보유 골드 10당 이자 1골드\n70골드부터 최대 이자", TacticalPerkTier.Gold, operational: true),
            new TacticalPerkDefinition(Ticket, "프리즘 티켓", "상점을 직접 새로고침할 때마다 40% 확률로 무료 새로고침 1회를 얻습니다.\n\n무료 새로고침도 발동 가능\n라운드 시작 시 자동 새로고침 제외", TacticalPerkTier.Gold, operational: true),
            new TacticalPerkDefinition(Radiant, "찬란한 진화", "즉시 진화 포인트 2개를 얻습니다. 이후 직접 진화한 포켓몬은 진화할 때마다 최대 체력이 영구적으로 10% 증가합니다.\n\n포켓몬당 최대 2회\n최대 체력 +20%", TacticalPerkTier.Gold, operational: true),
            new TacticalPerkDefinition(Crown, "저주받은 왕관", "필드에 포켓몬을 2마리 더 배치할 수 있습니다.\n\n플레이어 전투 패배 시\n트레이너가 받는 피해 +50%", TacticalPerkTier.Gold),
            new TacticalPerkDefinition(Tools, "도구의 달인", "서로 다른 무작위 완성 아이템 3개를 즉시 얻습니다.\n\n상징과 달의돌 제외", TacticalPerkTier.Gold, operational: true),
            new TacticalPerkDefinition(Stand, "최후의 저항", "처음 탈락할 피해를 받으면 트레이너가 체력 1로 생존합니다. 다음 전투부터 모든 아군이 강화됩니다.\n\n최대 체력 +200 · 공격 속도 +25%\n게임당 1회 발동", TacticalPerkTier.Gold),
            new TacticalPerkDefinition(Partners, "찰떡 파트너", "전투 시작 시 서로에게만 인접한 두 아군은 각각 공격 속도 +12%, 방어력과 특수 방어력 +12를 얻습니다.\n\n여러 쌍에 동시 적용", TacticalPerkTier.Bronze),
            new TacticalPerkDefinition(Exiles, "홀로서기", "전투 시작 시 인접한 아군이 없는 포켓몬은 8초간 최대 체력의 20%만큼 보호막을 얻습니다.\n\n주변 6칸에 아군 없음", TacticalPerkTier.Bronze),
            new TacticalPerkDefinition(Celebration, "성장 축하금", "즉시 무료 새로고침 {0}회를 얻습니다.\n트레이너 레벨이 오를 때마다 1회씩 추가로 얻습니다.\n\n즉시 획득분 포함 총 4회", TacticalPerkTier.Bronze, operational: true),
            new TacticalPerkDefinition(FrontDrill, "첫 배치 훈련", "전투 시작 시 가장 앞쪽 아군 줄에 2마리 이상 있으면 해당 줄의 아군은 8초간 최대 체력의 16%만큼 보호막을 얻습니다.\n\n가장 앞쪽 아군 줄", TacticalPerkTier.Bronze),
            new TacticalPerkDefinition(QuickPrep, "빠른 준비", "전투 시작 시 기본 최대 에너지가 가장 높은 아군 1마리가 에너지 25를 획득합니다.", TacticalPerkTier.Bronze),
            new TacticalPerkDefinition(Bandage, "긴급 붕대", "아군의 체력이 40% 이하로 떨어지면 자신의 최대 체력의 20%를 회복합니다.\n\n전투당 생존한 아군 선착순 2마리\n포켓몬당 1회", TacticalPerkTier.Bronze),
            new TacticalPerkDefinition(Allowance, "준비 수당", "즉시 4골드를 획득합니다.\n이후 플레이어 전투 2회 동안 전투가 끝날 때마다 1골드를 추가로 얻습니다.\n\n총 6골드", TacticalPerkTier.Bronze, operational: true),
            new TacticalPerkDefinition(BasicTraining, "기본 훈련", "즉시 경험치 {0}을 획득합니다.\n다음 플레이어 전투가 끝나면 경험치 2를 추가로 얻습니다.\n\n총 경험치 {1}", TacticalPerkTier.Bronze, operational: true),
            new TacticalPerkDefinition(Shelter, "바위 뒤의 안식", "대지 활성화 시\n시작 시 바위 옆 아군은 체력이 50% 이하가 되면 6초간 최대 체력의 25%만큼 보호막을 얻습니다.\n\n포켓몬당 전투 1회", TacticalPerkTier.Bronze, trait: SynergyTraits.Earth),
            new TacticalPerkDefinition(InvokerBreath, "기원자의 호흡", "기원자 활성화 시\n각 기원자가 첫 번째 스킬 사용을 완료하면 에너지 20을 획득합니다.\n\n기원자마다 전투당 1회", TacticalPerkTier.Bronze, trait: SynergyTraits.Invoker),
            new TacticalPerkDefinition(Backup, "후방 지원", "전투 시작 시 아군 진영의 뒤쪽 두 줄에 3마리 이상 배치하면 모든 아군의 공격 속도가 15% 증가합니다.\n\n뒤쪽 두 줄 합산", TacticalPerkTier.Silver),
            new TacticalPerkDefinition(Regular, "단골 트레이너", "즉시 무료 새로고침 {0}회를 얻습니다.\n이후 플레이어 전투 준비 단계마다 1회씩 추가로 얻습니다.\n\n즉시 획득분 포함 총 8회", TacticalPerkTier.Silver, operational: true),
            new TacticalPerkDefinition(Refit, "도구 재정비", "무작위 능력치 재료 1개와 교체권 3장을 얻습니다. 교체권으로 보관함의 재료를 제시된 다른 재료 3종 중 하나로 바꿀 수 있습니다.\n\n준비 단계당 1회 · 변함없는돌 제외", TacticalPerkTier.Silver, operational: true),
            new TacticalPerkDefinition(Relay, "전열 교대", "전투 시작 시 앞줄에서 최대 체력이 가장 높은 아군은 10초간 받는 피해가 18% 감소합니다. 체력이 처음 50% 이하가 되거나 쓰러지면 나머지 앞줄 아군이 보호막을 얻습니다.\n\n보호막 8초\n각자 최대 체력의 16%", TacticalPerkTier.Silver),
            new TacticalPerkDefinition(SecondBeat, "두 번째 박자", "스킬 사용을 완료할 때마다 자신의 방어력과 특수 방어력이 10씩 증가합니다. 두 번째 완료 시 6초간 최대 체력의 15%만큼 보호막을 얻습니다.\n\n포켓몬당 최대 3중첩 · 각각 최대 +30", TacticalPerkTier.Silver),
            new TacticalPerkDefinition(GearMastery, "장비 숙련", "완성 아이템을 1개 이상 장착한 아군은 공격 속도가 15%, 주문력이 18 증가합니다.\n\n상징과 달의돌 포함\n장착 수에 따른 중첩 없음", TacticalPerkTier.Silver),
            new TacticalPerkDefinition(PlannedBuy, "계획 구매", "골드로 상점을 새로고침한 뒤 첫 포켓몬을 구매하면 3골드를 돌려받습니다.\n\n무료 새로고침 제외\n환급 최대 4회 · 총 12골드", TacticalPerkTier.Silver, operational: true),
            new TacticalPerkDefinition(FocusTraining, "집중 훈련", "즉시 경험치 {0}을 얻습니다.\n완성 아이템을 장착한 아군이 출전한 플레이어 전투가 끝나면 경험치 4를 더 얻습니다.\n\n상징과 달의돌 포함 · 추가 보상 2회\n최대 경험치 {1}", TacticalPerkTier.Silver, operational: true),
            new TacticalPerkDefinition(Research, "현장 연구", "맹독 활성화 시 추가 보상\n즉시 표본 {0}개를 얻습니다. 플레이어 전투에서 서로 다른 적 3마리 이상을 오염시키면 종료 후 표본 4개를 더 얻습니다.\n\n소환수 제외 · 추가 보상 최대 5회\n최대 표본 {1}개", TacticalPerkTier.Silver, trait: SynergyTraits.Venom),
            new TacticalPerkDefinition(ForestShield, "숲의 보호막", "자연 활성화 시\n자연 아군은 체력 50% 이하에서 보호막을 얻습니다. 인접한 아군 중 체력 비율이 가장 낮은 1마리도 받습니다.\n\n최대 체력의 18% · 6초\n전투당 선착순 2마리", TacticalPerkTier.Silver, trait: SynergyTraits.Nature),
            new TacticalPerkDefinition(Supply, "실전 보급", "무작위 능력치 재료 1개와 경험치 6을 얻습니다. 보관함이 빈 채로 플레이어 전투를 시작하면 종료 후 경험치 4를 더 얻습니다.\n\n진화 포인트 제외\n3회까지 · 최대 경험치 18", TacticalPerkTier.Gold, operational: true),
            new TacticalPerkDefinition(Evolution, "진화의 순간", "모든 진화체가 강화됩니다.\n선택 후 직접 진화 시 보호막 추가\n\n능력치|기존 진화체|직접 진화\n최대 체력|+12%|+12%\n시작 에너지|+15|+15\n보호막|—|15% · 8초", TacticalPerkTier.Gold),
            new TacticalPerkDefinition(Patience, "천천히, 단단하게", "진화 가능한 기본형이 강화됩니다.\n플레이어 전투당 성장 · 최대 4회\n\n능력치|기본형|전투마다\n최대 체력|+18%|+3%\n공격력|+12%|+2%\n주문력|+12|+2", TacticalPerkTier.Gold),
            new TacticalPerkDefinition(LastPlan, "마지막 작전", "생존 아군이 처음으로 출전 인원의 절반 이하가 되면 생존한 아군 모두 에너지 30과 8초간 최대 체력의 25%만큼 보호막을 얻습니다.\n\n전투당 1회 · 소환수 제외", TacticalPerkTier.Gold),
            new TacticalPerkDefinition(Commander, "전술 지휘관", "최대 체력이 가장 높은 아군이 지휘관이 되어 방어력과 특수 방어력 +30을 얻습니다. 시작 시 인접 아군의 공격 속도가 12% 증가합니다.\n\n지휘관 첫 스킬 완료 시\n공격 속도 +25%로 강화", TacticalPerkTier.Gold),
            new TacticalPerkDefinition(CustomSupply, "맞춤 보급", "능력치 재료 2개를 직접 선택해 얻습니다. 같은 재료를 두 번 선택할 수 있습니다.\n\n변함없는돌 제외", TacticalPerkTier.Gold, operational: true),
            new TacticalPerkDefinition(ChainTraining, "연속 훈련", "즉시 경험치 {0}을 얻습니다. 이후 플레이어 전투가 끝날 때마다 경험치 4를 더 얻습니다.\n\n추가 보상 2회 · 총 경험치 {1}", TacticalPerkTier.Gold, operational: true),
            new TacticalPerkDefinition(ShopPlan, "상점 작전", "즉시 무료 새로고침 8회와 2골드를 얻습니다. 이후 플레이어 전투가 끝날 때마다 2골드를 더 얻습니다.\n\n추가 보상 2회 · 총 6골드", TacticalPerkTier.Gold, operational: true),
            new TacticalPerkDefinition(Comeback, "다시 일어설 시간", "역경 활성화 시\n역경 보상 정산 시 2회 충전합니다. 플레이어 전투마다 1회 소모해 아군 전체에 시작 에너지 +15와 8초간 최대 체력 20%의 보호막을 줍니다.\n\n최대 3회 충전", TacticalPerkTier.Gold, trait: SynergyTraits.Adversity),
            new TacticalPerkDefinition(StormWake, "폭풍의 여운", "폭풍 시너지 연계\n첫 폭풍이 발생하면 생존한 아군 모두 8초간 공격 속도 +20%, 주문력 +15를 얻습니다.\n\n두 번째 폭풍에 4초 연장\n이미 종료된 경우 4초간 재발동", TacticalPerkTier.Gold, trait: SynergyTraits.Storm)
        });
        public static TacticalPerkDefinition Get(string id) => All.FirstOrDefault(p => p.Id == id)
            ?? throw new ArgumentException("알 수 없는 전술 특전입니다.");
        private static int Initial(string id, int round)
        {
            int stage = round >= 16 ? 2 : round >= 10 ? 1 : 0;
            switch (id)
            {
                case Celebration: return 1 + stage;
                case Regular: return 2 + stage;
                case BasicTraining: return stage == 2 ? 6 : 4;
                case FocusTraining: return stage == 0 ? 6 : 8;
                case ChainTraining: return 8 + 4 * stage;
                case Research: return 4 + 4 * stage;
                case Supply: return 6;
                default: return 0;
            }
        }
        public static string GoldDetails(string id) => id switch
        {
            Recombine => "대기석과 5코스트는 그대로 유지됩니다. 공동 풀에 별 등급에 필요한 수량이 없으면 해당 포켓몬은 바뀌지 않습니다. 변경된 포켓몬은 진화 단계와 진화 특전의 성장 기록을 잃습니다.",
            Swarm => "공동 풀에 수량이 남은 1~3코스트 포켓몬을 같은 진화 단계의 1성으로 복제합니다. 장비는 복제되지 않습니다. 야생 전투는 횟수에서 제외됩니다.",
            Egg => "승패와 관계없이 플레이어 전투만 집계합니다. 완성 아이템은 일반 완성 아이템 중에서 중복 없이 지급됩니다.",
            Expand => "트레이너 레벨은 그대로 유지됩니다. 달의돌과 저주받은 왕관의 배치 한도 증가 효과도 함께 적용됩니다.",
            Wealth => "60골드를 보유하면 이자 6골드, 70골드 이상을 보유하면 이자 7골드를 받습니다.",
            Ticket => "특전이나 신비 시너지로 얻은 무료 새로고침에도 적용됩니다. 프리즘 티켓으로 얻은 무료 새로고침을 쓸 때도 다시 발동할 수 있습니다.",
            Radiant => "선택 전 진화는 제외됩니다. 동시에 진화한 포켓몬은 각각 중첩을 얻고, 별 등급 승급 시 가장 높은 중첩을 유지합니다. 대격변 생성기로 변경하면 중첩이 사라집니다.",
            Crown => "야생 전투에는 피해 증가가 적용되지 않습니다. 증가량의 소수점은 올림 처리하므로 기존 피해가 5라면 8을 받습니다.",
            Tools => "일반 완성 아이템 중 서로 다른 3개를 뽑습니다. 이미 보유한 아이템도 나올 수 있습니다.",
            Stand => "야생 전투에서도 생존 효과가 발동합니다. 발동 전에는 능력치가 증가하지 않으며 발동 후 강화는 게임이 끝날 때까지 유지됩니다.",
            Supply => "최초 지급 재료는 변함없는돌을 제외한 무작위 재료입니다. 전투 시작 시 보관함에 변함없는돌, 달의돌, 복제기 등 아이템이 하나라도 있으면 추가 경험치를 받지 못합니다.",
            Evolution => "선택 전에 진화한 포켓몬도 최대 체력과 시작 에너지가 증가합니다. 선택 후 진화 포인트로 직접 진화시킨 포켓몬만 매 전투 시작 시 8초간 최대 체력의 15%만큼 보호막을 얻습니다.",
            Patience => "플레이어 전투에 기본형으로 출전해 종료까지 기본형을 유지하면 1회 성장합니다. 진화 시 추가 성장분만 유지됩니다. 최대 성장 후 진화하면 최대 체력 +12%, 공격력 +8%, 주문력 +8이 남습니다.",
            LastPlan => "전투 시작 시 출전한 아군만 집계합니다. 7마리가 출전하면 3마리 이하, 8마리가 출전하면 4마리 이하가 될 때 발동합니다.",
            Commander => "전투 시작 시 지휘관과 인접한 아군을 정합니다. 이후 이동해도 대상은 바뀌지 않습니다. 지휘관 자신은 공격 속도 증가 효과를 받지 않습니다.",
            CustomSupply => "8종의 능력치 재료 중에서 원하는 재료를 한 번에 1개씩 선택합니다. 두 번 모두 같은 재료를 선택해도 됩니다.",
            ChainTraining => "승패와 관계없이 다음 두 번의 플레이어 전투에서 각각 경험치 4를 받습니다. 야생 전투는 횟수에서 제외됩니다.",
            ShopPlan => "사용하지 않은 무료 새로고침은 다음 라운드로 이월됩니다. 추가 골드는 플레이어 전투의 승패와 관계없이 지급됩니다.",
            Comeback => "선택 직후에는 충전이 없습니다. 역경 정산으로 골드나 선택 보상을 받으면 2회 충전됩니다. 야생 전투와 역경 비활성 전투는 충전을 소모하지 않습니다.",
            StormWake => "능력치는 중첩되지 않습니다. 효과가 3초 남았을 때 두 번째 폭풍이 발생하면 7초로 늘어납니다. 세 번째 폭풍부터는 추가 효과가 없습니다.",
            _ => ""
        };

        public static string Describe(string id, int round)
        {
            int initial = Initial(id, round);
            int bonus = id switch { BasicTraining => 2, FocusTraining or ChainTraining => 4 * 2, Research => 4 * 5, _ => 0 };
            return string.Format(Get(id).Description, initial, initial + bonus);
        }
        public static bool IsSelectionRound(int round) => round == 4 || round == 10 || round == 16;
        internal static DeterministicRandom Random(MatchState match, PlayerState player, int salt)
        {
            ulong seed = match.MatchSeed ^ ((ulong)match.RoundNumber << 32) ^ (uint)salt;
            foreach (char c in player.PlayerId) seed = unchecked((seed ^ c) * 1099511628211UL);
            return new DeterministicRandom(seed);
        }
        public static void Prepare(MatchState match, PlayerState player, PokemonCatalog catalog)
        {
            var state = player.Perks;
            if (player.IsEliminated || player.HP == 0 || state.PreparedRound >= match.RoundNumber) return;
            state.PreparedRound = match.RoundNumber;
            state.RoundRerolls = 0;
            if (state.Has(Pandora))
            {
                var roll = Random(match, player, 7311);
                int index = 0;
                foreach (var item in player.ItemInventory.Where(ItemCatalog.IsComponent).ToArray())
                {
                    var choices = ItemCatalog.Components.Where(c => c.Id != ItemCatalog.DefinitionId(item)).ToArray();
                    string next = choices[roll.NextInt(choices.Length)].Id;
                    player.ReplacePerkItem(item, $"item:{next}:pandora-{match.RoundNumber}-{index++}:{player.PlayerId}");
                }
            }
            if (!WildRoundSystem.IsWild(match))
            {
                if (state.Has(Regular) && state.RegularPreparations < 8)
                {
                    state.RegularPreparations++;
                    state.GrantStoredRerolls(1);
                }
            }
            if (!IsSelectionRound(match.RoundNumber) || state.SelectionRound >= match.RoundNumber) return;
            var counts = SynergyPreparation.Count(player, catalog);
            var tier = TierForRound(match.MatchSeed, match.RoundNumber);
            bool Eligible(TacticalPerkDefinition p)
            {
                if (player.Level >= player.Rules.MaxLevel &&
                    (p.Id == BasicTraining || p.Id == Celebration || p.Id == FocusTraining || p.Id == ChainTraining)) return false;
                if (p.Id == Research && player.Synergy.VenomSamples >= 120) return false;
                if (IsDitto(p.Id) && state.Selected.Any(IsDitto)) return false;
                if (p.Id == Recombine && (match.RoundNumber == 4 || match.Pool == null)) return false;
                if (p.Id == Explorer && !match.Rules.EnableWildRounds) return false;
                return p.Id != Patience || match.RoundNumber != 16 || player.Units.Any(u =>
                    u.EvolutionStage == 0 && catalog.Get(u.DefinitionId).Evolutions.Count > 0);
            }
            var general = All.Where(Eligible).Where(p => p.Tier == tier && p.RequiredTrait == null && !state.Has(p.Id)).ToArray();
            var specialty = All.Where(Eligible).Where(p => p.Tier == tier && p.RequiredTrait != null && !state.Has(p.Id) &&
                counts.Any(c => c.TraitId == p.RequiredTrait && c.Tier > 0)).ToArray();
            var random = Random(match, player, 7101);
            var offered = new List<string>();
            AddOffer(general.Where(p => !p.Operational));
            AddOffer(general.Where(p => p.Operational));
            if (offered.Count < 2) AddOffer(general);
            AddOffer(general.Concat(specialty));
            state.SetOffers(match.RoundNumber, offered.ToArray());
            // The first replacement can suggest a pivot before the composition is established.
            var replacementPool = match.RoundNumber == 4
                ? All.Where(Eligible).Where(p => p.Tier == tier && !state.Has(p.Id))
                : general.Concat(specialty);
            state.ReplacementPool = replacementPool.Select(p => p.Id).ToArray();

            void AddOffer(IEnumerable<TacticalPerkDefinition> pool)
            {
                var choices = pool.Where(p => !offered.Contains(p.Id)).ToArray();
                if (choices.Length > 0) offered.Add(choices[random.NextInt(choices.Length)].Id);
            }
        }

        public static TacticalPerkTier TierForRound(ulong seed, int round)
        {
            var tiers = new[] { TacticalPerkTier.Bronze, TacticalPerkTier.Silver, TacticalPerkTier.Gold };
            var random = new DeterministicRandom(seed ^ 0x54414354494552UL);
            for (int i = tiers.Length - 1; i > 0; i--)
            {
                int j = random.NextInt(i + 1);
                var tier = tiers[i];
                tiers[i] = tiers[j];
                tiers[j] = tier;
            }
            return tiers[round == 4 ? 0 : round == 10 ? 1 : 2];
        }

        public static void ReplaceOffer(MatchState match, string playerId, string id, long revision)
        {
            var player = match.GetPlayer(playerId);
            var state = player.Perks;
            if (match.Phase != MatchPhase.Preparation || player.IsEliminated || player.HP == 0 ||
                state.Revision != revision || state.SelectionRound != match.RoundNumber || state.Replaced || !state.Offers.Contains(id))
                throw new InvalidOperationException("특전 후보를 교체할 수 없습니다.");
            var choices = ReplacementChoices(state);
            if (choices.Length == 0) throw new InvalidOperationException("교체 가능한 후보가 없습니다.");
            state.Replace(id, choices[Random(match, player, 7110).NextInt(choices.Length)]);
        }

        private static string[] ReplacementChoices(TacticalPerkState state)
            => state.ReplacementPool.Where(candidate => !state.Offers.Contains(candidate) && !state.Has(candidate)).ToArray();
        internal static string[] Replaceable(TacticalPerkState state) => state.Replaced ? Array.Empty<string>() :
            ReplacementChoices(state).Length > 0 ? state.Offers.ToArray() : Array.Empty<string>();

        public static void Choose(MatchState match, string playerId, string id, long revision)
        {
            var player = match.GetPlayer(playerId); var state = player.Perks;
            if (match.Phase != MatchPhase.Preparation || player.IsEliminated || player.HP == 0 ||
                state.Revision != revision || state.SelectionRound != match.RoundNumber || !state.Offers.Contains(id))
                throw new InvalidOperationException("전술 특전 선택 상태가 변경되었습니다.");
            var perk = Get(id);
            if (IsDitto(id) && state.Selected.Any(IsDitto)) throw new InvalidOperationException("이미 메타몽 특전을 선택했습니다.");
            if (id == Recombine) RecombineBoard(match, player);
            state.Select(id);
            ApplyChoice(match, player, id);
            int initial = Initial(id, match.RoundNumber);
            if (id == Regular) { state.RegularPreparations = initial; state.GrantStoredRerolls(initial); }
            if (id == Celebration) { state.CelebrationGranted = initial; state.GrantStoredRerolls(initial); }
            if (id == Research) { player.Synergy.VenomSamples += initial; state.ResearchSamplesGranted += initial; }
            if (id == ShopPlan) { state.GrantStoredRerolls(8); state.ShopPlanGoldGranted += 2; }
            if (id == CustomSupply) state.ComponentChoices += 2;
            int gold = id == Allowance ? 4 : id == ShopPlan ? 2 : 0;
            int xp = id == BasicTraining || id == Supply || id == FocusTraining || id == ChainTraining ? initial : 0;
            if (gold > 0)
            {
                player.SetProgress(checked(player.Gold + gold), player.XP, player.Level);
                if (id == Allowance) state.AllowanceGoldGranted += gold;
            }
            if (xp > 0)
            {
                var grant = new LevelSystem().GrantXP(player, xp);
                if (id == BasicTraining || id == FocusTraining || id == ChainTraining || id == Supply)
                    state.TrainingXPGranted += grant.XPGranted;
            }
            if (id == Supply || id == Refit)
            {
                var random = Random(match, player, id == Supply ? 7102 : 7103);
                string item = GrantComponent(player, Components[random.NextInt(Components.Count)], match.RoundNumber, id);
                if (id == Supply) state.SupplyItemsGranted.Add(item);
            }
        }
        private static bool IsDitto(string id) => id == Ditto || id == Lab || id == Swarm;
        public static int CapacityBonus(IEnumerable<string> ids) =>
            ids == null ? 0 : (ids.Contains(Expand) ? 1 : 0) + (ids.Contains(Crown) ? 2 : 0);

        private static void ApplyChoice(MatchState match, PlayerState player, string id)
        {
            int round = match.RoundNumber;
            var state = player.Perks;
            var roll = Random(match, player, 7320);
            if (IsDitto(id))
            {
                GrantComponent(player, ItemCatalog.Duplicator, round, id);
                if (id == Swarm) GrantComponent(player, ItemCatalog.Duplicator, round, "swarm-extra");
                state.CopyCountdown = id == Lab ? 5 : id == Swarm ? 4 : 0;
            }
            if (id == Egg)
            {
                state.EggCountdown = 6;
                state.EggSeed = (ulong)roll.NextInt(1000000000) + 1;
            }
            if (id == Tools) GrantEquipment(player, round, id, 3, roll);
            if (id == Pandora || id == Berry) GrantComponent(player, Components[roll.NextInt(Components.Count)], round, id);
            if (id == Giant) player.SetHP(player.HP + 20);
            if (id == Study || id == Radiant) player.AddBonusEP(id == Study ? 1 : 2);
            int gold = id == Wealth ? 12 : id == Explorer ? 4 : id == Berry ? 2 : 0;
            if (gold > 0) player.SetProgress(player.Gold + gold, player.XP, player.Level);
        }

        private static void GrantEquipment(PlayerState player, int round, string source, int count, DeterministicRandom roll)
        {
            var choices = ItemCatalog.Completed.Where(i => i.Id != ItemCatalog.Moonstone &&
                !i.Id.StartsWith("emblem-", StringComparison.Ordinal)).ToList();
            for (int i = 0; i < count; i++)
            {
                int index = roll.NextInt(choices.Count);
                GrantComponent(player, choices[index].Id, round, source + "-" + i);
                choices.RemoveAt(index);
            }
        }

        private static void RecombineBoard(MatchState match, PlayerState player)
        {
            var pool = match.Pool;
            if (pool == null || (match.RoundNumber != 10 && match.RoundNumber != 16))
                throw new InvalidOperationException("대격변 생성기는 3-1과 4-1에서만 사용할 수 있습니다.");
            var roll = Random(match, player, 7340);
            var stocks = pool.Stocks.OrderBy(s => s.DefinitionId, StringComparer.Ordinal).ToArray();
            var available = stocks.ToDictionary(s => s.DefinitionId, s => s.Available);
            var board = player.Units.Where(u => u.Placement.Kind == PlacementKind.Board).ToArray();
            var changes = new List<(PoolHolding old, string next)>();
            // Higher tiers release their stock before lower tiers draw from it.
            foreach (var old in pool.ValidateRelease(board).OrderByDescending(h => pool.Definition(h.Origin).Cost)
                .ThenBy(h => h.Unit.InstanceId, StringComparer.Ordinal))
            {
                int cost = pool.Definition(old.Origin).Cost;
                if (cost < 1 || cost >= 5) continue;
                var choices = stocks.Where(s => s.Cost == cost + 1 && available[s.DefinitionId] >= old.Copies).ToArray();
                if (choices.Length == 0) continue;
                string next = choices[roll.NextInt(choices.Length)].DefinitionId;
                available[next] -= old.Copies;
                available[old.Origin] += old.Copies;
                changes.Add((old, next));
            }
            if (changes.Count == 0) return;
            player.ValidatePlacementChanges(1);
            _ = checked(player.ItemRevision + changes.Count);
            pool.Release(changes.Select(c => c.old).ToArray());
            foreach (var change in changes)
            {
                var unit = change.old.Unit;
                player.ReturnSoldItems(unit);
                unit.ApplyEvolution(change.next, 0);
                unit.SynergyTargetId = null;
                player.Perks.Evolved.Remove(unit.InstanceId);
                player.Perks.Growth.Remove(unit.InstanceId);
                player.Perks.RadiantStacks.Remove(unit.InstanceId);
                pool.Acquire(new PoolHolding(change.next, change.old.Copies), unit);
            }
            player.AdvancePlacementRevision();
        }

        internal static bool IsCompletedEquipment(string instanceId)
        {
            var id = ItemCatalog.DefinitionId(instanceId);
            return id != null && ItemCatalog.Get(id).FirstComponent != null;
        }
        public static void ChooseComponent(MatchState match, string playerId, string id, long revision)
        {
            var player = match.GetPlayer(playerId);
            var state = player.Perks;
            if (state.Revision != revision || state.ComponentChoices <= 0 || !Components.Contains(id) ||
                player.IsEliminated || (match.Phase != MatchPhase.Preparation && match.Phase != MatchPhase.Result))
                throw new InvalidOperationException("선택할 수 있는 보급 재료가 없습니다.");
            state.SupplyItemsGranted.Add(GrantComponent(player, id, match.RoundNumber, "custom-" + state.Revision));
            state.ConsumeComponentChoice();
        }
        public static readonly IReadOnlyList<string> Components = Array.AsReadOnly(new[] { "x-attack", "x-defense", "x-special", "x-sp-def", "x-speed", "dire-hit", "guard-spec", "pp-ether" });
        private static string GrantComponent(PlayerState player, string component, int round, string source)
        {
            string item = $"item:{component}:perk-{source}-{round}:{player.PlayerId}";
            player.GrantItemReward(round, new[] { item });
            return item;
        }
        public static string[] RefitOptions(int round, string item)
        {
            string definition = ItemCatalog.DefinitionId(item);
            if (!Components.Contains(definition)) return Array.Empty<string>();
            var pool = Components.Where(c => c != definition).ToList();
            var random = new DeterministicRandom((ulong)round ^ 7104UL);
            var result = new string[3];
            for (int i = 0; i < result.Length; i++)
            {
                int index = random.NextInt(pool.Count);
                result[i] = pool[index];
                pool.RemoveAt(index);
            }
            return result;
        }
        public static void RefitItem(MatchState match, string playerId, string item, long itemRevision, string target)
        {
            var player = match.GetPlayer(playerId); var state = player.Perks;
            string definition = ItemCatalog.DefinitionId(item);
            if (match.Phase != MatchPhase.Preparation || player.IsEliminated || player.HP == 0 || !state.Has(Refit) ||
                state.RefitPreparations > 2 || state.RefitRound >= match.RoundNumber || player.ItemRevision != itemRevision ||
                !player.ItemInventory.Contains(item) || !Components.Contains(definition))
                throw new InvalidOperationException("재정비할 능력치 재료를 선택하세요. 준비마다 한 번 사용할 수 있습니다.");
            if (!RefitOptions(match.RoundNumber, item).Contains(target))
                throw new InvalidOperationException("현재 교체 후보 중 하나를 선택하세요.");
            string replacement = $"item:{target}:perk-refit-{match.RoundNumber}:{player.PlayerId}";
            player.ReplacePerkItem(item, replacement);
            state.RefitPreparations++;
            state.RefitFromItem = item;
            state.RefitToItem = replacement;
            state.RefitRound = match.RoundNumber;
        }
        internal static void Settle(PlayerState player, LocalPairBattle pair, int round, RoundOutcome outcome = RoundOutcome.Win)
        {
            var state = player.Perks;
            if (pair.IsWild || state.SettledRound >= round) return;
            state.SettledRound = round;
            if (state.Has(Lesson) && outcome == RoundOutcome.Loss && state.Lessons < 5)
            {
                state.Lessons++;
                state.GrantStoredRerolls(1);
                new LevelSystem().GrantXP(player, 1);
            }
            if (state.CopyCountdown > 0 && --state.CopyCountdown == 0)
                GrantComponent(player, ItemCatalog.Duplicator, round, "delayed");
            if (state.EggCountdown > 0 && --state.EggCountdown == 0)
            {
                player.SetProgress(player.Gold + 20, player.XP, player.Level);
                GrantComponent(player, ItemCatalog.Duplicator, round, Egg);
                GrantEquipment(player, round, Egg, 2, new DeterministicRandom(state.EggSeed));
            }
            int team = pair.Pairing.PlayerOneId == player.PlayerId ? 1 : 2;
            var runtime = pair.Battle?.Tactics;
            var traits = team == 1 ? pair.OneSynergies : pair.TwoSynergies;
            bool Active(string trait) => traits?.Any(t => t.TraitId == trait && t.Tier > 0)
                ?? (pair.Battle?.Synergies.TeamTier(team, trait) > 0);
            foreach (var unit in player.Units.Where(u => u.EvolutionStage == 0 && state.StartedBasic.Contains(u.InstanceId)))
            {
                state.Growth.TryGetValue(unit.InstanceId, out int stacks);
                state.Growth[unit.InstanceId] = Math.Min(4, stacks + 1);
            }
            state.StartedBasic.Clear();
            int allowanceGold = state.Has(Allowance) && state.AllowanceBattles++ < 2 ? 1 : 0;
            int trainingXP = state.Has(BasicTraining) && state.BasicBattles++ < 1 ? 2 : 0;
            if (state.Has(ChainTraining) && state.ChainBattles++ < 2) trainingXP += 4;
            int shopPlanGold = state.Has(ShopPlan) && state.ShopBattles++ < 2 ? 2 : 0;
            int gold = allowanceGold + shopPlanGold;
            if (state.Has(Supply) && state.EmptyInventoryRound == round && state.SupplyBattles < 3) { state.SupplyBattles++; trainingXP += 4; }
            if (state.Has(FocusTraining) && state.EquippedRound == round && state.FocusBattles < 2) { state.FocusBattles++; trainingXP += 4; }
            if (gold > 0) player.SetProgress(checked(player.Gold + gold), player.XP, player.Level);
            state.ShopPlanGoldGranted += shopPlanGold;
            state.AllowanceGoldGranted += allowanceGold;
            if (trainingXP > 0)
                state.TrainingXPGranted += new LevelSystem().GrantXP(player, trainingXP).XPGranted;
            if (state.Has(Research) && state.ResearchGrants < 5 && Active(SynergyTraits.Venom) && (runtime?.ContaminatedCount(team) ?? 0) >= 3)
            {
                state.ResearchGrants++;
                player.Synergy.VenomSamples = checked(player.Synergy.VenomSamples + 4);
                state.ResearchSamplesGranted += 4;
            }
            if (state.ComebackBattles > 0 && Active(SynergyTraits.Adversity)) state.ComebackBattles--;
            var reward = player.Synergy.LastAdversitySettlement;
            if (state.Has(Comeback) && reward.round == round && (reward.gold > 0 || reward.choice))
                state.ComebackBattles = Math.Min(3, state.ComebackBattles + 2);
        }
    }

    public sealed class TacticalPerkState
    {
        private readonly List<string> selected = new List<string>();
        private string[] offers = Array.Empty<string>();
        public IReadOnlyList<string> Selected => selected.AsReadOnly();
        public IReadOnlyList<string> Offers => Array.AsReadOnly(offers);
        public long Revision { get; private set; }
        public int SelectionRound { get; private set; }
        public int RoundRerolls { get; internal set; }
        public int StoredRerolls { get; internal set; }
        public int FreeRerollsGranted { get; private set; }
        public int ShopPlanGoldGranted { get; internal set; }
        public int AllowanceGoldGranted { get; internal set; }
        public int TrainingXPGranted { get; internal set; }
        public int ResearchSamplesGranted { get; internal set; }
        internal readonly List<string> SupplyItemsGranted = new List<string>();
        public IReadOnlyList<string> SupplyGrants => SupplyItemsGranted.AsReadOnly();
        public int PlannedRefundGoldGranted { get; internal set; }
        public string RefitFromItem { get; internal set; }
        public string RefitToItem { get; internal set; }
        public int CelebrationGranted { get; internal set; }
        public int RefitRound { get; internal set; }
        public int PreparedRound { get; internal set; }
        public int SettledRound { get; internal set; }
        public int EmptyInventoryRound { get; internal set; }
        public int ComebackBattles { get; internal set; }
        public bool ComebackPending => ComebackBattles > 0;
        internal int RegularPreparations, RefitPreparations, AllowanceBattles, BasicBattles, ChainBattles, ShopBattles;
        internal int SupplyBattles, FocusBattles, ResearchGrants, EquippedRound;
        internal int PaidRerolls, ComponentChoices;
        internal int Lessons, CopyCountdown, EggCountdown, StarRewards, Studies, Explorations, DiscountRound, Discounts, TicketRolls;
        internal ulong EggSeed;
        internal bool Survived;
        internal readonly Dictionary<string, int> RadiantStacks = new Dictionary<string, int>();
        internal bool DiscountAvailable(int round, int cost) =>
            Has(TacticalPerks.Bargain) && cost <= 2 && Discounts < 8 && DiscountRound != round;
        public bool PlannedRefund { get; internal set; }
        internal void ConsumeComponentChoice() { ComponentChoices--; Revision++; }
        internal readonly HashSet<string> StartedBasic = new HashSet<string>();
        internal readonly Dictionary<string, int> Growth = new Dictionary<string, int>(StringComparer.Ordinal);
        internal readonly HashSet<string> Evolved = new HashSet<string>(StringComparer.Ordinal);
        public bool Has(string id) => selected.Contains(id);
        public bool HasFreeReroll => RoundRerolls + StoredRerolls > 0;
        internal void GrantRoundReroll()
        {
            RoundRerolls = 1;
            FreeRerollsGranted++;
        }

        internal void GrantStoredRerolls(int count)
        {
            StoredRerolls += count;
            FreeRerollsGranted += count;
        }
        internal string[] ReplacementPool = Array.Empty<string>();
        public bool Replaced { get; private set; }
        internal void SetOffers(int round, string[] values) { SelectionRound = round; offers = values; Replaced = false; Revision++; }
        internal void Replace(string old, string replacement)
        {
            offers[Array.IndexOf(offers, old)] = replacement;
            Replaced = true;
            Revision++;
        }
        internal readonly List<int> SelectedRounds = new List<int>();
        internal void Select(string id) { SelectedRounds.Add(SelectionRound); selected.Add(id); offers = Array.Empty<string>(); Revision++; }
        internal void OnLevelUp(int count)
        {
            if (!Has(TacticalPerks.Celebration)) return;
            int grant = Math.Min(4 - CelebrationGranted, count);
            GrantStoredRerolls(grant);
            CelebrationGranted += grant;
        }
    }

    [Serializable] public sealed class TacticalPerkView
    {
        public int[] selectedRounds = Array.Empty<int>();
        public string[] replaceable = Array.Empty<string>();
        public string[] selected = Array.Empty<string>(), offers = Array.Empty<string>();
        public long revision;
        public bool replaced, comebackPending, plannedRefund;
        public int freeRerollsGranted, shopPlanGoldGranted, allowanceGoldGranted, trainingXPGranted, plannedRefundGoldGranted;
        public string refitFromItem, refitToItem;
        public int researchSamplesGranted;
        public string[] supplyGrants = Array.Empty<string>();
        public int componentChoices, refitPreparations, comebackBattles;
        public int copyCountdown, eggCountdown;
        public bool survived;
        public int selectionRound, freeRerolls, celebrationGranted, refitRound;
        public static TacticalPerkView From(TacticalPerkState state) => new TacticalPerkView {
            selectedRounds = state.SelectedRounds.ToArray(), selected = state.Selected.ToArray(), offers = state.Offers.ToArray(), revision = state.Revision, replaced = state.Replaced, replaceable = TacticalPerks.Replaceable(state), componentChoices = state.ComponentChoices, comebackPending = state.ComebackPending, comebackBattles = state.ComebackBattles,
            selectionRound = state.SelectionRound, freeRerolls = state.RoundRerolls + state.StoredRerolls,
            copyCountdown = state.CopyCountdown, eggCountdown = state.EggCountdown, survived = state.Survived,
            freeRerollsGranted = state.FreeRerollsGranted, shopPlanGoldGranted = state.ShopPlanGoldGranted,
            allowanceGoldGranted = state.AllowanceGoldGranted, trainingXPGranted = state.TrainingXPGranted,
            researchSamplesGranted = state.ResearchSamplesGranted, supplyGrants = state.SupplyItemsGranted.ToArray(),
            plannedRefund = state.PlannedRefund, plannedRefundGoldGranted = state.PlannedRefundGoldGranted, refitFromItem = state.RefitFromItem, refitToItem = state.RefitToItem,
            celebrationGranted = state.CelebrationGranted, refitRound = state.RefitRound, refitPreparations = state.RefitPreparations
        };
    }
}
