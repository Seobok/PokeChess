using System;
using PokeChess.Core.Match;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;

namespace PokeChess.Client.UI
{
    public sealed partial class PlacementSandboxView
    {
        private static readonly Color settingsInk = new Color32(19, 24, 57, 255);
        private static readonly Color settingsBlue = new Color32(0, 95, 191, 255);
        private readonly Action[] resetSettings = new Action[4];
        private readonly RectTransform[] pages = new RectTransform[4];
        private readonly Button[] tabs = new Button[4];
        private RectTransform settingsPanel, salePanel;
        private int currentTab;
        private bool menuSettingsOnly;
        private Action<bool> setMenuInteractable;

        internal static void AttachMenuSettings(Canvas canvas, Button settings, Button play, Button quit)
        {
            // Configure the settings host before Awake so it never initializes a match.
            var host = new GameObject("MenuSettings");
            host.SetActive(false);
            host.transform.SetParent(canvas.transform, false);
            var view = host.AddComponent<PlacementSandboxView>();
            view.menuSettingsOnly = true;
            view.canvasRect = (RectTransform)canvas.transform;
            view.setMenuInteractable = value => play.interactable = settings.interactable = quit.interactable = value;
            settings.onClick.AddListener(view.OpenSettings);
            host.SetActive(true);
        }
        private const string Pref = "PokeChess.Settings.";

        private RectTransform SettingsOverlay(string id)
        {
            var image = HudImage(id, MatchLayer(MatchUiLayer.Settings), Vector2.zero, Vector2.zero,
                new Color(.02f,.04f,.14f,.6f));
            image.raycastTarget = true;
            var rect = image.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.gameObject.SetActive(false);
            return rect;
        }

        private static Sprite SettingsArt(string name) => Resources.Load<Sprite>("SettingsUI/" + name);

        private Image SettingsImage(Transform parent, string name, Vector2 pos, Vector2 size)
        {
            var image = HudImage(name, parent, size, pos, Color.white);
            image.sprite = SettingsArt(name);
            return image;
        }

        private RectTransform SettingsFrame(Transform parent, Vector2 size, string title)
        {
            bool main = parent == settingsPanel;
            var frame = SettingsImage(parent, main ? "Frame" : "Dialog", Vector2.zero, size).rectTransform;
            var heading = Label("Heading", frame, title, 23, new Vector2(240, 44),
                main ? new Vector2(-172,258) : new Vector2(0,80));
            heading.fontStyle = FontStyle.Bold;
            if (main)
            {
                heading.alignment = TextAnchor.MiddleLeft;
                SettingsImage(frame,"Gear",new Vector2(-321,258),new Vector2(30,30));
                SettingsButton(frame,"Close",new Vector2(327,258),new Vector2(34,32),CloseSettings,"Close");
            }
            else heading.color = settingsInk;
            return frame;
        }

        private Button SettingsButton(Transform parent, string title, Vector2 pos, Vector2 size, Action action, string art="Button")
        {
            var button = ActionButton(title, size, pos, action);
            button.transform.SetParent(parent, false);
            var image = button.image;
            image.sprite = SettingsArt(art);
            image.type = art=="Close" ? Image.Type.Simple : Image.Type.Sliced;
            image.color = Color.white;
            var caption = button.GetComponentInChildren<Text>(true);
            caption.color = settingsInk;
            caption.fontSize = 16;
            caption.fontStyle = FontStyle.Bold;
            if(art=="Close") caption.text="";
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() => EventSystem.current?.SetSelectedGameObject(null));
            return button;
        }

        private Text SettingLabel(Transform page, string title, float y, float x=-330)
        {
            var label = Label("Option",page,title,17,new Vector2(280,34),new Vector2(x+140,y));
            label.alignment = TextAnchor.MiddleLeft;
            label.color = settingsInk;
            label.fontStyle = FontStyle.Bold;
            return label;
        }

        private void SettingToggle(Transform page, string key, string title, float y, bool initial, Action<bool> apply)
        {
            bool audio = page == pages[0];
            bool left = key=="Mute";
            SettingLabel(page,title,y,audio && !left ? 64 : -330).fontSize = audio ? 16 : 17;
            bool value = PlayerPrefs.GetInt(Pref+key,initial ? 1 : 0) == 1;
            Button button = null;
            void Set(bool next, bool save)
            {
                value = next;
                ButtonText(button, value ? "켜짐" : "꺼짐");
                button.image.sprite = SettingsArt(value ? "On" : "Off");
                var text = button.GetComponentInChildren<Text>(true);
                text.rectTransform.anchoredPosition = new Vector2(value ? -13 : 13, 1);
                text.fontSize = 14;
                apply(value);
                if (!save) return;
                PlayerPrefs.SetInt(Pref+key,value ? 1 : 0);
                ApplySoundSettings();
            }
            button = SettingsButton(page,key,new Vector2(left ? -187 : 286,y),new Vector2(88,34),()=>Set(!value,true));
            button.image.type = Image.Type.Simple;
            Set(value,false);
            resetSettings[audio ? 0 : 2] += () => Set(initial,true);
        }

        private Button closeSettingsButton;

        private Button settingsSurrender;
        private RectTransform surrenderDialog;
        private MatchState surrenderMatch;
        private string surrenderOnlineId;

        private bool CanSurrenderFromSettings()
        {
            if (IsOnlineMatch)
                return OnlineInputReady && onlineService.PublicState != null &&
                    (onlineService.PublicState.phase == MatchPhase.Preparation ||
                     onlineService.PublicState.phase.IsBattlePhase());
            return Match != null && RoundLoop != null && Simulation?.Status != SimulationStatus.Running &&
                !Player.IsEliminated && Player.HP > 0 &&
                (Match.Phase == MatchPhase.Preparation || Match.Phase.IsBattlePhase());
        }

        private bool SurrenderStillValid() => CanSurrenderFromSettings() &&
            (IsOnlineMatch ? surrenderOnlineId != null && surrenderOnlineId == onlineMatchId :
                surrenderMatch != null && surrenderMatch == Match);

        private void BuildSurrenderDialog(Transform card)
        {
            var red = new Color32(255, 134, 123, 255);
            settingsSurrender = SettingsButton(card,"항복",new Vector2(152,-254),new Vector2(96,42),()=>{
                if (!CanSurrenderFromSettings()) return;
                CancelKeyCapture();
                surrenderMatch = IsOnlineMatch ? null : Match;
                surrenderOnlineId = IsOnlineMatch ? onlineMatchId : null;
                PlayCue(Cue.Open);
                surrenderDialog.gameObject.SetActive(true);
            });
            settingsSurrender.image.color = red;

            surrenderDialog = SettingsOverlay("ConfirmSurrender");
            var dialog = SettingsFrame(surrenderDialog,new Vector2(444,240),"항복하시겠습니까?");
            var warning = Label("Warning",dialog,"항복하면 이번 경기에서 즉시 탈락합니다.\n이 선택은 되돌릴 수 없습니다.",
                17,new Vector2(400,80),new Vector2(0,8));
            warning.color = settingsInk;
            SettingsButton(dialog,"취소",new Vector2(-92,-72),new Vector2(146,42),
                ()=>{PlayCue(Cue.Close);surrenderDialog.gameObject.SetActive(false);});
            SettingsButton(dialog,"항복하기",new Vector2(92,-72),new Vector2(146,42),()=>{
                if (!surrenderDialog.gameObject.activeInHierarchy || !SurrenderStillValid()) return;
                CloseSettings();
                SurrenderLocalPlayer();
            }).image.color = red;
        }

        private void BuildSettings()
        {
            settingsPanel = SettingsOverlay("Settings");
            var card = SettingsFrame(settingsPanel,new Vector2(736,588),"환경 설정");
            var titles = new[]{"사운드","화면","게임 플레이","단축키"};
            var icons = new[]{"Audio","Screen","Game","Keyboard"};
            for (int i=0;i<tabs.Length;i++)
            {
                int index = i;
                var tab = SettingsButton(card,titles[i],new Vector2((i-1.5f)*171,190),new Vector2(164,44),()=>ShowSettingsTab(index));
                tabs[i] = tab;
                var text = tab.GetComponentInChildren<Text>(true);
                text.rectTransform.anchoredPosition = new Vector2(15,1);
                var icon = SettingsImage(tab.transform,icons[i],new Vector2(-5-text.preferredWidth/2,1),new Vector2(22,22));
                icon.color = settingsInk;
                pages[i] = Rect("Page"+i,card,new Vector2(660,374),new Vector2(0,-32));
            }
            BuildAudioTab(pages[0]);
            BuildDisplayTab(pages[1]);
            BuildGameplayTab(pages[2]);
            BuildKeysTab(pages[3]);
            BuildSurrenderDialog(card);
            SettingsButton(card,"탭 기본값",new Vector2(-274,-254),new Vector2(124,42),()=>{
                CancelKeyCapture();
                resetSettings[currentTab]?.Invoke();
            });
            closeSettingsButton = SettingsButton(card,"닫기",new Vector2(274,-254),new Vector2(124,42),CloseSettings,"Primary");
            if (menuSettingsOnly)
            {
                settingsSurrender.gameObject.SetActive(false);
                return;
            }
            var openSettings = SettingsButton(MatchLayer(MatchUiLayer.Hud),"설정",new Vector2(325,332),new Vector2(40,40),OpenSettings);
            ButtonText(openSettings, "");
            SettingsImage(openSettings.transform, "Gear", Vector2.up, new Vector2(24,24)).color = settingsInk;
        }

        private void OpenSettings()
        {
            if (!menuSettingsOnly) ClearDragState();
            setMenuInteractable?.Invoke(false);
            ShowSettingsTab(currentTab);
            settingsSurrender.interactable = CanSurrenderFromSettings();
            if(!settingsPanel.gameObject.activeSelf)PlayCue(Cue.Open);
            settingsPanel.gameObject.SetActive(true);
        }

        private void ShowSettingsTab(int index)
        {
            CancelKeyCapture();
            currentTab = index;
            for (int i=0;i<pages.Length;i++)
            {
                pages[i].gameObject.SetActive(index==i);
                tabs[i].image.sprite = SettingsArt(i==index ? "Selected" : "Button");
            }
            closeSettingsButton.image.sprite = SettingsArt(index==1 ? "Button" : "Primary");
        }

        private void CloseSettings()
        {
            if (salePanel != null) CancelSale();
            if (surrenderDialog != null) surrenderDialog.gameObject.SetActive(false);
            surrenderMatch = null;
            surrenderOnlineId = null;
            if (settingsPanel == null || !settingsPanel.gameObject.activeSelf) return;
            CancelKeyCapture();
            discardDisplayChanges?.Invoke();
            if(settingsPanel.gameObject.activeSelf)PlayCue(Cue.Close);
            settingsPanel.gameObject.SetActive(false);
            setMenuInteractable?.Invoke(true);
            PlayerPrefs.Save();
        }

        private void UpdateSettingsInput()
        {
            var keyboard = Keyboard.current;
            bool escape = keyboard?.escapeKey.wasPressedThisFrame == true;
            if (salePanel.gameObject.activeSelf)
            {
                if (escape || !SaleStillValid()) CancelSale();
            }
            else if (settingsPanel.gameObject.activeSelf)
            {
                settingsSurrender.interactable = CanSurrenderFromSettings();
                if (surrenderDialog.gameObject.activeSelf)
                {
                    if (escape || !SurrenderStillValid()) {PlayCue(Cue.Close);surrenderDialog.gameObject.SetActive(false);}
                }
                else if (captureKey >= 0) CaptureBinding(keyboard);
                else if (escape) CloseSettings();
            }
            else if (!menuSettingsOnly) UpdateMatchHotkeys();
        }
    }
}
