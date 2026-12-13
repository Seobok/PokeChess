using PokeChess.Core.Match;
using UnityEngine;

namespace PokeChess.Client.UI
{
    public sealed class MatchMusicLibrary : ScriptableObject
    {
        public AudioClip[] playlist;
        public AudioClip wild, draft;
        [Range(0, 1)] public float volume = .14f;
    }

    public sealed partial class PlacementSandboxView
    {
        private MatchMusicLibrary music;
        private AudioSource mainMusic, roundMusic;
        private int trackIndex;
        private bool mainPaused;

        private AudioSource CreateMusicSource(bool loop)
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0;
            source.loop = loop;
            source.volume = 0;
            return source;
        }

        private void StopMatchMusic()
        {
            if (mainMusic == null) return;
            mainMusic.Stop();
            roundMusic.Stop();
            mainMusic.clip = roundMusic.clip = null;
            mainMusic.volume = roundMusic.volume = 0;
            mainPaused = false;
            trackIndex = 0;
        }

        private void UpdateMatchMusic()
        {
            var snapshot = IsOnlineMatch ? onlineService?.PublicState : null;
            var phase = IsOnlineMatch ? snapshot?.phase : Match?.Phase;
            if (!canvasRect.gameObject.activeInHierarchy || phase == null ||
                phase == MatchPhase.Waiting || phase == MatchPhase.Starting || phase == MatchPhase.Finished)
            {
                if (mainMusic != null && (mainMusic.clip != null || roundMusic.clip != null)) StopMatchMusic();
                return;
            }
            if (mainMusic == null)
            {
                music = Resources.Load<MatchMusicLibrary>("MatchMusic");
                mainMusic = CreateMusicSource(false);
                roundMusic = CreateMusicSource(true);
            }
            if (music == null || AudioListener.pause) return;
            int round = IsOnlineMatch ? snapshot.round : Match.RoundNumber;
            // Keep the regular playlist running through stage 1's three wild rounds.
            bool wild = round > 3 && (IsOnlineMatch || Match.Rules.EnableWildRounds) &&
                WildRoundSystem.IsWildRound(round);
            var special = phase == MatchPhase.SharedDraft ? music.draft : wild ? music.wild : null;
            float step = Time.unscaledDeltaTime * music.volume / .45f;
            if (special != null && roundMusic.clip != special)
            {
                roundMusic.clip = special;
                roundMusic.volume = 0;
                roundMusic.Play();
            }
            roundMusic.volume = Mathf.MoveTowards(roundMusic.volume, special ? music.volume : 0, step);
            if (!special && roundMusic.clip != null && roundMusic.volume == 0)
            {
                roundMusic.Stop();
                roundMusic.clip = null;
            }

            if (!special && mainPaused)
            {
                mainMusic.UnPause();
                mainPaused = false;
            }
            if (!special && !mainMusic.isPlaying && music.playlist.Length > 0)
            {
                mainMusic.clip = music.playlist[trackIndex];
                trackIndex = (trackIndex + 1) % music.playlist.Length;
                mainMusic.Play();
            }
            mainMusic.volume = Mathf.MoveTowards(mainMusic.volume, special ? 0 : music.volume, step);
            if (special && mainMusic.volume == 0 && mainMusic.isPlaying)
            {
                mainMusic.Pause();
                mainPaused = true;
            }
        }
    }
}
