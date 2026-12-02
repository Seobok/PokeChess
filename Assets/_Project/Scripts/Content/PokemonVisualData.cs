using UnityEngine;

namespace PokeChess.Content
{
    [CreateAssetMenu(menuName="PokeChess/Content/Pokemon Visual")]
    public sealed class PokemonVisualData : ScriptableObject
    {
        public string AnimationId;
        public string Idle="Idle", Walk="Walk", Attack="Attack", Hurt="Hurt", Skill="Charge";
        // Presentation markers only. Never change the simulation's effect timing.
        public int SkillHitFrame=-1, SkillRepeatFromFrame=-1;
        public int SkillFirstFrame=0, SkillLastFrame=-1;
        public int SkillChargeFromFrame=-1, SkillChargeToFrame=-1;
        public int SkillFireFromFrame=-1, SkillFireToFrame=-1;
        public int[] SkillHitFrames=System.Array.Empty<int>();
        public float SkillPoseLeadSeconds;
        public string RestAnimation="";
        public int RestLoopFromFrame=-1, RestLoopToFrame=-1;
        public Color Tint=Color.white;
    }
}
