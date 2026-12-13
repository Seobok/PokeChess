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
        public static IReadOnlyList<TacticalPerkDefinition> All { get; } = Array.AsReadOnly(new[] {
            new TacticalPerkDefinition(Partners, "찰떡 파트너", "서로의 유일한 인접 아군이면 공격속도 +8%, 방어·특수방어 +8.", TacticalPerkTier.Bronze),
            new TacticalPerkDefinition(Exiles, "홀로서기", "인접 아군이 없으면 최대 HP 12% 보호막 8초.", TacticalPerkTier.Bronze),
            new TacticalPerkDefinition(Celebration, "성장 축하금", "즉시 무료 리롤 1회. 레벨업마다 1회 추가, 최대 3회 추가 지급.", TacticalPerkTier.Bronze, operational: true),
            new TacticalPerkDefinition(FrontDrill, "첫 배치 훈련", "최전열에 아군 2마리 이상이면 해당 줄에 최대 HP 8% 보호막 6초.", TacticalPerkTier.Bronze),
            new TacticalPerkDefinition(QuickPrep, "빠른 준비", "기본 최대 마나가 가장 높은 아군의 시작 마나 +8.", TacticalPerkTier.Bronze),
            new TacticalPerkDefinition(Bandage, "긴급 붕대", "처음 HP 35% 이하로 떨어진 생존 아군이 최대 HP 10% 회복. 전투당 1회.", TacticalPerkTier.Bronze),
            new TacticalPerkDefinition(Allowance, "준비 수당", "즉시 2골드. 다음 두 번의 PvP 종료 후 1골드씩.", TacticalPerkTier.Bronze, operational: true),
            new TacticalPerkDefinition(BasicTraining, "기본 훈련", "즉시 XP 2. 다음 PvP 종료 후 XP 2.", TacticalPerkTier.Bronze, operational: true),
            new TacticalPerkDefinition(Shelter, "바위 뒤의 안식", "바위 인접 아군이 처음 HP 40% 이하로 떨어지면 최대 HP 10% 보호막 4초.", TacticalPerkTier.Bronze, trait: SynergyTraits.Earth),
            new TacticalPerkDefinition(InvokerBreath, "기원자의 호흡", "기원자 아군이 첫 기술을 완료하면 마나 6 획득.", TacticalPerkTier.Bronze, trait: SynergyTraits.Invoker),
            new TacticalPerkDefinition(Backup, "후방 지원", "후방 두 줄에 아군 3마리 이상이면 아군 전체 공격속도 +8%.", TacticalPerkTier.Silver),
            new TacticalPerkDefinition(Regular, "단골 트레이너", "즉시 및 다음 세 번의 PvP 준비마다 무료 리롤 1회. 미사용분은 다음 준비에 소멸.", TacticalPerkTier.Silver, operational: true),
            new TacticalPerkDefinition(Refit, "도구 재정비", "능력치 재료 1개. 현재와 다음 두 번의 PvP 준비마다 재료 교체 1회.", TacticalPerkTier.Silver, operational: true),
            new TacticalPerkDefinition(Relay, "전열 교대", "최전열 최대 HP 아군의 받는 피해 10% 감소 8초. 처음 HP 50% 이하가 되면 다른 최전열 아군에게 최대 HP 8% 보호막 6초.", TacticalPerkTier.Silver),
            new TacticalPerkDefinition(SecondBeat, "두 번째 박자", "두 번째 기술 완료 직후 방어·특수방어 +12, 7초.", TacticalPerkTier.Silver),
            new TacticalPerkDefinition(GearMastery, "장비 숙련", "완성 아이템 장착 아군에게 공격속도 +8%, 주문력 +8.", TacticalPerkTier.Silver),
            new TacticalPerkDefinition(PlannedBuy, "계획 구매", "다음 두 번의 유료 리롤로 열린 상점에서 첫 구매 시 2골드씩 환급.", TacticalPerkTier.Silver, operational: true),
            new TacticalPerkDefinition(FocusTraining, "집중 훈련", "즉시 XP 4. 다음 두 PvP에서 완성품 장착 아군을 배치했다면 각각 XP 2.", TacticalPerkTier.Silver, operational: true),
            new TacticalPerkDefinition(Research, "현장 연구", "적 3마리 이상 오염 시 표본 +2. 소환수 제외, 처음 3번 성공까지.", TacticalPerkTier.Silver, trait: SynergyTraits.Venom),
            new TacticalPerkDefinition(ForestShield, "숲의 보호막", "자연 아군이 처음 HP 50% 이하에서 생존하면 자신과 인접 아군 1마리에 최대 HP 10% 보호막 5초. 전투당 1회.", TacticalPerkTier.Silver, trait: SynergyTraits.Nature),
            new TacticalPerkDefinition(Supply, "실전 보급", "무작위 재료 1개와 XP 2. 다음 세 PvP 시작에 미장착 장비가 없으면 종료 후 XP 2씩. EP 제외.", TacticalPerkTier.Gold, operational: true),
            new TacticalPerkDefinition(Evolution, "진화의 순간", "EP로 진화시킨 첫 3마리가 다음 두 PvP에서 시작 마나 +15, 최대 HP 12% 보호막 8초. 재진화 시 횟수 갱신.", TacticalPerkTier.Gold),
            new TacticalPerkDefinition(Patience, "천천히, 단단하게", "진화 가능한 기본형 아군의 최대 HP +18%, 공격력 +12%, 주문력 +12. 진화하면 종료.", TacticalPerkTier.Gold),
            new TacticalPerkDefinition(LastPlan, "마지막 작전", "생존 아군이 처음 절반 이하가 되면 생존 아군에게 마나 15와 최대 HP 12% 보호막 6초. 소환수 제외.", TacticalPerkTier.Gold),
            new TacticalPerkDefinition(Commander, "전술 지휘관", "최대 HP 아군 1마리의 방어·특수방어 +18. 첫 기술 완료 시 인접 아군 공격속도 +18% 8초.", TacticalPerkTier.Gold),
            new TacticalPerkDefinition(CustomSupply, "맞춤 보급", "즉시 원하는 능력치 재료 1개. 두 번째 PvP 종료 후 1개 추가.", TacticalPerkTier.Gold, operational: true),
            new TacticalPerkDefinition(ChainTraining, "연속 훈련", "즉시 XP 6. 다음 두 PvP 종료 후 XP 3씩.", TacticalPerkTier.Gold, operational: true),
            new TacticalPerkDefinition(ShopPlan, "상점 작전", "무료 상점 리롤 4회 보관. 다음 두 PvP 종료 후 2골드씩.", TacticalPerkTier.Gold, operational: true),
            new TacticalPerkDefinition(Comeback, "다시 일어설 시간", "역경 활성화 PvP 패배 후 다음 PvP에도 역경 활성화 시 아군 전체 시작 마나 +10, 최대 HP 16% 보호막 8초. 최대 2회.", TacticalPerkTier.Gold, trait: SynergyTraits.Adversity),
            new TacticalPerkDefinition(StormWake, "폭풍의 여운", "첫 폭풍 발동 직후 생존 아군 전체 공격속도 +20%, 주문력 +15를 7초간 획득.", TacticalPerkTier.Gold, trait: SynergyTraits.Storm)
        });
        public static TacticalPerkDefinition Get(string id) => All.FirstOrDefault(p => p.Id == id)
            ?? throw new ArgumentException("알 수 없는 전술 특전입니다.");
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
            if (!WildRoundSystem.IsWild(match))
            {
                if (state.Has(Regular) && state.RegularPreparations++ < 3) state.GrantRoundReroll();
                if (state.Has(Refit)) state.RefitPreparations++;
            }
            if (!IsSelectionRound(match.RoundNumber) || state.SelectionRound >= match.RoundNumber) return;
            var counts = SynergyPreparation.Count(player, catalog);
            var tier = TierForRound(match.MatchSeed, match.RoundNumber);
            var general = All.Where(p => p.Tier == tier && p.RequiredTrait == null && !state.Has(p.Id)).ToArray();
            var specialty = All.Where(p => p.Tier == tier && p.RequiredTrait != null && !state.Has(p.Id) &&
                counts.Any(c => c.TraitId == p.RequiredTrait && c.Tier > 0)).ToArray();
            var random = Random(match, player, 7101);
            var offered = new List<string>();
            AddOffer(general.Where(p => !p.Operational));
            AddOffer(general.Where(p => p.Operational));
            AddOffer(general.Concat(specialty));
            state.SetOffers(match.RoundNumber, offered.ToArray());
            // The first replacement can suggest a pivot before the composition is established.
            var replacementPool = match.RoundNumber == 4
                ? All.Where(p => p.Tier == tier && !state.Has(p.Id))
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
            state.Select(id);
            if (id == Regular) state.GrantRoundReroll();
            if (id == Celebration) state.GrantStoredRerolls(1);
            if (id == ShopPlan) state.GrantStoredRerolls(4);
            if (id == CustomSupply) state.ComponentChoices++;
            int gold = id == Allowance ? 2 : 0;
            int xp = id == BasicTraining || id == Supply ? 2 : id == FocusTraining ? 4 : id == ChainTraining ? 6 : 0;
            if (gold > 0)
            {
                player.SetProgress(checked(player.Gold + gold), player.XP, player.Level);
                state.AllowanceGoldGranted += gold;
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
        public static void RefitItem(MatchState match, string playerId, string item, long itemRevision)
        {
            var player = match.GetPlayer(playerId); var state = player.Perks;
            string definition = ItemCatalog.DefinitionId(item);
            if (match.Phase != MatchPhase.Preparation || player.IsEliminated || player.HP == 0 || !state.Has(Refit) ||
                WildRoundSystem.IsWild(match) || state.RefitPreparations > 2 || state.RefitRound >= match.RoundNumber || player.ItemRevision != itemRevision ||
                !player.ItemInventory.Contains(item) || !Components.Contains(definition))
                throw new InvalidOperationException("재정비할 능력치 재료를 선택하세요. 준비마다 한 번 사용할 수 있습니다.");
            var options = Components.Where(c => c != definition).ToArray();
            var random = Random(match, player, 7104);
            string replacement = $"item:{options[random.NextInt(options.Length)]}:perk-refit-{match.RoundNumber}:{player.PlayerId}";
            player.ReplacePerkItem(item, replacement);
            state.RefitFromItem = item;
            state.RefitToItem = replacement;
            state.RefitRound = match.RoundNumber;
        }
        internal static void Settle(PlayerState player, LocalPairBattle pair, int round)
        {
            var state = player.Perks;
            if (pair.IsWild || state.SettledRound >= round) return;
            state.SettledRound = round;
            int team = pair.Pairing.PlayerOneId == player.PlayerId ? 1 : 2;
            var runtime = pair.Battle?.Tactics;
            int allowanceGold = state.Has(Allowance) && state.AllowanceBattles++ < 2 ? 1 : 0;
            int trainingXP = state.Has(BasicTraining) && state.BasicBattles++ < 1 ? 2 : 0;
            if (state.Has(ChainTraining) && state.ChainBattles++ < 2) trainingXP += 3;
            int shopPlanGold = state.Has(ShopPlan) && state.ShopBattles++ < 2 ? 2 : 0;
            int gold = allowanceGold + shopPlanGold;
            if (state.Has(CustomSupply) && ++state.CustomBattles == 2) state.ComponentChoices++;
            if (state.Has(Supply) && state.SupplyBattles++ < 3 && state.EmptyInventoryRound == round) trainingXP += 2;
            if (state.Has(FocusTraining) && state.FocusBattles++ < 2 && state.EquippedRound == round) trainingXP += 2;
            if (gold > 0) player.SetProgress(checked(player.Gold + gold), player.XP, player.Level);
            state.ShopPlanGoldGranted += shopPlanGold;
            state.AllowanceGoldGranted += allowanceGold;
            if (trainingXP > 0)
                state.TrainingXPGranted += new LevelSystem().GrantXP(player, trainingXP).XPGranted;
            if (state.Has(Research) && state.ResearchGrants < 3 && (runtime?.ContaminatedCount(team) ?? 0) >= 3)
            {
                state.ResearchGrants++;
                player.Synergy.VenomSamples = checked(player.Synergy.VenomSamples + 2);
                state.ResearchSamplesGranted += 2;
            }
            bool adversity = pair.Battle?.Synergies.TeamTier(team, SynergyTraits.Adversity) > 0;
            bool lost = pair.Result == (team == 1 ? BattleResult.TeamTwoWin : BattleResult.TeamOneWin);
            if (state.Has(Comeback) && state.ComebackGrants < 2 && adversity && lost)
                state.ComebackPending = true;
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
        public bool ComebackPending { get; internal set; }
        internal int RegularPreparations, RefitPreparations, AllowanceBattles, BasicBattles, ChainBattles, ShopBattles;
        internal int CustomBattles, SupplyBattles, FocusBattles, ResearchGrants, ComebackGrants, EquippedRound;
        internal int PaidRerolls, ComponentChoices;
        public bool PlannedRefund { get; internal set; }
        internal void ConsumeComponentChoice() { ComponentChoices--; Revision++; }
        internal readonly Dictionary<string, int> EvolutionBattles = new Dictionary<string, int>(StringComparer.Ordinal);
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
        internal void Select(string id) { selected.Add(id); offers = Array.Empty<string>(); Revision++; }
        internal void OnLevelUp(int count)
        {
            if (!Has(TacticalPerks.Celebration)) return;
            int grant = Math.Min(3 - CelebrationGranted, count);
            GrantStoredRerolls(grant);
            CelebrationGranted += grant;
        }
    }

    [Serializable] public sealed class TacticalPerkView
    {
        public string[] replaceable = Array.Empty<string>();
        public string[] selected = Array.Empty<string>(), offers = Array.Empty<string>();
        public long revision;
        public bool replaced, comebackPending, plannedRefund;
        public int freeRerollsGranted, shopPlanGoldGranted, allowanceGoldGranted, trainingXPGranted, plannedRefundGoldGranted;
        public string refitFromItem, refitToItem;
        public int researchSamplesGranted;
        public string[] supplyGrants = Array.Empty<string>();
        public int componentChoices, refitPreparations;
        public int selectionRound, freeRerolls, celebrationGranted, refitRound;
        public static TacticalPerkView From(TacticalPerkState state) => new TacticalPerkView {
            selected = state.Selected.ToArray(), offers = state.Offers.ToArray(), revision = state.Revision, replaced = state.Replaced, replaceable = TacticalPerks.Replaceable(state), componentChoices = state.ComponentChoices, comebackPending = state.ComebackPending,
            selectionRound = state.SelectionRound, freeRerolls = state.RoundRerolls + state.StoredRerolls,
            freeRerollsGranted = state.FreeRerollsGranted, shopPlanGoldGranted = state.ShopPlanGoldGranted,
            allowanceGoldGranted = state.AllowanceGoldGranted, trainingXPGranted = state.TrainingXPGranted,
            researchSamplesGranted = state.ResearchSamplesGranted, supplyGrants = state.SupplyItemsGranted.ToArray(),
            plannedRefund = state.PlannedRefund, plannedRefundGoldGranted = state.PlannedRefundGoldGranted, refitFromItem = state.RefitFromItem, refitToItem = state.RefitToItem,
            celebrationGranted = state.CelebrationGranted, refitRound = state.RefitRound, refitPreparations = state.RefitPreparations
        };
    }
}
