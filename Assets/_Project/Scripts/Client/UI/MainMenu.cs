using UnityEngine;
using UnityEngine.UI;

namespace PokeChess.Client.UI
{
    internal static class MainMenu
    {
        internal static void Show(Transform parent, System.Action openRooms)
        {
            var root = new GameObject("MainMenu", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster));
            root.transform.SetParent(parent, false);
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

            Color32 navy = new Color32(14, 24, 44, 255);
            Color32 gold = new Color32(255, 206, 85, 255);
            var bg = root.AddComponent<Image>();
            bg.color = navy;

            Image Block(string name, float x, float y, float width, float height, Color color)
            {
                var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                image.transform.SetParent(root.transform, false);
                image.rectTransform.anchoredPosition = new Vector2(x, y);
                image.rectTransform.sizeDelta = new Vector2(width, height);
                image.color = color;
                image.raycastTarget = false;
                return image;
            }

            void Label(Transform owner, string value, int size, float y, Color color)
            {
                var label = new GameObject("Label", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
                label.transform.SetParent(owner, false);
                label.rectTransform.anchoredPosition = new Vector2(0, y);
                label.rectTransform.sizeDelta = new Vector2(size * 10, size * 2);
                label.font = UiFont.Default;
                label.fontSize = size;
                label.fontStyle = FontStyle.Bold;
                label.alignment = TextAnchor.MiddleCenter;
                label.color = color;
                label.text = value;
                label.raycastTarget = false;

            }

            // Checkerboard fades into the background on both sides.
            for (int side = -1; side <= 1; side += 2)
            for (int col = 0; col < 5; col++)
            for (int row = -4; row <= 4; row++)
            {
                if ((row + col) % 2 != 0) continue;
                float fade = (5 - col) * (5 - Mathf.Abs(row)) / 25f;
                Block("Tile", side * (380 + col * 80), row * 80, 80, 80,
                    new Color(.24f, .65f, .85f, .15f * fade));
            }

            Block("Crown", 0, 151, 96, 32, gold);
            for (int i = -1; i <= 1; i++)
                Block("Point", i * 40, 175, 16, i == 0 ? 48 : 32, gold);
            Block("Base", 0, 123, 96, 8, gold);
            Label(root.transform, "<color=#FFCE55>Poke</color>Chess", 100, 36, Color.white);
            Label(root.transform, "A U T O   B A T T L E R", 18, -46, new Color32(145, 192, 223, 255));

            Block("Shadow", 0, -137, 336, 72, new Color32(170, 100, 32, 255));
            var face = Block("Play", 0, -130, 336, 72, Color.white);
            face.raycastTarget = true;
            var play = face.gameObject.AddComponent<Button>();
            play.targetGraphic = face;
            var colors = play.colors;
            colors.normalColor = gold;
            colors.highlightedColor = colors.selectedColor = new Color32(255, 230, 144, 255);
            colors.pressedColor = new Color32(237, 166, 54, 255);
            play.colors = colors;
            Label(face.transform, "게임시작", 26, 0, navy);
            var exit = Block("Quit game", 0, -288, 336, 56, Color.white);
            exit.raycastTarget = true;
            var quit = exit.gameObject.AddComponent<Button>();
            quit.targetGraphic = exit;
            colors.normalColor = new Color32(41, 60, 86, 255);
            colors.highlightedColor = colors.selectedColor = new Color32(58, 84, 115, 255);
            colors.pressedColor = new Color32(29, 44, 68, 255);
            quit.colors = colors;
            Label(exit.transform, "게임 종료", 22, 0, Color.white);
            quit.onClick.AddListener(QuitGame);

            var settingsFace = Block("Settings", 0, -216, 336, 56, Color.white);
            settingsFace.raycastTarget = true;
            var settings = settingsFace.gameObject.AddComponent<Button>();
            settings.targetGraphic = settingsFace;
            settings.colors = quit.colors;
            Label(settingsFace.transform, "설정", 22, 0, Color.white);
            PlacementSandboxView.AttachMenuSettings(canvas, settings, play, quit);
            play.onClick.AddListener(() =>
            {
                if (!root.activeSelf) return;
                root.SetActive(false);
                Object.Destroy(root);
                openRooms();
            });
        }

        private static void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
