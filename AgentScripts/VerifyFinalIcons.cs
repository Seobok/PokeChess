using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using PokeChess.Client.UI;
using PokeChess.Core.Match;
public static class VerifyFinalIcons {
 public static string Main(){
  var rooms=Object.FindFirstObjectByType<RoomFlowView>();
  if(rooms!=null)rooms.StartLocalMatch();
  var v=Object.FindFirstObjectByType<PlacementSandboxView>();
  if(v==null)v=new GameObject("Test").AddComponent<PlacementSandboxView>();
  v.ResetRosterDemo(PokeChess.Core.Pokemon.UnitRank.Two);
  v.Match.GetPlayer("p2").Units.First().AddItem("item:sitrus-berry:1:1");
  v.RoundLoop.Surrender("p2",v.Match.RoundNumber,v.Match.Phase);
  v.RefreshFromState();
  Canvas.ForceUpdateCanvases();
  var root=v.NewMatchButton.transform.parent;
  var icons=root.GetComponentsInChildren<Image>();
  int Count(string name)=>icons.Count(i=>i.name==name&&i.enabled&&i.sprite!=null);
  if(Count("Trait")==0||Count("Portrait")!=8||Count("Rank")!=8||Count("Item")!=1)
    throw new System.Exception("Missing result icons");
  v.NewMatchButton.onClick.Invoke();
  if(v.enabled||v.FinalResultVisible)throw new System.Exception("Exit failed");
  Object.FindFirstObjectByType<RoomFlowView>().StartLocalMatch();
  v.ResetPairingDemo(8);
  foreach(var p in v.Match.Players.Where(p=>p.PlayerId!="p2").ToArray())
    v.RoundLoop.Surrender(p.PlayerId,v.Match.RoundNumber,v.Match.Phase);
  v.RefreshFromState();
  Canvas.ForceUpdateCanvases();
  if(!v.FinalResultText.Contains("최종 8위")||root.GetComponentsInChildren<Image>().Count(i=>i.name.StartsWith("FinalRow_"))!=8)
    throw new System.Exception(v.FinalResultText);
  return "Verified portraits, ranks, traits, items, exit and 8 standings";
 }
}
