using System.Linq;
using PokeChess.Network.Session;
using UnityEngine;
using UnityEngine.UI;

namespace PokeChess.Client.UI
{
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class ProfileDisc : MaskableGraphic
    {
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            float radius=rectTransform.rect.width/2;
            mesh.AddVert(Vector3.zero,color,Vector2.zero);
            for(int i=0;i<48;i++)
            {
                float angle=i*Mathf.PI/24;
                mesh.AddVert(new Vector3(Mathf.Cos(angle),Mathf.Sin(angle))*radius,color,Vector2.zero);
                mesh.AddTriangle(0,i+1,(i+1)%48+1);
            }
        }
    }

    public sealed partial class RoomFlowView
    {
        private sealed class LoadingPlayer
        {
            public RectTransform Root;
            public Image Icon;
            public Text Name;
            public ProfileDisc Badge;
            public GameObject Check, Waiting;
            public RectTransform[] Dots=new RectTransform[3];
        }

        private readonly LoadingPlayer[] loadingPlayers=new LoadingPlayer[8];
        private readonly Sprite[] profileIcons=new Sprite[RoomMember.AvatarCount];
        private RectTransform loadingScreen;
        private bool startRequested;
        private string presentedMatch;

        private static RectTransform ProfileRect(Transform parent,string name,float w,float h,float x=0,float y=0)
        {
            var r=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
            r.SetParent(parent,false);
            r.sizeDelta=new Vector2(w,h);
            r.anchoredPosition=new Vector2(x,y);
            return r;
        }

        private static RectTransform ProfileOverlay(Transform parent,string name,Color color)
        {
            var root=ProfileRect(parent,name,0,0);
            root.anchorMin=Vector2.zero;
            root.anchorMax=Vector2.one;
            root.gameObject.AddComponent<Image>().color=color;
            root.gameObject.SetActive(false);
            return root;
        }

        private Text ProfileText(Transform parent,string value,int size,float width,float y)
        {
            var label=ProfileRect(parent,"Label",width,44,0,y).gameObject.AddComponent<Text>();
            label.font=font;
            label.supportRichText=false;
            label.alignment=TextAnchor.MiddleCenter;
            label.resizeTextForBestFit=true;
            label.resizeTextMinSize=10;
            label.resizeTextMaxSize=label.fontSize=size;
            label.horizontalOverflow=HorizontalWrapMode.Wrap;
            label.raycastTarget=false;
            label.text=value;
            return label;
        }

        private void BuildLoadingScreen(Transform parent)
        {
            loadingScreen=ProfileOverlay(parent,"MatchLoading",new Color32(27,39,72,255));
            for(int i=0;i<profileIcons.Length;i++)
                profileIcons[i]=Resources.Load<Sprite>($"PlayerSpectator/SpectatorAvatar{i+1:00}");
            for(int i=0;i<loadingPlayers.Length;i++)
            {
                var player=loadingPlayers[i]=new LoadingPlayer();
                player.Root=ProfileRect(loadingScreen,"Player"+i,208,164);
                var disc=ProfileRect(player.Root,"Portrait",116,116,0,18);
                disc.gameObject.AddComponent<ProfileDisc>().color=new Color32(85,105,143,255);
                player.Icon=ProfileRect(disc,"Icon",94,94).gameObject.AddComponent<Image>();
                player.Icon.preserveAspect=true;
                player.Name=ProfileText(player.Root,"",24,202,-62);
                var rim=ProfileRect(disc,"Status",38,38,43,-43);
                rim.gameObject.AddComponent<ProfileDisc>().color=new Color32(27,39,72,255);
                player.Badge=ProfileRect(rim,"Badge",32,32).gameObject.AddComponent<ProfileDisc>();
                var check=ProfileRect(rim,"Ready",32,32);
                player.Check=check.gameObject;
                ProfileRect(check,"Short",11,4,-5,-2).gameObject.AddComponent<Image>().transform.localRotation=Quaternion.Euler(0,0,-45);
                ProfileRect(check,"Long",18,4,3,1).gameObject.AddComponent<Image>().transform.localRotation=Quaternion.Euler(0,0,45);
                player.Waiting=ProfileRect(rim,"Waiting",32,32).gameObject;
                for(int j=0;j<3;j++)
                {
                    var dot=ProfileRect(player.Waiting.transform,"Dot",5,5,(j-1)*8);
                    dot.gameObject.AddComponent<ProfileDisc>();
                    player.Dots[j]=dot;
                }
            }
        }

        private void RenderLoading(RoomSnapshot room,float time)
        {
            loadingScreen.gameObject.SetActive(true);
            var members=room.Members.OrderByDescending(m=>m.IsHost).ThenBy(m=>m.Id,System.StringComparer.Ordinal).ToArray();
            int columns=members.Length<=4 ? members.Length : (members.Length+1)/2;
            float spacing=Mathf.Min(216,loadingScreen.rect.width/Mathf.Max(1,columns));
            for(int i=0;i<loadingPlayers.Length;i++)
            {
                var player=loadingPlayers[i];
                player.Root.gameObject.SetActive(i<members.Length);
                if(i>=members.Length)continue;
                int row=i/columns, count=Mathf.Min(columns,members.Length-row*columns);
                player.Root.anchoredPosition=new Vector2((i%columns-(count-1)*.5f)*spacing,
                    members.Length<=4 ? 0 : 98-row*196);
                player.Root.localScale=Vector3.one*Mathf.Min(1,spacing/210);
                var member=members[i];
                player.Name.text=member.Nickname;
                player.Icon.sprite=profileIcons[member.Avatar<0 ? i : member.Avatar];
                bool ready=member.StartConfirmed;
                player.Badge.color=ready ? new Color32(46,183,107,255) : new Color32(116,127,148,255);
                player.Check.SetActive(ready);
                player.Waiting.SetActive(!ready);
                if(ready)continue;
                for(int j=0;j<3;j++)
                    player.Dots[j].anchoredPosition=new Vector2((j-1)*8,4*Mathf.Max(0,Mathf.Sin(time*7-j*1.25f)));
            }
        }

        private async void RequestMatchStart()
        {
            var service=OnlineConnection.Instance;
            if(startRequested || service.StartBlockedReason!=null)return;
            startRequested=true;
            startButton.interactable=false;
            RenderLoading(service.Room,Time.unscaledTime);
            try
            {
                await Awaitable.NextFrameAsync();
                if(this!=null)await service.StartMatchAsync();
            }
            finally {startRequested=false;}
        }

        private void UpdateLoading(OnlineConnection service,RoomSnapshot room,bool inMatch)
        {
            if(room==null || service.LobbyState==LobbyPhase.Waiting && service.StartInfo==null)presentedMatch=null;
            bool active=room!=null && !service.IsRecovering &&
                (service.State==ConnectionState.Connected || service.State==ConnectionState.Connecting) &&
                (startRequested || service.LobbyState!=LobbyPhase.Waiting || service.StartInfo!=null);
            if(active && inMatch && service.StateSynchronized && matchClient!=null && matchClient.IsOnlineMatch)
                presentedMatch=service.StartInfo.matchId;
            if(active && (presentedMatch==null || presentedMatch!=service.StartInfo?.matchId))
                RenderLoading(room,Time.unscaledTime);
            else loadingScreen.gameObject.SetActive(false);
            if(room==null || active || service.IsRecovering)profileEditor.gameObject.SetActive(false);
        }
    }
}
