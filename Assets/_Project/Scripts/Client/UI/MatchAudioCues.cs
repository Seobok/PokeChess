using System;
using System.Collections.Generic;
using System.Linq;
using PokeChess.Core.Match;
using PokeChess.Core.Battle;
using UnityEngine;

namespace PokeChess.Client.UI
{
    internal enum Cue
    {
        Click, Open, Close, Roll, XP, Lock, Unlock, Collect, Equip, Combine, Return,
        Alert, Tick, Start, Win, Loss, Draw, Wins, Losses, Damage, Out, Final, Activate, Upgrade
    }

    public sealed partial class ActionSoundPlayer
    {
        private readonly Dictionary<Cue,AudioClip> cues = new Dictionary<Cue,AudioClip>();

        internal static void Click(Component button)
        {
            var view = button.GetComponentInParent<PlacementSandboxView>();
            if(view!=null){ view.PlayCue(Cue.Click); return; }
            var root = button.transform.root.gameObject;
            var player = root.GetComponent<ActionSoundPlayer>() ?? root.AddComponent<ActionSoundPlayer>();
            player.Initialize();
            float Gain(string key) => PlayerPrefs.GetInt("PokeChess.Audio."+key,100)/100f;
            player.ApplyVolume(PlayerPrefs.GetInt("PokeChess.Settings.Mute")==1 ? 0 : Gain("Master")*Gain("Effects")*Gain("UI"));
            player.PlayCue(Cue.Click);
        }

        private int lastCueFrame=-1;
        private readonly HashSet<Cue> playedThisFrame=new HashSet<Cue>();
        internal void PlayCue(Cue cue)
        {
            if(lastCueFrame!=Time.frameCount){
                lastCueFrame=Time.frameCount;
                playedThisFrame.Clear();
            }
            if(!playedThisFrame.Add(cue))return;
            if(cue==Cue.Click && playedThisFrame.Count>1)return;
            Initialize();
            if(!cues.TryGetValue(cue,out var clip)) cues[cue]=clip=CreateCue(cue);
            purchaseSource.PlayOneShot(clip,cue==Cue.Click?.30f:cue>=Cue.Start && cue<=Cue.Final?.52f:.68f);
        }

        private static AudioClip CreateCue(Cue cue)
        {
            // Short pitched transients for controls, longer phrases for results.
            int[] notes = cue switch
            {
                Cue.Click => new[]{890}, Cue.Open => new[]{520,780}, Cue.Close => new[]{690,460},
                Cue.Roll => new[]{330,490,392}, Cue.XP => new[]{587,740,880},
                Cue.Lock => new[]{440,220}, Cue.Unlock => new[]{330,660},
                Cue.Collect => new[]{880,1320}, Cue.Equip => new[]{310,930},
                Cue.Combine => new[]{523,659,784,1047}, Cue.Return => new[]{880,660,440},
                Cue.Alert => new[]{1175,1568}, Cue.Tick => new[]{988},
                Cue.Start => new[]{196,294,392}, Cue.Win => new[]{523,659,784},
                Cue.Draw => new[]{440,330,440},
                Cue.Wins => new[]{523,659,784,1047,1319}, Cue.Loss => new[]{392,330,262},
                Cue.Losses => new[]{392,330,262,196}, Cue.Damage => new[]{147,98},
                Cue.Out => new[]{330,294,247,165}, Cue.Final => new[]{392,523,659,523},
                Cue.Activate => new[]{659,988}, Cue.Upgrade => new[]{659,988,1319},
                _ => throw new ArgumentOutOfRangeException(nameof(cue))
            };
            const int rate=24000;
            float step=cue==Cue.Click?.025f:cue>=Cue.Start && cue<=Cue.Final?.13f:.065f;
            int stride=(int)(rate*step);
            var samples=new float[stride*(notes.Length+1)];
            for(int n=0;n<notes.Length;n++)
            for(int i=0;i<2*stride;i++)
            {
                float t=i/(float)rate, phase=2*Mathf.PI*notes[n]*t;
                float envelope=Mathf.Min(1,t*400)*Mathf.Exp(-3*t/step)*Mathf.Min(1,(2*stride-i)/100f);
                samples[n*stride+i]+=envelope*(.66f*Mathf.Sin(phase)+.16f*Mathf.Sin(2*phase));
            }
            var clip=AudioClip.Create(cue.ToString(),samples.Length,1,rate,false);
            clip.SetData(samples,0);
            return clip;
        }
    }

    public sealed partial class PlacementSandboxView
    {
        private bool AudioBlocked => Simulation?.Status==SimulationStatus.Running ||
            (IsOnlineMatch && (onlineService==null || onlineService.IsRecovering || !onlineService.StateSynchronized));

        internal void PlayCue(Cue cue)
        {
            if(AudioBlocked || !isActiveAndEnabled)return;
            if(actionSoundPlayer==null)actionSoundPlayer=gameObject.AddComponent<ActionSoundPlayer>();
            actionSoundPlayer.PlayCue(cue);
        }

        private object countdownMatch,tierMatch;
        private int countdownRound,countdownSecond;
        private void CountdownCue(object match,int round,double remaining)
        {
            if(!Equals(countdownMatch,match)||countdownRound!=round){
                countdownMatch=match;countdownRound=round;countdownSecond=4;
            }
            int second=(int)Math.Ceiling(remaining);
            if(second<=0||second>=countdownSecond)return;
            countdownSecond=second;
            PlayCue(Cue.Tick);
        }

        private readonly Dictionary<string,int> audioTiers=new Dictionary<string,int>();
        private void CheckTierAudio(object match,IReadOnlyList<SynergyCount> counts,bool active)
        {
            if(!active){tierMatch=null;return;}
            bool upgrade=false,activate=false;
            foreach(var count in counts){
                audioTiers.TryGetValue(count.TraitId,out int old);
                if(count.Tier>old){if(old>0)upgrade=true;else activate=true;}
                audioTiers[count.TraitId]=count.Tier;
            }
            if(Equals(tierMatch,match)&&(upgrade||activate))PlayCue(upgrade?Cue.Upgrade:Cue.Activate);
            tierMatch=match;
        }

        private MatchPhase audioPhase;
        private int audioHP,audioResultRound;
        private bool audioOut;
        private readonly HashSet<string> previousGear=new HashSet<string>();
        private readonly HashSet<string> previousBag=new HashSet<string>();

        private void CheckMatchAudio(OwnerMatchState owner,bool muted)
        {
            var pub=IsOnlineMatch?onlineService.PublicState:null;
            var phase=pub?.phase??Match.Phase;
            int hp=owner?.hp??Player.HP;
            bool eliminated=owner?.eliminated??Player.IsEliminated;
            int resultRound=pub?.resultRound??RoundLoop.LastResult?.Round??0;
            if(!muted && !AudioBlocked){
                CheckRoundAudio(owner,pub,phase,hp,eliminated,resultRound);
            }
            audioPhase=phase;
            audioHP=hp;
            audioOut=eliminated;
            audioResultRound=resultRound;
            long revision=owner?.itemRevision??Player.ItemRevision;
            if(!muted && audioItemRevision==revision)return;
            audioItemRevision=revision;
            var bag=owner!=null ? owner.inventory??Array.Empty<string>() : Player.ItemInventory.ToArray();
            var gear=owner!=null ? owner.units.SelectMany(u=>u.items??Array.Empty<string>()).ToArray()
                : Player.Units.SelectMany(u=>u.ItemInstanceIds).ToArray();
            if(!muted && !AudioBlocked){
                bool returned=bag.Any(previousGear.Contains);
                bool added=bag.Concat(gear).Any(id=>!previousBag.Contains(id)&&!previousGear.Contains(id));
                if(returned)PlayCue(Cue.Return);
                if(added)PlayCue(bag.Length+gear.Length<previousBag.Count+previousGear.Count?Cue.Combine:Cue.Collect);
                else if(gear.Any(previousBag.Contains))PlayCue(Cue.Equip);
            }
            previousBag.Clear();previousBag.UnionWith(bag);
            previousGear.Clear();previousGear.UnionWith(gear);
        }

        private long audioItemRevision;

        private void CheckRoundAudio(OwnerMatchState owner, PublicMatchState pub, MatchPhase phase,
            int hp, bool eliminated, int resultRound)
        {
            if(phase==MatchPhase.Combat && audioPhase!=phase && !eliminated)PlayCue(Cue.Start);
            if(hp<audioHP)PlayCue(Cue.Damage);
            if(eliminated&&!audioOut)PlayCue(Cue.Out);
            if(phase==MatchPhase.Finished && audioPhase!=phase){
                bool winner=pub!=null ? pub.winnerPlayerId==owner.playerId : Match.FinalResult?.WinnerPlayerId==Player.PlayerId;
                if(winner && mainMusic!=null && music!=null && music.victory!=null){
                    StopMatchMusic();
                    mainMusic.clip=music.victory;
                    mainFade=music.volume;
                    ApplyMusicVolume();
                    mainMusic.Play();
                }else PlayCue(Cue.Final);
            }else if(resultRound>audioResultRound && !eliminated){
                string outcome=null;
                if(pub!=null)outcome=pub.results?.FirstOrDefault(r=>r.playerId==owner.playerId)?.outcome;
                else if(RoundLoop.LastResult.PlayerResults.TryGetValue(Player.PlayerId,out var result))outcome=result.Outcome.ToString();
                if(outcome=="Draw")PlayCue(Cue.Draw);
                if(outcome=="Win")PlayCue((owner?.winStreak??Player.WinStreak)>1?Cue.Wins:Cue.Win);
                if(outcome=="Loss")PlayCue((owner?.loseStreak??Player.LoseStreak)>1?Cue.Losses:Cue.Loss);
            }
        }
    }
}
