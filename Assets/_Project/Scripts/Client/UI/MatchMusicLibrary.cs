using PokeChess.Core.Match;
using UnityEngine;

namespace PokeChess.Client.UI
{
    public sealed class MatchMusicLibrary : ScriptableObject
    {
        public AudioClip[] playlist;
        public AudioClip title, rooms, wild, draft, victory;
        // Relative trims based on the RMS of the eight source recordings.
        internal float Trim(AudioClip clip)
        {
            if(!clip)return 1;
            if(clip==victory)return 1.95f;
            if(clip==rooms)return 1.38f;
            if(clip==wild)return .66f;
            if(clip==draft)return 1.5f;
            if(playlist!=null && playlist.Length>1 && clip==playlist[1])return .98f;
            return .85f;
        }
        [Range(0, 1)] public float volume = .14f;
    }

    public sealed partial class PlacementSandboxView
    {
        private MatchMusicLibrary music;
        private AudioSource mainMusic, roundMusic, titleMusic;

        private void StartTitleMusic()
        {
            music = Resources.Load<MatchMusicLibrary>("MatchMusic");
            if (!music || !music.title) return;
            titleMusic = CreateMusicSource(true);
            titleMusic.clip = music.title;
            ApplyMusicVolume();
            titleMusic.Play();
        }
        private float mainFade, roundFade;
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
            mainFade = roundFade = 0;
            ApplyMusicVolume();
            mainPaused = false;
            trackIndex = 0;
        }

        private void UpdateMatchMusic()
        {
            var snapshot = IsOnlineMatch ? onlineService?.PublicState : null;
            var phase = IsOnlineMatch ? snapshot?.phase : Match?.Phase;
            if (!canvasRect.gameObject.activeInHierarchy || phase == null ||
                phase == MatchPhase.Waiting || phase == MatchPhase.Starting)
            {
                if (mainMusic != null && (mainMusic.clip != null || roundMusic.clip != null)) StopMatchMusic();
                return;
            }
            if (phase == MatchPhase.Finished) {
                if(mainMusic!=null && (mainMusic.clip!=music?.victory || roundMusic.clip!=null)) StopMatchMusic();
                return;
            }
            if (mainMusic == null)
            {
                music = Resources.Load<MatchMusicLibrary>("MatchMusic");
                mainMusic = CreateMusicSource(false);
                roundMusic = CreateMusicSource(true);
            }
            if (music == null || AudioListener.pause) return;
            if (music.victory != null && mainMusic.clip == music.victory) StopMatchMusic();
            int round = IsOnlineMatch ? snapshot.round : Match.RoundNumber;
            // Keep the regular playlist running through stage 1's three wild rounds.
            bool wild = round > 3 && (IsOnlineMatch || Match.Rules.EnableWildRounds) &&
                WildRoundSystem.IsWildRound(round);
            var special = phase == MatchPhase.SharedDraft ? music.draft : wild ? music.wild : null;
            float step = Time.unscaledDeltaTime * music.volume / .45f;
            if (special != null && roundMusic.clip != special)
            {
                roundMusic.clip = special;
                roundFade = 0;
                roundMusic.Play();
            }
            roundFade = Mathf.MoveTowards(roundFade, special ? music.volume : 0, step);
            if (!special && roundMusic.clip != null && roundFade == 0)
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
            mainFade = Mathf.MoveTowards(mainFade, special ? 0 : music.volume, step);
            ApplyMusicVolume();
            if (special && mainFade == 0 && mainMusic.isPlaying)
            {
                mainMusic.Pause();
                mainPaused = true;
            }
        }
    }
}
