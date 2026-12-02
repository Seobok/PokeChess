using System;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using PokeChess.Client.UI;
public static class MatchHotkeysQA
{
    public static string Run()
    {
        var root=new GameObject("HotkeyQA");root.SetActive(false);var view=root.AddComponent<PlacementSandboxView>();
        var canvasObject=new GameObject("HotkeyCanvas",typeof(RectTransform),typeof(Canvas),typeof(GraphicRaycaster));
        var canvas=canvasObject.GetComponent<Canvas>();canvas.sortingOrder=32760;
        var cameraObject=new GameObject("HotkeyCamera",typeof(Camera));var camera=cameraObject.GetComponent<Camera>();var renderTarget=new RenderTexture(1280,720,24);camera.targetTexture=renderTarget;
        canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=1;
        var eventsObject=new GameObject("HotkeyEvents",typeof(EventSystem));var previousEvents=EventSystem.current;var events=eventsObject.GetComponent<EventSystem>();typeof(EventSystem).GetMethod("OnEnable",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(events,null);EventSystem.current=events;
        RaycasterManager.GetRaycasters().Add(canvasObject.GetComponent<GraphicRaycaster>());
        var previousKeyboard=Keyboard.current;var keyboard=InputSystem.AddDevice<Keyboard>();
        try
        {
            var type=typeof(PlacementSandboxView);var flags=BindingFlags.Instance|BindingFlags.NonPublic;
            void Set(string name,object value)=>type.GetField(name,flags).SetValue(view,value);
            var handle=type.GetMethod("UpdateMatchHotkeys",flags);Set("canvasRect",canvasObject.GetComponent<RectTransform>());
            GameObject Element(string name,Vector2 position)
            {var go=new GameObject(name,typeof(RectTransform),typeof(Image));go.transform.SetParent(canvasObject.transform,false);var rect=go.GetComponent<RectTransform>();rect.sizeDelta=new Vector2(80,50);rect.anchoredPosition=position;return go;}
            var reroll=Element("Reroll",new Vector2(-250,100)).AddComponent<Button>();var xp=Element("XP",new Vector2(-150,100)).AddComponent<Button>();Set("rerollButton",reroll);Set("xpButton",xp);
            int rerolls=0,purchases=0;reroll.onClick.AddListener(()=>rerolls++);xp.onClick.AddListener(()=>purchases++);
            var unit=Element("Unit",Vector2.zero);var drag=unit.AddComponent<PlacementDragToken>();drag.View=view;drag.UnitId="actual-hover";Set("selectedUnitId","pinned-other");
            var shop=Element("Shop",new Vector2(150,0));var hover=shop.AddComponent<UnitHoverTarget>();hover.View=view;hover.ShopSlot=0;hover.UnitId="shop-offer";
            Canvas.ForceUpdateCanvases();camera.Render();var under=type.GetMethod("UnitUnderPointer",flags);
            string At(GameObject go)=>(string)under.Invoke(view,new object[]{RectTransformUtility.WorldToScreenPoint(camera,go.transform.position)});
            if(At(unit)!="actual-hover")
            {
                var hits=new System.Collections.Generic.List<RaycastResult>();var point=RectTransformUtility.WorldToScreenPoint(camera,unit.transform.position);events.RaycastAll(new PointerEventData(events){position=point},hits);
                throw new Exception("Pointer result="+At(unit)+", point="+point+", depth="+unit.GetComponent<Image>().depth+", hits="+string.Join(",",hits.ConvertAll(h=>h.gameObject.name)));
            }
            if(At(shop)!=null)throw new Exception("Shop offer resolved as a sellable unit.");
            var blocker=Element("Overlay",Vector2.zero);Canvas.ForceUpdateCanvases();camera.Render();if(At(unit)!=null)throw new Exception("Pointer selected unit through overlay.");
            return "Passed: actual pointer target independent of pinned selection, shop offers excluded, and UI overlays block unit targeting.";
        }
        finally
        {
            RaycasterManager.GetRaycasters().Remove(canvasObject.GetComponent<GraphicRaycaster>());
            InputSystem.RemoveDevice(keyboard);if(previousKeyboard!=null)previousKeyboard.MakeCurrent();
            typeof(EventSystem).GetMethod("OnDisable",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(events,null);EventSystem.current=previousEvents;camera.targetTexture=null;UnityEngine.Object.DestroyImmediate(cameraObject);UnityEngine.Object.DestroyImmediate(renderTarget);UnityEngine.Object.DestroyImmediate(eventsObject);UnityEngine.Object.DestroyImmediate(canvasObject);UnityEngine.Object.DestroyImmediate(root);
        }
    }
}


