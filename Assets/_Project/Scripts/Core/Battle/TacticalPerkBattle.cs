using System;
using System.Collections.Generic;
using System.Linq;
using PokeChess.Core.Board;
using PokeChess.Core.Match;

namespace PokeChess.Core.Battle
{
    // Detached combat configuration: a shadow never mutates its source player's progression.
    public sealed class TacticalPerkBattleConfig
    {
        public string[] Selected { get; }
        public string[] Evolved { get; }
        public bool Comeback { get; }
        public TacticalPerkBattleConfig(IEnumerable<string> selected, IEnumerable<string> evolved, bool comeback)
        { Selected = selected.ToArray(); Evolved = evolved.ToArray(); Comeback = comeback; }
        public static TacticalPerkBattleConfig Capture(PlayerState player) =>
            new TacticalPerkBattleConfig(player.Perks.Selected, player.Perks.Evolved, player.Perks.ComebackPending);
    }

    public sealed class TacticalPerkBattle
    {
        private readonly BattleState battle;
        private bool initialized;
        private readonly Dictionary<int, TacticalPerkBattleConfig> teams = new Dictionary<int, TacticalPerkBattleConfig>();
        private readonly HashSet<string> patienceApplied = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> sheltered = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> triggered = new HashSet<string>(StringComparer.Ordinal);
        private readonly Dictionary<int, HashSet<string>> contaminated = new Dictionary<int, HashSet<string>>();
        internal TacticalPerkBattle(BattleState battle) { this.battle = battle; }
        public void Configure(int team, TacticalPerkBattleConfig config) => teams[team] = config;
        public int ContaminatedCount(int team) => contaminated.TryGetValue(team, out var targets) ? targets.Count : 0;
        internal void Contaminate(UnitCombatState source, UnitCombatState target)
        {
            if (!battle.IsPvP || !target.IsOriginalCombatUnit || target.IsSynergySummon) return;
            if (!contaminated.TryGetValue(source.TeamId, out var targets)) contaminated[source.TeamId] = targets = new HashSet<string>();
            targets.Add(target.UnitInstanceId);
        }
        private void Buff(UnitCombatState unit, string id, params StatModifierDefinition[] modifiers)
            => battle.StatusEffects.Apply(new StatusEffectDefinition("perk-" + id, 3600,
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
                var allies = battle.Units.Where(u => u.TeamId == team && u.IsOriginalCombatUnit && !u.IsSynergySummon)
                    .OrderBy(u => u.UnitInstanceId, StringComparer.Ordinal).ToArray();
                var neighbors = allies.ToDictionary(u => u.UnitInstanceId,
                    u => allies.Where(a => a != u && HexCoordinates.Distance(a.Position, u.Position) == 1).ToArray());
                bool backup = Has(TacticalPerks.Backup) && allies.Count(u => team == 1 ? u.Position.Row < 2 : u.Position.Row >= 6) >= 4;
                foreach (var unit in allies)
                {
                    if (Has(TacticalPerks.Patience) && EligibleForPatience(unit))
                    { patienceApplied.Add(unit.UnitInstanceId); unit.ScaleMaxHP(.15f); ApplyPatience(unit); }
                    if (Has(TacticalPerks.Partners) && neighbors[unit.UnitInstanceId].Length == 1 &&
                        neighbors[neighbors[unit.UnitInstanceId][0].UnitInstanceId].Length == 1)
                        Buff(unit, TacticalPerks.Partners, new StatModifierDefinition(CombatStat.AttackSpeed, StatModifierType.Percentage, .10f),
                            new StatModifierDefinition(CombatStat.Armor, StatModifierType.Flat, 10),
                            new StatModifierDefinition(CombatStat.MagicResistance, StatModifierType.Flat, 10));
                    if (Has(TacticalPerks.Exiles) && neighbors[unit.UnitInstanceId].Length == 0) Shield(unit, TacticalPerks.Exiles, .15f, 8);
                    if (backup) Buff(unit, TacticalPerks.Backup, new StatModifierDefinition(CombatStat.AttackSpeed, StatModifierType.Percentage, .10f));
                    if (battle.IsPvP && Has(TacticalPerks.Evolution) && config.Evolved.Contains(unit.UnitInstanceId))
                    { unit.SetEnergy(unit.CurrentEnergy + 15); Shield(unit, TacticalPerks.Evolution, .10f, 6); }
                    if (battle.IsPvP && Has(TacticalPerks.Comeback) && config.Comeback && battle.Synergies.TeamTier(team, SynergyTraits.Adversity) > 0)
                        Shield(unit, TacticalPerks.Comeback, .12f, 6);
                    if (Has(TacticalPerks.Shelter) && battle.Synergies.TeamTier(team, SynergyTraits.Earth) > 0 &&
                        battle.Synergies.RockTiles(team).Any(tile => HexCoordinates.Distance(tile, unit.Position) == 1))
                        sheltered.Add(unit.UnitInstanceId);
                }
            }
        }
        private bool EligibleForPatience(UnitCombatState unit) => unit.EvolutionStage == 0 && battle.Catalog.Get(unit.DefinitionId).Evolutions.Count > 0;
        private void ApplyPatience(UnitCombatState unit) => Buff(unit, TacticalPerks.Patience,
            new StatModifierDefinition(CombatStat.Attack, StatModifierType.Percentage, .10f),
            new StatModifierDefinition(CombatStat.SpellPower, StatModifierType.Flat, 10));
        internal void OnEvolution(UnitCombatState unit)
        {
            if (!patienceApplied.Remove(unit.UnitInstanceId)) return;
            // A base-form bonus ends immediately when a player evolves during combat.
            foreach (var effect in battle.StatusEffects.Active.Where(e => e.TargetId == unit.UnitInstanceId &&
                e.Definition.Id == "perk-" + TacticalPerks.Patience).ToArray()) battle.StatusEffects.Remove(effect.InstanceId);
            unit.ScaleMaxHP(1f / 1.15f - 1);
        }
        internal void Advance()
        {
            foreach (var unit in battle.Units.Where(u => u.CurrentHP > 0 && u.IsOnBoard &&
                sheltered.Contains(u.UnitInstanceId) && !triggered.Contains(u.UnitInstanceId) && u.CurrentHP <= u.Stats.MaxHP * .40f))
            { triggered.Add(unit.UnitInstanceId); Shield(unit, TacticalPerks.Shelter, .12f, 4); }
        }
    }
}
