using System;
using UnityEngine;
using UnityEngine.UI;

namespace PokeChess.Client.UI
{
    public sealed partial class PlacementSandboxView
    {
        private float masterGain = 1, musicGain = 1, effectsGain = 1, cryGain = 1, battleGain = 1, uiGain = 1;
        private bool muted, muteBackground, unfocused;
        private float MasterVolume => muted || (muteBackground && unfocused) ? 0 : masterGain;
        internal float UiVolume => MasterVolume * effectsGain * uiGain;
        internal float CombatVolume => MasterVolume * effectsGain * battleGain;
        internal float CryVolume => MasterVolume * effectsGain * cryGain;

        private void ApplyMusicVolume()
        {
            if (titleMusic) titleMusic.volume = (music ? music.Trim(titleMusic.clip) : 1f) * music.volume * MasterVolume * musicGain;
            if (mainMusic == null) return;
            mainMusic.volume = (music ? music.Trim(mainMusic.clip) : 1f) * mainFade * MasterVolume * musicGain;
            roundMusic.volume = (music ? music.Trim(roundMusic.clip) : 1f) * roundFade * MasterVolume * musicGain;
        }

        private void ApplySoundSettings()
        {
            ApplyMusicVolume();
            actionSoundPlayer?.ApplyVolume(UiVolume);
            combatAudio?.ApplyVolume(CombatVolume);
            cryPlayer?.ApplyVolume(CryVolume);
        }

        private void BuildAudioTab(RectTransform page)
        {
            HudImage("Subgroup",page,new Vector2(660,122),new Vector2(0,-26),new Color32(238,244,250,255));
            HudImage("Accent",page,new Vector2(4,122),new Vector2(-328,-26),new Color32(149,178,207,255));
            HudImage("Divider",page,new Vector2(660,2),new Vector2(0,-99),new Color32(181,199,216,255));
            SoundSlider(page, "Master", "전체 음량", 148, v => masterGain = v);
            SoundSlider(page, "Music", "배경음악", 104, v => musicGain = v);
            SoundSlider(page, "Effects", "전체 효과음", 60, v => effectsGain = v);
            SoundSlider(page, "Cry", "울음소리", 13, v => cryGain = v);
            SoundSlider(page, "Combat", "전투 효과음", -26, v => battleGain = v);
            SoundSlider(page, "UI", "조작 및 알림음", -65, v => uiGain = v);
            SettingToggle(page, "Mute", "전체 음소거", -130, false, v => muted = v);
            SettingToggle(page, "Background", "다른 창 사용 중 음소거", -130, false, v => muteBackground = v);
            ApplySoundSettings();
        }

        private void SoundSlider(Transform page, string id, string title, float y, Action<float> setGain)
        {
            string key = "PokeChess.Audio." + id;
            string icon = id=="Master" ? "Audio" : id=="Music" ? "Music" : id=="Effects" ? "Effects" : null;
            if (icon!=null)
                SettingsImage(page,icon,new Vector2(-319,y),new Vector2(22,22)).color = new Color32(31,99,154,255);
            else HudImage("Bullet",page,new Vector2(8,8),new Vector2(-286,y),new Color32(113,148,183,255));
            SettingLabel(page,title,y,icon==null ? -266 : -296).fontSize = icon==null ? 16 : 17;
            var percent = Label(id + "Value", page, "", 17, new Vector2(70, 34), new Vector2(295, y));
            percent.color = settingsInk;
            percent.fontStyle = FontStyle.Bold;
            percent.alignment = TextAnchor.MiddleRight;
            var hit = HudImage(id, page, new Vector2(350, 36), new Vector2(74, y), Color.clear);
            hit.raycastTarget = true;
            var track = SettingsImage(hit.transform,"Track",Vector2.zero,new Vector2(336,16)).rectTransform;
            var fill = SettingsImage(track,"Fill",Vector2.zero,Vector2.zero);
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillOrigin = 0;
            var handle = SettingsImage(track,"Thumb",Vector2.zero,new Vector2(16,10));
            var slider = hit.gameObject.AddComponent<Slider>();
            slider.maxValue = 100;
            slider.wholeNumbers = true;
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            slider.value = PlayerPrefs.GetInt(key, 100);
            void Display(float value)
            {
                percent.text = $"{value:0}%";
                setGain(value / 100f);
            }
            Display(slider.value);
            slider.onValueChanged.AddListener(value =>
            {
                Display(value);
                PlayerPrefs.SetInt(key, (int)value);
                ApplySoundSettings();
            });
            resetSettings[0] += () => slider.value = 100;
        }
    }
}
