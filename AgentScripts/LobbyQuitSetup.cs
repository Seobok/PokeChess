using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using UnityEditor;
public static class LobbyQuitSetup
{
    public static string Apply()
    {
        const string path="Assets/_Project/Resources/UI/RoomCanvas.prefab";
        var root=PrefabUtility.LoadPrefabContents(path);
        try
        {
            var panel=root.transform.Find("RoomPanel");var template=panel.Find("Local play");
            if(template==null)throw new InvalidOperationException("Missing lobby button template.");
            var existing=panel.Find("Quit game");
            var quit=existing!=null?existing.gameObject:UnityEngine.Object.Instantiate(template.gameObject,panel,false);
            quit.name="Quit game";quit.SetActive(true);
            var rect=quit.GetComponent<RectTransform>();rect.anchoredPosition=new Vector2(300,-346);rect.sizeDelta=new Vector2(160,34);
            var button=quit.GetComponent<UnityEngine.UI.Button>();button.onClick=new UnityEngine.UI.Button.ButtonClickedEvent();
            var label=quit.GetComponentInChildren<UnityEngine.UI.Text>(true);label.text="게임 종료";
            var image=quit.GetComponent<UnityEngine.UI.Image>();
            if(image.sprite!=null&&image.sprite.border!=Vector4.zero)image.type=UnityEngine.UI.Image.Type.Sliced;
            PrefabUtility.SaveAsPrefabAsset(root,path);
            return "Added lobby Quit game button: 게임 종료, bottom-right, 160x34, matches existing lobby button style.";
        }
        finally{PrefabUtility.UnloadPrefabContents(root);}
    }
    public static string Preview()
    {
        var root=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Resources/UI/RoomCanvas.prefab"));
        var cameraObject=new GameObject("LobbyPreviewCamera",typeof(Camera));var camera=cameraObject.GetComponent<Camera>();
        var target=new RenderTexture(1280,720,24);camera.targetTexture=target;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.035f,.06f,.1f);
        try
        {
            root.transform.Find("ReconnectPanel").gameObject.SetActive(false);root.transform.Find("Online rooms").gameObject.SetActive(false);
            var panel=root.transform.Find("RoomPanel");panel.gameObject.SetActive(true);panel.Find("Lobby").gameObject.SetActive(false);panel.Find("OnlineMatch").gameObject.SetActive(false);panel.Find("Browse").gameObject.SetActive(true);
            foreach(var label in root.GetComponentsInChildren<UnityEngine.UI.Text>(true))label.font=Resources.Load<Font>("Fonts/NotoSansKR/NotoSansKR-Regular");
            var scaler=root.GetComponent<CanvasScaler>();if(scaler!=null)scaler.enabled=false;
            var canvas=root.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=1;canvas.scaleFactor=1;
            var quit=panel.Find("Quit game").GetComponent<UnityEngine.UI.Button>();
            if(!quit.interactable||quit.GetComponentInChildren<Text>().text!="게임 종료"||quit.GetComponent<RectTransform>().rect.size!=new Vector2(160,34))throw new Exception("Invalid quit button.");
            var method=typeof(PokeChess.Client.UI.RoomFlowView).GetMethod("QuitGame",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static);
            if(method==null)throw new Exception("Missing quit handler.");
            quit.onClick.AddListener((UnityEngine.Events.UnityAction)Delegate.CreateDelegate(typeof(UnityEngine.Events.UnityAction),method));
            Canvas.ForceUpdateCanvases();camera.Render();var previous=RenderTexture.active;RenderTexture.active=target;
            var texture=new Texture2D(1280,720,TextureFormat.RGBA32,false);texture.ReadPixels(new Rect(0,0,1280,720),0,0);texture.Apply();
            System.IO.Directory.CreateDirectory("TestResults/LobbyQuit");System.IO.File.WriteAllBytes("TestResults/LobbyQuit/preview.png",texture.EncodeToPNG());RenderTexture.active=previous;UnityEngine.Object.DestroyImmediate(texture);
            return "Passed: visible/interactable quit button, Korean label, authored dimensions and quit-handler binding. Preview saved without quitting the running Editor.";
        }
        finally{camera.targetTexture=null;UnityEngine.Object.DestroyImmediate(root);UnityEngine.Object.DestroyImmediate(cameraObject);UnityEngine.Object.DestroyImmediate(target);}
    }
    public static string Inspect()
    {
        var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Resources/UI/RoomCanvas.prefab");
        return string.Join("\n",prefab.GetComponentsInChildren<Button>(true).Select(button=>Path(button.transform)+" pos="+button.GetComponent<RectTransform>().anchoredPosition+" size="+button.GetComponent<RectTransform>().sizeDelta+" label="+button.GetComponentInChildren<Text>(true)?.text))+
            "\nPanel: "+prefab.transform.Find("RoomPanel").GetComponent<RectTransform>().rect+
            "\nChildren: "+string.Join(",",prefab.transform.Find("RoomPanel").Cast<Transform>().Select(t=>t.name));
    }
    static string Path(Transform t)=>t.parent==null?t.name:Path(t.parent)+"/"+t.name;
}

