using System;
using System.Collections.Generic;
using System.Linq;
using PokeChess.Core.Board;

namespace PokeChess.Core.Battle
{
    public sealed partial class ItemCombatSystem
    {
        private static readonly StatusEffectDefinition EmblemBurn =
            new StatusEffectDefinition("emblem-flame", 3, behavior: StatusBehavior.Burn);
        private static readonly StatusEffectDefinition Toxicity =
            new StatusEffectDefinition("emblem-venom", 5, behavior: StatusBehavior.Toxicity,
                stackPolicy: StackPolicy.Stack, maxStack: 5, sourceRule: SourceStackRule.Shared);

        private sealed class Growth
        {
            public float StartHP;
            public double Recovered;
            public int Steps;
        }

        private readonly Dictionary<UnitCombatState, Growth> growth = new();
        private readonly Dictionary<UnitCombatState, float> stormCosts = new();

        internal void InitializeEmblems()
        {
            foreach (var unit in battle.Units)
            {
                if (Has(unit, "emblem-nature"))
                    growth[unit] = new Growth { StartHP = unit.Stats.MaxHP };
                if (!Has(unit, "emblem-mystic") || !unit.IsActiveOnBoard) continue;
                int count = Math.Min(6, battle.Synergies.TeamCounts(unit.TeamId)
                    .Count(c => c.Tier > 0 && SynergyTraits.Origins.Contains(c.TraitId)));
                if (count == 0) continue;
                var resonance = new StatusEffectDefinition("emblem-mystic", 3600, StatusTargetTeam.Ally,
                    modifiers: new[] {
                        new StatModifierDefinition(CombatStat.Attack, StatModifierType.Percentage, .05f * count),
                        new StatModifierDefinition(CombatStat.SpellPower, StatModifierType.Flat, 5 * count),
                        new StatModifierDefinition(CombatStat.AttackSpeed, StatModifierType.Percentage, .03f * count)
                    });
                battle.StatusEffects.Apply(resonance, unit.UnitInstanceId, unit.UnitInstanceId);
            }
        }

        internal void OnActualHealing(UnitCombatState unit, float amount)
        {
            if (amount <= 0 || !Has(unit, "emblem-nature")) return;
            if (!growth.TryGetValue(unit, out var state))
                growth.Add(unit, state = new Growth { StartHP = unit.Stats.MaxHP });
            if (state.Steps >= 10) return;
            state.Recovered += amount;
            int steps = Math.Min(10, (int)Math.Floor(state.Recovered * 10 / state.StartHP));
            if (steps <= state.Steps) return;
            float gain = state.StartHP * .03f * (steps - state.Steps);
            state.Steps = steps;
            // AddRoundStats normally preserves HP ratio. Growth grants the full increment.
            float hp = unit.CurrentHP;
            unit.AddRoundStats(gain, 0);
            unit.SetVitals(Math.Min(unit.Stats.MaxHP, hp + gain), unit.CurrentEnergy);
            Emit("emblem-nature", unit, unit, gain);
        }

        internal static int AdversityStacks(UnitCombatState unit)
        {
            if (!Has(unit, "emblem-adversity") || !unit.IsActiveOnBoard) return 0;
            return Math.Min(8, (int)Math.Floor(10d * (unit.Stats.MaxHP - unit.CurrentHP) / unit.Stats.MaxHP));
        }

        internal void DrainEmblem(UnitCombatState unit, float hpDamage, int stacks)
        {
            if (hpDamage <= 0 || stacks == 0 || !unit.IsActiveOnBoard || battle.PreserveHealthForPreview) return;
            float restored = battle.Healing.Apply(unit, hpDamage * (.02f * stacks), source: unit);
            if (restored > 0) Emit("emblem-adversity", unit, unit, restored);
        }

        private void CompleteStorm(UnitCombatState caster)
        {
            if (!stormCosts.TryGetValue(caster, out float cost)) return;
            stormCosts.Remove(caster);
            if (!Has(caster, "emblem-storm")) return;
            battle.Energy.Refund(caster, cost * .15f);
            var enemy = battle.Units.Where(u => u.TeamId != caster.TeamId && u.IsTargetable)
                .OrderBy(u => HexCoordinates.Distance(caster.Position, u.Position))
                .ThenBy(u => u.UnitInstanceId, StringComparer.Ordinal).FirstOrDefault();
            if (enemy != null)
                EmblemHit("emblem-storm", caster, enemy, caster.EffectiveStats.SpellPower * .7f);
        }

        private void OnDirectEmblemHit(UnitCombatState source, UnitCombatState target, bool basic)
        {
            if (target.IsActiveOnBoard && Has(target, "emblem-earth"))
            {
                var trigger = Trigger(Equipment(target, "emblem-earth").First());
                if (++trigger.Hits == 5)
                {
                    trigger.Hits = 0;
                    var stats = target.EffectiveStats;
                    float damage = Math.Max(0, stats.Armor + stats.MagicResistance) * .8f;
                    foreach (var enemy in battle.Units.Where(u => u.TeamId != target.TeamId &&
                        u.IsAreaTargetable && HexCoordinates.Distance(target.Position, u.Position) <= 1).ToArray())
                        EmblemHit("emblem-earth", target, enemy, damage, true);
                }
            }

            if (!target.IsActiveOnBoard || !source.IsActiveOnBoard) return;
            if (target.IsTargetable || target.IsSynergyStealthed)
            {
                if (Has(source, "emblem-venom"))
                    battle.StatusEffects.Apply(Toxicity, source.UnitInstanceId, target.UnitInstanceId);
                if (basic && Has(source, "emblem-flame"))
                {
                    bool burning = battle.StatusEffects.HasBehavior(target, StatusBehavior.Burn);
                    battle.StatusEffects.Apply(EmblemBurn, source.UnitInstanceId, target.UnitInstanceId);
                    if (burning) EmblemHit("emblem-flame", source, target, source.EffectiveStats.Attack * .2f);
                }
            }
            if (basic && Has(source, "emblem-torrent") && source.CurrentShield > 0)
                EmblemHit("emblem-torrent", source, target, source.CurrentShield * .1f);
        }

        internal void EmblemHit(string id, UnitCombatState source, UnitCombatState target, float raw, bool area = false)
        {
            if (raw <= 0 || !target.IsActiveOnBoard) return;
            var result = new DamageProcessor().Apply(battle, new DamageRequest(source.UnitInstanceId,
                target.UnitInstanceId, raw, DamageType.Magic, origin: DamageOrigin.Item, isAreaDamage: area));
            Emit(id, source, target, result.AppliedDamage);
            // Item hits bypass normal attack and spell procs, but can finish a burning enemy.
            if (result.Killed) battle.Synergies.OnDamageResolved(result);
        }
    }
}
