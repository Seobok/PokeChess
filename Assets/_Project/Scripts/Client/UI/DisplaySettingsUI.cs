using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace PokeChess.Client.UI
{
    public sealed partial class PlacementSandboxView
    {
        private Action discardDisplayChanges;

        private void BuildDisplayTab(RectTransform page)
        {
            var modes = new[]{FullScreenMode.FullScreenWindow, FullScreenMode.Windowed, FullScreenMode.ExclusiveFullScreen};
            var names = new[]{"테두리 없는 창","창 모드","전체 화면"};
            var rates = new[]{30,60,120,-1};
            var desktop = new Vector2Int(Screen.currentResolution.width,Screen.currentResolution.height);
            var current = new Vector2Int(Screen.width,Screen.height);
            var sizes = Screen.resolutions.Select(r=>new Vector2Int(r.width,r.height))
                .Where(s=>s.x>=800 && s.y>=600).Append(desktop).Append(current)
                .Where(s=>s.x>0 && s.y>0).Distinct().OrderBy(s=>s.x).ThenBy(s=>s.y).ToList();
            int mode = Mathf.Clamp(PlayerPrefs.GetInt(Pref+"Mode",Array.IndexOf(modes,Screen.fullScreenMode)),0,2);
            int rate = Mathf.Clamp(Array.IndexOf(rates,PlayerPrefs.GetInt(Pref+"FPS",60)),0,3);
            bool sync = PlayerPrefs.GetInt(Pref+"Sync",QualitySettings.vSyncCount)>0;
            int size = sizes.IndexOf(new Vector2Int(PlayerPrefs.GetInt(Pref+"Width",current.x),PlayerPrefs.GetInt(Pref+"Height",current.y)));
            if (size<0) size = Mathf.Max(0,sizes.IndexOf(current));
            HudImage("Note",page,new Vector2(660,70),new Vector2(0,-124),new Color32(239,245,251,255));
            HudImage("Accent",page,new Vector2(4,70),new Vector2(-328,-124),settingsBlue);
            var status = Label("DisplayStatus",page,"",15,new Vector2(624,60),new Vector2(0,-124));
            status.alignment = TextAnchor.MiddleLeft;
            status.color = settingsBlue;
            Action refresh = null;
            void Option(string title,float y,int count,Func<int> get,Action<int> set,Func<string> format)
            {
                SettingLabel(page,title,y);
                HudImage("Line",page,new Vector2(660,1),new Vector2(0,y-32),new Color32(172,193,213,255));
                var text = Label(title,page,"",16,new Vector2(196,40),new Vector2(183,y));
                text.color = settingsInk;
                void Change(int step)
                {
                    set((get()+count+step)%count);
                    refresh();
                    status.text="변경 후 화면 적용을 눌러 주세요";
                }
                SettingsButton(page,"<",new Vector2(60,y),new Vector2(48,42),()=>Change(-1));
                SettingsButton(page,">",new Vector2(306,y),new Vector2(48,42),()=>Change(1));
                refresh += ()=>text.text=format();
            }
            Option("화면 모드",138,3,()=>mode,v=>mode=v,()=>names[mode]);
            Option("해상도",73,sizes.Count,()=>size,v=>size=v,()=>sizes[size].x+" × "+sizes[size].y);
            Option("최대 FPS",8,4,()=>rate,v=>{rate=v;sync=false;},()=>sync?"모니터 주사율":rates[rate]<0?"무제한":rates[rate].ToString());
            Option("수직 동기화",-57,2,()=>sync?1:0,v=>sync=v==1,()=>sync?"켜짐":"꺼짐");
            void Apply()
            {
                QualitySettings.vSyncCount = sync ? 1 : 0;
                Application.targetFrameRate = sync ? -1 : rates[rate];
                if (!Application.isEditor)
                    Screen.SetResolution(sizes[size].x,sizes[size].y,modes[mode]);
            }
            var applied = (mode,size,rate,sync);
            discardDisplayChanges = ()=>{
                (mode,size,rate,sync) = applied;
                refresh();
                status.text="최대 FPS를 변경하면 수직 동기화가 꺼집니다.\n적용하지 않은 변경 사항은 창을 닫으면 취소됩니다.";
            };
            void SaveDisplay()
            {
                applied = (mode,size,rate,sync);
                PlayerPrefs.SetInt(Pref+"Mode",mode);
                PlayerPrefs.SetInt(Pref+"Width",sizes[size].x);
                PlayerPrefs.SetInt(Pref+"Height",sizes[size].y);
                PlayerPrefs.SetInt(Pref+"FPS",rates[rate]);
                PlayerPrefs.SetInt(Pref+"Sync",sync?1:0);
                PlayerPrefs.Save();
                Apply();
                status.text = Application.isEditor ? "저장 완료 · 화면 모드와 해상도는 빌드에서 적용됩니다" : "화면 설정을 적용했습니다";
            }
            SettingsButton(page,"화면 적용",new Vector2(30,-222),new Vector2(124,42),SaveDisplay,"Primary");
            status.text="최대 FPS를 변경하면 수직 동기화가 꺼집니다.\n적용하지 않은 변경 사항은 창을 닫으면 취소됩니다.";
            resetSettings[1] = ()=>{
                mode=0;size=Mathf.Max(0,sizes.IndexOf(desktop));rate=1;sync=false;
                refresh();
                status.text="기본값을 사용하려면 화면 적용을 눌러 주세요";
            };
            refresh();
            if (PlayerPrefs.HasKey(Pref+"Mode")) Apply();
        }
    }
}
