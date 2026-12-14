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
        public int AdversityPower { get; }
        public TacticalPerkBattleConfig(IEnumerable<string> selected, IEnumerable<string> evolved, bool comeback, int adversityPower = 0)
        { Selected = selected.ToArray(); Evolved = evolved.ToArray(); Comeback = comeback; AdversityPower = adversityPower; }
        public static TacticalPerkBattleConfig Capture(PlayerState player) =>
            new TacticalPerkBattleConfig(player.Perks.Selected, player.Perks.Evolved, player.Perks.ComebackPending, player.Synergy.AdversityPower);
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
            if (!battle.IsPvP) return;
            foreach (var pair in teams.OrderBy(p => p.Key))
            {
                int team = pair.Key; var config = pair.Value;
                bool Has(string id) => config.Selected.Contains(id);
                var allies = battle.Units.Where(u => u.TeamId == team && u.IsOriginalCombatUnit && !u.IsSynergySummon)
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
                foreach (var unit in allies)
                {
                    if (Has(TacticalPerks.Patience) && EligibleForPatience(unit))
                    { patienceApplied.Add(unit.UnitInstanceId); unit.ScaleMaxHP(.18f); ApplyPatience(unit); }
                    if (Has(TacticalPerks.Partners) && neighbors[unit.UnitInstanceId].Length == 1 &&
                        neighbors[neighbors[unit.UnitInstanceId][0].UnitInstanceId].Length == 1)
                    {
                        Buff(unit, TacticalPerks.Partners, new StatModifierDefinition(CombatStat.AttackSpeed, StatModifierType.Percentage, .08f),
                            new StatModifierDefinition(CombatStat.Armor, StatModifierType.Flat, 8),
                            new StatModifierDefinition(CombatStat.MagicResistance, StatModifierType.Flat, 8));
                        var partner = neighbors[unit.UnitInstanceId][0];
                        if (StringComparer.Ordinal.Compare(unit.UnitInstanceId, partner.UnitInstanceId) < 0)
                            Emit(PartnersVisual, unit, partner);
                    }
                    if (Has(TacticalPerks.Exiles) && neighbors[unit.UnitInstanceId].Length == 0) Shield(unit, TacticalPerks.Exiles, .12f, 8);
                    if (backup) Buff(unit, TacticalPerks.Backup, new StatModifierDefinition(CombatStat.AttackSpeed, StatModifierType.Percentage, .08f));
                    if (battle.IsPvP && Has(TacticalPerks.Evolution) && config.Evolved.Contains(unit.UnitInstanceId))
                    {
                        unit.SetEnergy(unit.CurrentEnergy + 15);
                        Shield(unit, TacticalPerks.Evolution, .12f, 8);
                        Emit(EvolutionVisual, unit, unit, 15);
                    }
                    if (battle.IsPvP && Has(TacticalPerks.Comeback) && config.Comeback)
                    {
                        unit.SetEnergy(unit.CurrentEnergy + 15);
                        Shield(unit, TacticalPerks.Comeback, .20f, 8);
                        Emit(ComebackVisual, unit, unit, 15);
                    }
                    if (frontDrill && unit.Position.Row == frontRow)
                        Shield(unit, TacticalPerks.FrontDrill, .08f, 6);
                    if (Has(TacticalPerks.QuickPrep) && unit == quick)
                    {
                        unit.SetEnergy(unit.CurrentEnergy + 8);
                        Emit(QuickPrepVisual, unit, unit, 8);
                    }
                    if (Has(TacticalPerks.GearMastery) && unit.ItemInstanceIds.Any(TacticalPerks.IsCompletedEquipment))
                        Buff(unit, TacticalPerks.GearMastery, Speed(.08f), Flat(CombatStat.SpellPower, 8));
                    if (Has(TacticalPerks.Shelter) && battle.Synergies.TeamTier(team, SynergyTraits.Earth) > 0 &&
                        battle.Synergies.RockTiles(team).Any(tile => HexCoordinates.Distance(tile, unit.Position) == 1))
                        sheltered.Add(unit.UnitInstanceId);
                }
                if (Has(TacticalPerks.Relay) && front.Length > 0)
                {
                    var relay = relays[team] = front.OrderByDescending(u => u.Stats.MaxHP).First();
                    TimedBuff(relay, TacticalPerks.Relay, 8, Flat(CombatStat.DamageReduction, .10f));
                    Emit(RelayGuardVisual, relay, relay);
                }
                if (Has(TacticalPerks.Commander))
                {
                    var leader = leaders[team] = allies.OrderByDescending(u => u.Stats.MaxHP).First();
                    Buff(leader, TacticalPerks.Commander, Flat(CombatStat.Armor, 18), Flat(CombatStat.MagicResistance, 18));
                    Emit(CommanderMarkVisual, leader, leader);
                }
            }
        }
        private bool EligibleForPatience(UnitCombatState unit) => unit.EvolutionStage == 0 && battle.Catalog.Get(unit.DefinitionId).Evolutions.Count > 0;
        private void ApplyPatience(UnitCombatState unit) => Buff(unit, TacticalPerks.Patience,
            new StatModifierDefinition(CombatStat.Attack, StatModifierType.Percentage, .12f),
            new StatModifierDefinition(CombatStat.SpellPower, StatModifierType.Flat, 12));
        internal void OnEvolution(UnitCombatState unit)
        {
            if (!patienceApplied.Remove(unit.UnitInstanceId)) return;
            // A base-form bonus ends immediately when a player evolves during combat.
            foreach (var effect in battle.StatusEffects.Active.Where(e => e.TargetId == unit.UnitInstanceId &&
                e.Definition.Id == "perk-" + TacticalPerks.Patience).ToArray()) battle.StatusEffects.Remove(effect.InstanceId);
            unit.ScaleMaxHP(1f / 1.18f - 1);
        }
        private static StatModifierDefinition Flat(CombatStat stat, float value)
            => new StatModifierDefinition(stat, StatModifierType.Flat, value);
        private static StatModifierDefinition Speed(float value)
            => new StatModifierDefinition(CombatStat.AttackSpeed, StatModifierType.Percentage, value);
        private static bool Alive(UnitCombatState unit) => unit.CurrentHP > 0 && unit.IsOnBoard;
        private bool Has(int team, string id) => teams.TryGetValue(team, out var config) && config.Selected.Contains(id);
        private static bool Low(UnitCombatState unit, float ratio) => Alive(unit) && unit.CurrentHP <= unit.Stats.MaxHP * ratio;
        private static void Gain(UnitCombatState unit, float mana)
            => unit.SetEnergy(Math.Max(unit.CurrentEnergy, Math.Min(unit.Stats.MaxEnergy, unit.CurrentEnergy + mana)));

        internal void OnSkillCompleted(UnitCombatState unit)
        {
            int team = unit.TeamId;
            if (!formations.TryGetValue(team, out var allies) || !allies.Contains(unit)) return;
            int count = casts.TryGetValue(unit.UnitInstanceId, out int prior) ? prior + 1 : 1;
            casts[unit.UnitInstanceId] = count;
            if (count == 1 && Has(team, TacticalPerks.InvokerBreath) && unit.TraitIds.Contains(SynergyTraits.Invoker) &&
                battle.Synergies.TeamTier(team, SynergyTraits.Invoker) > 0)
            {
                float before = unit.CurrentEnergy;
                Gain(unit, 6);
                if (unit.CurrentEnergy > before) Emit(InvokerBreathVisual, unit, unit, unit.CurrentEnergy - before);
            }
            if (count == 2 && Has(team, TacticalPerks.SecondBeat))
            {
                TimedBuff(unit, TacticalPerks.SecondBeat, 7, Flat(CombatStat.Armor, 12), Flat(CombatStat.MagicResistance, 12));
                Emit(SecondBeatVisual, unit, unit);
            }
            if (count == 1 && leaders.TryGetValue(team, out var leader) && unit == leader)
            {
                Emit(CommanderPulseVisual, unit, unit);
                foreach (var ally in allies.Where(a => Alive(a) && HexCoordinates.Distance(a.Position, unit.Position) == 1))
                {
                    TimedBuff(ally, TacticalPerks.Commander + "-cast", 8, Speed(.18f));
                    Emit(CommanderPulseVisual, unit, ally);
                }
            }
        }

        internal void OnStorm(UnitCombatState caster)
        {
            int team = caster.TeamId;
            if (!formations.TryGetValue(team, out var allies) || !Has(team, TacticalPerks.StormWake) ||
                !teamTriggers.Add((team, TacticalPerks.StormWake))) return;
            foreach (var ally in allies.Where(Alive))
            {
                TimedBuff(ally, TacticalPerks.StormWake, 7, Speed(.20f), Flat(CombatStat.SpellPower, 15));
                Emit(StormWakeVisual, caster, ally);
            }
        }

        internal void Advance()
        {
            foreach (var unit in battle.Units.Where(u => u.CurrentHP > 0 && u.IsOnBoard &&
                sheltered.Contains(u.UnitInstanceId) && !triggered.Contains(u.UnitInstanceId) && u.CurrentHP <= u.Stats.MaxHP * .40f))
            {
                triggered.Add(unit.UnitInstanceId);
                Shield(unit, TacticalPerks.Shelter, .10f, 4);
                Emit(ShelterVisual, unit, unit);
            }

            foreach (var pair in formations)
            {
                int team = pair.Key;
                var living = pair.Value.Where(Alive).ToArray();
                if (Has(team, TacticalPerks.Bandage))
                {
                    var unit = living.FirstOrDefault(u => Low(u, .35f));
                    if (unit != null && teamTriggers.Add((team, TacticalPerks.Bandage)))
                    {
                        float before = unit.CurrentHP;
                        battle.Healing.Apply(unit, unit.Stats.MaxHP * .10f, false);
                        if (unit.CurrentHP > before) Emit(BandageVisual, unit, unit, unit.CurrentHP - before);
                    }
                }
                if (relays.TryGetValue(team, out var relay) && Low(relay, .50f) && teamTriggers.Add((team, TacticalPerks.Relay)))
                    foreach (var unit in fronts[team].Where(u => u != relay && Alive(u)))
                    {
                        Shield(unit, TacticalPerks.Relay, .08f, 6);
                        Emit(RelayShieldVisual, relay, unit);
                    }
                if (Has(team, TacticalPerks.ForestShield) && battle.Synergies.TeamTier(team, SynergyTraits.Nature) > 0)
                {
                    var unit = living.FirstOrDefault(u => u.TraitIds.Contains(SynergyTraits.Nature) && Low(u, .50f));
                    if (unit != null && teamTriggers.Add((team, TacticalPerks.ForestShield)))
                    {
                        Shield(unit, TacticalPerks.ForestShield, .10f, 5);
                        Emit(ForestVisual, unit, unit);
                        var neighbor = living.Where(u => HexCoordinates.Distance(u.Position, unit.Position) == 1)
                            .OrderBy(u => u.CurrentHP / u.Stats.MaxHP).FirstOrDefault();
                        if (neighbor != null)
                        {
                            Shield(neighbor, TacticalPerks.ForestShield, .10f, 5);
                            Emit(ForestVisual, unit, neighbor);
                        }
                    }
                }
                if (living.Length > 0 && living.Length * 2 <= pair.Value.Length &&
                    Has(team, TacticalPerks.LastPlan) && teamTriggers.Add((team, TacticalPerks.LastPlan)))
                    foreach (var unit in living)
                    {
                        float before = unit.CurrentEnergy;
                        Gain(unit, 15);
                        Shield(unit, TacticalPerks.LastPlan, .12f, 6);
                        Emit(LastPlanVisual, living[0], unit, unit.CurrentEnergy - before);
                    }
            }
        }
    }
}
