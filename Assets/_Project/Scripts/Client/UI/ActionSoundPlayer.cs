using UnityEngine;
namespace PokeChess.Client.UI
{
    public enum ActionSoundKind { Purchase, Placement }
    public sealed partial class ActionSoundPlayer : MonoBehaviour
    {
        private AudioSource source;
        private AudioSource purchaseSource;
        private AudioClip draftChime, draftPing;

        public void PlayDraftChime()
        {
            Initialize();
            if (draftChime == null) draftChime = CreateChime(false);
            purchaseSource.PlayOneShot(draftChime, .65f);
        }

        public void PlayDraftPing()
        {
            Initialize();
            if (draftPing == null) draftPing = CreateChime(true);
            purchaseSource.PlayOneShot(draftPing, .45f);
        }

        private static AudioClip CreateChime(bool ping)
        {
            const int rate = 24000;
            var samples = new float[ping ? rate / 4 : rate / 2];
            for (int i = 0; i < samples.Length; i++)
            {
                float t = i / (float)rate;
                samples[i] = ping ? Note(t, 1175) + .32f * Note(t, 1760)
                    : Note(t, 660) + Note(t - .115f, 990);
            }
            var clip = AudioClip.Create(ping ? "DraftPing" : "DraftTurn", samples.Length, 1, rate, false);
            clip.SetData(samples, 0);
            return clip;

            static float Note(float t, float hz) => t <= 0 ? 0 :
                Mathf.Sin(2 * Mathf.PI * hz * t) * Mathf.Min(1, t * 200) * Mathf.Exp(-16 * t);
        }

        private void OnDestroy()
        {
            foreach(var clip in cues.Values) Destroy(clip);
            if (draftChime != null) Destroy(draftChime);
            if (draftPing != null) Destroy(draftPing);
        }
        private ActionSoundLibrary library;
        private double nextTime;
        public AudioSource Source=>source;
        public AudioSource PurchaseSource=>purchaseSource;
        public int PlaybackCount {get;private set;}
        public ActionSoundKind LastKind {get;private set;}
        public void Initialize()
        {
            if(library==null)library=Resources.Load<ActionSoundLibrary>("ActionSounds");
            if(source!=null)return;
            source=gameObject.AddComponent<AudioSource>();source.playOnAwake=false;source.loop=false;source.spatialBlend=0;
            purchaseSource=gameObject.AddComponent<AudioSource>();purchaseSource.playOnAwake=false;purchaseSource.loop=false;purchaseSource.spatialBlend=0;ApplyVolume(GetComponent<PlacementSandboxView>()?.UiVolume ?? 1f);
        }
        internal void ApplyVolume(float gain)
        {
            if (source != null) source.volume = .26f * gain;
            if (purchaseSource != null) purchaseSource.volume = .25f * gain;
        }
        public bool Play(ActionSoundKind kind)
        {
            Initialize();var clip=kind==ActionSoundKind.Purchase?library?.purchase:library?.placement;
            if(clip==null)return false;
            if(kind==ActionSoundKind.Purchase){
                purchaseSource.PlayOneShot(clip,1.65f);
                LastKind=kind;PlaybackCount++;return true;
            }
            if(Time.unscaledTimeAsDouble<nextTime||source.isPlaying)return false;
            source.clip=clip;source.Play();
            nextTime=Time.unscaledTimeAsDouble+.08;LastKind=kind;PlaybackCount++;return true;
        }
        private void OnDisable(){if(source!=null)source.Stop();if(purchaseSource!=null)purchaseSource.Stop();nextTime=0;}
    }
    public sealed partial class PlacementSandboxView
    {
        private ActionSoundPlayer actionSoundPlayer;
        private void PlayActionSound(ActionSoundKind kind)
        {
            if(Simulation?.Status==PokeChess.Core.Match.SimulationStatus.Running)return;
            if(actionSoundPlayer==null)actionSoundPlayer=gameObject.AddComponent<ActionSoundPlayer>();
            actionSoundPlayer.Play(kind);
        }
    }
}
