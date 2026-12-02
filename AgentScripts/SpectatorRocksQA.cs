using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using UnityEngine;
using PokeChess.Client.UI;
using PokeChess.Core.Match;
using PokeChess.Core.Pokemon;
using PokeChess.Network.Session;
public static class SpectatorRocksQA
{
    public static string Run()
    {
        var root=new GameObject("SpectatorRocksQA",typeof(RectTransform));root.SetActive(false);
        try
        {
            var view=root.AddComponent<PlacementSandboxView>();var type=typeof(PlacementSandboxView);var flags=BindingFlags.Instance|BindingFlags.NonPublic;
            type.GetField("canvasRect",flags).SetValue(view,root.GetComponent<RectTransform>());
            type.GetField("<IsOnlineMatch>k__BackingField",flags).SetValue(view,true);
            var service=new GameObject("OfflineConnection");service.transform.SetParent(root.transform,false);var connection=service.AddComponent<OnlineConnection>();type.GetField("onlineService",flags).SetValue(view,connection);
            typeof(OnlineConnection).GetField("watchingPlayer",flags).SetValue(connection,"p2");
            var slotType=type.GetNestedType("Slot",BindingFlags.NonPublic);var slots=(IList)type.GetField("slots",flags).GetValue(view);
            for(int row=0;row<4;row++)for(int col=0;col<7;col++)
            {
                var rect=new GameObject("Slot",typeof(RectTransform)).GetComponent<RectTransform>();rect.SetParent(root.transform,false);rect.sizeDelta=new Vector2(60,70);rect.anchoredPosition=new Vector2(col*60,-row*52);
                var slot=Activator.CreateInstance(slotType,true);slotType.GetField("Placement").SetValue(slot,UnitPlacement.OnBoard(new BoardPosition(col,row)));slotType.GetField("Rect").SetValue(slot,rect);slots.Add(slot);
            }
            var mine=new PublicPlayer{id="p1",board=Array.Empty<PublicBoardUnit>(),rockTiles=new[]{new CombatCellView{column=0,row=0}}};
            var theirs=new PublicPlayer{id="p2",board=Array.Empty<PublicBoardUnit>(),rockTiles=new[]{new CombatCellView{column=3,row=2},new CombatCellView{column=5,row=1}}};
            var state=new PublicMatchState{phase=MatchPhase.Preparation,players=new[]{mine,theirs}};
            var choose=type.GetMethod("OnlinePreparationRockTiles",BindingFlags.Static|BindingFlags.NonPublic);var render=type.GetMethod("RenderEarthPreparation",flags);
            void Render(string watching,int tier){var tiles=choose.Invoke(null,new object[]{state,watching,tier});render.Invoke(view,new[]{tiles,(object)tier});}
            UnityEngine.UI.Image[] Rocks()=>root.GetComponentsInChildren<UnityEngine.UI.Image>(true).Where(image=>image.name=="Earth_Preview"&&image.enabled).ToArray();
            Render("p2",4);if(Rocks().Length!=2||Rocks().Any(image=>image.raycastTarget))throw new Exception("Expected two visible spectator rocks with dragging disabled.");
            if(!Rocks().Any(image=>image.rectTransform.anchoredPosition==new Vector2(180,-104)))throw new Exception("Wrong watched rock position.");
            if(!root.GetComponentsInChildren<UnityEngine.UI.Image>(true).Any(image=>image.name=="Earth_PreviewRange"&&image.enabled))throw new Exception("Missing protection range.");
            theirs.rockTiles=new[]{new CombatCellView{column=4,row=1}};Render("p2",2);
            if(Rocks().Length!=1||Rocks()[0].rectTransform.anchoredPosition!=new Vector2(240,-52))throw new Exception("Moved rock did not update.");
            Render("p1",2);if(Rocks().Length!=1||Rocks()[0].rectTransform.anchoredPosition!=Vector2.zero)throw new Exception("Switching players retained wrong rocks.");
            theirs.rockTiles=Array.Empty<CombatCellView>();Render("p2",2);if(Rocks().Length!=0)throw new Exception("Empty rocks retained old visuals.");
            state.phase=MatchPhase.Combat;Render("p1",2);if(Rocks().Length!=0)throw new Exception("Preparation rocks remained during combat.");
            return "Passed: watched player's rocks and range, two-rock tier, moved coordinates, player switching, empty/phase clearing, disabled dragging.";
        }
        finally{UnityEngine.Object.DestroyImmediate(root);}
    }
}
