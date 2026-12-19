using System.Collections;
using PokeChess.Core.Match;
using UnityEngine;
using UnityEngine.UI;

namespace PokeChess.Client.UI
{
    public sealed partial class PlacementSandboxView
    {
        private int shownEvolutionRound;
        private Coroutine evolutionReward;
        private RectTransform rewardRoot;
        private Texture2D starSheet;
        private RawImage idleStar;

        private void ClearEvolutionReward()
        {
            if (evolutionReward != null) StopCoroutine(evolutionReward);
            evolutionReward = null;
            if (rewardRoot != null) Destroy(rewardRoot.gameObject);
            if (idleStar != null) Destroy(idleStar.gameObject);
            idleStar = null;
            if (starSheet != null) Destroy(starSheet);
            rewardRoot = null;
            starSheet = null;
        }

        private static bool ShouldShowGrant(int grant, int round, MatchPhase phase, int shown)
            => grant > shown && grant == round && phase == MatchPhase.Preparation;

        private void ObserveEvolutionGrant(int grant, int round, MatchPhase phase)
        {
            if (!Application.isPlaying || !ShouldShowGrant(grant, round, phase, shownEvolutionRound) ||
                !isActiveAndEnabled || CurrentEvolutionPoints <= 0) return;
            bool first = grant == EvolutionPointRules.NextGrantRound(0);
            shownEvolutionRound = grant;
            ClearEvolutionReward();
            evolutionReward = StartCoroutine(ShowEvolutionGrant(first));
        }

        private RectTransform RewardTarget()
        {
            return InventoryWindowVisible ? (RectTransform)inventoryChoices[0].transform
                : (RectTransform)boardObjectButtons[0].transform;
        }

        private IEnumerator ShowEvolutionGrant(bool first)
        {
            yield return null;
            rewardRoot = Rect("EvolutionReward", MatchLayer(MatchUiLayer.Drag), Vector2.zero, Vector2.zero);
            rewardRoot.gameObject.AddComponent<CanvasGroup>().blocksRaycasts = false;
            starSheet = new Texture2D(2,2,TextureFormat.RGBA32,false);
            starSheet.LoadImage(Resources.Load<TextAsset>("InventoryEvolution/EvolutionStar").bytes,true);
            starSheet.filterMode = FilterMode.Point;

            var burst = Rect("Stars",rewardRoot,Vector2.one*288,Vector2.zero).gameObject.AddComponent<RawImage>();
            burst.texture = starSheet;
            var trail = new RawImage[7];
            for (int i=0;i<trail.Length;i++)
            {
                trail[i] = Rect("Trail",rewardRoot,Vector2.one*(50-i*5)*1.5f,Vector2.zero).gameObject.AddComponent<RawImage>();
                trail[i].texture = starSheet;
                trail[i].uvRect = new UnityEngine.Rect(0,.75f,.25f,.25f);
            }
            var stone = Rect("MoonStone",rewardRoot,Vector2.one*78,Vector2.zero).gameObject.AddComponent<Image>();
            stone.sprite = inventoryMoonStone;
            stone.preserveAspect = true;
            var banner = Rect("RewardBanner",rewardRoot,first ? new Vector2(408,88) : new Vector2(288,58),
                new Vector2(0,first ? -63 : -49));
            banner.gameObject.AddComponent<Image>().color = new Color32(33,15,63,224);
            var bannerGroup = banner.gameObject.AddComponent<CanvasGroup>();
            var title = Label("Reward",banner,$"진화포인트 +{EvolutionPointRules.PointsPerGrant} EP",30,new Vector2(280,48),new Vector2(0,first ? 16 : 0));
            title.color = new Color32(243,225,255,255);
            title.gameObject.AddComponent<Outline>().effectColor = new Color32(26,10,53,255);
            var hint = Label("Hint",banner,"진화의 돌을 내 유닛에 드래그해 진화시키세요",19,new Vector2(400,36),new Vector2(0,-20));
            hint.gameObject.AddComponent<Outline>().effectColor = Color.black;
            hint.enabled = first;
            if (actionSoundPlayer == null) actionSoundPlayer = gameObject.AddComponent<ActionSoundPlayer>();
            actionSoundPlayer.PlayDraftChime();
            float launch = first ? 2f : 1f;
            bool landed = false;
            var count = Label("Balance",rewardRoot,"",23,new Vector2(150,40),Vector2.zero);
            var countOutline = count.gameObject.AddComponent<Outline>();
            countOutline.effectColor = new Color32(33,15,63,255);
            countOutline.effectDistance = new Vector2(2,-2);
            for (float time=0;time<launch+3.8f;time+=Time.unscaledDeltaTime)
            {
                var target = RewardTarget();
                Vector2 end = rewardRoot.InverseTransformPoint(target.TransformPoint(target.rect.center));
                float flight = (time-launch)*2;
                float after = time-launch-.5f;
                float fade = 1-Mathf.Clamp01(flight*3);
                bannerGroup.alpha = fade;
                float scale = Mathf.SmoothStep(0,1,time/.25f);
                stone.rectTransform.anchoredPosition = RewardPath(end,flight);
                stone.rectTransform.localScale = Vector3.one*scale*Mathf.Lerp(1,.47f,flight);
                stone.enabled = after<0 || (InventoryWindowVisible && after<.3f);
                if (after>=0 && stone.enabled)
                {
                    var icon = (RectTransform)target.Find("Icon");
                    stone.rectTransform.anchoredPosition = rewardRoot.InverseTransformPoint(icon.TransformPoint(icon.rect.center));
                    stone.rectTransform.sizeDelta = icon.rect.size;
                    stone.rectTransform.localScale = Vector3.one*(1+.35f*Mathf.Sin(Mathf.PI*after/.3f));
                }
                for(int i=0;i<trail.Length;i++)
                {
                    float u = flight-(i+1)*.037f;
                    trail[i].enabled = u>0 && u<1;
                    trail[i].rectTransform.anchoredPosition = RewardPath(end,u);
                }
                if(after>=0 && !landed)
                {
                    landed = true;
                    count.text = CurrentEvolutionPoints + " EP";
                    actionSoundPlayer.PlayDraftPing();
                }
                count.enabled = landed && after < 1;
                if (count.enabled)
                {
                    count.rectTransform.anchoredPosition = end + Vector2.right*(target.rect.width*.5f+42+after*12);
                    count.canvasRenderer.SetAlpha(Mathf.Clamp01((1-after)*3));
                }
                float age = landed ? after : time;
                float cycle = age<1 ? age : Mathf.Repeat(age,1);
                int frame = Mathf.Clamp((int)(cycle*12),0,11);
                burst.uvRect = new UnityEngine.Rect(frame%4*.25f,.75f-frame/4*.25f,.25f,.25f);
                burst.enabled = landed || time<1;
                burst.rectTransform.anchoredPosition = landed ? end : RewardPath(end,0);
                burst.rectTransform.sizeDelta = Vector2.one*(landed ? (age<1 ? 216 : 144) : 288);
                burst.canvasRenderer.SetAlpha(age<1 ? 1 : .48f*Mathf.Clamp01((3.8f-age)*3));
                yield return null;
            }
            // Keep a small twinkle on the inventory icon while EP remains available.
            idleStar = burst;
            burst.raycastTarget = false;
            burst.rectTransform.SetParent(inventoryChoices[0].transform.Find("Icon"),false);
            Destroy(rewardRoot.gameObject);
            rewardRoot = null;
            burst.rectTransform.anchoredPosition = new Vector2(10,10);
            burst.rectTransform.sizeDelta = Vector2.one*34;
            burst.uvRect = new UnityEngine.Rect(0,.75f,.25f,.25f);
            burst.canvasRenderer.SetAlpha(1);
            while (CurrentEvolutionPoints > 0)
            {
                burst.enabled = false;
                yield return new WaitForSecondsRealtime(4);
                if (!InventoryWindowVisible || CurrentEvolutionPoints <= 0) continue;
                burst.enabled = true;
                for (float t=0;t<.55f;t+=Time.unscaledDeltaTime)
                {
                    burst.rectTransform.localScale = Vector3.one*Mathf.Sin(t*Mathf.PI/.55f);
                    yield return null;
                }
            }
            evolutionReward = null;
            ClearEvolutionReward();
        }

        private static Vector2 RewardPath(Vector2 end,float progress)
        {
            float t = Mathf.Clamp01(progress);
            t *= t;
            return Vector2.Lerp(Vector2.up*45,end,t)+Vector2.up*(440*t*(1-t));
        }
    }
}
