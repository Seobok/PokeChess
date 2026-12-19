using PokeChess.Network.Session;
using UnityEngine;
using UnityEngine.UI;

namespace PokeChess.Client.UI
{
    public sealed partial class RoomFlowView
    {
        private RectTransform profileEditor;
        private InputField nicknameInput;
        private Text profilePrompt;
        private readonly Image[] iconChoices=new Image[RoomMember.AvatarCount];
        private int selectedIcon;

        private void BuildProfileEditor(Transform parent)
        {
            profileEditor=ProfileOverlay(parent,"ProfileEditor",new Color32(10,18,43,195));
            var card=ProfileRect(profileEditor,"Profile",496,520);
            card.gameObject.AddComponent<Image>().color=new Color32(27,39,72,255);
            profilePrompt=ProfileText(card,"닉네임과 프로필 아이콘",23,460,222);
            var input=ProfileRect(card,"Nickname",380,48,166);
            input.gameObject.AddComponent<Image>();
            var label=ProfileText(input,"",21,360,0);
            label.resizeTextForBestFit=false;
            label.color=new Color32(27,39,72,255);
            nicknameInput=input.gameObject.AddComponent<NicknameInputField>();
            nicknameInput.textComponent=label;
            nicknameInput.characterLimit=RoomMember.MaxNicknameLength;
            for(int i=0;i<iconChoices.Length;i++)
            {
                int index=i;
                var choice=ProfileRect(card,"Choice"+i,68,68,(i%5-(i>=15 ? 1.5f : 2f))*80,92-i/5*76);
                iconChoices[i]=choice.gameObject.AddComponent<Image>();
                var icon=ProfileRect(choice,"Icon",62,62).gameObject.AddComponent<Image>();
                icon.preserveAspect=true;
                icon.sprite=profileIcons[i];
                choice.gameObject.AddComponent<Button>().onClick.AddListener(()=>SelectProfileIcon(index));
            }
            var cancel=ProfileRect(card,"Cancel",180,48,-100,-210);
            cancel.gameObject.AddComponent<Image>().color=new Color32(78,94,127,255);
            ProfileText(cancel,"취소",21,160,0);
            cancel.gameObject.AddComponent<Button>().onClick.AddListener(()=>profileEditor.gameObject.SetActive(false));
            var save=ProfileRect(card,"Save",180,48,100,-210);
            save.gameObject.AddComponent<Image>().color=new Color32(29,130,95,255);
            ProfileText(save,"저장",21,160,0);
            save.gameObject.AddComponent<Button>().onClick.AddListener(async ()=>
            {
                var name=nicknameInput.text.Trim();
                if(!RoomMember.ValidNickname(name)){profilePrompt.text=$"닉네임을 1~{RoomMember.MaxNicknameLength}자로 입력해 주세요";return;}
                if(OnlineConnection.Instance.LobbyBusy)return;
                profilePrompt.text="저장 중…";
                bool saved=await OnlineConnection.Instance.SaveProfileAsync(name,selectedIcon);
                if(this==null)return;
                if(saved)profileEditor.gameObject.SetActive(false);
                else profilePrompt.text="저장하지 못했습니다. 다시 시도해 주세요";
            });
        }

        private void SelectProfileIcon(int index)
        {
            selectedIcon=index;
            for(int i=0;i<iconChoices.Length;i++)
                iconChoices[i].color=i==index ? new Color32(81,214,163,255) : new Color32(85,105,143,255);
        }

        private void EditProfile(LobbySlot slot)
        {
            profilePrompt.text="닉네임과 프로필 아이콘";
            nicknameInput.text=slot.Name.text;
            SelectProfileIcon(System.Array.IndexOf(profileIcons,slot.Portrait.sprite));
            profileEditor.gameObject.SetActive(true);
        }
    }
}
