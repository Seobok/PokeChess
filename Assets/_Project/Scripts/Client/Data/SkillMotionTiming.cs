using System;
using System.Collections.Generic;
using System.Linq;
using PokeChess.Content;
using PokeChess.Core.Battle;

namespace PokeChess.Client.Data
{
    // Shares the Core step offsets and rounding. No independent clock or gameplay mutations.
    public static class SkillMotionTiming
    {
        public static double Sample(PokemonSpriteAnimation animation,PokemonVisualData visual,SkillDefinition skill,
            double tick,long start,long effect,long end,int rate)
        {
            int first=Math.Max(0,Math.Min(animation.FrameCount-1,visual.SkillFirstFrame));
            int last=visual.SkillLastFrame<0?animation.FrameCount-1:Math.Max(first,Math.Min(animation.FrameCount-1,visual.SkillLastFrame));
            double from=animation.FrameTime(first),to=animation.FrameTime(last+1)-.00000001;
            double elapsed=(tick-start)/rate;
            if(visual.SkillChargeFromFrame>=0&&tick<effect)
                return animation.LoopRangeTime(elapsed,visual.SkillChargeFromFrame,visual.SkillChargeToFrame);
            if(visual.SkillFireFromFrame>=0&&tick>=effect) {
                int fireLast=visual.SkillFireToFrame<0?last:visual.SkillFireToFrame;
                return Interpolate(animation.FrameTime(visual.SkillFireFromFrame),animation.FrameTime(fireLast+1)-.00000001,tick,effect,end);
            }
            int hit=visual.SkillHitFrame>=0?visual.SkillHitFrame:animation.HitFrame;
            double hitTime=hit>=0?animation.FrameTime(hit):(from+to)*.5;
            double poseEffect=Math.Max(start,effect-Math.Max(0,visual.SkillPoseLeadSeconds)*rate);
            double Single()=>tick<poseEffect?Interpolate(from,hitTime,tick,start,poseEffect):Interpolate(hitTime,to,tick,poseEffect,end);
            if((visual.SkillRepeatFromFrame<0&&visual.SkillHitFrames.Length<2)||skill==null)return Single();
            var times=EffectTicks(skill,start,effect,rate);
            if(times.Length==0)return Single();
            if(visual.SkillHitFrames.Length>1) {
                int count=Math.Min(times.Length,visual.SkillHitFrames.Length);
                if(tick<times[0])return Interpolate(from,animation.FrameTime(visual.SkillHitFrames[0]),tick,start,times[0]);
                int marker=Math.Min(count-1,Array.FindLastIndex(times,t=>t<=tick+.000001));
                double pose=animation.FrameTime(visual.SkillHitFrames[marker]);
                return marker==count-1?Interpolate(pose,to,tick,times[marker],end):
                    Interpolate(pose,animation.FrameTime(visual.SkillHitFrames[marker+1]),tick,times[marker],times[marker+1]);
            }
            if(times.Length<2||tick<times[0])return Single();
            double rangeStart=animation.FrameTime(visual.SkillRepeatFromFrame);
            int index=Array.FindLastIndex(times,t=>t<=tick+.000001);
            if(index==times.Length-1)return Interpolate(hitTime,to,tick,times[index],end);
            double length=animation.FrameTime(last+1)-rangeStart;
            double phase=(tick-times[index])/(times[index+1]-times[index]);
            return rangeStart+((hitTime-rangeStart+phase*length)%Math.Max(.000001,length));
        }
        private static double Interpolate(double from,double to,double tick,double start,double end)
            =>from+Math.Max(0,Math.Min(1,(tick-start)/Math.Max(1,end-start)))*(to-from);
        public static long[] EffectTicks(SkillDefinition skill,long start,long effect,int rate)
        {
            long pause=effect-start-BattleSimulation.ToTicks(skill.CastTime,rate,false);
            var launches=new List<long>();
            foreach(var step in skill.Steps.Where(s=>s.Lifetime==SkillStepLifetime.Cast&&
                s.Effects.Any(e=>e.Type==SkillEffectType.Damage||e.Type==SkillEffectType.ProjectileDamage||e.Type==SkillEffectType.PathProjectileDamage)))
                for(int i=0;i<step.Count;i++)launches.Add(start+pause+
                    BattleSimulation.ToTicks((double)skill.CastTime+step.Delay,rate,false)+
                    BattleSimulation.ToTicks((double)step.Interval*i,rate,false));
            return launches.Distinct().OrderBy(t=>t).ToArray();
        }
    }
}
