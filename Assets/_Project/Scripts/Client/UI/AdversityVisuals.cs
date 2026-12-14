using System;
using System.Collections.Generic;
using System.Linq;
using PokeChess.Core.Match;
using UnityEngine;
using Image = UnityEngine.UI.Image;
using Text = UnityEngine.UI.Text;
using Button = UnityEngine.UI.Button;

namespace PokeChess.Client.UI
{
    public sealed class AdversityVisuals : ScriptableObject
    {
        public Sprite[] resolveIcon;
        public Sprite[] lossSpark;
        public Sprite[] resolveCollect;
        public Sprite[] cashout;
        public Sprite[] gold;
        public Sprite[] equipment;
        public Sprite[] emblem;
        public Sprite[] choiceReady;
        public Sprite[] choiceConfirm;
        public Sprite[] rewardCollect;
    }

    internal sealed class AdversityHud
    {
        private sealed class Playback
        {
            public Image Image;
            public Sprite[] Frames;
            public Vector2 From, To;
            public double Start, Duration;
        }

        private const double Fps = 12;
        private const double TravelTime = .34;
        private readonly AdversityVisuals art;
        private readonly RectTransform canvas, goldTarget, inventoryTarget, resultTitle;
        private readonly RectTransform choiceTarget;
        private readonly Button[] buttons;
        private readonly Text[] labels = new Text[3];
        private readonly Sprite[][] rewards;
        private readonly List<Playback> playing = new();
        private object match;
        private string player;
        private int settlementRound, choiceSequence;

        public AdversityHud(RectTransform canvas, Font font, RectTransform resultTitle,
            RectTransform goldTarget, RectTransform inventoryTarget, RectTransform choiceTarget, Button[] buttons, RectTransform popup)
        {
            this.canvas = canvas;
            this.resultTitle = resultTitle;
            this.goldTarget = goldTarget;
            this.inventoryTarget = inventoryTarget;
            this.choiceTarget = choiceTarget;
            this.buttons = buttons;
            art = Resources.Load<AdversityVisuals>("AdversityVisuals");
            if (art != null) rewards = new[] { art.gold, art.equipment, art.emblem };
            for (int i = 0; i < buttons.Length; i++)
            {
                var rect = (RectTransform)buttons[i].transform;
                rect.SetParent(popup, false);
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
                rect.sizeDelta = new Vector2(234, 104);
                rect.anchoredPosition = new Vector2((i - 1) * 242, 158);
                foreach (var icon in rect.GetComponentsInChildren<Image>(true))
                    if (icon.transform != rect) icon.enabled = false;
                if (art != null)
                    MakeImage(rect, "RewardIcon" + i, new Vector2(-96, 33), 22).sprite = rewards[i][0];
                var label = labels[i] = buttons[i].GetComponentInChildren<Text>(true);
                label.font = font;
                label.fontSize = 14;
                label.resizeTextForBestFit = true;
                label.resizeTextMinSize = 11;
                label.resizeTextMaxSize = 14;
                label.horizontalOverflow = HorizontalWrapMode.Wrap;
                label.rectTransform.anchorMin = label.rectTransform.anchorMax = new Vector2(.5f, .5f);
                label.alignment = TextAnchor.MiddleCenter;
                label.rectTransform.sizeDelta = new Vector2(216, 98);
                label.rectTransform.anchoredPosition = Vector2.zero;
                buttons[i].gameObject.SetActive(false);
            }
        }

        public void Show(object matchKey, string playerId, int round, MatchPhase phase, bool visible, bool canChoose,
            AdversityReward[] offers,
            AdversitySettlement settlement, AdversityChoice choice)
        {
            bool show = visible && offers?.Length == 3 && phase == MatchPhase.Preparation;
            for (int i = 0; i < buttons.Length; i++)
            {
                buttons[i].gameObject.SetActive(show);
                if (!show) continue;
                buttons[i].interactable = canChoose;
                var offer = offers[i];
                string title = i == 0 ? "골드" : i == 1 ? "장비" : "상징";
                labels[i].text = $"역경 · {title}   {offer.gold}G\n" +
                    string.Join(" · ", offer.items.Select(id => ItemCatalog.Get(id).Name));
            }
            if (art == null) return;
            double now = Time.unscaledTimeAsDouble;
            bool newScope = !Equals(match, matchKey) || player != playerId;
            if (newScope || !visible)
            {
                foreach (var clip in playing) UnityEngine.Object.Destroy(clip.Image.gameObject);
                playing.Clear();
            }
            if (!newScope && visible)
            {
                if (settlement.round > settlementRound && settlement.round == round && phase == MatchPhase.Result)
                    PlaySettlement(settlement, now);
                if (choice.sequence > choiceSequence && phase == MatchPhase.Preparation)
                    PlayChoice(choice.slot, now);
            }
            match = matchKey;
            player = playerId;
            if (newScope || !visible || settlement.round < round || (settlement.round == round && phase == MatchPhase.Result))
                settlementRound = settlement.round;
            if (newScope || !visible || phase == MatchPhase.Preparation)
                choiceSequence = choice.sequence;
            Tick(now);
        }

        private void PlaySettlement(AdversitySettlement settlement, double now)
        {
            Vector2 counter = Point(choiceTarget);
            if (settlement.resolveDelta > 0)
            {
                Vector2 origin = Point(resultTitle) + new Vector2(-155, 0);
                Flash("Loss", art.lossSpark, origin, 64, now);
                const double release = .25;
                Fly("Resolve", art.resolveIcon[0], origin, counter, now + release);
                double resolveArrival = now + release + TravelTime;
                Flash("ResolveCollect", art.resolveCollect, counter, 46, resolveArrival);
                return;
            }

            if (!settlement.choice && settlement.gold == 0) return;
            Flash("Cashout", art.cashout, counter, 92, now);
            double rewardAt = now + .5;
            if (settlement.choice)
                Flash("ChoiceReady", art.choiceReady, Point(choiceTarget), 128, rewardAt);
            else
            {
                if (settlement.gold > 0)
                    Collect(art.gold[0], counter, Point(goldTarget) + new Vector2(-50, 0), rewardAt);
                if (settlement.materials > 0)
                    Collect(art.equipment[0], counter, Point(inventoryTarget), rewardAt + .12);
            }
        }

        private void PlayChoice(int slot, double now)
        {
            Vector2 start = Point((RectTransform)buttons[slot].transform);
            Vector2 end = slot == 0 ? Point(goldTarget) + new Vector2(-50, 0) : Point(inventoryTarget);
            Flash("ChoiceConfirm", art.choiceConfirm, start, 128, now);
            Collect(rewards[slot][0], start, end, now + .26);
        }

        private void Collect(Sprite icon, Vector2 from, Vector2 to, double at)
        {
            Fly("Reward", icon, from, to, at);
            Flash("RewardCollect", art.rewardCollect, to, 54, at + TravelTime);
        }

        private void Fly(string name, Sprite sprite, Vector2 from, Vector2 to, double at)
        {
            var image = MakeImage(canvas, name, from, 26);
            image.sprite = sprite;
            image.enabled = false;
            playing.Add(new Playback { Image = image, From = from, To = to, Start = at, Duration = TravelTime });
        }

        private void Flash(string name, Sprite[] frames, Vector2 at, float size, double start)
        {
            var image = MakeImage(canvas, name, at, size);
            image.enabled = false;
            playing.Add(new Playback { Image = image, Frames = frames, Start = start, Duration = frames.Length / Fps });
        }

        public void Tick(double now)
        {
            if (art == null) return;
            for (int i = playing.Count - 1; i >= 0; i--)
            {
                var clip = playing[i];
                double age = now - clip.Start;
                if (age < 0) continue;
                if (age >= clip.Duration)
                {
                    UnityEngine.Object.Destroy(clip.Image.gameObject);
                    playing.RemoveAt(i);
                    continue;
                }
                clip.Image.enabled = true;
                clip.Image.transform.SetAsLastSibling();
                if (clip.Frames != null)
                    clip.Image.sprite = clip.Frames[(int)(age * Fps)];
                else
                {
                    float progress = (float)(age / clip.Duration);
                    clip.Image.rectTransform.anchoredPosition = Vector2.Lerp(clip.From, clip.To, Mathf.SmoothStep(0, 1, progress))
                        + Vector2.up * (Mathf.Sin(progress * Mathf.PI) * 24);
                }
            }
        }

        private Vector2 Point(RectTransform target) => canvas.InverseTransformPoint(target.position);

        private static Image MakeImage(Transform parent, string name, Vector2 at, float size)
        {
            var image = new GameObject("Adversity_" + name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.transform.SetParent(parent, false);
            image.rectTransform.anchoredPosition = at;
            image.rectTransform.sizeDelta = new Vector2(size, size);
            image.raycastTarget = false;
            image.preserveAspect = true;
            return image;
        }
    }
}
