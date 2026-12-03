#if UNITY_EDITOR
using System;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using PokeChess.Client.UI;
using PokeChess.Core.Match;
namespace PokeChess.Core.Tests
{
    public sealed class StormVisualTests
    {
        private GameObject root;
        private SkillVisualBattleView view;
        private StormVisuals art;
        private CombatFrame frame;
        private static Vector2 Point(int c,int r)=>new Vector2(c*60,-r*40);
        private CombatUnitView Unit(string id,int col,int team=1)=>new CombatUnitView {
            id=id,definitionId="pikachu",column=col,row=2,team=team,hp=100,onBoard=true,statusDetails=Array.Empty<CombatStatusView>()
        };
        [SetUp] public void Setup() {
            root=new GameObject("StormVisualTest",typeof(RectTransform));
            root.GetComponent<RectTransform>().sizeDelta=new Vector2(600,350);
            view=SkillVisualBattleView.Get(root.transform,null);art=Resources.Load<StormVisuals>("StormVisuals");
            root.AddComponent<CanvasRenderer>();
            root.AddComponent<UnityEngine.UI.Text>();
            var hud = new GameObject("Hud", typeof(RectTransform));
            hud.transform.SetParent(root.transform, false);
            typeof(SkillVisualBattleView).GetMethod("SetStormHud", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(view, new object[] { (RectTransform)hud.transform, 1 });
            frame=new CombatFrame{battleId="storm",tickRate=30,events=Array.Empty<CombatEventView>(),units=new[]{Unit("a",0),Unit("b",1,2),Unit("c",2,2),Unit("d",3,2)}};
        }
        [TearDown] public void Cleanup()=>UnityEngine.Object.DestroyImmediate(root);
        private UnityEngine.UI.Image[] Images(string name)=>root.GetComponentsInChildren<UnityEngine.UI.Image>(true).Where(i=>i.name==name).ToArray();
        private UnityEngine.UI.Text Label() => root.GetComponentsInChildren<UnityEngine.UI.Text>(true).Single(t => t.name == "Label");
        private UnityEngine.UI.Graphic Graphic(string name) => root.GetComponentsInChildren<UnityEngine.UI.Graphic>(true).Single(g => g.name == name);
        private int FullSlots() => root.GetComponentsInChildren<UnityEngine.UI.Image>(true)
            .Count(i => i.name.StartsWith("Storm_ChargeSlot") && i.sprite == art.chargeFull);
        private void Render(double tick)=>view.RenderPlayback(frame,tick,Point);
        private CombatEventView Event(string clip,string from,string to,long tick=20)=>new CombatEventView{kind="Synergy",detail="storm:"+clip,source=from,target=to,tick=tick};
        [Test] public void AdditionalSheetsAreRegisteredWithAuthoredFrameCounts() {
            Assert.That(new[] { art.chargeEmpty, art.chargeFull }.All(sprite => sprite != null), Is.True);
            Assert.That(art.current.All(sprite => sprite != null), Is.True);
        }
        [Test] public void CircuitFootprintRestoresFromSnapshotWithoutEvents()
        {
            frame.units[0].stormCircuitBonus = .25f;
            Render(0);
            var marker = Graphic("StormCircuitFootprint");
            Assert.That(marker.enabled, Is.True);
            frame.units[0].hp = 0;
            Render(2);
            Assert.That(marker.enabled, Is.False);
        }
        [Test] public void TeamChargeRestoresWithoutEventsAndSurvivesCasterDeath()
        {
            frame.units[0].stormTier = 6;
            frame.units[0].stormEnergy = 3;
            Render(10);
            Assert.That(FullSlots(), Is.EqualTo(3));
            frame.units[0].hp = 0;
            Render(11);
            Assert.That(FullSlots(), Is.EqualTo(3));
            Assert.That(Label().text, Does.Contain("3/4"));
        }
        [Test] public void TierFourDoesNotShowFourSlotGauge()
        {
            frame.units[0].stormTier = 4;
            frame.units[0].stormEnergy = 20;
            Render(0);
            Assert.That(Images("Storm_ChargeSlot0"), Is.Empty);
        }
        [Test] public void OverchargeShowsFullGaugeThenDischargeAndEmptyGauge()
        {
            frame.units[0].stormTier = 6;
            frame.events = new[] { Event("DISCHARGE", "a", "b") };
            Render(20);
            Assert.That(Images("Storm_ChargeFlash").Single().enabled, Is.True);
            Assert.That(FullSlots(), Is.EqualTo(4));
            Assert.That(Graphic("Storm_DischargeLine").enabled, Is.False);
            Render(33);
            Assert.That(Graphic("Storm_DischargeLine").enabled, Is.True);
            Assert.That(Images("Storm_ChargeFlash").Single().enabled, Is.False);
            Assert.That(FullSlots(), Is.Zero);
            Render(70);
            Assert.That(Graphic("Storm_DischargeLine").enabled, Is.False);
        }
        [Test] public void ChainsAreStaggeredAttenuatedAndDuplicateEventsAreIdempotent() {
            frame.events=new[]{Event("ARC","a","b"),Event("CHAIN","b","c"),Event("CHAIN","c","d")};
            Render(20);Assert.That(Images("Storm_CHAIN").Count(i=>i.enabled),Is.Zero);
            Render(23);Assert.That(Images("Storm_CHAIN").Count(i=>i.enabled),Is.EqualTo(1));
            Render(26);var chains=Images("Storm_CHAIN");Assert.That(chains.Count(i=>i.enabled),Is.EqualTo(2));
            Assert.That(chains[1].color.a,Is.LessThan(chains[0].color.a));
            Render(26);Assert.That(Images("Storm_CHAIN").Length,Is.EqualTo(2));
        }
    }
}
#endif
