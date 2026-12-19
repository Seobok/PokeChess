using System;
using System.Collections.Generic;
using System.Linq;
using PokeChess.Core.Battle;
using PokeChess.Core.Match;
using PokeChess.Core.Pokemon;
using UnityEngine;
using UnityEngine.UI;

namespace PokeChess.Client.UI
{
    public sealed partial class PlacementSandboxView
    {
        private readonly List<PlacementHexGraphic> traitHighlights = new();
        private readonly List<Image> relationBadges = new();
        private readonly List<Image> relationLines = new();
        private readonly List<(string from,string to,string key,Color color)> relations = new();
        private readonly Dictionary<string,int> knownTiers = new();
        private readonly Dictionary<string,float> tierFlashes = new();
        private readonly List<(PlacementHexGraphic ring,float start)> tierRings=new();
        private string feedbackOwner;
        private int badgeCount;

        private void ClearTraitHighlights()
        {
            foreach (var mark in traitHighlights)
                if (mark!=null) mark.gameObject.SetActive(false);
        }

        private void HighlightTraitMembers(string key)
        {
            ClearTraitHighlights();
            if (key==null || synergyBoard==null) return;
            int index=0;
            var unique=synergyEntries.FirstOrDefault(e=>e.key==key);
            if (unique.key==null) return;
            var seen=new HashSet<string>();
            void Show(string id,string species,IEnumerable<string> traits,bool bench)
            {
                var family=SynergyTraits.Family(species);
                if (unique.unique>=0 ? !UniqueSynergies[unique.unique].species.Any(s=>SynergyTraits.Family(s)==family)
                    : !traits.Contains(key)) return;
                Transform parent=null;
                if (tokens.TryGetValue(id,out var token) && token!=null && token.gameObject.activeInHierarchy) parent=token;
                else if (!bench && combatTokens.TryGetValue(id,out var label) && label!=null) parent=label.transform.parent;
                if (parent==null) return;
                if (index==traitHighlights.Count) traitHighlights.Add(null);
                var mark=traitHighlights[index];
                if (mark==null)
                {
                    mark=Rect("TraitHighlight",parent,BoardCellSize,Vector2.zero).gameObject.AddComponent<PlacementHexGraphic>();
                    mark.raycastTarget=false;
                    mark.OutlineOnly=true;
                    traitHighlights[index]=mark;
                }
                index++;
                mark.transform.SetParent(parent,false);
                mark.transform.SetAsFirstSibling();
                mark.rectTransform.sizeDelta=bench ? new Vector2(58,50) : BoardCellSize;
                mark.rectTransform.anchoredPosition=Vector2.zero;
                bool duplicate=!bench && !seen.Add(family);
                mark.LineWidth=bench || duplicate ? 2 : 4;
                mark.color=bench ? new Color32(108,233,255,255) : duplicate ? new Color32(255,219,100,165) : new Color32(255,219,65,255);
                mark.gameObject.SetActive(true);
            }
            foreach (var unit in synergyBoard.OrderByDescending(u=>u.stage).ThenByDescending(u=>u.rank).ThenBy(u=>u.id,StringComparer.Ordinal))
                Show(unit.id,unit.species,unit.traits,false);
            if (IsOnlineMatch)
            {
                var observed=onlineService.PublicState.players.FirstOrDefault(p=>p.id==onlineService.WatchingPlayerId);
                foreach(var unit in observed?.bench??Array.Empty<PublicBenchUnit>())
                {
                    var traits=catalog.Get(unit.definitionId).TraitIds.Concat((unit.items??Array.Empty<string>())
                        .Select(ItemCatalog.DefinitionId).Where(id=>id!=null && id.StartsWith("emblem-",StringComparison.Ordinal)).Select(id=>id.Substring(7)));
                    Show(unit.id,unit.definitionId,traits,true);
                }
            }
            else foreach(var unit in ViewedPlayer.Units.Where(u=>u.Placement.Kind==PlacementKind.Bench))
                Show(unit.InstanceId,unit.DefinitionId,SynergyPreparation.Traits(unit,catalog),true);
        }

        private void RefreshRelations(UnitInstance[] board,(string guardian,string target)[] guardPairs)
        {
            relations.Clear();
            badgeCount=0;
            foreach(var badge in relationBadges) if(badge!=null) badge.gameObject.SetActive(false);
            foreach(var line in relationLines) if(line!=null) line.gameObject.SetActive(false);
            if(board.Length==0) return;
            var slots=new Dictionary<string,int>();
            UnitInstance Leader(string species)=>board.Where(u=>SynergyTraits.Family(u.DefinitionId)==SynergyTraits.Family(species))
                .OrderByDescending(u=>u.EvolutionStage).ThenByDescending(u=>u.Rank).ThenBy(u=>u.InstanceId,StringComparer.Ordinal).FirstOrDefault();
            void Badge(string id,string key,Color tint)
            {
                if (!tokens.TryGetValue(id,out var token) || token==null) return;
                if (badgeCount==relationBadges.Count) relationBadges.Add(null);
                var badge=relationBadges[badgeCount];
                if (badge==null)
                {
                    badge=HudImage("Relation",token,Vector2.one*19,Vector2.zero,tint);
                    badge.raycastTarget=false;
                    var outline=badge.gameObject.AddComponent<Outline>();
                    outline.effectDistance=new Vector2(1,-1);
                    outline.effectColor=new Color32(15,21,44,255);
                    var icon=HudImage("Symbol",badge.transform,Vector2.one*19,Vector2.zero,Color.white);
                    icon.raycastTarget=false;
                    icon.preserveAspect=true;
                    Rect("Effect",badge.transform,Vector2.one*26,Vector2.zero)
                        .gameObject.AddComponent<UniqueTraitGraphic>().raycastTarget=false;
                    relationBadges[badgeCount]=badge;
                }
                badgeCount++;
                badge.transform.SetParent(token,false);
                badge.transform.SetAsLastSibling();
                slots.TryGetValue(id,out int slot);
                slots[id]=slot+1;
                badge.rectTransform.anchoredPosition=new Vector2(slot%2==0 ? 26 : -26,6-21*(slot/2));
                badge.color=tint;
                var symbol=badge.transform.GetChild(0).GetComponent<Image>();
                symbol.sprite=synergyPanelIcons?.Find(key);
                bool guardian=key==SynergyTraits.Guardian;
                badge.enabled=guardian;
                badge.GetComponent<Outline>().enabled=guardian;
                symbol.enabled=key!="unique-3" && symbol.sprite!=null;
                var effect=badge.transform.GetChild(1).GetComponent<UniqueTraitGraphic>();
                effect.color=tint;
                effect.Configure(key,true,false);
                effect.enabled=!guardian;
                badge.gameObject.SetActive(true);
            }
            void Connect(UnitInstance a,UnitInstance b,string key,Color tint)
            {
                if(a==null || b==null) return;
                relations.Add((a.InstanceId,b.InstanceId,key,tint));
                if(key=="unique-3") Badge(b.InstanceId,key,tint);
            }
            var lapras=Leader("lapras");
            var mountain=Leader("snorlax");
            var queen=Leader("nidoran-f");
            var king=Leader("nidoran-m");
            if (queen!=null && king!=null)
            {
                Connect(queen,king,"unique-3",new Color32(93,172,255,255));
                Badge(queen.InstanceId,"unique-3",new Color32(255,126,189,255));
            }
            foreach(var position in SynergySystem.PreviewBoardingTiles(board))
                Connect(lapras,board.FirstOrDefault(u=>u.Placement.Position.Value.Equals(position)),"unique-1",Color.cyan);
            foreach(var position in SynergySystem.PreviewMountainTiles(board))
                Connect(mountain,board.FirstOrDefault(u=>u.Placement.Position.Value.Equals(position)),"unique-2",new Color32(99,237,177,255));
            foreach(var u in board)
            {
                var copied=SynergyPreparation.TextureOrigin(u,board,catalog);
                if(copied==null) continue;
                Badge(u.InstanceId,copied,new Color32(205,159,255,255));
                foreach(var side in SynergySystem.GuardianSideTiles(u.Placement.Position.Value))
                {
                    var neighbor=board.FirstOrDefault(v=>v.Placement.Position.Value.Equals(side));
                    if(neighbor!=null) relations.Add((u.InstanceId,neighbor.InstanceId,"unique-0",new Color32(205,159,255,255)));
                }
            }
            foreach(var pair in guardPairs)
            {
                relations.Add((pair.guardian,pair.target,SynergyTraits.Guardian,Color.yellow));
                Badge(pair.target,SynergyTraits.Guardian,Color.yellow);
            }
        }

        private void TrackTierChanges()
        {
            string owner=IsOnlineMatch ? onlineService.PublicState.matchId+"/"+onlineService.WatchingPlayerId : Match.MatchId+"/"+localViewedPlayerId;
            bool same=feedbackOwner==owner;
            if(!same) tierFlashes.Clear();
            feedbackOwner=owner;
            foreach(var entry in synergyEntries)
            {
                knownTiers.TryGetValue(entry.key,out int old);
                if(!same || entry.tier<=old) continue;
                tierFlashes[entry.key]=Time.unscaledTime;
                var phase=IsOnlineMatch ? onlineService.PublicState.phase : Match.Phase;
                if(phase!=MatchPhase.Preparation) continue;
                var members=synergyBoard.Where(unit=>entry.unique<0 ? unit.traits.Contains(entry.key) :
                    UniqueSynergies[entry.unique].species.Any(id=>SynergyTraits.Family(id)==SynergyTraits.Family(unit.species)));
                foreach(var unit in members.OrderByDescending(u=>u.stage).ThenByDescending(u=>u.rank)
                    .ThenBy(u=>u.id,StringComparer.Ordinal).GroupBy(u=>SynergyTraits.Family(u.species)).Select(g=>g.First()))
                {
                    if(!tokens.TryGetValue(unit.id,out var token) || token==null) continue;
                    var ring=token.Find("TierPulse")?.GetComponent<PlacementHexGraphic>();
                    if(ring==null)
                    {
                        ring=Rect("TierPulse",token,BoardCellSize,Vector2.zero).gameObject.AddComponent<PlacementHexGraphic>();
                        ring.raycastTarget=false;
                        ring.OutlineOnly=true;
                        ring.LineWidth=3;
                        ring.transform.SetAsFirstSibling();
                    }
                    ring.gameObject.SetActive(true);
                    tierRings.RemoveAll(item=>item.ring==ring);
                    tierRings.Add((ring,Time.unscaledTime));
                }
            }
            knownTiers.Clear();
            foreach(var entry in synergyEntries) knownTiers[entry.key]=entry.tier;
        }

        private void TickTraitFeedback()
        {
            if(synergyRoot==null) return;
            for(int j=tierRings.Count-1;j>=0;j--)
            {
                var (ring,startTime)=tierRings[j];
                float progress=(Time.unscaledTime-startTime)/.6f;
                if(ring==null || progress>=1)
                {
                    if(ring!=null) ring.gameObject.SetActive(false);
                    tierRings.RemoveAt(j);
                    continue;
                }
                ring.transform.localScale=Vector3.one*(.65f+.5f*progress);
                ring.color=new Color(1,.88f,.32f,1-progress);
            }
            if(synergyRoot.gameObject.activeInHierarchy)
                foreach(var row in synergyRows)
                {
                    if(row?.Key==null) continue;
                    float age=tierFlashes.TryGetValue(row.Key,out float start) ? Time.unscaledTime-start : 1;
                    float pulse=age<.6f ? Mathf.Sin(age*Mathf.PI/.6f) : 0;
                    row.Icon.transform.localScale=Vector3.one*(1+.24f*pulse);
                    row.Image.color=Color.Lerp(Color.white,new Color32(255,221,106,255),pulse);
                }
            int i=0;
            foreach(var link in relations)
            {
                if(IsDragging || (selectedUnitId!=link.from && selectedUnitId!=link.to && synergyHovered!=link.key)) continue;
                if(!tokens.TryGetValue(link.from,out var a) || !tokens.TryGetValue(link.to,out var b) ||
                   a==null || b==null || !a.gameObject.activeInHierarchy || !b.gameObject.activeInHierarchy) continue;
                if(i==relationLines.Count) relationLines.Add(HudImage("TraitLink",canvasRect,Vector2.zero,Vector2.zero,link.color));
                var line=relationLines[i++];
                line.raycastTarget=false;
                line.color=link.color;
                Vector2 p=canvasRect.InverseTransformPoint(a.position), q=canvasRect.InverseTransformPoint(b.position);
                line.rectTransform.anchoredPosition=(p+q)*.5f;
                line.rectTransform.sizeDelta=new Vector2(Mathf.Max(0,(q-p).magnitude-38),3);
                line.rectTransform.localRotation=Quaternion.Euler(0,0,Mathf.Atan2(q.y-p.y,q.x-p.x)*Mathf.Rad2Deg);
                line.gameObject.SetActive(true);
            }
            for(;i<relationLines.Count;i++) relationLines[i].gameObject.SetActive(false);
        }
    }
}
