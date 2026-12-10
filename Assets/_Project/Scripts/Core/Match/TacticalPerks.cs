using System;
using System.Collections.Generic;
using System.Linq;
using PokeChess.Core.Battle;
using PokeChess.Core.Pokemon;
using PokeChess.Core.Random;

namespace PokeChess.Core.Match
{
    public sealed class TacticalPerkDefinition
    {
        public string Id { get; }
        public string Name { get; }
        public string Description { get; }
        public string RequiredTrait { get; }
        internal TacticalPerkDefinition(string id, string name, string description, string trait = null)
        { Id = id; Name = name; Description = description; RequiredTrait = trait; }
    }

    public static class TacticalPerks
    {
        public const string Partners = "partners", Exiles = "exiles", Backup = "backup",
            Regular = "regular", Celebration = "celebration", Supply = "supply", Refit = "refit",
            Evolution = "evolution", Patience = "patience", Shelter = "shelter",
            Research = "research", Comeback = "comeback";
        public static IReadOnlyList<TacticalPerkDefinition> All { get; } = Array.AsReadOnly(new[] {
            new TacticalPerkDefinition(Partners,"찰떡 파트너","전투 시작 시 서로에게만 인접한 아군 두 마리는 공격속도 +10%, 방어·특수방어 +10."),
            new TacticalPerkDefinition(Exiles,"홀로서기","전투 시작 시 인접 아군이 없는 포켓몬은 최대 HP 15% 보호막을 8초간 획득."),
            new TacticalPerkDefinition(Backup,"후방 지원","후방 두 줄에 아군 4마리 이상 배치 시 아군 전체 공격속도 +10%."),
            new TacticalPerkDefinition(Regular,"단골 트레이너","선택 즉시 및 이후 PvP 준비마다 무료 리롤 1회. 미사용분은 다음 준비에 소멸."),
            new TacticalPerkDefinition(Celebration,"성장 축하금","선택 이후 레벨업마다 무료 리롤 2회 획득. 총 8회까지 지급하며 미사용분 보관."),
            new TacticalPerkDefinition(Supply,"실전 보급","능력치 재료 1개 획득. PvP 시작 시 보관함이 비어 있었다면 종료 후 XP +2. 진화 포인트는 검사에서 제외."),
            new TacticalPerkDefinition(Refit,"도구 재정비","능력치 재료 1개 획득. 준비마다 보관함의 능력치 재료 하나를 무작위 다른 능력치 재료로 변경 가능."),
            new TacticalPerkDefinition(Evolution,"진화의 순간","선택 이후 EP로 진화시킨 개체는 다음 PvP에서 시작 마나 +15, 최대 HP 10% 보호막 6초. 전투 중 진화는 다음 PvP에 적용."),
            new TacticalPerkDefinition(Patience,"천천히, 단단하게","진화 가능한 기본형 아군은 최대 HP +15%, 공격력 +10%, 주문력 +10. 진화하면 보너스 소멸."),
            new TacticalPerkDefinition(Shelter,"바위 뒤의 안식","대지 활성화 시 전투 시작에 바위와 인접한 아군은 처음 HP 40% 이하가 되면 최대 HP 12% 보호막 4초.",SynergyTraits.Earth),
            new TacticalPerkDefinition(Research,"현장 연구","맹독 활성화 PvP에서 서로 다른 일반 적 4마리 이상 오염 시 정산 표본 +2. 소환수 제외.",SynergyTraits.Venom),
            new TacticalPerkDefinition(Comeback,"다시 일어설 시간","역경 투지 보상 정산 후 다음 PvP에서 역경 활성화 시 아군 전체 최대 HP 12% 보호막 6초.",SynergyTraits.Adversity)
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
            state.RoundRerolls = state.Has(Regular) && !WildRoundSystem.IsWild(match) ? 1 : 0;
            if (!IsSelectionRound(match.RoundNumber) || state.SelectionRound >= match.RoundNumber) return;
            var counts = SynergyPreparation.Count(player, catalog);
            var choices = All.Where(p => !state.Has(p.Id) && (p.RequiredTrait == null ||
                counts.Any(c => c.TraitId == p.RequiredTrait && c.Tier > 0))).ToList();
            var random = Random(match, player, 7101);
            var offered = new List<string>();
            while (offered.Count < 3 && choices.Count > 0)
            { int index = random.NextInt(choices.Count); offered.Add(choices[index].Id); choices.RemoveAt(index); }
            state.SetOffers(match.RoundNumber, offered.ToArray());
        }
        public static void Choose(MatchState match, string playerId, string id, long revision)
        {
            var player = match.GetPlayer(playerId); var state = player.Perks;
            if (match.Phase != MatchPhase.Preparation || player.IsEliminated || player.HP == 0 ||
                state.Revision != revision || state.SelectionRound != match.RoundNumber || !state.Offers.Contains(id))
                throw new InvalidOperationException("전술 특전 선택 상태가 변경되었습니다.");
            var perk = Get(id);
            state.Select(id);
            if (id == Regular && !WildRoundSystem.IsWild(match)) state.RoundRerolls = 1;
            if (id == Supply || id == Refit)
            {
                var random = Random(match, player, id == Supply ? 7102 : 7103);
                GrantComponent(player, Components[random.NextInt(Components.Length)], match.RoundNumber, id);
            }
        }
        internal static readonly string[] Components = { "x-attack", "x-defense", "x-special", "x-sp-def", "x-speed", "dire-hit", "guard-spec", "pp-ether" };
        private static void GrantComponent(PlayerState player, string component, int round, string source)
            => player.GrantItemReward(round, new[] { $"item:{component}:perk-{source}-{round}:{player.PlayerId}" });
        public static void RefitItem(MatchState match, string playerId, string item, long itemRevision)
        {
            var player = match.GetPlayer(playerId); var state = player.Perks;
            string definition = ItemCatalog.DefinitionId(item);
            if (match.Phase != MatchPhase.Preparation || player.IsEliminated || player.HP == 0 || !state.Has(Refit) ||
                state.RefitRound >= match.RoundNumber || player.ItemRevision != itemRevision ||
                !player.ItemInventory.Contains(item) || !Components.Contains(definition))
                throw new InvalidOperationException("재정비할 능력치 재료를 선택하세요. 준비마다 한 번 사용할 수 있습니다.");
            var options = Components.Where(c => c != definition).ToArray();
            var random = Random(match, player, 7104);
            player.ReplacePerkItem(item, $"item:{options[random.NextInt(options.Length)]}:perk-refit-{match.RoundNumber}:{player.PlayerId}");
            state.RefitRound = match.RoundNumber;
        }
        internal static void Settle(PlayerState player, LocalPairBattle pair, int round)
        {
            var state = player.Perks;
            if (pair.IsWild || state.SettledRound >= round) return;
            state.SettledRound = round;
            int team = pair.Pairing.PlayerOneId == player.PlayerId ? 1 : 2;
            var runtime = pair.Battle?.Tactics;
            if (state.Has(Supply) && state.EmptyInventoryRound == round) new LevelSystem().GrantXP(player, 2);
            if (state.Has(Research) && (runtime?.ContaminatedCount(team) ?? 0) >= 4)
                player.Synergy.VenomSamples = checked(player.Synergy.VenomSamples + 2);
            if (state.Has(Comeback) && player.Synergy.LastAdversitySettlement.round == round &&
                player.Synergy.LastAdversitySettlement.resolveDelta < 0) state.ComebackPending = true;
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
        public int CelebrationGranted { get; internal set; }
        public int RefitRound { get; internal set; }
        public int PreparedRound { get; internal set; }
        public int SettledRound { get; internal set; }
        public int EmptyInventoryRound { get; internal set; }
        public bool ComebackPending { get; internal set; }
        internal readonly HashSet<string> Evolved = new HashSet<string>(StringComparer.Ordinal);
        public bool Has(string id) => selected.Contains(id);
        public bool HasFreeReroll => RoundRerolls + StoredRerolls > 0;
        internal void SetOffers(int round, string[] values) { SelectionRound = round; offers = values; Revision++; }
        internal void Select(string id) { selected.Add(id); offers = Array.Empty<string>(); Revision++; }
        internal void OnLevelUp(int count)
        {
            if (!Has(TacticalPerks.Celebration)) return;
            int grant = Math.Min(8 - CelebrationGranted, count * 2);
            StoredRerolls += grant; CelebrationGranted += grant;
        }
    }

    [Serializable] public sealed class TacticalPerkView
    {
        public string[] selected = Array.Empty<string>(), offers = Array.Empty<string>();
        public long revision;
        public int selectionRound, freeRerolls, celebrationGranted, refitRound;
        public static TacticalPerkView From(TacticalPerkState state) => new TacticalPerkView {
            selected = state.Selected.ToArray(), offers = state.Offers.ToArray(), revision = state.Revision,
            selectionRound = state.SelectionRound, freeRerolls = state.RoundRerolls + state.StoredRerolls,
            celebrationGranted = state.CelebrationGranted, refitRound = state.RefitRound
        };
    }
}
