using System;
using System.Collections.Generic;
using System.Linq;
using PokeChess.Core.Board;
using PokeChess.Core.Match;
using PokeChess.Core.Pokemon;
namespace PokeChess.Core.Battle
{
    public sealed class SynergyRules
    {
        public static SynergyRules Disabled { get; } = new SynergyRules(false);
        public bool Enabled { get; }
        // Origin tuning is separate from combat trait constants.
        public SynergyOriginTuning Origins { get; }
        public float FlameDamage => Origins.FlameDamage;
        public float StormDamage => Origins.StormDamage;
        public float TorrentShield => Origins.TorrentShield;
        public SynergyRules(bool enabled = true,SynergyOriginTuning origins=null) { Enabled = enabled; Origins=origins??new SynergyOriginTuning(); }
    }
    public readonly struct SynergyCount
    {
        public string TraitId { get; }
        public int Count { get; }
        public int Tier { get { int count=Count; return SynergyTraits.Thresholds(TraitId).Where(t => count >= t).DefaultIfEmpty(0).Max(); } }
        public int NextThreshold { get { int count=Count; return SynergyTraits.Thresholds(TraitId).FirstOrDefault(t => t > count); } }
        public int Needed => NextThreshold == 0 ? 0 : NextThreshold - Count;
        public SynergyCount(string traitId, int count) { TraitId = traitId; Count = count; }
    }
    public readonly struct SynergyEvent
    {
        public string TraitId { get; }
        public string SourceId { get; }
        public string TargetId { get; }
        public string Detail { get; }
        public float Value { get; }
        public long Tick { get; }
        public BoardPosition? Cell { get; }
        public BoardPosition? Destination { get; }
        public SynergyEvent(string trait, string source, string target, string detail, float value, long tick, BoardPosition? cell = null, BoardPosition? destination = null)
        { TraitId=trait; SourceId=source; TargetId=target; Detail=detail; Value=value; Tick=tick; Cell=cell; Destination=destination; }
    }
    public enum BruiserHealthBonus { None, Team, Member }

    public sealed partial class SynergySystem
    {
        private sealed class Runtime
        {
            public int Attacks, Casts, Marks;
            public long MarkReady, LastWeakenTick = -1;
            public long LastHit=-1, SupportReady, ManaReady, ChaseReady, BruiserSurvivalUntil;
            public bool FirstCast, FirstKill, ShieldUsed, SurvivalUsed, FirstHit, Suppressed, AssassinAttack;
            public float GuardReduction, GuardFirst;
            public bool Guarded;
            public long ChaseAttackEnd, DuelistChaseEnd;
            public BruiserHealthBonus BruiserHealth;
            public readonly HashSet<string> MarkedCasts=new HashSet<string>();
            public readonly HashSet<string> Contributors = new HashSet<string>();
        }
        private readonly BattleState battle;
        private readonly SynergyRules rules;
        private readonly Dictionary<string,Runtime> runtime;
        private readonly Dictionary<int,IReadOnlyList<SynergyCount>> teams;
        private readonly List<SynergyEvent> events=new List<SynergyEvent>();
        private bool initialized;
        private readonly Dictionary<long,bool> skillCriticals=new Dictionary<long,bool>();
        internal bool ResolveCritical(DamageRequest request,bool rolled) { long cast=request.SkillPolicy?.CastId??0;if(cast==0||!SkillCanCrit(battle.Units.First(u=>u.UnitInstanceId==request.SourceId),request))return rolled;if(skillCriticals.TryGetValue(cast,out bool cached))return cached;skillCriticals[cast]=rolled;return rolled; }
        internal bool? CachedCritical(DamageRequest request) {long cast=request.SkillPolicy?.CastId??0;return cast!=0&&skillCriticals.TryGetValue(cast,out bool cached)?cached:(bool?)null;}
        public IReadOnlyList<SynergyEvent> EventsThisTick => events.AsReadOnly();
        public static IReadOnlyList<SynergyCount> CountAssignments(IEnumerable<KeyValuePair<string,IReadOnlyList<string>>> assignments) { var rows=assignments.ToArray();return Array.AsReadOnly(SynergyTraits.All.Select(t=>new SynergyCount(t,rows.Where(r=>r.Value.Contains(t)).Select(r=>SynergyTraits.Family(r.Key)).Distinct(StringComparer.Ordinal).Count())).ToArray()); }
        public static IReadOnlyList<SynergyCount> Count(IEnumerable<PokeChess.Core.Pokemon.PokemonDefinition> definitions)
        {
            var units=definitions.ToArray();
            return Array.AsReadOnly(SynergyTraits.All.Select(t => new SynergyCount(t,units.Where(d=>d.TraitIds.Contains(t)).Select(d=>SynergyTraits.Family(d.Id)).Distinct(StringComparer.Ordinal).Count())).ToArray());
        }
        internal SynergySystem(BattleState battle,SynergyRules rules)
        {
            this.battle=battle;this.rules=rules??new SynergyRules();
            runtime=battle.Units.ToDictionary(u=>u.UnitInstanceId,_=>new Runtime(),StringComparer.Ordinal);
            teams=new Dictionary<int,IReadOnlyList<SynergyCount>>();
            foreach (int team in new[]{1,2}) RefreshTeamCounts(team);
        }
        internal void RefreshTeamCounts(int team)
        {
            // Deployed units contribute for the whole battle, including after defeat.
            teams[team] = CountAssignments(battle.Units.Where(u => u.TeamId == team)
                .Select(u => new KeyValuePair<string, IReadOnlyList<string>>(u.DefinitionId, u.TraitIds)));
        }
        public IReadOnlyList<SynergyCount> TeamCounts(int team)=>teams[team];
        public int TeamTier(int team,string trait)=>rules.Enabled?teams[team].First(c=>c.TraitId==trait).Tier:0;
        public int Tier(UnitCombatState unit,string trait)=>unit.TraitIds.Contains(trait)?TeamTier(unit.TeamId,trait):0;
        private Runtime R(UnitCombatState u)=>runtime[u.UnitInstanceId];
        public BruiserHealthBonus AppliedBruiserHealth(UnitCombatState unit) => R(unit).BruiserHealth;
        public long BruiserSurvivalEnd(UnitCombatState unit) => R(unit).BruiserSurvivalUntil;
        private IEnumerable<UnitCombatState> Allies(UnitCombatState u)=>battle.Units.Where(x=>x.TeamId==u.TeamId&&x.CurrentHP>0&&x.IsOnBoard);
        private IEnumerable<UnitCombatState> Enemies(UnitCombatState u)=>battle.Units.Where(x=>x.TeamId!=u.TeamId&&x.IsTargetable);
        private long T(float seconds)=>BattleSimulation.ToTicks(seconds,battle.TickRate);
        private void Record(string trait,UnitCombatState source,UnitCombatState target,string detail,float value)=>events.Add(new SynergyEvent(trait,source.UnitInstanceId,target.UnitInstanceId,detail,value,battle.CurrentTick));
        private void Buff(string id,UnitCombatState source,UnitCombatState target,CombatStat stat,float value,float duration=60,StatModifierType type=StatModifierType.Flat)
        {
            if (!source.IsActiveOnBoard || !target.IsActiveOnBoard) return;
            // Replace the shared category so updated stack values take effect immediately.
            foreach(var old in battle.StatusEffects.Active.Where(e=>e.TargetId==target.UnitInstanceId&&e.Definition.Id==id).ToArray())battle.StatusEffects.Remove(old.InstanceId);
            battle.StatusEffects.Apply(new StatusEffectDefinition(id,duration,source.TeamId==target.TeamId?StatusTargetTeam.Ally:StatusTargetTeam.Enemy,sourceRule:SourceStackRule.Shared,modifiers:new[]{new StatModifierDefinition(stat,type,value)}),source.UnitInstanceId,target.UnitInstanceId);
        }
        private void Shield(string trait,UnitCombatState source,UnitCombatState target,float value,float duration)
        {
            if (!target.IsActiveOnBoard) return;
            value*=battle.IsOvertime?.34f:1;
            // One shared trait shield per target; weaker applications never replace stronger remaining shields.
            var old=battle.Shields.Active.Where(s=>s.TargetId==target.UnitInstanceId&&s.Group==trait).Select(s=>s.Remaining).DefaultIfEmpty(0).Max();
            battle.Shields.Add(target,"synergy:"+trait,trait,Math.Max(old,value),duration);
            Record(trait,source,target,"SHIELD",value);
        }
        public static IEnumerable<BoardPosition> GuardianSideTiles(BoardPosition position)
        {
            if (position.Column > 0)
            {
                var left = new BoardPosition(position.Column - 1, position.Row);
                if (HexBoardBounds.Combat.Contains(left)) yield return left;
            }
            var right = new BoardPosition(position.Column + 1, position.Row);
            if (HexBoardBounds.Combat.Contains(right)) yield return right;
        }

        private static IEnumerable<(UnitCombatState guardian, UnitCombatState target)> GuardianPairs(IEnumerable<UnitCombatState> team)
        {
            var eligible = team.Where(a=>a.IsOnBoard && a.CurrentHP>0 && !a.IsSynergySummon)
                .OrderBy(a=>a.UnitInstanceId,StringComparer.Ordinal).ToArray();
            var guardians = eligible.Where(a=>a.TraitIds.Contains(SynergyTraits.Guardian));
            var targets = eligible.Where(a=>!a.TraitIds.Contains(SynergyTraits.Guardian)).OrderBy(a=>a.CurrentHP);
            return guardians.Zip(targets,(guardian,target)=>(guardian,target));
        }

        public static IEnumerable<BoardPosition> PreviewGuardianTiles(IEnumerable<UnitInstance> roster, PokemonCatalog catalog)
        {
            var board = roster.Where(u=>u.Placement.Kind==PlacementKind.Board).ToArray();
            var ids = new HashSet<string>(PreviewGuardianLinks(board,catalog).Select(pair=>pair.target));
            return board.Where(u=>ids.Contains(u.InstanceId)).Select(u=>u.Placement.Position.Value);
        }

        public static IEnumerable<(string guardian,string target)> PreviewGuardianLinks(IEnumerable<UnitInstance> roster,PokemonCatalog catalog)
        {
            var board=roster.Where(u=>u.Placement.Kind==PlacementKind.Board).ToArray();
            int tier=SynergyPreparation.CountUnits(board,catalog).First(c=>c.TraitId==SynergyTraits.Guardian).Tier;
            if(tier==0)yield break;
            var units=board.Select(u=>{
                var definition=catalog.Get(u.DefinitionId);
                var stats=RankRules.Default.Apply(definition,u.Rank);
                return new UnitCombatState(u,stats,1,u.Placement.Position.Value,definition.SkillId,SynergyPreparation.Traits(u,catalog),definition.Evolutions.Count>0);
            }).ToArray();
            foreach(var (guardian,target) in GuardianPairs(units))
                yield return (guardian.UnitInstanceId,target.UnitInstanceId);
        }

        internal void Initialize()
        {
            if(initialized)return;initialized=true;
            foreach(int team in new[]{1,2})researchSamples[team]=battle.VenomSamples.TryGetValue(team,out var samples)?samples:0;
            foreach(var u in battle.Units.OrderBy(u=>u.UnitInstanceId,StringComparer.Ordinal))
            {
                if (Tier(u, SynergyTraits.Adversity) == 6 && battle.Tactics.AdversityPower(u.TeamId) > 0)
                {
                    float bonus = battle.Tactics.AdversityPower(u.TeamId) / 100f;
                    u.ScaleMaxHP(bonus);
                    Buff("adversity-attack", u, u, CombatStat.Attack, bonus, 3600, StatModifierType.Percentage);
                    Buff("adversity-power", u, u, CombatStat.SpellPower, bonus, 3600, StatModifierType.Percentage);
                }
                int bruiser=TeamTier(u.TeamId,SynergyTraits.Bruiser);
                if (bruiser > 0)
                {
                    bool member = Tier(u, SynergyTraits.Bruiser) > 0;
                    float bonus = bruiser == 6 ? .08f : bruiser == 4 ? .06f : .04f;
                    if (member) bonus += bruiser == 6 ? .38f : bruiser == 4 ? .22f : .10f;
                    u.ScaleMaxHP(bonus);
                    R(u).BruiserHealth = member ? BruiserHealthBonus.Member : BruiserHealthBonus.Team;
                }
                int guardian=Tier(u,SynergyTraits.Guardian);
                if(guardian>0){float armor=guardian==5?28:guardian==4?20:10;Buff("synergy-guardian-armor",u,u,CombatStat.Armor,armor);Buff("synergy-guardian-mr",u,u,CombatStat.MagicResistance,armor);Record(SynergyTraits.Guardian,u,u,"GUARD_START",armor);}
                int sorcerer=Tier(u,SynergyTraits.Sorcerer);
                if(sorcerer>0)Buff("synergy-sorcerer-base",u,u,CombatStat.SpellPower,sorcerer==6?36:sorcerer==4?24:12);
                int assassin=Tier(u,SynergyTraits.Assassin);
                if(assassin>0)Buff("synergy-assassin-crit",u,u,CombatStat.CritChance,assassin==3?.20f:.12f);
            }
            foreach(var team in battle.Units.GroupBy(unit=>unit.TeamId))
            foreach(var (u,ally) in GuardianPairs(team))
            {
                int tier=Tier(u,SynergyTraits.Guardian);
                if (tier==0) continue;
                var r=R(ally);
                r.Guarded=true;
                r.GuardReduction=tier==5?.10f:tier==4?.07f:.04f;
                r.GuardFirst=tier==5?.20f:tier==4?.15f:0;
                Record(SynergyTraits.Guardian,u,ally,"GUARD",tier);
            }
            InitializeOrigins();
            battle.Tactics.Initialize();
            battle.Items.InitializeEmblems();
            InitializeBoarding();
        }
        internal void BeginTick()=>events.Clear();
        internal void Advance()
        {
            if(!rules.Enabled)return;
            if (battle.CurrentTick > 0 && battle.CurrentTick % T(3) == 0)
            {
                foreach (var unit in battle.Units.Where(u => u.CurrentHP > 0 && u.IsOnBoard))
                {
                    int tier = TeamTier(unit.TeamId, SynergyTraits.Invoker);
                    if (tier == 0) continue;
                    int common = tier == 4 ? 6 : 3;
                    int bonus = Tier(unit, SynergyTraits.Invoker) > 0 ? (tier == 4 ? 4 : 3) : 0;
                    Mana(unit, common + bonus, SynergyTraits.Invoker, common);
                }
            }
            AdvanceOrigins();
        }
        private void Mana(UnitCombatState u, float amount, string trait, float? periodicCommon = null)
        {
            if (!u.IsActiveOnBoard) return;
            float before = u.CurrentEnergy;
            float energyGain = u.EffectiveStats.EnergyGain;
            float reduced = amount * energyGain;
            u.SetEnergy(Math.Min(u.Stats.MaxEnergy, before + reduced));
            float gained = u.CurrentEnergy - before;
            if (trait != SynergyTraits.Invoker)
                Record(trait, u, u, "MANA", gained);
            else if (gained > 0)
            {
                string detail = "REFUND";
                if (periodicCommon.HasValue)
                {
                    float commonEnd = Math.Min(u.Stats.MaxEnergy, before + periodicCommon.Value * energyGain);
                    detail = u.CurrentEnergy > commonEnd ? "PERIODIC_BONUS" : "PERIODIC";
                }
                events.Add(new SynergyEvent(trait, u.UnitInstanceId, u.UnitInstanceId, detail, gained,
                    battle.CurrentTick, u.Position));
            }
            RecordVenomManaErosion(u, before, reduced);
        }
        public int SorcererStacks(UnitCombatState unit) => R(unit).Casts;
        public int DuelistStacks(UnitCombatState u)=>R(u).Attacks;
        public long DuelistChaseEnd(UnitCombatState unit) => R(unit).DuelistChaseEnd;
        public long DuelistAttackEnd(UnitCombatState unit) => R(unit).ChaseAttackEnd;
        public int TrackerStacks(UnitCombatState u)=>R(u).LastHit>=0&&battle.CurrentTick-R(u).LastHit<T(3)?R(u).Marks:0;
        public string TrackerTarget(UnitCombatState u)=>TrackerStacks(u)>0?u.UnitInstanceId:null;
        public long TrackerExpiry(UnitCombatState unit) => R(unit).LastHit < 0 ? 0 : R(unit).LastHit + T(3);
        public bool IsGuarded(UnitCombatState u)=>R(u).Guarded;
        public bool AssassinAttackReady(UnitCombatState unit) => R(unit).AssassinAttack;
        internal float AttackBonus(UnitCombatState u)=>u.EffectiveStats.Attack*((R(u).ChaseAttackEnd>battle.CurrentTick?.25f:0)+(R(u).AssassinAttack?.20f:0));
        internal bool SkillCanCrit(UnitCombatState u,DamageRequest req)=>Tier(u,SynergyTraits.Assassin)>0&&!req.IsBasicAttack&&req.Origin==DamageOrigin.Direct&&req.SkillPolicy!=null;
        internal float CriticalBonus(UnitCombatState u)=>Tier(u,SynergyTraits.Assassin)==3?.25f:Tier(u,SynergyTraits.Assassin)>0?.15f:0;
        internal bool HasStatusDamageReduction(UnitCombatState unit)
            => IsGuarded(unit) || R(unit).BruiserSurvivalUntil > battle.CurrentTick ||
                (TeamTier(unit.TeamId, SynergyTraits.Earth) > 0 && InEarthRange(unit));

        internal float IncomingMultiplier(UnitCombatState u,DamageRequest req)
        {
            var r=R(u);float multiplier=1;
            if(r.Guarded)multiplier*=(1-r.GuardReduction)*(r.FirstHit?1:1-r.GuardFirst);
            if(r.BruiserSurvivalUntil>battle.CurrentTick)multiplier*=.85f;
            return multiplier*OriginIncoming(u,req);
        }
        internal float OutgoingMultiplier(UnitCombatState u,UnitCombatState target)
        {int tier=Tier(u,SynergyTraits.Tracker);float value=tier>0&&u.TeamId!=target.TeamId&&TrackerStacks(target)>=2?(tier==4?.25f:tier==3?.18f:.10f):0;return (1+value)*DisruptorVulnerability(target);}
        private float DisruptorVulnerability(UnitCombatState u)=>battle.StatusEffects.Active.Any(e=>e.TargetId==u.UnitInstanceId&&e.Definition.Id=="synergy-disruptor-expose")?1+(TeamTier(u.TeamId==1?2:1,SynergyTraits.Disruptor)==6?.12f:.08f):1;
        internal void OnSkillEffect(UnitCombatState u) { }
        internal void OnSkillCompleted(UnitCombatState u)
        {
            if(u.CurrentHP<=0||!u.IsOnBoard)return;
            var r=R(u);int tier=Tier(u,SynergyTraits.Sorcerer);
            if (tier > 0)
            {
                int capacity = tier == 6 ? 6 : tier == 4 ? 5 : 4;
                if (r.Casts < capacity)
                {
                    r.Casts++;
                    Record(SynergyTraits.Sorcerer, u, u, "AP", r.Casts);
                }
                Buff("synergy-sorcerer-stack", u, u, CombatStat.SpellPower, r.Casts * (tier == 6 ? 8 : tier == 4 ? 5 : 3));
            }
            if(!r.FirstCast&&Tier(u,SynergyTraits.Invoker)==4)Mana(u,10,SynergyTraits.Invoker);r.FirstCast=true;
            tier=Tier(u,SynergyTraits.Supporter);
            if(tier>0&&battle.CurrentTick>=r.SupportReady)
            {
                var ally=Allies(u).OrderBy(a=>a.CurrentHP/a.Stats.MaxHP).ThenBy(a=>a.CurrentHP).ThenBy(a=>SynergyTraits.Dex(a.DefinitionId)).ThenBy(a=>a.UnitInstanceId,StringComparer.Ordinal).FirstOrDefault();
                if(ally!=null){r.SupportReady=battle.CurrentTick+T(4);Shield(SynergyTraits.Supporter,u,ally,tier==4?140:80,4);if(tier==4&&battle.CurrentTick>=R(ally).ManaReady){R(ally).ManaReady=battle.CurrentTick+T(6);Mana(ally,8,SynergyTraits.Supporter);}}
            }
            UniqueSkillCompleted(u);
            if (u.IsActiveOnBoard) StormCompleted(u);
            if (u.IsActiveOnBoard) VenomReaction(u);
        }
        internal void OnDebuffApplied(StatusEffectDefinition d,UnitCombatState source,UnitCombatState target)
        {
            if (IsPassengerControl(d)) Disembark(target);
        }
        internal void OnHardenReflection(UnitCombatState defender, UnitCombatState attacker, float amount)
        {
            Record("harden",defender,attacker,"REFLECT",amount);
            if (defender.IsAlive && defender.IsOnBoard && (attacker.IsTargetable || attacker.IsSynergyStealthed))
                WeakenOnSkillHit(defender,attacker);
        }

        private void WeakenOnSkillHit(UnitCombatState source, UnitCombatState target)
        {
            int tier=Tier(source,SynergyTraits.Disruptor);
            if(tier==0 || source.TeamId==target.TeamId || !source.IsActiveOnBoard || !target.IsActiveOnBoard ||
               (!target.IsTargetable && !target.IsSynergyStealthed) ||
               R(target).LastWeakenTick==battle.CurrentTick) return;
            R(target).LastWeakenTick=battle.CurrentTick;
            float penalty=tier==6?-.18f:tier==4?-.12f:-.08f;
            Buff("synergy-disruptor-at",source,target,CombatStat.Attack,penalty,3,StatModifierType.Percentage);Buff("synergy-disruptor-ap",source,target,CombatStat.SpellPower,penalty,3,StatModifierType.Percentage);
            if(tier>=4)Buff("synergy-disruptor-expose",source,target,CombatStat.Armor,0,3);
            if(tier==6&&!R(target).Suppressed){R(target).Suppressed=true;Buff("synergy-disruptor-mana",source,target,CombatStat.EnergyGain,-.25f,3,StatModifierType.Percentage);}
            Record(SynergyTraits.Disruptor,source,target,"WEAKEN",-penalty);
        }
        internal void OnDamageResolved(DamageResult result)
        {
            var source=battle.Units.Single(u=>u.UnitInstanceId==result.Request.SourceId);var target=battle.Units.Single(u=>u.UnitInstanceId==result.Request.TargetId);
            if(result.Missed||result.AppliedDamage+result.ShieldAbsorbed<=0)return;
            var r=R(source);var tr=R(target);
            if(result.Request.Origin==DamageOrigin.Direct&&(result.Request.IsBasicAttack||result.Request.SkillPolicy!=null))Contaminate(source,target,true);
            if(!tr.FirstHit && tr.GuardFirst>0)Record(SynergyTraits.Guardian,source,target,"FIRST_HIT",tr.GuardFirst);
            tr.FirstHit=true;tr.Contributors.Add(source.UnitInstanceId);
            if (result.IsCritical && Tier(source, SynergyTraits.Assassin) > 0 &&
                (result.Request.IsBasicAttack || SkillCanCrit(source, result.Request)))
                events.Add(new SynergyEvent(SynergyTraits.Assassin, source.UnitInstanceId, target.UnitInstanceId,
                    "CRITICAL", 0, battle.CurrentTick, target.Position));
            if(result.Request.IsBasicAttack)
            {
                if (r.ChaseAttackEnd > battle.CurrentTick)
                    events.Add(new SynergyEvent(SynergyTraits.Duelist, source.UnitInstanceId, target.UnitInstanceId,
                        "EMPOWERED_HIT", 0, battle.CurrentTick, target.Position));
                r.ChaseAttackEnd = 0;
                if (r.AssassinAttack)
                    events.Add(new SynergyEvent(SynergyTraits.Assassin, source.UnitInstanceId, target.UnitInstanceId,
                        "EMPOWERED_HIT", 0, battle.CurrentTick, target.Position));
                r.AssassinAttack = false;
                int tier = Tier(source, SynergyTraits.Duelist);
                if (tier > 0 && source.CurrentHP > 0 && source.IsOnBoard)
                {
                    if (r.Attacks < 6)
                    {
                        r.Attacks++;
                        Record(SynergyTraits.Duelist, source, source, "HASTE", r.Attacks);
                    }
                    Buff("synergy-duelist", source, source, CombatStat.AttackSpeed,
                        r.Attacks * (tier == 6 ? .08f : tier == 4 ? .06f : .04f), type: StatModifierType.Percentage);
                }
            }
            bool direct=result.Request.Origin==DamageOrigin.Direct;
            if(direct && !result.Request.IsBasicAttack && result.Request.SkillPolicy!=null) WeakenOnSkillHit(source,target);
            if(source.TeamId!=target.TeamId && Tier(source,SynergyTraits.Tracker)>0&&direct&&(result.Request.IsBasicAttack||result.Request.SkillPolicy!=null))
            {
                long cast=result.Request.SkillPolicy?.CastId??-1;
                if(result.Request.IsBasicAttack || r.MarkedCasts.Add(cast+"/"+target.UnitInstanceId))
                    AddTrackerMark(source,target);
            }
            AdvancePassengers();
            OriginDamage(source,target,result);
            if(target.CurrentHP>0&&target.IsOnBoard)
            {
                if(tr.Guarded&&TeamTier(target.TeamId,SynergyTraits.Guardian)==5&&!tr.ShieldUsed&&target.CurrentHP<=target.Stats.MaxHP*.5f){tr.ShieldUsed=true;Shield(SynergyTraits.Guardian,target,target,target.Stats.MaxHP*.12f,5);}
                if(Tier(target,SynergyTraits.Bruiser)==6&&!tr.SurvivalUsed&&target.CurrentHP<=target.Stats.MaxHP*.4f){tr.SurvivalUsed=true;tr.BruiserSurvivalUntil=battle.CurrentTick+T(4);Record(SynergyTraits.Bruiser,target,target,"SURVIVE",.15f);}
            }
            if(result.Killed)Takedown(target);
        }
        private void Takedown(UnitCombatState target)
        {
            StarterTakedown(target);
            foreach(var u in battle.Units.Where(u=>R(target).Contributors.Contains(u.UnitInstanceId)&&u.CurrentHP>0&&u.IsOnBoard).OrderBy(u=>u.UnitInstanceId,StringComparer.Ordinal))
            {
                var r=R(u);var next=Enemies(u).OrderBy(e=>HexCoordinates.Distance(u.Position,e.Position)).ThenBy(e=>e.UnitInstanceId,StringComparer.Ordinal).FirstOrDefault();
                if (Tier(u, SynergyTraits.Duelist) == 6 && battle.CurrentTick >= r.ChaseReady)
                {
                    r.ChaseReady = battle.CurrentTick + T(5);
                    r.DuelistChaseEnd = r.ChaseAttackEnd = battle.CurrentTick + T(2);
                    u.CurrentTargetId = next?.UnitInstanceId;
                    Buff("synergy-chase", u, u, CombatStat.MoveSpeed, .4f, 2, StatModifierType.Percentage);
                }
                if(Tier(u,SynergyTraits.Assassin)==3&&!r.FirstKill){r.FirstKill=true;r.AssassinAttack=true;battle.StatusEffects.Apply(new StatusEffectDefinition("synergy-stealth",1.2f,StatusTargetTeam.Ally,behavior:StatusBehavior.Untargetable),u.UnitInstanceId,u.UnitInstanceId);Record(SynergyTraits.Assassin,u,u,"STEALTH",1.2f);}
            }
            if (TrackerStacks(target)==0) return;
            R(target).Marks=0;
            var tracker=battle.Units.Where(a=>a.TeamId!=target.TeamId && a.IsOnBoard && a.CurrentHP>0 &&
                Tier(a,SynergyTraits.Tracker)==4).OrderBy(a=>a.UnitInstanceId,StringComparer.Ordinal).FirstOrDefault();
            if (tracker==null) return;
            var recipient=Enemies(tracker).Where(a=>a!=target).OrderBy(a=>HexCoordinates.Distance(target.Position,a.Position))
                .ThenBy(a=>a.UnitInstanceId,StringComparer.Ordinal).FirstOrDefault();
            if (recipient==null) return;
            AddTrackerMark(tracker,recipient,target.Position);
        }

        // A team only fights one opposing team. Store one timer and one stack count on the victim.
        private void AddTrackerMark(UnitCombatState source, UnitCombatState target, BoardPosition? departure=null)
        {
            int before=TrackerStacks(target);
            var mark=R(target);
            mark.LastHit=battle.CurrentTick;
            mark.Marks=Math.Min(3,before+1);
            if (departure.HasValue)
                events.Add(new SynergyEvent(SynergyTraits.Tracker,source.UnitInstanceId,target.UnitInstanceId,
                    "TRANSFER",mark.Marks,battle.CurrentTick,departure,target.Position));
            else Record(SynergyTraits.Tracker,source,target,"TRACK",mark.Marks);
            int tier=Tier(source,SynergyTraits.Tracker);
            if(before!=2 || tier<3 || battle.CurrentTick<mark.MarkReady || !target.IsTargetable) return;
            mark.MarkReady=battle.CurrentTick+T(5);
            var cell=target.Position;
            var hit=Deal(source,target,tier==4?110:70,DamageOrigin.Synergy);
            if(hit.HasValue && hit.Value.AppliedDamage+hit.Value.ShieldAbsorbed>0)
                events.Add(new SynergyEvent(SynergyTraits.Tracker,source.UnitInstanceId,target.UnitInstanceId,
                    "COMPLETION",0,battle.CurrentTick,cell));
        }
        private DamageResult? Deal(UnitCombatState source, UnitCombatState target, float amount, DamageOrigin origin = DamageOrigin.Synergy)
        {
            if (target.CurrentHP <= 0 || !target.IsOnBoard) return null;
            return new DamageProcessor().Apply(battle,
                new DamageRequest(source.UnitInstanceId, target.UnitInstanceId, amount, DamageType.Magic, origin: origin, isAreaDamage: true));
        }
    }
}
