using System;
using System.Collections.Generic;
using System.Linq;
using PokeChess.Core.Battle;

namespace PokeChess.Core.Match
{
    [Serializable] public sealed class CombatUnitView
    {
        public float damageDealt, damageTaken;
        public BattleDamageBreakdown damageDealtTypes, damageTakenTypes;
        public string id,definitionId,owner,target;public int team,rank,column,row,moveColumn,moveRow,duelistStacks,trackerStacks;
        public bool assassinReady;
        public int sorcererTier, sorcererStacks;
        public int trackerTier;
        public long trackerExpiryTick;
        public string trackerTarget,passengerSpecies; public bool guarded,isSynergySummon,contaminated; public int natureTier,stormEnergy,venomResearch,venomSamples;
        public long contaminationEndTick; public bool venomErosion;
        public BruiserHealthBonus bruiserHealth;
        public long bruiserSurvivalEndTick;
        public int duelistTier;
        public long duelistChaseEndTick, duelistAttackEndTick;
        public int stormTier; public float stormCircuitBonus;
        public float hp,maxHP,energy,maxEnergy,shield;public bool onBoard;public CombatActionState action;
        public string[] items,synergyIds;
        public string skillId;
        public long castId;
        public bool untargetable,isBoss;
        public float accuracy,evasion,critChance,attackSpeed;public int attackRange,bountyStacks;
        public string[] otherStatusIcons;
        public CombatStatusView[] statusDetails;public CombatShieldView[] shields;
        public long startTick,effectTick,endTick;public string[] statuses;
    }
    [Serializable] public sealed class CombatStatusView
    {
        public string[] iconKeys;public long id,startTick,endTick,nextTick;public string definition,source;public int behavior,crowdControl,stacks,pulses,polarity;}
    [Serializable] public sealed class CombatShieldView
    {public long id,endTick;public string source,group;public float remaining;}
    [Serializable] public sealed class CombatProjectileView
    {
        public long id,spawnTick,arrivalTick;public string source,target;public int column,row,targetColumn,targetRow;
        public string skillId;public long castId;public int stepIndex,iteration;
    }
    [Serializable] public sealed class CombatEventView
    {
        public DamageOrigin origin;
        public long sequence,tick;public string kind,source,target,detail;public float shieldAbsorbed,value,hpAfter,shieldAfter;
        public long castId,effectId;public int stepIndex,iteration,effectIndex;
        public CombatCellView synergyCell,synergyDestination,itemRewardCell;
        public CombatAreaView area;public CombatMovementView movement;
        public CombatProjectileView projectile;public bool conditionMatched,isBasicAttack;
    }
    [Serializable] public sealed class CombatIndependentSkillView
    {
        public long id,castId,nextTick,lastTick;public string skillId,casterId;
        public int stepIndex,nextIteration,column,row,centerColumn,centerRow;public bool hasCenter;
        public CombatAreaView[] areas;
    }
    [Serializable] public sealed class CombatCellView {public int column,row;}
    [Serializable] public sealed class CombatAreaView
    {public int effectIndex,shape;public CombatCellView origin,center,aim;public CombatCellView[] cells;}
    [Serializable] public sealed class CombatMovementView
    {public long id,castId,startTick,departureTick,endTick;public string source,unit;public int kind,stepIndex,iteration;public CombatCellView[] path;}
    [Serializable] public sealed class CombatPathProjectileView
    {public long id,castId,spawnTick,nextTick,previousTick;public string source,skill;public int stepIndex,iteration,nextIndex,outgoingCount,column,row;public CombatCellView[] path;}
    [Serializable] public sealed class CombatFrame
    {
        public CombatFrame ForTransmission(long nextSequence,CombatEventView[] combinedEvents){var copy=(CombatFrame)MemberwiseClone();copy.sequence=nextSequence;copy.events=combinedEvents;return copy;}
        public string matchId,battleId,one,two;public int round,tickRate=30;public long sequence,tick;
        public bool shadow,wild,complete,baseline;public string result,reason;public long overtimeTick,timeLimitTick;
        public CombatCellView[] synergyFire,synergyRocksOne,synergyRocksTwo;
        public CombatUnitView[] units;public CombatProjectileView[] projectiles;public CombatEventView[] events;
        public CombatIndependentSkillView[] independentSkills;
        public CombatMovementView[] movements;public CombatPathProjectileView[] pathProjectiles;
        public CombatGroundView[] grounds;public CombatChainView[] chains;
    }
    [Serializable] public sealed class CombatGroundView {public long id,startTick,endTick;public string source,status;public int column,row,radius;}
    [Serializable] public sealed class CombatChainView {public long id,nextTick;public string source,skill;public int column,row;public string[] visited;}
    [Serializable] public sealed class CombatBatch {public int protocol=1;public CombatFrame[] frames;}

    // Owns the authoritative clock, not a client replay simulation.
    public sealed class OnlineCombatRuntime : IRoundFlowRuntime
    {
        private readonly LocalRoundCoordinator rounds;
        private readonly HostCommandProcessor commands;
        private readonly Dictionary<LocalPairBattle,long> sequences=new Dictionary<LocalPairBattle,long>();
        private readonly Dictionary<LocalPairBattle,long> eventSequences=new Dictionary<LocalPairBattle,long>();
        private readonly Dictionary<LocalPairBattle,long> lastTicks=new Dictionary<LocalPairBattle,long>();
        private readonly HashSet<LocalPairBattle> ended=new HashSet<LocalPairBattle>();
        private readonly Dictionary<LocalPairBattle,CombatFrame> previousFrames=new Dictionary<LocalPairBattle,CombatFrame>();
        public event Action<CombatFrame> FrameProduced;
        public RoundFlowController Clock {get;}
        public MatchState Match=>rounds.Match;
        public bool PreparationReady=>rounds.PreparationReady;
        public bool NextPreparationPending=>rounds.NextPreparationPending;
        public bool IsSettled=>rounds.IsSettled;
        public bool ResultReady=>rounds.ResultReady;
        public int TickRate=>rounds.TickRate;
        public OnlineCombatRuntime(LocalRoundCoordinator rounds,HostCommandProcessor commands,RoundFlowRules rules=null)
        {this.rounds=rounds;this.commands=commands;Clock=new RoundFlowController(this,rules);}
        public void Advance(double seconds)
        {
            var phase = Match.Phase;
            int draftRevision = Match.Draft?.Revision ?? 0;
            long placements = Match.Draft == null ? 0 : Match.Players.Sum(player => player.PlacementRevision);
            Clock.AdvanceTime(seconds);
            if (phase == Match.Phase && Match.Draft != null &&
                (draftRevision != Match.Draft.Revision || placements != Match.Players.Sum(player => player.PlacementRevision)))
                commands.NotifyHostStateChanged();
            CaptureCommandEffects();
            Clock.RefreshState();
        }
        public bool StartCombat(int round)
        {
            if(!rounds.StartCombat(round))return false;
            sequences.Clear();eventSequences.Clear();lastTicks.Clear();ended.Clear();previousFrames.Clear();
            foreach(var pair in rounds.Battles)Capture(pair,true);
            commands.NotifyHostStateChanged();return true;
        }
        public void Step()
        {
            var phase = Match.Phase;
            bool wild = rounds.IsWildRound;
            long itemRevisionBefore = wild ? Match.Players.Sum(player => player.ItemRevision) : 0;
            rounds.Step();
            foreach (var pair in rounds.Battles) Capture(pair, false);
            if (phase != Match.Phase || wild && Match.Players.Sum(player => player.ItemRevision) != itemRevisionBefore)
                commands.NotifyHostStateChanged();
        }
        public void SettleResult(){rounds.SettleResult();commands.NotifyHostStateChanged();}
        public bool NextRound(int round){if(!rounds.NextRound(round))return false;commands.NotifyHostStateChanged();return true;}
        public void CaptureCommandEffects(){foreach(var pair in rounds.Battles)if(sequences.ContainsKey(pair)&&pair.IsComplete&&!ended.Contains(pair))Capture(pair,false);}
        private static CombatCellView Cell(PokeChess.Core.Pokemon.BoardPosition p)=>new CombatCellView{column=p.Column,row=p.Row};
        private static CombatAreaView Area(SkillAreaGeometry a)=>new CombatAreaView{effectIndex=a.EffectIndex,shape=(int)a.Shape,
            origin=Cell(a.Origin),center=Cell(a.Center),aim=Cell(a.Aim),cells=a.Cells.Select(Cell).ToArray()};
        public static CombatProjectileView Projectile(ProjectileState p)=>new CombatProjectileView{id=p.Id,source=p.SourceId,target=p.TargetId,
            spawnTick=p.SpawnTick,arrivalTick=p.ArrivalTick,column=p.LaunchPosition.Column,row=p.LaunchPosition.Row,
            targetColumn=p.TargetPositionAtLaunch.Column,targetRow=p.TargetPositionAtLaunch.Row,skillId=p.SkillId,castId=p.CastId,stepIndex=p.StepIndex,iteration=p.Iteration};
        public static CombatPathProjectileView PathProjectile(PathProjectileState p)=>new CombatPathProjectileView{id=p.Id,castId=p.CastId,source=p.SourceId,skill=p.SkillId,
            stepIndex=p.StepIndex,iteration=p.Iteration,spawnTick=p.SpawnTick,nextTick=p.NextTick,previousTick=p.PreviousTick,column=p.LaunchPosition.Column,row=p.LaunchPosition.Row,
            nextIndex=p.NextIndex,outgoingCount=p.OutgoingCount,path=p.Path.Select(Cell).ToArray()};
        private static CombatMovementView Movement(CombatMovementSnapshot m)=>new CombatMovementView{id=m.Id,castId=m.CastId,stepIndex=m.StepIndex,iteration=m.Iteration,source=m.SourceId,unit=m.UnitId,
            kind=(int)m.Kind,startTick=m.StartTick,departureTick=m.DepartureTick,endTick=m.EndTick,path=m.Path.Select(Cell).ToArray()};
        private void Capture(LocalPairBattle pair,bool baseline)
        {
            var battle=pair.Battle;long tick=battle?.CurrentTick??0;
            if(!baseline&&ended.Contains(pair))return;
            if(!baseline&&lastTicks.TryGetValue(pair,out var previous)&&previous==tick&&!pair.IsComplete)return;
            var events=new List<CombatEventView>();
            Action<string,string,string,string,float,float,float> add=(kind,source,target,detail,value,hp,shield)=>{
                eventSequences.TryGetValue(pair,out var sequence);eventSequences[pair]=++sequence;
                events.Add(new CombatEventView{sequence=sequence,tick=tick,kind=kind,source=source,target=target,detail=detail,value=value,hpAfter=hp,shieldAfter=shield});};
            if (battle != null && (baseline || !lastTicks.TryGetValue(pair, out var perkTick) || perkTick != tick))
                foreach (var perk in battle.Tactics.ActivationsThisTick)
                {
                    add("TacticalPerk", perk.SourceId, perk.TargetId, perk.Kind, perk.Value, 0, 0);
                    var entry = events[events.Count - 1];
                    entry.tick = perk.Tick;
                    entry.synergyCell = Cell(perk.Source);
                    entry.synergyDestination = Cell(perk.Target);
                }
            if(baseline) {
                add("BattleStarted",null,null,null,0,0,0);
                if(battle!=null)foreach(var e in battle.Synergies.EventsThisTick)
                {
                    add(e.Cell.HasValue?"SynergyTile":"Synergy",e.SourceId,e.TargetId,e.TraitId+":"+e.Detail,e.Value,0,0);
                    if(e.TraitId==SynergyTraits.Torrent || e.TraitId==SynergyTraits.Nature)events[events.Count-1].tick=e.Tick;
                    if(e.Cell.HasValue)events[events.Count-1].synergyCell=Cell(e.Cell.Value);
                    if(e.Destination.HasValue)events[events.Count-1].synergyDestination=Cell(e.Destination.Value);
                }
            }
            else if(battle!=null&&(!lastTicks.TryGetValue(pair,out var old)||tick!=old||pair.IsComplete && (battle.Synergies.OriginVisualEndTick>tick || battle.Items.EventsThisTick.Any(e=>e.ItemId==ItemCatalog.Moonstone)))){
                foreach(var e in battle.Synergies.EventsThisTick)
                {
                    add(e.Cell.HasValue?"SynergyTile":"Synergy",e.SourceId,e.TargetId,e.TraitId+":"+e.Detail,e.Value,0,0);
                    if(e.TraitId==SynergyTraits.Torrent || e.TraitId==SynergyTraits.Nature)events[events.Count-1].tick=e.Tick;
                    if(e.Cell.HasValue)events[events.Count-1].synergyCell=Cell(e.Cell.Value);
                    if(e.Destination.HasValue)events[events.Count-1].synergyDestination=Cell(e.Destination.Value);
                }
                foreach(var e in battle.Items.EventsThisTick)add("Item",e.SourceId,e.TargetId,e.ItemId,e.Value,0,0);
                foreach(var d in battle.DamageResultsThisTick){add("Damage",d.Request.SourceId,d.Request.TargetId,d.Missed?"Miss":d.IsCritical?"Critical":d.Request.Type.ToString(),d.AppliedDamage,d.RemainingHP,d.RemainingShield);events[events.Count-1].shieldAbsorbed=d.ShieldAbsorbed;events[events.Count-1].origin=d.Request.Origin;events[events.Count-1].isBasicAttack=d.Request.IsBasicAttack;}
                foreach(var award in battle.SkillProcs.GoldAwardsThisTick)add("SkillGoldAwarded",award.Key,award.Key,"bounty",award.Value,0,0);
                foreach(var e in battle.Shields.EventsThisTick){add("Shield"+e.Kind,e.Shield.SourceId,e.Shield.TargetId,e.Shield.Group,e.Shield.Remaining,0,0);events[events.Count-1].effectId=e.Shield.Id;}
                foreach(var e in battle.SkillEventsThisTick){add("Skill"+e.Kind,e.UnitId,e.TargetId,e.SkillId,0,0,0);
                    var v=events[events.Count-1];v.castId=e.CastId;v.stepIndex=e.StepIndex;v.iteration=e.Iteration;}
                foreach(var e in battle.SkillEffectEventsThisTick){add("Effect"+e.Type,e.CasterId,e.TargetId,e.Outcome.ToString(),e.ActualValue,0,0); events[events.Count-1].conditionMatched=e.ConditionMatched;events[events.Count-1].effectIndex=e.EffectIndex;
                    var v=events[events.Count-1];v.castId=e.CastId;v.stepIndex=e.StepIndex;v.iteration=e.Iteration;}
                foreach(var e in battle.SkillTimeline.EventsThisTick){add("IndependentSkill"+e.Kind,e.Effect.CasterId,null,e.Effect.SkillId,0,0,0);
                    var v=events[events.Count-1];v.effectId=e.Effect.Id;v.castId=e.Effect.CastId;v.stepIndex=e.Effect.StepIndex;v.iteration=e.Effect.NextIteration;}
                foreach(var e in battle.SkillAreasThisTick){add("SkillArea",e.CasterId,null,null,0,0,0);
                    var v=events[events.Count-1];v.castId=e.CastId;v.stepIndex=e.StepIndex;v.iteration=e.Iteration;v.area=Area(e.Area);}
                foreach(var e in battle.Movement.EventsThisTick){add("Movement"+e.Kind,e.Movement.SourceId,e.Movement.UnitId,e.Movement.Kind.ToString(),0,0,0);
                    var v=events[events.Count-1];v.movement=Movement(e.Movement);v.castId=e.Movement.CastId;v.stepIndex=e.Movement.StepIndex;v.iteration=e.Movement.Iteration;}
                foreach(var e in battle.PathProjectiles.EventsThisTick){add("PathProjectile"+e.Kind,e.SourceId,e.TargetId,e.Leg.ToString(),0,0,0);
                    var v=events[events.Count-1];v.effectId=e.Id;v.castId=e.CastId;}
                foreach(var e in battle.StatusEffects.EventsThisTick){add("Status"+e.Kind,e.Effect.SourceId,e.Effect.TargetId,e.Effect.Definition.Id,e.Effect.StackCount,0,0);
                    events[events.Count-1].effectId=e.Effect.InstanceId;}
                foreach(var e in battle.Projectiles.EventsThisTick){add("Projectile"+e.Kind,e.Projectile.SourceId,e.Projectile.TargetId,e.Projectile.Id.ToString(),0,0,0);
                    events[events.Count-1].projectile=Projectile(e.Projectile);}
                foreach(var e in battle.LifecycleEventsThisTick)if(e.Kind!=BattleLifecycleEventKind.BattleEnded)add(e.Kind.ToString(),e.UnitId,e.UnitId,e.DeathReason.ToString(),0,0,0);
            }
            if (!baseline)
                foreach (var drop in pair.WildDropsThisStep)
                {
                    add("WildItemDrop", drop.monster, pair.Pairing.PlayerOneId, drop.itemId.Split(':')[2], 0, 0, 0);
                    var reward = events[events.Count - 1];
                    reward.itemRewardCell = Cell(drop.position);
                    reward.iteration = drop.index;
                }
            sequences.TryGetValue(pair,out var frameSequence);sequences[pair]=++frameSequence;lastTicks[pair]=tick;
            var frame=new CombatFrame{matchId=Match.MatchId,battleId=battle?.BattleId??Match.MatchId+"-empty-"+Match.RoundNumber+"-"+pair.Pairing.PlayerOneId,
                round=Match.RoundNumber,sequence=frameSequence,tick=tick,tickRate=TickRate,baseline=baseline,one=pair.Pairing.PlayerOneId,two=pair.Pairing.PlayerTwoId,shadow=pair.IsShadow,wild=pair.IsWild,
                complete=pair.IsComplete,result=pair.Result.ToString(),reason=pair.Reason.ToString(),overtimeTick=battle?.OvertimeStartTick??0,timeLimitTick=battle?.TimeLimitTick??0,events=events.ToArray(),
                synergyFire=battle?.Synergies.FireTiles.Select(p=>new CombatCellView{column=p.Column,row=p.Row}).ToArray()??Array.Empty<CombatCellView>(),synergyRocksOne=battle?.Synergies.RockTiles(1).Select(p=>new CombatCellView{column=p.Column,row=p.Row}).ToArray()??Array.Empty<CombatCellView>(),synergyRocksTwo=battle?.Synergies.RockTiles(2).Select(p=>new CombatCellView{column=p.Column,row=p.Row}).ToArray()??Array.Empty<CombatCellView>(),
                grounds=battle?.WorldEffects.Grounds.Select(g=>new CombatGroundView{id=g.Id,source=g.SourceId,status=g.StatusId,startTick=g.StartTick,endTick=g.EndTick,column=g.Center.Column,row=g.Center.Row,radius=g.Radius}).ToArray()??Array.Empty<CombatGroundView>(),
                chains=battle?.WorldEffects.Chains.Select(c=>new CombatChainView{id=c.Id,source=c.SourceId,skill=c.SkillId,nextTick=c.NextTick,column=c.Center.Column,row=c.Center.Row,visited=c.Visited}).ToArray()??Array.Empty<CombatChainView>(),
                independentSkills=battle?.SkillTimeline.Active.Select(e=>new CombatIndependentSkillView{id=e.Id,castId=e.CastId,
                    skillId=e.SkillId,casterId=e.CasterId,stepIndex=e.StepIndex,nextIteration=e.NextIteration,nextTick=e.NextTick,lastTick=e.LastTick,
                    column=e.Origin.Column,row=e.Origin.Row,hasCenter=e.Center.HasValue,centerColumn=e.Center?.Column??0,centerRow=e.Center?.Row??0,areas=e.Areas.Select(Area).ToArray()}).ToArray()
                    ??Array.Empty<CombatIndependentSkillView>(),
                movements=battle?.Movement.Active.Select(Movement).ToArray()??Array.Empty<CombatMovementView>(),
                pathProjectiles=battle?.PathProjectiles.Active.Select(PathProjectile).ToArray()??Array.Empty<CombatPathProjectileView>(),
                units=battle==null?Array.Empty<CombatUnitView>():battle.Units.Select(u=>{
                    var a=pair.GetActionRuntime(u.UnitInstanceId);var cast=a.SkillCast;var effective=u.EffectiveStats;
                    return new CombatUnitView{damageDealtTypes=battle.DamageDealtTypes(u.UnitInstanceId),damageTakenTypes=battle.DamageTakenTypes(u.UnitInstanceId),damageDealt=battle.DamageDealtBy(u.UnitInstanceId),damageTaken=battle.DamageTakenBy(u.UnitInstanceId),id=u.UnitInstanceId,definitionId=u.DefinitionId,owner=u.OwnerPlayerId,team=u.TeamId,rank=(int)u.Rank,column=u.Position.Column,row=u.Position.Row,
                        hp=u.CurrentHP,maxHP=u.Stats.MaxHP,energy=u.CurrentEnergy,maxEnergy=u.Stats.MaxEnergy,shield=u.CurrentShield,onBoard=u.IsOnBoard,action=u.ActionState,target=cast?.TargetId??u.CurrentTargetId,
                        assassinReady=battle.Synergies.AssassinAttackReady(u),
                        sorcererTier=battle.Synergies.Tier(u,SynergyTraits.Sorcerer),sorcererStacks=battle.Synergies.SorcererStacks(u),
                        trackerTier=battle.Synergies.Tier(u,SynergyTraits.Tracker),trackerExpiryTick=battle.Synergies.TrackerExpiry(u),
                        duelistTier=battle.Synergies.Tier(u,SynergyTraits.Duelist),duelistChaseEndTick=battle.Synergies.DuelistChaseEnd(u),
                        duelistAttackEndTick=battle.Synergies.DuelistAttackEnd(u),
                        bruiserHealth=battle.Synergies.AppliedBruiserHealth(u),bruiserSurvivalEndTick=battle.Synergies.BruiserSurvivalEnd(u),
                        synergyIds=u.TraitIds.ToArray(),duelistStacks=battle.Synergies.DuelistStacks(u),trackerStacks=battle.Synergies.TrackerStacks(u),trackerTarget=battle.Synergies.TrackerTarget(u),passengerSpecies=battle.Synergies.PassengerSpecies(u),guarded=battle.Synergies.IsGuarded(u),isSynergySummon=u.IsSynergySummon,contaminated=battle.Synergies.IsContaminated(u),contaminationEndTick=battle.Synergies.ContaminationEnd(u),venomErosion=battle.Synergies.HasVenomManaErosion(u),natureTier=battle.Synergies.TeamTier(u.TeamId,SynergyTraits.Nature),stormEnergy=battle.Synergies.StormEnergy(u.TeamId),stormTier=battle.Synergies.TeamTier(u.TeamId,SynergyTraits.Storm),stormCircuitBonus=battle.Synergies.StormCircuitBonus(u),venomResearch=battle.Synergies.VenomResearch(u.TeamId),venomSamples=battle.Synergies.VenomSampleCount(u.TeamId),skillId=cast?.Definition.Id,castId=cast?.CastId??0,
                        startTick=cast?.StartTick??a.StartTick,effectTick=cast?.EffectTick??a.EffectTick,endTick=cast?.EndTick??a.EndTick,
                        moveColumn=a.MoveDestination?.Column??u.Position.Column,moveRow=a.MoveDestination?.Row??u.Position.Row,
                        untargetable=u.IsUntargetable,isBoss=u.IsBoss,accuracy=effective.Accuracy,evasion=effective.Evasion,
                        critChance=effective.CritChance,attackSpeed=effective.AttackSpeed,attackRange=battle.StatusEffects.AttackRange(u),bountyStacks=u.BountyStacks,
                        otherStatusIcons=CombatStatusIcons.ForOtherEffects(battle,u).ToArray(),
                        statusDetails=battle.StatusEffects.Active.Where(s=>s.TargetId==u.UnitInstanceId).Select(s=>new CombatStatusView{id=s.InstanceId,
                            definition=s.Definition.Id,iconKeys=CombatStatusIcons.ForStatus(s.Definition).ToArray(),source=s.SourceId,behavior=(int)s.Definition.Behavior,crowdControl=(int)s.Definition.CrowdControl,stacks=s.StackCount, polarity=s.Definition.TargetTeam==StatusTargetTeam.Ally?1:-1,
                            startTick=s.StartTick,endTick=s.ExpireTick,nextTick=s.NextTick,pulses=s.Pulses}).ToArray(),
                        shields=battle.Shields.Active.Where(s=>s.TargetId==u.UnitInstanceId).Select(s=>new CombatShieldView{id=s.Id,source=s.SourceId,
                            group=s.Group,remaining=s.Remaining,endTick=s.ExpireTick}).ToArray(),
                        items=u.ItemInstanceIds.ToArray(),statuses=battle.StatusEffects.Active.Where(s=>s.TargetId==u.UnitInstanceId).Select(s=>s.Definition.Id).ToArray()};}).ToArray(),
                projectiles=battle?.Projectiles.Active.Select(Projectile).ToArray()??Array.Empty<CombatProjectileView>()};
            previousFrames.TryGetValue(pair,out var prior);
            foreach(var unit in frame.units){var old=prior?.units.FirstOrDefault(u=>u.id==unit.id);
                if(old!=null&&(old.action!=unit.action||old.startTick!=unit.startTick))add("ActionChanged",unit.id,unit.target,unit.action.ToString(),0,unit.hp,unit.shield);
                if(old!=null&&(old.column!=unit.column||old.row!=unit.row))add("Moved",unit.id,null,null,0,unit.hp,unit.shield);
                if(old?.hp>0&&unit.hp<=0&&!events.Any(e=>e.kind=="UnitDied"&&e.target==unit.id))add("UnitDied",unit.id,unit.id,"StateChange",0,0,unit.shield);
                if(old!=null&&old.energy!=unit.energy)add("EnergyChanged",unit.id,unit.id,null,unit.energy-old.energy,unit.hp,unit.shield);
            }
            if(pair.IsComplete){ended.Add(pair);add("BattleEnded",null,null,pair.Result.ToString(),0,0,0);}
            frame.events=events.ToArray();previousFrames[pair]=frame;FrameProduced?.Invoke(frame);
        }
    }
    // A bounded presentation timeline. Every frame is also a complete public recovery baseline.
    public sealed class CombatPlayback
    {
        private readonly Queue<CombatFrame> pending=new Queue<CombatFrame>();
        public CombatFrame Current {get;private set;}
        public CombatFrame Latest {get;private set;}
        public double Tick {get;private set;}
        public int ReceivedEvents {get;private set;}
        public int RecoveredGaps {get;private set;}
        public double EndHold {get;private set;}
        public event Action<CombatEventView> EventPlayed;
        public bool IsPlaying=>Latest!=null&&(!Latest.complete||Current?.sequence!=Latest.sequence||EndHold<.35);
        public bool Accept(CombatFrame frame,string matchId,string playerId,int currentRound)
        {
            if(frame==null||frame.matchId!=matchId||frame.round!=currentRound||frame.sequence<1||frame.tickRate!=30||frame.tick<0||frame.units==null||frame.units.Length>56||frame.events==null||frame.projectiles==null||
                frame.one!=playerId&&(frame.shadow||frame.two!=playerId)||frame.units.Any(u=>u==null||string.IsNullOrEmpty(u.definitionId)||u.statuses==null))return false;
            if(Latest!=null&&Latest.round>frame.round)return false;
            if(Latest!=null&&Latest.round==frame.round&&Latest.battleId!=frame.battleId)return false;
            bool recover=false;
            if(Latest!=null&&Latest.battleId==frame.battleId){if(frame.sequence<=Latest.sequence||frame.tick<Latest.tick)return false;if(frame.sequence>Latest.sequence+1){RecoveredGaps++;recover=true;}}
            else {Clear();Tick=Math.Max(0,frame.tick-6);recover=frame.tick>0;}
            if(recover){pending.Clear();Latest=Current=frame;Tick=frame.tick;foreach(var e in frame.events){ReceivedEvents++;EventPlayed?.Invoke(e);}return true;}
            Latest=frame;pending.Enqueue(frame);while(pending.Count>120){Current=pending.Dequeue();Tick=Current.tick;RecoveredGaps++;}
            return true;
        }
        public void Advance(double seconds)
        {
            if(Latest==null)return;
            double target=Math.Max(Tick,Latest.complete?Latest.tick:Math.Max(0,Latest.tick-6));
            if(target-Tick>30)Tick=target-6;
            Tick=Math.Min(target,Tick+Math.Max(0,seconds)*30);
            while(pending.Count>0&&pending.Peek().tick<=Tick){Current=pending.Dequeue();foreach(var e in Current.events){ReceivedEvents++;EventPlayed?.Invoke(e);}}
            if(Latest.complete&&Current?.sequence==Latest.sequence)EndHold+=Math.Max(0,seconds);
        }
        public void Clear(){pending.Clear();Current=Latest=null;Tick=EndHold=0;ReceivedEvents=RecoveredGaps=0;}
    }
}
