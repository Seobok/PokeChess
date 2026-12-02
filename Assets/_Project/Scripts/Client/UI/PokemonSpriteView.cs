using System;
using System.Linq;
using UnityEngine;
using PokeChess.Client.Data;
using PokeChess.Core.Battle;
using PokeChess.Core.Pokemon;

namespace PokeChess.Client.UI
{
    // Presentation only: never triggers damage, healing, or simulation state changes.
    public sealed class PokemonSpriteView : MonoBehaviour
    {
        private UnityEngine.UI.Image image;
        private StatusSpriteView statusView;
        private PokemonAnimationLibrary library;
        private SkillCatalog motionSkills;
        private Material hardenMaterial;
        private Material originalMaterial;
        private string pokemon;
        private string animationPokemon;
        private int direction;
        private CombatActionState previousAction;
        private long idleStart, hurtStart=-1000,deathStart=-1;
        private float previousHP=-1;
        private bool skillHidden;
        private float drawnAlpha=1;
        private float skillScale=1;
        private float guardianScale=1;
        private float wildScale=1;
        private string wildScaleInstanceId;
        private float idleHeadPixels, overheadPixelScale=PixelScale*UnitSizeMultiplier;
        internal float StableOverheadHeight => idleHeadPixels * overheadPixelScale * guardianScale * wildScale;
        private Color guardianTint=Color.white;
        public Vector2 SkillLungeOffset {get;private set;}
        private const float PixelScale=1.5f;
        private const float UnitSizeMultiplier=1.5f;
        public string PokemonId=>pokemon;
        public string UnitInstanceId {get;private set;}
        public UnityEngine.UI.Image CharacterImage=>image;
        public bool Visible=>image!=null&&image.enabled&&image.color.a>0;
        public void Initialize(string id,string instanceId=null)
        {
            UnitInstanceId=instanceId;
            SetWildScale(instanceId);
            SetSkillLungeOffset(Vector2.zero);SetSkillScale(1);skillHidden=false;drawnAlpha=1;
            pokemon=id;library=PokemonAnimationLibrary.Load();motionSkills=null;
            animationPokemon=library?.Find(id,"Idle")!=null ? id : (id=="exeggcute"||id=="exeggutor"?"tangela":PokeChess.Content.GameContent.BaseForm(id));
            // Use a fixed envelope of the idle frames rather than the currently drawn action frame.
            var idle = library?.Find(animationPokemon, "Idle");
            idleHeadPixels = 0;
            if (idle != null)
                for (int i = 0; i < idle.Frames.Length; i++)
                {
                    var frame = idle.Frames[i];
                    if (frame == null) continue;
                    float ground = idle.GroundOffsets != null && i < idle.GroundOffsets.Length ? idle.GroundOffsets[i].y : 0;
                    idleHeadPixels = Mathf.Max(idleHeadPixels, ground + frame.bounds.max.y * frame.pixelsPerUnit);
                }
            image=GetComponent<UnityEngine.UI.Image>()??gameObject.AddComponent<UnityEngine.UI.Image>();
            SetHardened(false);
            image.raycastTarget=false;image.color=Color.white;
            statusView=GetComponent<StatusSpriteView>()??gameObject.AddComponent<StatusSpriteView>();statusView.Clear();
            direction=0;previousHP=-1;deathStart=-1;hurtStart=-1000;
        }
        public bool ShowIdle(double seconds)
        {statusView?.Clear();SetSkillLungeOffset(Vector2.zero);SetSkillHidden(false);SetSkillScale(1);SetHardened(false);return Draw("Idle",seconds,true,1);}
        public void ShowCombat(BattleState battle,UnitCombatState unit,UnitActionRuntime action,Vector2 facing,float pixelScale=PixelScale,double? presentationTick=null)
        {
            double tick = presentationTick ?? battle.CurrentTick;
            bool actionFinished = battle.Result != BattleResult.InProgress && tick >= action.EndTick;
            UnitInstanceId=unit.UnitInstanceId;
            SetWildScale(UnitInstanceId);
            SetGuardianForm(unit.IsSynergySummon?battle.Synergies.TeamTier(unit.TeamId,SynergyTraits.Nature):0);
            if(facing.sqrMagnitude>.001f)
                direction=((int)Math.Round(Math.Atan2(facing.x,-facing.y)/(Math.PI/4))+8)%8;
            if(previousHP>=0 && unit.CurrentHP<previousHP && unit.IsAlive)hurtStart=battle.CurrentTick;
            previousHP=unit.CurrentHP;
            double elapsed=(tick-action.StartTick)/(double)battle.TickRate;
            string name=unit.ActionState==CombatActionState.Moving?"Walk":unit.ActionState==CombatActionState.Attacking?
                AttackAnimation():unit.ActionState==CombatActionState.Casting?
                SkillAnimation():"Idle";
            if(unit.ActionState!=previousAction){idleStart=battle.CurrentTick;previousAction=unit.ActionState;}
            double time=elapsed;
            var anim=library==null?null:library.Find(animationPokemon,name);
            if(anim!=null && (unit.ActionState==CombatActionState.Attacking||unit.ActionState==CombatActionState.Casting))
            {
                var cast=unit.ActionState==CombatActionState.Casting?action.SkillCast:null;
                long start=cast?.StartTick??action.StartTick;
                long effect=cast?.EffectTick??action.EffectTick;
                long end=cast?.EndTick??action.EndTick;
                time=anim.ActionTime((tick-start)/(double)battle.TickRate,
                    (effect-start)/(double)battle.TickRate,(end-start)/(double)battle.TickRate);
                if(cast!=null)time=ReviewedSkillTime(anim,cast.Definition,tick,start,effect,end,battle.TickRate);
            }
            if (actionFinished && unit.IsAlive) name = "Idle";
            bool loop=name=="Idle"||name=="Walk";
            if(name=="Idle")time=(tick-(actionFinished ? action.EndTick : idleStart))/(double)battle.TickRate;
            float alpha = unit.IsSynergyStealthed ? AssassinBattleVisuals.StealthAlpha : 1;
            if(!unit.IsAlive)
            {
                if(deathStart<0)deathStart=battle.CurrentTick;
                name="Hurt";time=(tick-deathStart)/(double)battle.TickRate;loop=false;
                alpha=Mathf.Clamp01(1-(float)time/.45f);
            }
            // Hurt never replaces an attack/cast: the synchronized effect pose keeps priority.
            else if(name=="Idle" && tick-hurtStart<battle.TickRate/6d)
            {name="Hurt";time=(tick-hurtStart)/(double)battle.TickRate;loop=false;}
            var rest=unit.IsAlive&&battle.Result==BattleResult.InProgress?battle.StatusEffects.Active.FirstOrDefault(s=>
                s.TargetId==unit.UnitInstanceId&&s.Definition.Behavior==StatusBehavior.RestSleep&&s.StartTick<=tick&&s.ExpireTick>tick):null;
            if(rest!=null&&TryRestPose((tick-rest.StartTick)/battle.TickRate,ref name,ref time))loop=false;
            SetHardened(unit.IsAlive && unit.ActionState!=CombatActionState.Casting &&
                battle.StatusEffects.Active.Any(s=>s.TargetId==unit.UnitInstanceId &&
                    s.StartTick<=tick && s.ExpireTick>tick && IsHarden(s.Definition.Id)));
            DrawScaled(name,time,loop,alpha,pixelScale);
            statusView.Render(battle.StatusEffects.Active.Where(s=>s.TargetId==unit.UnitInstanceId).Select(s=>s.Definition.Behavior),
                tick/(double)battle.TickRate,image,unit.IsAlive&&image.enabled,pixelScale*UnitSizeMultiplier/2.25f,battle.StatusEffects.Active.Where(s=>s.TargetId==unit.UnitInstanceId&&s.StartTick<=tick&&s.ExpireTick>tick).Select(s=>s.Definition.CrowdControl));
        }
        private bool Draw(string name,double seconds,bool loop,float alpha)
            =>DrawScaled(name,seconds,loop,alpha,PixelScale);
        public void ShowPlayback(PokeChess.Core.Match.CombatUnitView unit,double tick,int tickRate,Vector2 facing,float pixelScale=1f,bool battleComplete=false)
        {
            UnitInstanceId=unit.id;
            SetWildScale(UnitInstanceId);
            if(facing.sqrMagnitude>.001f)direction=((int)Math.Round(Math.Atan2(facing.x,-facing.y)/(Math.PI/4))+8)%8;
            SetGuardianForm(unit.isSynergySummon?unit.natureTier:0);
            if(previousHP>=0&&unit.hp<previousHP&&unit.hp>0)hurtStart=(long)tick;previousHP=unit.hp;
            string name=unit.action==CombatActionState.Moving?"Walk":unit.action==CombatActionState.Attacking?
                AttackAnimation():
                unit.action==CombatActionState.Casting?SkillAnimation():"Idle";
            if(previousAction!=unit.action){idleStart=(long)tick;previousAction=unit.action;}
            double seconds=(tick-unit.startTick)/tickRate;var animation=library?.Find(animationPokemon,name);
            if(animation!=null&&(unit.action==CombatActionState.Attacking||unit.action==CombatActionState.Casting))seconds=animation.ActionTime(seconds,(unit.effectTick-unit.startTick)/(double)tickRate,(unit.endTick-unit.startTick)/(double)tickRate);
            if(animation!=null&&unit.action==CombatActionState.Casting)
                seconds=ReviewedSkillTime(animation,null,tick,unit.startTick,unit.effectTick,unit.endTick,tickRate,unit.skillId);
            bool actionFinished = battleComplete && tick >= unit.endTick;
            if (actionFinished && unit.hp > 0) name = "Idle";
            if(name=="Idle")seconds=(tick-(actionFinished ? unit.endTick : idleStart))/tickRate;
            bool stealthed = unit.statusDetails != null
                ? unit.statusDetails.Any(s => s.definition == AssassinBattleVisuals.Stealth && s.startTick <= tick && s.endTick > tick)
                : (unit.statuses ?? Array.Empty<string>()).Contains(AssassinBattleVisuals.Stealth);
            float alpha = stealthed ? AssassinBattleVisuals.StealthAlpha : 1;
            if(unit.hp<=0){if(deathStart<0)deathStart=(long)tick;name="Hurt";seconds=(tick-deathStart)/tickRate;alpha=Mathf.Clamp01(1-(float)seconds/.45f);}
            else if(name=="Idle"&&tick-hurtStart<tickRate/6d){name="Hurt";seconds=(tick-hurtStart)/tickRate;}
            var rest=unit.hp>0&&unit.onBoard&&!battleComplete?unit.statusDetails?.FirstOrDefault(s=>
                s.behavior==(int)StatusBehavior.RestSleep&&s.startTick<=tick&&s.endTick>tick):null;
            if(rest!=null)TryRestPose((tick-rest.startTick)/tickRate,ref name,ref seconds);
            bool hardened=unit.statusDetails!=null
                ?unit.statusDetails.Any(s=>s.startTick<=tick && s.endTick>tick && IsHarden(s.definition))
                :(unit.statuses??Array.Empty<string>()).Any(IsHarden);
            SetHardened(unit.hp>0 && unit.onBoard && unit.action!=CombatActionState.Casting && hardened);
            DrawScaled(name,Math.Max(0,seconds),name=="Idle"||name=="Walk",alpha,pixelScale);
            var behaviors=unit.statusDetails!=null
                ?unit.statusDetails.Where(s=>s.endTick>tick).Select(s=>(StatusBehavior)s.behavior)
                :(unit.statuses??Array.Empty<string>()).Select(id=>PokeChess.Content.GameContent.Roster.Statuses.FirstOrDefault(s=>s.Id==id)?.Behavior??StatusBehavior.None);
            var crowdControls=unit.statusDetails!=null?unit.statusDetails.Where(s=>s.startTick<=tick&&s.endTick>tick).Select(s=>(CrowdControlKind)s.crowdControl):(unit.statuses??Array.Empty<string>()).Select(id=>PokeChess.Content.GameContent.Roster.Statuses.FirstOrDefault(s=>s.Id==id)?.CrowdControl??CrowdControlKind.None); statusView.Render(behaviors,tick/tickRate,image,unit.hp>0&&unit.onBoard&&image.enabled,pixelScale*UnitSizeMultiplier/2.25f,crowdControls);
        }
        private bool DrawScaled(string name,double seconds,bool loop,float alpha,float scale)
        {
            overheadPixelScale = scale * UnitSizeMultiplier;
            scale*=UnitSizeMultiplier*skillScale*guardianScale*wildScale;
            var anim=library==null?null:library.Find(animationPokemon,name);
            if(anim==null){image.enabled=false;return false;}
            int index=(anim.Directions==1?0:direction)*anim.FrameCount+anim.FrameAt(seconds,loop);
            image.enabled=true;image.sprite=anim.Frames[index];
            var tint=PokeChess.Content.GameContent.FindPokemon(pokemon)?.Visual?.Tint ?? Color.white;
            tint*=guardianTint;
            drawnAlpha=alpha;
            image.color=new Color(tint.r,tint.g,tint.b,skillHidden?0:alpha);
            image.rectTransform.sizeDelta=anim.Frames[index].rect.size*scale;
            image.rectTransform.anchoredPosition=anim.GroundOffsets[index]*scale+SkillLungeOffset;
            return true;
        }
        internal void SetGuardianForm(int tier) {
            guardianScale=tier>=10?1.45f:tier>=6?1.15f:1;
            guardianTint=tier>=10?new Color(.75f,1,.55f):tier>=6?new Color(.8f,1,.8f):Color.white;
        }
        private void SetWildScale(string instanceId)
        {
            if(wildScaleInstanceId==instanceId)return;
            wildScaleInstanceId=instanceId;
            wildScale=1;
            if(instanceId==null||!instanceId.StartsWith("wild-",StringComparison.Ordinal))return;
            var parts=instanceId.Split('-');
            if(parts.Length>1&&int.TryParse(parts[1],out int round)&&round>=9)
                wildScale=PokeChess.Core.Match.WildRoundSystem.BossVisualScale(round);
        }
        private string AttackAnimation()
            =>PokeChess.Content.GameContent.FindPokemon(pokemon)?.Visual?.Attack ?? "Attack";
        private string SkillAnimation()
            =>PokeChess.Content.GameContent.FindPokemon(pokemon)?.Visual?.Skill ?? "Charge";
        private double ReviewedSkillTime(PokemonSpriteAnimation animation,SkillDefinition skill,double tick,
            long start,long effect,long end,int rate,string skillId=null)
        {
            var visual=PokeChess.Content.GameContent.FindPokemon(pokemon)?.Visual;
            if(visual==null)
                return animation.ActionTime((tick-start)/rate,(effect-start)/(double)rate,(end-start)/(double)rate);
            if(skill==null&&(visual.SkillRepeatFromFrame>=0||visual.SkillHitFrames.Length>1)) {
                if(motionSkills==null)motionSkills=PokeChess.Content.GameContent.CreateSkills();
                motionSkills.TryGet(skillId??"",out skill);
            }
            return SkillMotionTiming.Sample(animation,visual,skill,tick,start,effect,end,rate);
        }
        private bool TryRestPose(double elapsed,ref string name,ref double seconds)
        {
            var visual=PokeChess.Content.GameContent.FindPokemon(pokemon)?.Visual;
            if(visual==null||string.IsNullOrEmpty(visual.RestAnimation)||visual.RestLoopFromFrame<0||visual.RestLoopToFrame<visual.RestLoopFromFrame)return false;
            var animation=library?.Find(animationPokemon,visual.RestAnimation);if(animation==null)return false;
            name=visual.RestAnimation;seconds=animation.LoopRangeTime(elapsed,visual.RestLoopFromFrame,visual.RestLoopToFrame);return true;
        }
        public void SetSkillLungeOffset(Vector2 value)
        {
            if(image!=null)image.rectTransform.anchoredPosition+=value-SkillLungeOffset;
            SkillLungeOffset=value;
        }
        public void SetSkillScale(float value)
        {
            value=Mathf.Max(.01f,value);if(Mathf.Approximately(skillScale,value))return;
            if(image!=null){float ratio=value/skillScale;image.rectTransform.sizeDelta*=ratio;image.rectTransform.anchoredPosition=(image.rectTransform.anchoredPosition-SkillLungeOffset)*ratio+SkillLungeOffset;}
            skillScale=value;
        }
        public void SetSkillHidden(bool hidden)
        {
            skillHidden=hidden;
            if(image!=null){var color=image.color;color.a=hidden?0:drawnAlpha;image.color=color;}
        }
        // Match the buff, rather than the species: Metronome can also grant Harden.
        private static bool IsHarden(string id)
            =>id!=null && (id.StartsWith("status-metapod-r",StringComparison.Ordinal) ||
                id.StartsWith("status-kakuna-r",StringComparison.Ordinal)) && id.EndsWith("-s0",StringComparison.Ordinal);
        private void SetHardened(bool active)
        {
            if(image==null)return;
            if(active && hardenMaterial==null)
            {
                var shader=Resources.Load<Shader>("HardenSprite");
                if(shader==null)return;
                originalMaterial=image.material;
                hardenMaterial=new Material(shader){hideFlags=HideFlags.HideAndDontSave};
            }
            if(hardenMaterial!=null)image.material=active?hardenMaterial:originalMaterial;
        }
        private void OnDestroy()
        {
            if(hardenMaterial!=null)
            {
                if(Application.isPlaying)Destroy(hardenMaterial);
                else DestroyImmediate(hardenMaterial);
            }
        }
    }
}
