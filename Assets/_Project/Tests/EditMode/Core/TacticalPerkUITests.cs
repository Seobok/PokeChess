using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using PokeChess.Client.UI;
using PokeChess.Core.Match;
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
                var stackRender=typeof(PlacementSandboxView).GetMethod("RenderSynergyStacks",BindingFlags.NonPublic|BindingFlags.Instance);
                stackRender.Invoke(view,new object[]{true,4,1,true,2,1,0,1,1,false,true,false,1,0d,30});
                var effects=root.GetComponentsInChildren<RectTransform>(true).Single(r=>r.name=="SynergyEffects");
                var scroll=effects.GetComponent<UnityEngine.UI.ScrollRect>();
                Assert.That(effects.parent.name,Is.EqualTo("Synergies"));
                Assert.That(scroll.content.rect.height,Is.GreaterThan(scroll.viewport.rect.height));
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
