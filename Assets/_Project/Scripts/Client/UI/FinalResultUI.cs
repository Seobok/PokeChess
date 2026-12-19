using System.Collections.Generic;
using System.Linq;
using PokeChess.Core.Battle;
using PokeChess.Core.Match;
using UnityEngine;
using UnityEngine.UI;

namespace PokeChess.Client.UI
{
    public sealed partial class PlacementSandboxView
    {
        private RectTransform finalRoot, finalBackdrop, finalPresentation;
        private Text finalInfo, myMarker;
        private Image myArrow;
        private FinalStandingsGraphic standingsGraphic;
        private readonly Image[] finalAvatars = new Image[8];
        private Button newMatchButton;
        private readonly Image[] finalRows = new Image[8];
        private readonly Text[,] finalCells = new Text[8,4];
        private string displayedFinalMatch;
        public string FinalResultText => finalInfo.text;
        public Button NewMatchButton => newMatchButton;

        private static void ResultRect(RectTransform rect, float x, float y, float w, float h)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one * .5f;
            rect.anchoredPosition = new Vector2(x,y);
            rect.sizeDelta = new Vector2(w,h);
        }

        private static void ResultLabel(Text label, float x, float y, float width, int size)
        {
            ResultRect(label.rectTransform,x,y,width,size*2);
            label.font = UiFont.Default;
            label.fontStyle = FontStyle.Bold;
            label.supportRichText = false;
            label.fontSize = size;
            label.resizeTextForBestFit = false;
            label.alignment = TextAnchor.MiddleLeft;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.raycastTarget = false;
            label.color = Color.white;
        }

        private void BuildFinalResultUI()
        {
            finalPresentation = UiPrefab.Instantiate("FinalResult", MatchLayer(MatchUiLayer.Modal));
            finalBackdrop = UiPrefab.Get<RectTransform>(finalPresentation, "FinalBackdrop");
            var surface = Rect("StandingsSurface", finalBackdrop, Vector2.zero, Vector2.zero);
            surface.anchorMin = Vector2.zero;
            surface.anchorMax = Vector2.one;
            standingsGraphic = surface.gameObject.AddComponent<FinalStandingsGraphic>();
            standingsGraphic.raycastTarget = false;
            finalRoot = UiPrefab.Get<RectTransform>(finalPresentation, "MatchFinalResult");
            ResultRect(finalRoot,0,0,1200,720);
            finalRoot.GetComponent<Image>().enabled = false;
            finalInfo = UiPrefab.Get<Text>(finalRoot,"FinalStandings");
            finalInfo.gameObject.SetActive(false);
            finalRoot.Find("FinalSummary").gameObject.SetActive(false);
            finalRoot.Find("FinalTitle").gameObject.SetActive(false);
            string[] names = { "순위", "트레이너", "시너지", "최종 조합" };
            int[] left = { 70,149,336,615 };
            for (int c=0;c<4;c++)
            {
                var header = UiPrefab.Get<Text>(finalRoot,"StandingsHeader_"+c);
                ResultLabel(header,left[c]-580,307,120,16);
                header.text = names[c];
            }
            for (int i=0;i<finalRows.Length;i++)
            {
                var row = finalRows[i] = UiPrefab.Get<Image>(finalRoot,"FinalRow_"+i);
                int y = 360 - FinalStandingsGraphic.FirstRow - i*FinalStandingsGraphic.RowHeight;
                ResultRect(row.rectTransform,0,y,1184,FinalStandingsGraphic.RowHeight);
                row.color = Color.clear;
                row.raycastTarget = false;
                row.transform.Find("Standing").gameObject.SetActive(false);
                for (int c=0;c<4;c++)
                {
                    var cell = finalCells[i,c] = UiPrefab.Get<Text>(row.transform,"StandingCell_"+c);
                    cell.text = "";
                    if (c>=2) cell.enabled = false;
                }
                var rank = finalCells[i,0];
                ResultLabel(rank,-551,1,36,19);
                rank.alignment = TextAnchor.MiddleCenter;
                rank.color = i<3 ? FinalStandingsGraphic.Ink : new Color32(67,90,120,255);
                ResultLabel(finalCells[i,1],-391,1,104,18);
                ResultLabel(finalCells[i,2],-190,0,260,15);
                ResultLabel(finalCells[i,3],266,0,614,16);
                finalAvatars[i] = ResultIcon(row.transform,"Avatar",null,-475,1,42);
            }
            myMarker = Label("Self",finalRoot,"나",13,new Vector2(32,26),Vector2.zero);
            ResultLabel(myMarker,-355,0,32,13);
            myMarker.alignment = TextAnchor.MiddleCenter;
            myArrow = ResultIcon(finalRoot,"SelfArrow",LoadSpectatorSprite("SelectionArrow"),-580,0,16);
            newMatchButton = UiPrefab.Bind(finalRoot,"New match",ExitResults);
            ResultRect((RectTransform)newMatchButton.transform,508,-312,178,49);
            newMatchButton.image.sprite = ShopSprite("ActionButton");
            newMatchButton.image.color = Color.white;
            var caption = UiPrefab.Get<Text>(newMatchButton.transform,"Label");
            ResultLabel(caption,0,2,176,19);
            caption.alignment = TextAnchor.MiddleCenter;
            caption.color = FinalStandingsGraphic.Ink;
            caption.text = "나가기";
            LoadUnitOverheadSprites();
        }

        private void ExitResults()
        {
            if (IsOnlineMatch) { LeaveOnlineMatch(); return; }
            var rooms = FindFirstObjectByType<RoomFlowView>();
            if (rooms == null) rooms = new GameObject("RoomFlowView").AddComponent<RoomFlowView>();
            finalRoot.gameObject.SetActive(false);
            finalBackdrop.gameObject.SetActive(false);
            eliminationRoot.gameObject.SetActive(false);
            canvasRect.gameObject.SetActive(false);
            enabled = false;
            rooms.ShowRooms();
        }

        private void RenderFinalResultUI()
        {
            bool finished = Match.Phase == MatchPhase.Finished && Match.FinalResult != null;
            finalBackdrop.gameObject.SetActive(finished);
            finalRoot.gameObject.SetActive(finished);
            if (!finished) { displayedFinalMatch = null; return; }
            if (displayedFinalMatch == null)
                ShowStandings(MatchStateProjection.Public(Match,RoundLoop,0),Player.PlayerId);
            finalPresentation.SetAsLastSibling();
        }

        private void ShowStandings(PublicMatchState state, string self)
        {
            finalPresentation.SetAsLastSibling();
            if (displayedFinalMatch == state.matchId) return;
            var players = state.players.OrderBy(p => p.placement).ToArray();
            int rank = players.First(p => p.id == self).placement;
            int own = System.Array.FindIndex(players,p=>p.id==self);
            int offset = (finalRows.Length-players.Length)*FinalStandingsGraphic.RowHeight/2;
            finalRoot.anchoredPosition = Vector2.down*offset;
            ((RectTransform)newMatchButton.transform).anchoredPosition = new Vector2(508,-312+offset*2);
            standingsGraphic.Show(players.Length,own);
            float markerY = finalRows[own].rectTransform.anchoredPosition.y;
            myMarker.rectTransform.anchoredPosition = new Vector2(-355,markerY);
            myArrow.rectTransform.anchoredPosition = new Vector2(-580,markerY);
            finalInfo.text = $"최종 {rank}위\n" + string.Join("\n",players.Select(p => $"{p.placement} {p.id}"));
            for (int i=0; i<finalRows.Length; i++)
            {
                finalRows[i].gameObject.SetActive(i<players.Length);
                if (i>=players.Length) continue;
                var p = players[i];
                bool mine = p.id == self;
                int seat = System.Array.IndexOf(state.players,p);
                finalAvatars[i].sprite = spectatorAvatars[seat];
                finalAvatars[i].enabled = finalAvatars[i].sprite != null;
                finalCells[i,0].text = p.placement.ToString();
                var name = finalCells[i,1];
                name.text = IsOnlineMatch && p.id.Length>10 ? p.id.Substring(p.id.Length-8) : p.id;
                name.resizeTextForBestFit = true;
                name.resizeTextMinSize = 12;
                name.resizeTextMaxSize = 18;
                name.horizontalOverflow = HorizontalWrapMode.Wrap;
                name.verticalOverflow = VerticalWrapMode.Truncate;
                ResultRect(name.rectTransform,mine ? -408 : -391,1,mine ? 70 : 104,36);
                name.color = mine ? new Color32(3,94,187,255) : FinalStandingsGraphic.Ink;
                var traits = ClearResultCell(finalCells[i,2]);
                var units = ClearResultCell(finalCells[i,3]);
                DrawResultTraits(traits,p.board);
                var board = p.board.OrderBy(u=>u.row).ThenBy(u=>u.column).ToArray();
                float step = Mathf.Min(70,614f/Mathf.Max(1,board.Length));
                for (int j=0; j<board.Length; j++)
                    DrawResultUnit(units,board[j],-307+step*(j+.5f),step);
            }
            displayedFinalMatch = state.matchId;
        }

        private static Transform ClearResultCell(Text cell)
        {
            foreach (Transform child in cell.transform)
            {
                child.gameObject.SetActive(false);
                Destroy(child.gameObject);
            }
            return cell.transform;
        }

        private Image ResultIcon(Transform parent,string kind,Sprite sprite,float x,float y,float size)
        {
            var icon = HudImage(kind,parent,Vector2.one*size,new Vector2(x,y),Color.white);
            icon.preserveAspect = true;
            icon.sprite = sprite;
            icon.enabled = sprite != null;
            return icon;
        }

        private void DrawResultTraits(Transform parent,PublicBoardUnit[] board)
        {
            var counts = SynergySystem.CountAssignments(board.Select(u =>
                new KeyValuePair<string,IReadOnlyList<string>>(u.definitionId,u.synergyIds ?? SynergyTraits.ForPokemon(u.definitionId))));
            var active = counts.Where(c=>c.Tier>0).OrderByDescending(c=>c.Tier).ThenByDescending(c=>c.Count)
                .Select(c=>(key:c.TraitId,count:c.Count)).ToList();
            var families = board.Select(u=>SynergyTraits.Family(u.definitionId)).ToHashSet();
            for (int i=0; i<UniqueSynergies.Length; i++)
            {
                var species = UniqueSynergies[i].species;
                int count = species.Count(id=>families.Contains(SynergyTraits.Family(id)));
                if (count >= (i==4 ? 2 : species.Length)) active.Add(("unique-"+i,count));
            }
            int columns = active.Count<=6 ? Mathf.Max(1,active.Count) : (active.Count+1)/2;
            float step = Mathf.Min(52,250f/columns);
            for (int i=0; i<active.Count; i++)
            {
                float x = -114 + i%columns*step;
                float y = active.Count<=6 ? 0 : 14-i/columns*28;
                ResultIcon(parent,"Trait",synergyPanelIcons?.Find(active[i].key),x,y,Mathf.Min(24,step*.55f));
                var count = Label("Count",parent,active[i].count.ToString(),15,new Vector2(20,30),new Vector2(x+20,y));
                ResultLabel(count,x+20,y,20,15);
                count.alignment = TextAnchor.MiddleCenter;
                count.color = FinalStandingsGraphic.Ink;
            }
        }

        private readonly Dictionary<Sprite, UnityEngine.Rect> resultInk = new Dictionary<Sprite, UnityEngine.Rect>();

        // Small idle frames can have a full rectangular mesh despite transparent margins.
        // Read just the frame once, without enabling Read/Write on the animation sheets.
        private UnityEngine.Rect ResultInkBounds(Sprite sprite)
        {
            if (resultInk.TryGetValue(sprite, out var cached)) return cached;
            var rect = sprite.rect;
            int w = (int)rect.width, h = (int)rect.height;
            var source = sprite.texture;
            var previous = RenderTexture.active;
            var target = RenderTexture.GetTemporary(w,h,0,RenderTextureFormat.ARGB32);
            var pixels = new Texture2D(w,h,TextureFormat.RGBA32,false);
            try
            {
                var texel = new Vector2(1f/source.width,1f/source.height);
                Graphics.Blit(source,target,Vector2.Scale(rect.size,texel),Vector2.Scale(rect.position,texel));
                RenderTexture.active = target;
                pixels.ReadPixels(new UnityEngine.Rect(0,0,w,h),0,0,false);
                var data = pixels.GetPixelData<Color32>(0);
                int left=w, right=-1, bottom=h, top=-1;
                for (int y=0; y<h; y++)
                for (int x=0; x<w; x++)
                {
                    if (data[y*w+x].a < 32) continue;
                    left=Mathf.Min(left,x);
                    right=Mathf.Max(right,x);
                    bottom=Mathf.Min(bottom,y);
                    top=Mathf.Max(top,y);
                }
                return resultInk[sprite] = right < left ? new UnityEngine.Rect(0,0,w,h)
                    : UnityEngine.Rect.MinMaxRect(left,bottom,right+1,top+1);
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                Destroy(pixels);
            }
        }

        private void FitResultPortrait(Image image)
        {
            var sprite = image.sprite;
            if (!sprite) return;
            var ink = ResultInkBounds(sprite);
            float scale = 36f / Mathf.Max(ink.width,ink.height);
            image.preserveAspect = false;
            image.rectTransform.sizeDelta = sprite.rect.size * scale;
            image.rectTransform.anchoredPosition = new Vector2(5,8) + (sprite.rect.size*.5f-ink.center)*scale;
        }

        private void DrawResultUnit(Transform parent,PublicBoardUnit unit,float x,float step)
        {
            var slot = Rect("Unit",parent,new Vector2(step,60),new Vector2(x,0));
            slot.localScale = Vector3.one*Mathf.Min(1,step/60);
            var portrait = ResultIcon(slot,"Portrait",null,0,0,34);
            SetEvolutionPortrait(portrait,unit.definitionId);
            // Keep every silhouette on the same line, even when there are no items.
            FitResultPortrait(portrait);
            ResultIcon(slot,"Rank",unitRankSprites[Mathf.Clamp(unit.rank,1,3)-1],-19,18,18);
            var items = unit.items ?? System.Array.Empty<string>();
            float spacing = Mathf.Min(18,54f/Mathf.Max(1,items.Length));
            for (int i=0; i<items.Length; i++)
                ResultIcon(slot,"Item",itemIcons?.Get(ItemCatalog.DefinitionId(items[i])),
                    Mathf.Min(6,(step-items.Length*spacing)*.5f)+(i-(items.Length-1)*.5f)*spacing,-19,spacing-1);
        }
    }
}
