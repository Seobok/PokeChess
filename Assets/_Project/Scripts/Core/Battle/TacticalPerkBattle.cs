using System;
using System.Collections.Generic;
using System.Linq;
using PokeChess.Core.Board;
using PokeChess.Core.Match;
using PokeChess.Core.Pokemon;

namespace PokeChess.Core.Battle
{
    // Detached combat configuration: a shadow never mutates its source player's progression.
    public sealed class TacticalPerkBattleConfig
    {
        public string[] Selected { get; }
        public string[] Evolved { get; }
        public bool Comeback { get; }
        internal readonly Dictionary<string, int> Growth = new Dictionary<string, int>();
        public int AdversityPower { get; }
        public TacticalPerkBattleConfig(IEnumerable<string> selected, IEnumerable<string> evolved, bool comeback, int adversityPower = 0, IDictionary<string, int> growth = null)
        { if (growth != null) Growth = new Dictionary<string, int>(growth); Selected = selected.ToArray(); Evolved = evolved.ToArray(); Comeback = comeback; AdversityPower = adversityPower; }
        internal bool Survived;
        internal Dictionary<string, int> RadiantStacks = new Dictionary<string, int>();
        public static TacticalPerkBattleConfig Capture(PlayerState player) =>
            new TacticalPerkBattleConfig(player.Perks.Selected, player.Perks.Evolved, player.Perks.ComebackPending, player.Synergy.AdversityPower, player.Perks.Growth)
            {
                Survived = player.Perks.Survived,
                RadiantStacks = new Dictionary<string, int>(player.Perks.RadiantStacks)
            };
    }

    public sealed class TacticalPerkBattle
    {
        public const string BandageVisual = "bandage", RelayGuardVisual = "relay-guard",
            RelayShieldVisual = "relay-shield", LastPlanVisual = "last-plan",
            PartnersVisual = "partners-link", FrontDrillVisual = "front-drill-row", BackupVisual = "backup-row",
            QuickPrepVisual = "quick-prep-mana", InvokerBreathVisual = "invoker-breath-mana", SecondBeatVisual = "second-beat-guard",
            ShelterVisual = "earth-shelter", ForestVisual = "forest-shield", StormWakeVisual = "storm-wake",
            EvolutionVisual = "evolution-moment", CommanderMarkVisual = "commander-mark",
            CommanderPulseVisual = "commander-pulse", ComebackVisual = "comeback-shield";
        public readonly struct Activation
        {
            public readonly string Kind, SourceId, TargetId;
            public readonly BoardPosition Source, Target;
            public readonly long Tick;
            public readonly float Value;

            public Activation(string kind, UnitCombatState source, UnitCombatState target, long tick, float value,
                BoardPosition? from = null, BoardPosition? to = null)
            {
                Kind = kind; SourceId = source.UnitInstanceId; TargetId = target.UnitInstanceId;
                Source = from ?? source.Position; Target = to ?? target.Position; Tick = tick; Value = value;
            }
        }

        private readonly List<Activation> activations = new List<Activation>();
        public IReadOnlyList<Activation> ActivationsThisTick => activations;
        internal void BeginTick() => activations.Clear();
        private void Emit(string kind, UnitCombatState source, UnitCombatState target, float value = 0)
            => activations.Add(new Activation(kind, source, target, battle.CurrentTick, value));
        private void EmitRow(string kind, UnitCombatState anchor, int row)
            => activations.Add(new Activation(kind, anchor, anchor, battle.CurrentTick, 0,
                new BoardPosition(0, row), new BoardPosition(6, row)));

        private readonly BattleState battle;
        private bool initialized;
        private readonly Dictionary<int, UnitCombatState[]> formations = new Dictionary<int, UnitCombatState[]>();
        private readonly Dictionary<int, UnitCombatState[]> fronts = new Dictionary<int, UnitCombatState[]>();
        private readonly Dictionary<int, UnitCombatState> leaders = new Dictionary<int, UnitCombatState>();
        private readonly Dictionary<int, UnitCombatState> relays = new Dictionary<int, UnitCombatState>();
        private readonly Dictionary<string, int> casts = new Dictionary<string, int>();
        private readonly HashSet<(int team, string perk)> teamTriggers = new HashSet<(int, string)>();
        private readonly Dictionary<int, TacticalPerkBattleConfig> teams = new Dictionary<int, TacticalPerkBattleConfig>();
        private readonly Dictionary<int, UnitCombatState[]> commanded = new Dictionary<int, UnitCombatState[]>();
        private readonly Dictionary<int, long> stormEnd = new Dictionary<int, long>();
        private readonly HashSet<(int team, string perk, string unit)> recipients = new HashSet<(int, string, string)>();
        private IEnumerable<UnitCombatState> FirstTwo(int team, string perk, IEnumerable<UnitCombatState> eligible)
        {
            foreach (var unit in eligible)
            {
                if (recipients.Count(r => r.team == team && r.perk == perk) >= 2) yield break;
                if (recipients.Add((team, perk, unit.UnitInstanceId))) yield return unit;
            }
        }
        private readonly HashSet<string> patienceApplied = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> sheltered = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> triggered = new HashSet<string>(StringComparer.Ordinal);
        private readonly Dictionary<int, HashSet<string>> contaminated = new Dictionary<int, HashSet<string>>();
        internal TacticalPerkBattle(BattleState battle) { this.battle = battle; }
        internal int AdversityPower(int team) => teams.TryGetValue(team, out var config) ? config.AdversityPower : 0;
        public void Configure(int team, TacticalPerkBattleConfig config) => teams[team] = config;
        public int ContaminatedCount(int team) => contaminated.TryGetValue(team, out var targets) ? targets.Count : 0;
        internal void Contaminate(UnitCombatState source, UnitCombatState target)
        {
            if (!battle.IsPvP || !target.IsOriginalCombatUnit || target.IsSynergySummon) return;
            if (!contaminated.TryGetValue(source.TeamId, out var targets)) contaminated[source.TeamId] = targets = new HashSet<string>();
            targets.Add(target.UnitInstanceId);
        }
        private void Buff(UnitCombatState unit, string id, params StatModifierDefinition[] modifiers)
            => TimedBuff(unit, id, 3600, modifiers);
        private void TimedBuff(UnitCombatState unit, string id, float seconds, params StatModifierDefinition[] modifiers)
            => battle.StatusEffects.Apply(new StatusEffectDefinition("perk-" + id, seconds,
                StatusTargetTeam.Ally, sourceRule: SourceStackRule.Shared, modifiers: modifiers), unit.UnitInstanceId, unit.UnitInstanceId);
        private void Shield(UnitCombatState unit, string id, float fraction, float seconds)
            => battle.Shields.Add(unit, unit.UnitInstanceId, "perk-" + id,
                unit.Stats.MaxHP * fraction * (battle.IsOvertime ? .34f : 1), seconds);
        internal void Initialize()
        {
            if (initialized) return;
            initialized = true;
            foreach (var pair in teams.OrderBy(p => p.Key))
            {
                int team = pair.Key; var config = pair.Value;
                bool Has(string id) => config.Selected.Contains(id);
                var allies = battle.Units.Where(u => u.TeamId == team && Alive(u) && u.IsOriginalCombatUnit && !u.IsSynergySummon)
                    .OrderBy(u => u.Position.Row).ThenBy(u => u.Position.Column).ToArray();
                if (allies.Length == 0) continue;
                formations[team] = allies;
                int frontRow = team == 1 ? allies.Max(u => u.Position.Row) : allies.Min(u => u.Position.Row);
                var front = fronts[team] = allies.Where(u => u.Position.Row == frontRow).ToArray();
                var quick = allies.OrderByDescending(u => u.BaseMaxEnergy).First();
                var neighbors = allies.ToDictionary(u => u.UnitInstanceId,
                    u => allies.Where(a => a != u && HexCoordinates.Distance(a.Position, u.Position) == 1).ToArray());
                bool backup = Has(TacticalPerks.Backup) && allies.Count(u => team == 1 ? u.Position.Row < 2 : u.Position.Row >= 6) >= 3;
                bool frontDrill = Has(TacticalPerks.FrontDrill) && front.Length >= 2;
                if (frontDrill) EmitRow(FrontDrillVisual, front[0], frontRow);
                if (backup)
                {
                    int back = team == 1 ? 0 : 6;
                    EmitRow(BackupVisual, allies[0], back);
                    EmitRow(BackupVisual, allies[0], back + 1);
                }
                bool collector = Has(TacticalPerks.Collector) && allies.Select(u => u.DefinitionId).Distinct().Count() >= 6;
                int diversity = Has(TacticalPerks.Diversity) ? Math.Min(7,
                    SynergyTraits.All.Count(t => battle.Synergies.TeamTier(team, t) > 0)) : 0;
                foreach (var unit in allies)
                {
                    int cost = battle.Catalog.Get(unit.DefinitionId).Cost;
                    if (Has(TacticalPerks.Junior) && cost == 1)
                    {
                        unit.ScaleMaxHP(.15f);
                        Buff(unit, TacticalPerks.Junior, Speed(.10f));
                    }
                    if (Has(TacticalPerks.Light) && unit.ItemInstanceIds.Count == 0)
                        Buff(unit, TacticalPerks.Light, Speed(.18f));
                    if (Has(TacticalPerks.Opener))
                        TimedBuff(unit, TacticalPerks.Opener, 8, Flat(CombatStat.DamageAmplification, .12f));
                    if (collector) unit.AddRoundStats(100, 0);
                    if (Has(TacticalPerks.Middle) && (cost == 2 || cost == 3))
                    {
                        unit.ScaleMaxHP(.15f);
                        OffensiveStats(unit, TacticalPerks.Middle, .15f);
                    }
                    if (diversity > 0) OffensiveStats(unit, TacticalPerks.Diversity, .03f * diversity);
                    if (Has(TacticalPerks.PairGear) && unit.ItemInstanceIds.Count(TacticalPerks.IsCompletedEquipment) == 2)
                        Buff(unit, TacticalPerks.PairGear, Flat(CombatStat.DamageAmplification, .2f), Flat(CombatStat.DamageReduction, .1f));
                    if (config.RadiantStacks.TryGetValue(unit.UnitInstanceId, out int radiant)) unit.ScaleMaxHP(.1f * radiant);
                    if (config.Survived)
                    {
                        unit.AddRoundStats(200, 0);
                        Buff(unit, TacticalPerks.Stand, Speed(.25f));
                    }
                    if (Has(TacticalPerks.Patience))
                    {
                        config.Growth.TryGetValue(unit.UnitInstanceId, out int stacks);
                        bool basic = EligibleForPatience(unit);
                        unit.ScaleMaxHP((basic ? .18f : 0) + stacks * .03f);
                        if (basic) { patienceApplied.Add(unit.UnitInstanceId); ApplyPatience(unit); }
                        if (stacks > 0) Buff(unit, "patience-growth",
                            new StatModifierDefinition(CombatStat.Attack, StatModifierType.Percentage, .02f * stacks),
                            Flat(CombatStat.SpellPower, 2 * stacks));
                    }
                    if (Has(TacticalPerks.Evolution) && unit.EvolutionStage > 0) unit.ScaleMaxHP(.12f);
                    if (Has(TacticalPerks.Partners) && neighbors[unit.UnitInstanceId].Length == 1 &&
                        neighbors[neighbors[unit.UnitInstanceId][0].UnitInstanceId].Length == 1)
                    {
                        Buff(unit, TacticalPerks.Partners, new StatModifierDefinition(CombatStat.AttackSpeed, StatModifierType.Percentage, .12f),
                            new StatModifierDefinition(CombatStat.Armor, StatModifierType.Flat, 12),
                            new StatModifierDefinition(CombatStat.MagicResistance, StatModifierType.Flat, 12));
                        var partner = neighbors[unit.UnitInstanceId][0];
                        if (StringComparer.Ordinal.Compare(unit.UnitInstanceId, partner.UnitInstanceId) < 0)
                            Emit(PartnersVisual, unit, partner);
                    }
                    if (Has(TacticalPerks.Exiles) && neighbors[unit.UnitInstanceId].Length == 0) Shield(unit, TacticalPerks.Exiles, .20f, 8);
                    if (backup) Buff(unit, TacticalPerks.Backup, new StatModifierDefinition(CombatStat.AttackSpeed, StatModifierType.Percentage, .15f));
                    if (Has(TacticalPerks.Evolution) && unit.EvolutionStage > 0)
                    {
                        Gain(unit, 15);
                        if (config.Evolved.Contains(unit.UnitInstanceId)) Shield(unit, TacticalPerks.Evolution, .15f, 8);
                        Emit(EvolutionVisual, unit, unit, 15);
                    }
                    if (battle.IsPvP && Has(TacticalPerks.Comeback) && config.Comeback && battle.Synergies.TeamTier(team, SynergyTraits.Adversity) > 0)
                    {
                        Gain(unit, 15);
                        Shield(unit, TacticalPerks.Comeback, .20f, 8);
                        Emit(ComebackVisual, unit, unit, 15);
                    }
                    if (frontDrill && unit.Position.Row == frontRow)
                        Shield(unit, TacticalPerks.FrontDrill, .16f, 8);
                    if (Has(TacticalPerks.QuickPrep) && unit == quick)
                    {
                        Gain(unit, 25);
                        Emit(QuickPrepVisual, unit, unit, 25);
                    }
                    if (Has(TacticalPerks.GearMastery) && unit.ItemInstanceIds.Any(TacticalPerks.IsCompletedEquipment))
                        Buff(unit, TacticalPerks.GearMastery, Speed(.15f), Flat(CombatStat.SpellPower, 18));
                    if (Has(TacticalPerks.Shelter) && battle.Synergies.TeamTier(team, SynergyTraits.Earth) > 0 &&
                        battle.Synergies.RockTiles(team).Any(tile => HexCoordinates.Distance(tile, unit.Position) == 1))
                        sheltered.Add(unit.UnitInstanceId);
                }
                if (Has(TacticalPerks.Relay) && front.Length > 0)
                {
                    var relay = relays[team] = front.OrderByDescending(u => u.Stats.MaxHP).First();
                    TimedBuff(relay, TacticalPerks.Relay, 10, Flat(CombatStat.DamageReduction, .18f));
                    Emit(RelayGuardVisual, relay, relay);
                }
                if (Has(TacticalPerks.Commander))
                {
                    var leader = leaders[team] = allies.OrderByDescending(u => u.Stats.MaxHP).First();
                    Buff(leader, TacticalPerks.Commander, Flat(CombatStat.Armor, 30), Flat(CombatStat.MagicResistance, 30));
                    commanded[team] = neighbors[leader.UnitInstanceId];
                    foreach (var ally in commanded[team]) Buff(ally, "commander-start", Speed(.12f));
                    Emit(CommanderMarkVisual, leader, leader);
                }
            }
        }
        private bool EligibleForPatience(UnitCombatState unit) => unit.EvolutionStage == 0 && battle.Catalog.Get(unit.DefinitionId).Evolutions.Count > 0;
        private void ApplyPatience(UnitCombatState unit) => Buff(unit, TacticalPerks.Patience,
            new StatModifierDefinition(CombatStat.Attack, StatModifierType.Percentage, .12f),
            new StatModifierDefinition(CombatStat.SpellPower, StatModifierType.Flat, 12));
        private void OffensiveStats(UnitCombatState unit, string id, float value) =>
            Buff(unit, id, new StatModifierDefinition(CombatStat.Attack, StatModifierType.Percentage, value),
                new StatModifierDefinition(CombatStat.SpellPower, StatModifierType.Percentage, value));

        internal float AidMultiplier(int team) => Has(team, TacticalPerks.Aid) ? 1.2f : 1f;
        internal void DrainHealth(UnitCombatState unit, float damage)
        {
            if (damage > 0 && Has(unit.TeamId, TacticalPerks.Drain) && Alive(unit))
                battle.Healing.Apply(unit, damage * .15f);
        }

        internal void OnEvolution(UnitCombatState unit)
        {
            if (!Alive(unit)) return;
            if (Has(unit.TeamId, TacticalPerks.Radiant))
            {
                var counts = teams[unit.TeamId].RadiantStacks;
                counts.TryGetValue(unit.UnitInstanceId, out int old);
                if (old < 2)
                {
                    unit.ScaleMaxHP(.1f / (1 + .1f * old));
                    counts[unit.UnitInstanceId] = old + 1;
                }
            }
            if (!patienceApplied.Remove(unit.UnitInstanceId)) return;
            // A base-form bonus ends immediately when a player evolves during combat.
            foreach (var effect in battle.StatusEffects.Active.Where(e => e.TargetId == unit.UnitInstanceId &&
                e.Definition.Id == "perk-" + TacticalPerks.Patience).ToArray()) battle.StatusEffects.Remove(effect.InstanceId);
            teams[unit.TeamId].Growth.TryGetValue(unit.UnitInstanceId, out int stacks);
            unit.ScaleMaxHP((1f + .03f * stacks) / (1.18f + .03f * stacks) - 1);
        }
        private static StatModifierDefinition Flat(CombatStat stat, float value)
            => new StatModifierDefinition(stat, StatModifierType.Flat, value);
        private static StatModifierDefinition Speed(float value)
            => new StatModifierDefinition(CombatStat.AttackSpeed, StatModifierType.Percentage, value);
        private static bool Alive(UnitCombatState unit) => unit.IsActiveOnBoard;
        private bool Has(int team, string id) => teams.TryGetValue(team, out var config) && config.Selected.Contains(id);
        private static bool Low(UnitCombatState unit, float ratio) => Alive(unit) && unit.CurrentHP <= unit.Stats.MaxHP * ratio;
        private static void Gain(UnitCombatState unit, float mana)
            => unit.SetEnergy(Math.Max(unit.CurrentEnergy, Math.Min(unit.Stats.MaxEnergy, unit.CurrentEnergy + mana)));

        internal void OnSkillCompleted(UnitCombatState unit)
        {
            if (!Alive(unit)) return;
            int team = unit.TeamId;
            if (!formations.TryGetValue(team, out var allies) || !allies.Contains(unit)) return;
            int count = casts.TryGetValue(unit.UnitInstanceId, out int prior) ? prior + 1 : 1;
            casts[unit.UnitInstanceId] = count;
            if (count == 1 && Has(team, TacticalPerks.InvokerBreath) && unit.TraitIds.Contains(SynergyTraits.Invoker) &&
                battle.Synergies.TeamTier(team, SynergyTraits.Invoker) > 0)
            {
                float before = unit.CurrentEnergy;
                Gain(unit, 20);
                if (unit.CurrentEnergy > before) Emit(InvokerBreathVisual, unit, unit, unit.CurrentEnergy - before);
            }
            if (count <= 3 && Has(team, TacticalPerks.SecondBeat))
            {
                Buff(unit, TacticalPerks.SecondBeat + "-" + count, Flat(CombatStat.Armor, 10), Flat(CombatStat.MagicResistance, 10));
                if (count == 2) Shield(unit, TacticalPerks.SecondBeat, .15f, 6);
                Emit(SecondBeatVisual, unit, unit);
            }
            if (count == 1 && leaders.TryGetValue(team, out var leader) && unit == leader)
            {
                Emit(CommanderPulseVisual, unit, unit);
                foreach (var ally in commanded[team].Where(Alive))
                {
                    Buff(ally, TacticalPerks.Commander + "-cast", Speed(.13f));
                    Emit(CommanderPulseVisual, unit, ally);
                }
            }
        }

        internal void OnStorm(UnitCombatState caster)
        {
            if (!Alive(caster)) return;
            int team = caster.TeamId;
            if (!formations.TryGetValue(team, out var allies) || !Has(team, TacticalPerks.StormWake)) return;
            bool second = stormEnd.TryGetValue(team, out long end);
            if (second && !teamTriggers.Add((team, TacticalPerks.StormWake))) return;
            stormEnd[team] = Math.Max(end, battle.CurrentTick) + (second ? 4 : 8) * battle.TickRate;
            float duration = (stormEnd[team] - battle.CurrentTick) / (float)battle.TickRate;
            foreach (var ally in allies.Where(Alive))
            {
                TimedBuff(ally, TacticalPerks.StormWake, duration, Speed(.20f), Flat(CombatStat.SpellPower, 15));
                Emit(StormWakeVisual, caster, ally);
            }
        }

        internal void Advance()
        {
            foreach (var unit in battle.Units.Where(u => u.CurrentHP > 0 && u.IsOnBoard &&
                sheltered.Contains(u.UnitInstanceId) && !triggered.Contains(u.UnitInstanceId) && u.CurrentHP <= u.Stats.MaxHP * .50f))
            {
                triggered.Add(unit.UnitInstanceId);
                Shield(unit, TacticalPerks.Shelter, .25f, 6);
                Emit(ShelterVisual, unit, unit);
            }

            foreach (var pair in formations)
            {
                int team = pair.Key;
                var living = pair.Value.Where(Alive).ToArray();
                if (living.Length == 1 && Has(team, TacticalPerks.Lone) && teamTriggers.Add((team, TacticalPerks.Lone)))
                {
                    Buff(living[0], TacticalPerks.Lone, Speed(.45f));
                    battle.Healing.Apply(living[0], living[0].Stats.MaxHP * .2f, false);
                }
                if (Has(team, TacticalPerks.Bandage))
                {
                    foreach (var unit in FirstTwo(team, TacticalPerks.Bandage, living.Where(u => Low(u, .40f))))
                    {
                        float before = unit.CurrentHP;
                        battle.Healing.Apply(unit, unit.Stats.MaxHP * .20f, false);
                        if (unit.CurrentHP > before) Emit(BandageVisual, unit, unit, unit.CurrentHP - before);
                    }
                }
                if (relays.TryGetValue(team, out var relay) && (relay.CurrentHP <= 0 || Low(relay, .50f)) && teamTriggers.Add((team, TacticalPerks.Relay)))
                    foreach (var unit in fronts[team].Where(u => u != relay && Alive(u)))
                    {
                        Shield(unit, TacticalPerks.Relay, .16f, 8);
                        Emit(RelayShieldVisual, relay, unit);
                    }
                if (Has(team, TacticalPerks.ForestShield) && battle.Synergies.TeamTier(team, SynergyTraits.Nature) > 0)
                {
                    foreach (var unit in FirstTwo(team, TacticalPerks.ForestShield, living.Where(u => u.TraitIds.Contains(SynergyTraits.Nature) && Low(u, .50f))))
                    {
                        Shield(unit, TacticalPerks.ForestShield, .18f, 6);
                        Emit(ForestVisual, unit, unit);
                        var neighbor = living.Where(u => HexCoordinates.Distance(u.Position, unit.Position) == 1)
                            .OrderBy(u => u.CurrentHP / u.Stats.MaxHP).FirstOrDefault();
                        if (neighbor != null)
                        {
                            Shield(neighbor, TacticalPerks.ForestShield, .18f, 6);
                            Emit(ForestVisual, unit, neighbor);
                        }
                    }
                }
                if (living.Length > 0 && living.Length * 2 <= pair.Value.Length &&
                    Has(team, TacticalPerks.LastPlan) && teamTriggers.Add((team, TacticalPerks.LastPlan)))
                    foreach (var unit in living)
                    {
                        float before = unit.CurrentEnergy;
                        Gain(unit, 30);
                        Shield(unit, TacticalPerks.LastPlan, .25f, 8);
                        Emit(LastPlanVisual, living[0], unit, unit.CurrentEnergy - before);
                    }
            }
        }
    }
}
