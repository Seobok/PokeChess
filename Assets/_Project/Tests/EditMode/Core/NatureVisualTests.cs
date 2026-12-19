#if UNITY_EDITOR
using System;
using System.Linq;
using NUnit.Framework;
using PokeChess.Client.UI;
using PokeChess.Core.Battle;
using PokeChess.Core.Match;
using UnityEngine;

namespace PokeChess.Core.Tests
{
    public sealed class NatureVisualTests
    {
        private GameObject root;
        private SkillVisualBattleView view;
        private NatureVisuals art;
        private CombatFrame frame;
        private CombatUnitView guardian, enemy;
        private static Vector2 Point(int column, int row) => new Vector2(column * 60, -row * 45);

        [SetUp] public void Setup()
        {
            root = new GameObject("NatureVisualTest", typeof(RectTransform));
            view = SkillVisualBattleView.Get(root.transform, null);
            art = Resources.Load<NatureVisuals>("NatureVisuals");
            guardian = new CombatUnitView { id = "guardian", team = 1, isSynergySummon = true, natureTier = 10, hp = 15000, onBoard = true, column = 2, row = 3 };
            enemy = new CombatUnitView { id = "enemy", team = 2, hp = 100, onBoard = true, column = 3, row = 3 };
            frame = new CombatFrame { battleId = "nature", tickRate = 30, units = new[] { guardian, enemy } };
        }

        [TearDown] public void Cleanup() => UnityEngine.Object.DestroyImmediate(root);

        private UnityEngine.UI.Image Find(string clip)
            => root.GetComponentsInChildren<UnityEngine.UI.Image>(true).SingleOrDefault(image => image.name == "Nature_" + clip);
        private void Render(double tick) => view.RenderPlayback(frame, tick, Point);
        private static CombatEventView Signal(string name, CombatUnitView target, long tick, int value = 10)
            => new CombatEventView { kind = "SynergyTile", detail = "nature:" + name, source = "guardian",
                target = target.id, tick = tick, value = value, synergyCell = new CombatCellView { column = target.column, row = target.row } };

        [TestCase(1,5)]
        [TestCase(2,2)]
        public void SurgeReachesFifthRowOnDamageTick(int team, int row)
        {
            frame.events = new[] { new CombatEventView { kind="SynergyTile", detail="torrent:surge",
                source="caster", value=team, tick=0, synergyCell=new CombatCellView { column=3,row=4 } } };
            Render(9);
            var wave=root.GetComponentsInChildren<TorrentSurgeGraphic>(true).Single();
            float target=Point(3,row).y;
            float direction=team==1?-1:1;
            Assert.Less((wave.rectTransform.anchoredPosition.y-target)*direction,0);
            Render(10);
            Assert.AreEqual(target,wave.rectTransform.anchoredPosition.y,.001f);
            frame.complete=true;
            Render(12);
            Assert.AreEqual(Point(3,team==1?7:0).y,wave.rectTransform.anchoredPosition.y,.001f);
            Render(45);
            Assert.IsFalse(wave.enabled);
        }

        [Test] public void WorldtreeSummonPulseAndManaSkillAreSeparate()
        {
            frame.events = new[] { Signal("SUMMON", guardian, 0) };
            Render(0);
            Assert.That(Find("WorldtreeSummon"), Is.Null); // Summons play during preparation.

            frame.events = new[] { Signal("PULSE", guardian, 240) };
            enemy.hp = 0;
            Render(241);
            Assert.That(Find("Pulse").sprite, Is.SameAs(art.pulse[0]));
            Assert.That(Find("PulseHit"), Is.Null);
            Render(249);
            int Tiles() => root.GetComponentsInChildren<UnityEngine.UI.Image>().Count(i=>i.name=="Nature_PulseTile" && i.enabled);
            Assert.AreEqual(1,Tiles());
            frame.events = new[] { Signal("PULSE_HIT", enemy, 249, 6000) };
            Render(250);
            Assert.AreEqual(7,Tiles());
            Assert.That(Find("PulseHit").enabled, Is.True);
            Assert.That(Find("PulseHit").rectTransform.anchoredPosition, Is.EqualTo(Point(3, 3)));
            Assert.That(Find("Judgment"), Is.Null);

            frame.events = new[] { Signal("GUARDIAN_CAST", guardian, 300), Signal("JUDGMENT_CHARGE", enemy, 300) };
            Render(301);
            Render(306);
            Assert.IsTrue(root.transform.Find("Nature_JudgmentBeam").GetComponent<UnityEngine.UI.Graphic>().enabled);
            Assert.That(Find("Pulse").enabled, Is.False);
            Assert.That(Find("Judgment"), Is.Null);
            Assert.That(Find("JudgmentDim").enabled, Is.True);
            frame.events = new[] { Signal("JUDGMENT_HIT", enemy, 306, 1500), Signal("HEAL", guardian, 306, 10) };
            frame.complete = true;
            Render(306);
            Assert.That(Find("JudgmentHit").sprite, Is.SameAs(art.judgmentHit[0]));
            Assert.That(Find("Heal"), Is.Null);
            Assert.IsTrue(root.transform.Find("Nature_TauntOutline").GetComponent<UnityEngine.UI.Graphic>().enabled);
        }

        [Test] public void RecoveryRestoresTargetStatesAndPlaysTheirOwnExitClips()
        {
            guardian.shields = new[] { new CombatShieldView { id = 3, group = "nature", remaining = 20, endTick = 120 } };
            enemy.statusDetails = new[]
            {
                new CombatStatusView { id = 1, definition = "synergy-control-Root", source = guardian.id, startTick = 0, endTick = 120 },
                new CombatStatusView { id = 2, definition = "synergy-control-Taunt", crowdControl = (int)CrowdControlKind.Taunt, source = guardian.id, startTick = 30, endTick = 110 }
            };
            Render(90);
            Assert.That(Find("WorldtreeSummon"), Is.Null);
            Assert.That(art.rootLoop, Does.Contain(Find("Root").sprite));
            Assert.That(art.shieldLoop, Does.Contain(Find("Shield").sprite));

            guardian.shields = Array.Empty<CombatShieldView>();
            frame.events = new[] { new CombatEventView { kind = "ShieldAbsorbed", detail = "nature", target = guardian.id, tick = 110, value = 0 } };
            Render(110);
            Assert.That(Find("Shield").sprite, Is.SameAs(art.shieldLoop[0]));
            frame.events = Array.Empty<CombatEventView>();
            Render(120);
            Assert.That(Find("Root").sprite, Is.SameAs(art.rootLoop[0]));
            frame.complete = true;
            Render(121);
            Assert.That(Find("Root"), Is.Null);
        }

        [Test] public void NormalGuardianUsesSmallWaveAndNatureShieldTransitions()
        {
            guardian.natureTier = 4;
            guardian.shields = new[] { new CombatShieldView { id = 1, group = "nature", remaining = 200, endTick = 120 } };
            frame.events = new[]
            {
                Signal("SUMMON", guardian, 0, 4), Signal("GUARDIAN_CAST", guardian, 30, 4),
                new CombatEventView { kind = "ShieldApplied", detail = "nature", target = guardian.id, tick = 30, value = 200 }
            };
            Render(0);
            Assert.That(Find("Summon"), Is.Null);
            Assert.That(Find("WorldtreeSummon"), Is.Null);
            Render(30);
            Assert.IsTrue(root.transform.Find("Nature_TauntOutline").GetComponent<UnityEngine.UI.Graphic>().enabled);
            Assert.That(Find("Shield").sprite, Is.SameAs(art.shieldEnter[0]));
            frame.events = Array.Empty<CombatEventView>();
            guardian.shields = Array.Empty<CombatShieldView>();
            Render(120);
            Assert.That(Find("Shield").sprite, Is.SameAs(art.shieldLoop[0]));
        }
    }
}
#endif
