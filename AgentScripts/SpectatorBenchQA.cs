using System;
using System.Collections;
using System.Reflection;
using UnityEngine;
using PokeChess.Client.UI;
using PokeChess.Core.Match;
using PokeChess.Core.Pokemon;
using PokeChess.Network.Session;
public static class SpectatorBenchQA
{
    public static string Run()
    {
        var root=new GameObject("SpectatorBenchQA",typeof(RectTransform));root.SetActive(false);
        try
        {
            var view=root.AddComponent<PlacementSandboxView>();var flags=BindingFlags.Instance|BindingFlags.NonPublic;var type=typeof(PlacementSandboxView);
            void Set(string field,object value)=>type.GetField(field,flags).SetValue(view,value);
            Set("canvasRect",root.GetComponent<RectTransform>());Set("catalog",PokeChess.Content.GameContent.CreateCatalog());
            Set("font",Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
            var service=new GameObject("OfflineConnection");service.transform.SetParent(root.transform,false);var connection=service.AddComponent<OnlineConnection>();Set("onlineService",connection);
            var watching=typeof(OnlineConnection).GetField("watchingPlayer",flags);
            var slotType=type.GetNestedType("Slot",BindingFlags.NonPublic);var slots=(IList)type.GetField("slots",flags).GetValue(view);
            for(int i=0;i<9;i++)
            {
                var go=new GameObject("Bench_"+i,typeof(RectTransform),typeof(UnityEngine.UI.Image));go.transform.SetParent(root.transform,false);
                var rect=go.GetComponent<RectTransform>();rect.sizeDelta=new Vector2(60,60);rect.anchoredPosition=new Vector2(i*65,-200);
                var slot=Activator.CreateInstance(slotType,true);slotType.GetField("Placement").SetValue(slot,UnitPlacement.OnBench(i));slotType.GetField("Rect").SetValue(slot,rect);slotType.GetField("Graphic").SetValue(slot,go.GetComponent<UnityEngine.UI.Image>());slots.Add(slot);
            }
            var tokens=(IDictionary)type.GetField("tokens",flags).GetValue(view);var groups=(IDictionary)type.GetField("groups",flags).GetValue(view);var labels=(IDictionary)type.GetField("tokenLabels",flags).GetValue(view);
            foreach(string id in new[]{"mine","theirs"})
            {
                var token=new GameObject(id,typeof(RectTransform),typeof(CanvasGroup));token.transform.SetParent(root.transform,false);tokens[id]=token.GetComponent<RectTransform>();groups[id]=token.GetComponent<CanvasGroup>();
                var label=new GameObject("Name",typeof(RectTransform),typeof(UnityEngine.UI.Text));label.transform.SetParent(token.transform,false);labels[id]=label.GetComponent<UnityEngine.UI.Text>();
            }
            var owner=new OwnerMatchState{playerId="p1",units=new[]{new OwnerUnit{id="mine",definitionId="pikachu",rank=1,placement=PlacementKind.Bench,bench=0,items=Array.Empty<string>()}}};
            var mine=new PublicPlayer{id="p1",board=Array.Empty<PublicBoardUnit>(),bench=new[]{new PublicBenchUnit{id="mine",definitionId="pikachu",rank=1,bench=0,items=Array.Empty<string>()}}};
            var theirs=new PublicPlayer{id="p2",board=Array.Empty<PublicBoardUnit>(),bench=new[]{new PublicBenchUnit{id="theirs",definitionId="squirtle",rank=2,bench=3,items=Array.Empty<string>()}}};
            var pub=new PublicMatchState{phase=MatchPhase.Preparation,round=1,players=new[]{mine,theirs}};var render=type.GetMethod("RenderOnlineUnits",flags);
            bool Visible(string id)=>((RectTransform)tokens[id]).gameObject.activeSelf;
            void Render(string player){watching.SetValue(connection,player);render.Invoke(view,new object[]{owner,pub});}
            Render("p2");if(Visible("mine")||!Visible("theirs")||((RectTransform)tokens["theirs"]).anchoredPosition.x!=195)throw new Exception("Spectator shows wrong player's bench or wrong slot.");
            Render("p1");if(!Visible("mine")||Visible("theirs"))throw new Exception("Switching back did not restore own bench.");
            foreach(var phase in new[]{MatchPhase.Combat,MatchPhase.Result}){pub.phase=phase;Render("p2");if(Visible("mine")||!Visible("theirs"))throw new Exception("Wrong bench during "+phase);}
            theirs.bench=Array.Empty<PublicBenchUnit>();Render("p2");if(Visible("mine")||Visible("theirs"))throw new Exception("Empty observed bench retained stale tokens.");
            return "Passed: observed bench and slot, switching back to own bench, combat/result spectating, clearing empty benches.";
        }
        finally{UnityEngine.Object.DestroyImmediate(root);}
    }
}
