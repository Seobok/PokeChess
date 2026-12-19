using UnityEngine;

namespace PokeChess.Client.UI
{
    // The room list and waiting lobby share the same panel.
    public sealed class RoomMusic : MonoBehaviour
    {
        private AudioSource source;
        private float baseVolume;

        private void Awake()
        {
            var music = Resources.Load<MatchMusicLibrary>("MatchMusic");
            if (!music || !music.rooms) return;
            baseVolume = music.volume * music.Trim(music.rooms);
            source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.clip = music.rooms;
        }

        private void OnEnable()
        {
            if (!source) return;
            ApplyVolume(Application.isFocused);
            source.Play();
        }

        private void OnDisable()
        {
            if (source) source.Stop();
        }

        private void OnApplicationFocus(bool focused)
        {
            if (source) ApplyVolume(focused);
        }

        private void ApplyVolume(bool focused)
        {
            bool muted = PlayerPrefs.GetInt("PokeChess.Settings.Mute") == 1 ||
                (!focused && PlayerPrefs.GetInt("PokeChess.Settings.Background") == 1);
            source.volume = muted ? 0 : baseVolume *
                (PlayerPrefs.GetInt("PokeChess.Audio.Master", 100) / 100f) *
                (PlayerPrefs.GetInt("PokeChess.Audio.Music", 100) / 100f);
        }
    }
}
