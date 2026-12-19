using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using PokeChess.Client.UI;
using PokeChess.Core.Match;
using PokeChess.Core.Pokemon;
using UnityEngine;

namespace PokeChess.Core.Tests
{
    public sealed class TacticalPerkUITests
    {
        private GameObject events;
        private UnityEngine.EventSystems.EventSystem previousEvents;
        [SetUp] public void IsolateEventSystem()
        {
            previousEvents=UnityEngine.EventSystems.EventSystem.current;
            events=new GameObject("TacticalPerkTestEvents",typeof(UnityEngine.EventSystems.EventSystem));
            var system=events.GetComponent<UnityEngine.EventSystems.EventSystem>();
            var systems=(System.Collections.IList)typeof(UnityEngine.EventSystems.EventSystem)
                .GetField("m_EventSystems",BindingFlags.Static|BindingFlags.NonPublic).GetValue(null);
            // EditMode does not invoke MonoBehaviour.OnEnable for this runtime component.
            if(!systems.Contains(system)) typeof(UnityEngine.EventSystems.EventSystem)
                .GetMethod("OnEnable",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(system,null);
            UnityEngine.EventSystems.EventSystem.current=system;
        }
        [TearDown] public void RestoreEventSystem()
        {
            typeof(UnityEngine.EventSystems.EventSystem).GetMethod("OnDisable",BindingFlags.Instance|BindingFlags.NonPublic)
                .Invoke(events.GetComponent<UnityEngine.EventSystems.EventSystem>(),null);
            Object.DestroyImmediate(events);
            if(previousEvents!=null) UnityEngine.EventSystems.EventSystem.current=previousEvents;
        }
        private static void Invoke(PlacementSandboxView view,string method) => typeof(PlacementSandboxView)
            .GetMethod(method,BindingFlags.NonPublic|BindingFlags.Instance).Invoke(view,null);

        [Test] public void BoardObjectButtonsToggleExistingWindowsAndKeepTheBoardUnchanged()
        {
            var root=new GameObject("BoardObjectDock-QA");
            try
            {
                var view=root.AddComponent<PlacementSandboxView>();if(view.Match==null)Invoke(view,"Awake");
                Assert.That(view.InventoryWindowVisible,Is.True);
                Assert.That(view.SynergyWindowVisible,Is.True);Assert.That(view.TacticalPerkWindowVisible,Is.False);
                int cells=view.Player.BoardCells.Count;int units=view.Player.Units.Count;
                var bag=view.BoardObjectButton(BoardObjectWindow.Inventory);
                var dex=view.BoardObjectButton(BoardObjectWindow.Synergies);
                var gift=view.BoardObjectButton(BoardObjectWindow.TacticalPerks);
                var pending=gift.transform.Find("PendingPerk").gameObject;
                Assert.That(pending.activeSelf,Is.False);
                var top=(RectTransform)dex.transform;var middle=(RectTransform)gift.transform;var bottom=(RectTransform)bag.transform;
                Assert.That(top.anchoredPosition.y,Is.GreaterThan(middle.anchoredPosition.y));
                Assert.That(middle.anchoredPosition.y,Is.GreaterThan(bottom.anchoredPosition.y));
                Assert.That(top.anchoredPosition.x,Is.EqualTo(bottom.anchoredPosition.x));
                Assert.That(middle.anchoredPosition.x,Is.LessThan(top.anchoredPosition.x));
                bag.onClick.Invoke();Assert.That(view.InventoryWindowVisible,Is.False);
                bag.onClick.Invoke();Assert.That(view.InventoryWindowVisible,Is.True);
                dex.onClick.Invoke();Assert.That(view.SynergyWindowVisible,Is.False);Assert.That(view.InventoryWindowVisible,Is.True);
                dex.onClick.Invoke();Assert.That(view.SynergyWindowVisible,Is.True);
                gift.onClick.Invoke();Assert.That(view.TacticalPerkWindowVisible,Is.True);Assert.That(view.InventoryWindowVisible,Is.True);
                var panel=root.GetComponentsInChildren<RectTransform>(true).Single(r=>r.name=="TacticalPerks");
                Assert.That(panel.anchoredPosition,Is.EqualTo(Vector2.zero));
                var close=panel.Find("보드 보기").GetComponent<UnityEngine.UI.Button>();
                close.onClick.Invoke();Invoke(view,"UpdateTacticalPerksUI");Assert.That(view.TacticalPerkWindowVisible,Is.False);
                view.Player.Perks.SetOffers(view.Match.RoundNumber,new[]{TacticalPerks.Partners,TacticalPerks.Evolution,TacticalPerks.Refit});
                Invoke(view,"UpdateTacticalPerksUI");Invoke(view,"UpdateBoardObjectDock");
                Assert.That(view.TacticalPerkWindowVisible,Is.True);
                Assert.That(pending.activeSelf,Is.True);
                close.onClick.Invoke();Invoke(view,"UpdateTacticalPerksUI");Assert.That(view.TacticalPerkWindowVisible,Is.False);
                Assert.That(view.Player.Perks.Offers.Count,Is.EqualTo(3));
                gift.onClick.Invoke();Assert.That(view.TacticalPerkWindowVisible,Is.True);
                view.Player.Perks.Select(TacticalPerks.Partners);
                Invoke(view,"UpdateTacticalPerksUI");Invoke(view,"UpdateBoardObjectDock");
                Assert.That(pending.activeSelf,Is.False);
                Assert.That(view.Player.BoardCells.Count,Is.EqualTo(cells));Assert.That(view.Player.Units.Count,Is.EqualTo(units));
                Assert.That(bag.GetComponent<PlacementDragToken>(),Is.Null);
                Assert.That(dex.GetComponent<PlacementDragToken>(),Is.Null);
                Assert.That(gift.GetComponent<PlacementDragToken>(),Is.Null);
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test] public void SynergyObjectsFollowOwnerAndFreeRerollsRestoreNormalCost()
        {
            var root=new GameObject("SynergyObjectTest");
            try
            {
                var view=root.AddComponent<PlacementSandboxView>();
                if(view.Match==null) Invoke(view,"Awake");
                const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
                var render=typeof(PlacementSandboxView).GetMethod("RenderSynergyObjects",flags);
                var reroll=typeof(PlacementSandboxView).GetMethod("RenderFreeReroll",flags);
                void Show(bool own,int tier,int points) => render.Invoke(view,new object[]{
                    view.Match,view.Match.RoundNumber,own,tier,points,3,0,default(AdversitySettlement),tier,32,10});
                var nodes=root.GetComponentsInChildren<RectTransform>(true);
                var chest=nodes.Single(r=>r.name=="AdversityChest");
                var flask=nodes.Single(r=>r.name=="VenomFlask");
                var hint=nodes.Single(r=>r.name=="SynergyObjectHint");
                var cost=nodes.Single(r=>r.name=="Reroll").GetComponentInChildren<UnityEngine.UI.Text>(true);
                Show(true,4,18);
                Assert.That(chest.anchoredPosition.y,Is.LessThan(flask.anchoredPosition.y));
                reroll.Invoke(view,new object[]{2,2});
                Assert.That(cost.text,Is.EqualTo("무료 ×2"));
                var events=chest.GetComponent<UnityEngine.EventSystems.EventTrigger>();
                events.OnPointerEnter(new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current));
                Invoke(view,"TickSynergyObjects");
                Assert.That(hint.gameObject.activeSelf,Is.True);
                if(SystemInfo.graphicsDeviceType!=UnityEngine.Rendering.GraphicsDeviceType.Null) Capture(root,"synergy-chest");
                var flaskEvents=flask.GetComponent<UnityEngine.EventSystems.EventTrigger>();
                flaskEvents.OnPointerEnter(new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current));
                Invoke(view,"TickSynergyObjects");
                Assert.That(hint.Find("Heading").GetComponent<UnityEngine.UI.Text>().text,Does.Contain("맹독"));
                if(SystemInfo.graphicsDeviceType!=UnityEngine.Rendering.GraphicsDeviceType.Null) Capture(root,"synergy-flask");
                Show(false,4,18);
                Assert.That(hint.gameObject.activeSelf||chest.gameObject.activeSelf||flask.gameObject.activeSelf,Is.False);
                Show(true,0,18);
                Assert.That(chest.gameObject.activeSelf && !flask.gameObject.activeSelf,Is.True);
                Show(true,0,0);
                Assert.That(chest.gameObject.activeSelf,Is.False);
                reroll.Invoke(view,new object[]{1,2});
                Assert.That(cost.text,Is.EqualTo("무료"));
                reroll.Invoke(view,new object[]{0,2});
                Assert.That(cost.text,Is.EqualTo("2G"));
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test] public void TraitPortraitsExcludeBenchWhileHoverIncludesItAndInactiveUniqueSortsLast()
        {
            var root=new GameObject("TraitHoverTest");
            try
            {
                var view=root.AddComponent<PlacementSandboxView>();
                if(view.Match==null) Invoke(view,"Awake");
                var catalog=PokeChess.Content.GameContent.CreateCatalog();
                view.Player.SetProgress(5,0,5);
                void Add(string id,UnitPlacement placement) => SharedPoolSystem.RegisterUnit(view.Match,
                    catalog.CreateUnit(id,id,"p1",UnitRank.One,0,placement),id);
                Add("bulbasaur",UnitPlacement.OnBoard(new BoardPosition(1,1)));
                Add("caterpie",UnitPlacement.OnBoard(new BoardPosition(3,1)));
                Add("ekans",UnitPlacement.OnBoard(new BoardPosition(5,1)));
                Add("paras",UnitPlacement.OnBench(0));
                Invoke(view,"Render");
                Assert.That(view.SynergyDisplay.IndexOf("교란자"),Is.LessThan(view.SynergyDisplay.IndexOf("스타팅")));
                var row=root.GetComponentsInChildren<RectTransform>().Single(r=>r.name=="SynergyRow_0");
                Assert.That(row.Find("Name").GetComponent<UnityEngine.UI.Text>().text,Is.EqualTo("교란자"));
                row.GetComponent<UnityEngine.EventSystems.EventTrigger>().OnPointerEnter(
                    new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current));
                var nodes=root.GetComponentsInChildren<RectTransform>();
                Assert.That(nodes.Count(r=>r.name=="OwnedBackground"),Is.EqualTo(2));
                Assert.That(nodes.Where(r=>r.name=="TraitHighlight").Select(r=>r.parent.name),
                    Is.EquivalentTo(new[]{"Unit_caterpie","Unit_ekans","Unit_paras"}));
                if(SystemInfo.graphicsDeviceType!=UnityEngine.Rendering.GraphicsDeviceType.Null) Capture(root,"trait-hover");
                view.BoardObjectButton(BoardObjectWindow.Synergies).onClick.Invoke();
                Assert.That(root.GetComponentsInChildren<RectTransform>().Any(r=>r.name=="TraitHighlight"),Is.False);
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test] public void OverlappingBoardingAndMountainTilesKeepBothSymbolsVisible()
        {
            var root=new GameObject("SharedTileTest");
            try
            {
                var view=root.AddComponent<PlacementSandboxView>();
                if(view.Match==null) Invoke(view,"Awake");
                var catalog=PokeChess.Content.GameContent.CreateCatalog();
                view.Player.SetProgress(5,0,3);
                var center=new BoardPosition(4,2);
                var rear=PokeChess.Core.Battle.SynergySystem.MountainProtectionTiles(center,1).First();
                void Add(string id,BoardPosition cell)=>SharedPoolSystem.RegisterUnit(view.Match,
                    catalog.CreateUnit(id,id,"p1",UnitRank.One,0,UnitPlacement.OnBoard(cell)),id);
                Add("snorlax",center);
                Add("lapras",new BoardPosition(rear.Column-1,rear.Row));
                Invoke(view,"Render");
                var boarding=root.GetComponentsInChildren<RectTransform>().Single(t=>t.name=="BoardingTargetTile");
                var mountain=boarding.parent.Find("MountainProtectionTile");
                Assert.That(mountain.Find("TileSymbol").gameObject.activeInHierarchy,Is.True);
                Assert.That(boarding.Find("TileSymbol").gameObject.activeInHierarchy,Is.True);
                if(SystemInfo.graphicsDeviceType!=UnityEngine.Rendering.GraphicsDeviceType.Null) Capture(root,"unique-shared");
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test] public void PreparationBadgesIdentifyBothProtectedAlliesAndPassenger()
        {
            var root=new GameObject("TraitBadgeTest");
            try
            {
                var view=root.AddComponent<PlacementSandboxView>();
                if(view.Match==null) Invoke(view,"Awake");
                var catalog=PokeChess.Content.GameContent.CreateCatalog();
                view.Player.SetProgress(5,0,7);
                void Add(string id,BoardPosition cell)=>SharedPoolSystem.RegisterUnit(view.Match,
                    catalog.CreateUnit(id,id,"p1",UnitRank.One,0,UnitPlacement.OnBoard(cell)),id);
                var center=new BoardPosition(4,2);
                var rear=PokeChess.Core.Battle.SynergySystem.MountainProtectionTiles(center,1).ToArray();
                Add("snorlax",center);
                Add("lapras",new BoardPosition(0,2));
                view.BoardObjectButton(BoardObjectWindow.Inventory).onClick.Invoke();
                Invoke(view,"Render");
                var tiles=root.GetComponentsInChildren<RectTransform>()
                    .Where(r=>r.name=="MountainProtectionTile" || r.name=="BoardingTargetTile").ToArray();
                Assert.That(tiles.Length,Is.EqualTo(3));
                Assert.That(tiles.All(t=>t.Find("TileSymbol").gameObject.activeInHierarchy),Is.True);
                Assert.That(tiles.SelectMany(t=>t.GetComponentsInChildren<UnityEngine.UI.Graphic>()).Any(g=>g.raycastTarget),Is.False);
                if(SystemInfo.graphicsDeviceType!=UnityEngine.Rendering.GraphicsDeviceType.Null) Capture(root,"unique-empty");
                Add("caterpie",rear[0]);
                Add("ekans",rear[1]);
                Add("paras",new BoardPosition(1,2));
                Add("nidoran-f",new BoardPosition(1,0));
                Add("nidoran-m",new BoardPosition(3,0));
                Invoke(view,"Render");
                Assert.That(tiles.All(t=>t.Find("TileSymbol").gameObject.activeInHierarchy),Is.True);
                Invoke(view,"TickTraitFeedback");
                foreach(var pulse in root.GetComponentsInChildren<RectTransform>().Where(r=>r.name=="TierPulse"))
                    pulse.gameObject.SetActive(false); // Capture the settled board in EditMode.
                var marks=root.GetComponentsInChildren<RectTransform>().Where(r=>r.name=="Relation").ToArray();
                Assert.That(marks.Select(r=>r.parent.name),Is.EquivalentTo(new[]{
                    "Unit_nidoran-f","Unit_nidoran-m"}));
                Assert.That(marks.All(r=>r.Find("Effect").GetComponent<UnityEngine.UI.Graphic>().isActiveAndEnabled),Is.True);
                Assert.That(marks.Any(r=>r.GetComponent<UnityEngine.UI.Image>().enabled),Is.False);
                if(SystemInfo.graphicsDeviceType!=UnityEngine.Rendering.GraphicsDeviceType.Null) Capture(root,"trait-badges");
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test] public void CaptureBoardObjectDockAndWindows()
        {
            if(SystemInfo.graphicsDeviceType==UnityEngine.Rendering.GraphicsDeviceType.Null)Assert.Ignore("Requires graphics device for UI capture.");
            var root=new GameObject("BoardObjectDock-Capture");
            try
            {
                var view=root.AddComponent<PlacementSandboxView>();if(view.Match==null)Invoke(view,"Awake");
                Invoke(view,"UpdateTacticalPerksUI");Invoke(view,"UpdateBoardObjectDock");Capture(root,"board-objects");
                var bag=view.BoardObjectButton(BoardObjectWindow.Inventory);
                UnityEngine.EventSystems.ExecuteEvents.Execute(bag.gameObject,
                    new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current),UnityEngine.EventSystems.ExecuteEvents.pointerEnterHandler);
                Invoke(view,"UpdateBoardObjectDock");Capture(root,"board-objects-hover");
                UnityEngine.EventSystems.ExecuteEvents.Execute(bag.gameObject,
                    new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current),UnityEngine.EventSystems.ExecuteEvents.pointerExitHandler);
                view.BoardObjectButton(BoardObjectWindow.Inventory).onClick.Invoke();Capture(root,"board-objects-inventory");
                var catalog=PokeChess.Content.GameContent.CreateCatalog();
                SharedPoolSystem.RegisterUnit(view.Match,catalog.CreateUnit("dock-preview","bulbasaur","p1",
                    PokeChess.Core.Pokemon.UnitRank.One,0,PokeChess.Core.Pokemon.UnitPlacement.OnBoard(new PokeChess.Core.Pokemon.BoardPosition(2,0))),"bulbasaur");
                view.BoardObjectButton(BoardObjectWindow.Synergies).onClick.Invoke();Capture(root,"board-objects-synergies");
                view.BoardObjectButton(BoardObjectWindow.TacticalPerks).onClick.Invoke();Capture(root,"board-objects-perks");
                view.Player.Perks.SetOffers(view.Match.RoundNumber,new[]{TacticalPerks.Partners,TacticalPerks.Evolution,TacticalPerks.Refit});
                Invoke(view,"UpdateTacticalPerksUI");Invoke(view,"UpdateBoardObjectDock");
                root.GetComponentsInChildren<RectTransform>(true).Single(r=>r.name=="TacticalPerks").Find("보드 보기").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                Invoke(view,"UpdateTacticalPerksUI");Invoke(view,"UpdateBoardObjectDock");Capture(root,"board-objects-perk-pending");
                if(!view.SynergyWindowVisible)view.BoardObjectButton(BoardObjectWindow.Synergies).onClick.Invoke();
                var render=typeof(PlacementSandboxView).GetMethod("RenderSynergyObjects",BindingFlags.NonPublic|BindingFlags.Instance);
                render.Invoke(view,new object[]{view.Match,view.Match.RoundNumber,true,4,18,6,0,default(AdversitySettlement),2,32,10});
                var nodes=root.GetComponentsInChildren<RectTransform>(true);
                Assert.That(nodes.Any(r=>r.name=="SynergyEffects"),Is.False);
                Assert.That(nodes.Single(r=>r.name=="AdversityChest").gameObject.activeSelf,Is.True);
                Assert.That(nodes.Single(r=>r.name=="VenomFlask").gameObject.activeSelf,Is.True);
                Capture(root,"board-objects-synergy-effects");
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test] public void SelectionButtonsChooseAndOwnedCardsShowFullDescriptions()
        {
            var root=new GameObject("TacticalPerkUI-QA");
            try
            {
                var view=root.AddComponent<PlacementSandboxView>();
                if(view.Match==null)Invoke(view,"Awake");
                var state=view.Player.Perks;
                state.SetOffers(view.Match.RoundNumber,new[]{TacticalPerks.Evolution,TacticalPerks.Supply,TacticalPerks.Refit});
                Invoke(view,"UpdateTacticalPerksUI");
                var panel=root.GetComponentsInChildren<RectTransform>(true).Single(r=>r.name=="TacticalPerks");
                Assert.That(panel.gameObject.activeSelf,Is.True);
                for(int offset=0;offset<TacticalPerks.All.Count;offset+=3)
                {
                    state.SetOffers(view.Match.RoundNumber,TacticalPerks.All.Skip(offset).Take(3).Select(p=>p.Id).ToArray());
                    Invoke(view,"UpdateTacticalPerksUI");
                    foreach(var text in panel.GetComponentsInChildren<UnityEngine.UI.Text>())
                        if(text.name=="Description")Assert.That(text.preferredHeight,Is.LessThanOrEqualTo(text.rectTransform.rect.height+1),text.text);
                }
                state.SetOffers(view.Match.RoundNumber,new[]{TacticalPerks.Evolution,TacticalPerks.Supply,TacticalPerks.Refit});
                Invoke(view,"UpdateTacticalPerksUI");
                var button=panel.Find("PerkChoice2/Select").GetComponent<UnityEngine.UI.Button>();
                Assert.That(button.interactable,Is.True);button.onClick.Invoke();
                Assert.That(state.Selected,Does.Contain(TacticalPerks.Refit));Assert.That(view.Player.ItemInventory.Count,Is.EqualTo(1));
                Invoke(view,"UpdateTacticalPerksUI");
                Assert.That(panel.gameObject.activeSelf,Is.False);
            }
            finally { Object.DestroyImmediate(root); }
        }

        // Run with a graphics device to inspect the actual in-game canvas.
        [Test] public void CardBorderAndBadgeColorsCanChangeWithoutChangingOffers()
        {
            var root=new GameObject("TacticalPerkStyle-QA");
            try
            {
                var view=root.AddComponent<PlacementSandboxView>();if(view.Match==null)Invoke(view,"Awake");
                var offers=new[]{TacticalPerks.Partners,TacticalPerks.Evolution,TacticalPerks.Refit};
                view.Player.Perks.SetOffers(view.Match.RoundNumber,offers);
                Invoke(view,"UpdateTacticalPerksUI");
                var panel=root.GetComponentsInChildren<RectTransform>(true).Single(r=>r.name=="TacticalPerks");
                var first=panel.Find("PerkChoice0/CardFrame").GetComponent<TacticalPerkCardGraphic>();
                var second=panel.Find("PerkChoice1/CardFrame").GetComponent<TacticalPerkCardGraphic>();
                var badge=panel.Find("PerkChoice1/CategoryBadge").GetComponent<TacticalPerkCardGraphic>();
                Assert.That(first.BorderColor,Is.Not.EqualTo(second.BorderColor));
                Assert.That(panel.Find("PerkChoice0/Category").GetComponent<UnityEngine.UI.Text>().text,Is.EqualTo("브론즈"));
                Assert.That(panel.Find("PerkChoice1/Category").GetComponent<UnityEngine.UI.Text>().text,Is.EqualTo("골드"));
                Assert.That(panel.Find("PerkChoice2/Category").GetComponent<UnityEngine.UI.Text>().text,Is.EqualTo("실버"));
                var style=new TacticalPerkCardStyle {BorderColor=new Color(.75f,.55f,.2f),BadgeColor=new Color(.2f,.45f,.35f),BadgeTextColor=Color.white};
                view.SetTacticalPerkCardStyle(1,style);
                Invoke(view,"UpdateTacticalPerksUI");
                Assert.That(second.BorderColor,Is.EqualTo(style.BorderColor));
                Assert.That(badge.SurfaceColor,Is.EqualTo(style.BadgeColor));
                Assert.That(first.BorderColor,Is.Not.EqualTo(style.BorderColor));
                Assert.That(view.Player.Perks.Offers,Is.EqualTo(offers));
                Assert.That(view.Player.Perks.Selected,Is.Empty);
                panel.Find("PerkChoice1/Select").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                Assert.That(view.Player.Perks.Selected,Does.Contain(TacticalPerks.Evolution));
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test] public void RefitShowsThreeFixedOptionsAndConsumesOnlyConfirmedChoice()
        {
            var root=new GameObject("Refit-UI");
            try
            {
                var view=root.AddComponent<PlacementSandboxView>();
                if(view.Match==null) Invoke(view,"Awake");
                var state=view.Player.Perks;
                state.SetOffers(view.Match.RoundNumber,new[]{TacticalPerks.Refit});
                TacticalPerks.Choose(view.Match,view.Player.PlayerId,TacticalPerks.Refit,state.Revision);
                Invoke(view,"BeginInventoryRefit");
                var slot=root.GetComponentsInChildren<UnityEngine.UI.Button>(true).Single(b=>b.name=="InventoryItem_1");
                var buttons=(UnityEngine.UI.Button[])typeof(PlacementSandboxView)
                    .GetField("refitOptions",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(view);
                slot.onClick.Invoke();
                Assert.That(buttons.Count(b=>b.gameObject.activeInHierarchy && b.interactable),Is.EqualTo(3));
                string[] Labels()=>buttons.Select(b=>b.GetComponentInChildren<UnityEngine.UI.Text>().text).ToArray();
                var initial=Labels();
                Assert.That(initial.Distinct().Count(),Is.EqualTo(3));
                if(SystemInfo.graphicsDeviceType!=UnityEngine.Rendering.GraphicsDeviceType.Null) Capture(root,"refit-options");
                Invoke(view,"CancelInventoryRefit");
                Assert.That(view.Player.Perks.RefitPreparations,Is.Zero);
                Invoke(view,"BeginInventoryRefit");
                slot.onClick.Invoke();
                Assert.That(Labels(),Is.EqualTo(initial));
                buttons[1].onClick.Invoke();
                Assert.That(view.Player.Perks.RefitPreparations,Is.EqualTo(1));
                Assert.That(initial[1],Does.Contain(ItemCatalog.DisplayName(view.Player.Perks.RefitToItem)));
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test] public void CaptureTacticalPerkSelectionAndOwnedPanel()
        {
            if(SystemInfo.graphicsDeviceType==UnityEngine.Rendering.GraphicsDeviceType.Null)Assert.Ignore("Requires graphics device for UI capture.");
            var root=new GameObject("TacticalPerkUI-Capture");
            try
            {
                var view=root.AddComponent<PlacementSandboxView>();if(view.Match==null)Invoke(view,"Awake");
                var perks = view.Player.Perks;
                perks.SetOffers(view.Match.RoundNumber,new[]{TacticalPerks.Evolution,TacticalPerks.Supply,TacticalPerks.CustomSupply});
                perks.ReplacementPool = TacticalPerks.All.Where(p=>p.Tier==TacticalPerkTier.Gold && p.RequiredTrait==null).Select(p=>p.Id).ToArray();
                Invoke(view,"UpdateTacticalPerksUI");Capture(root,"selection");
                var panel=root.GetComponentsInChildren<RectTransform>(true).Single(r=>r.name=="TacticalPerks");
                var hover=panel.Find("PerkChoice1/Select").GetComponent<UnityEngine.EventSystems.EventTrigger>();
                hover.triggers.First(e=>e.eventID==UnityEngine.EventSystems.EventTriggerType.PointerEnter).callback
                    .Invoke(new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current));
                Invoke(view,"UpdateTacticalPerksUI");Capture(root,"selection-hover");
                var replace = panel.Find("PerkChoice0/교체").GetComponent<UnityEngine.UI.Button>();
                Assert.That(replace.gameObject.activeInHierarchy,Is.True);
                replace.onClick.Invoke();
                Assert.That(perks.Offers,Does.Not.Contain(TacticalPerks.Evolution));
                Assert.That(replace.gameObject.activeInHierarchy,Is.False);
                panel.Find("PerkChoice2/Select").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                typeof(PlacementSandboxView).GetField("perksExpanded",BindingFlags.NonPublic|BindingFlags.Instance).SetValue(view,true);
                Invoke(view,"UpdateTacticalPerksUI");Capture(root,"owned");
                var picker = panel.Find("PerkComponentPicker");
                Assert.That(picker.gameObject.activeInHierarchy,Is.True);
                var claim = picker.Find("재료 받기").GetComponent<UnityEngine.UI.Button>();
                Assert.That(claim.interactable, Is.False);
                picker.GetChild(0).GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                Assert.That(view.Player.ItemInventory, Is.Empty);
                Assert.That(claim.interactable, Is.True);
                claim.onClick.Invoke();
                Assert.That(view.Player.ItemInventory.Count,Is.EqualTo(1));
                Assert.That(picker.gameObject.activeInHierarchy,Is.True);
                Assert.That(claim.interactable,Is.False);
                picker.GetChild(0).GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                claim.onClick.Invoke();
                Assert.That(view.Player.ItemInventory.Distinct().Count(),Is.EqualTo(2));
                Assert.That(picker.gameObject.activeInHierarchy,Is.False);
            }
            finally { Object.DestroyImmediate(root); }
        }
        private static void Capture(GameObject root,string name)
        {
            var canvas=root.GetComponentInChildren<Canvas>();var scaler=canvas.GetComponent<UnityEngine.UI.CanvasScaler>();
            var cameraObject=new GameObject("TacticalPerkCaptureCamera");var camera=cameraObject.AddComponent<Camera>();
            var target=new RenderTexture(1280,720,24);var previous=RenderTexture.active;Texture2D image=null;
            try
            {
                target.Create();camera.targetTexture=target;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Color.black;
                scaler.enabled=false;canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=1;canvas.scaleFactor=1;
                Canvas.ForceUpdateCanvases();camera.Render();RenderTexture.active=target;
                image=new Texture2D(1280,720,TextureFormat.RGBA32,false);image.ReadPixels(new Rect(0,0,1280,720),0,0);image.Apply();
                string directory=Path.GetFullPath("TestResults/TacticalPerks");Directory.CreateDirectory(directory);File.WriteAllBytes(Path.Combine(directory,name+".png"),image.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active=previous;camera.targetTexture=null;Object.DestroyImmediate(cameraObject);
                if(image!=null)Object.DestroyImmediate(image);target.Release();Object.DestroyImmediate(target);
            }
        }
    }
}
