using System;
using System.Linq;
using System.Threading.Tasks;
using Unity.Services.Multiplayer;
using UnityEngine;

namespace PokeChess.Network.Session
{
    public sealed partial class OnlineConnection
    {
        private string cachedStartJson, cachedStartId;
        private static string ProfileValue(IReadOnlyPlayer player,string key) =>
            player.Properties.TryGetValue(key,out var value) ? value.Value : null;

        private RoomSnapshot ReadRoom()
        {
            if(session==null)return null;
            string json=SessionValue("matchStart");
            if(json!=cachedStartJson)
            {
                cachedStartJson=json;
                cachedStartId=null;
                if(!string.IsNullOrEmpty(json))
                {
                    try { cachedStartId=JsonUtility.FromJson<MatchStartInfo>(json)?.matchId; }
                    catch(ArgumentException) { /* The lobby handles invalid start data. */ }
                }
            }
            var phase=LobbyState;
            return new RoomSnapshot(session.Name,session.MaxPlayers,session.IsPrivate,session.Code,
                session.Players.Select(p=>
                {
                    bool host=p.Id==session.Host;
                    bool confirmed=phase==LobbyPhase.Started || (phase==LobbyPhase.Starting &&
                        !string.IsNullOrEmpty(cachedStartId) && (host || ProfileValue(p,"startAck")==cachedStartId));
                    return new RoomMember(p.Id,host,PlayerFlag(p,"ready"),PlayerFlag(p,"connected"),
                        ProfileValue(p,"nickname"),int.TryParse(ProfileValue(p,"avatar"),out int icon)?icon:-1,confirmed);
                }).ToArray());
        }

        private static void SetProfile(ISession room,string name,int icon)
        {
            room.CurrentPlayer.SetProperty("nickname",new PlayerProperty(name,VisibilityPropertyOptions.Member));
            room.CurrentPlayer.SetProperty("avatar",new PlayerProperty(icon.ToString(),VisibilityPropertyOptions.Member));
        }

        private static void PublishSavedProfile(ISession room)
        {
            var key="RoomProfile."+room.CurrentPlayer.Id;
            var name=PlayerPrefs.GetString(key);
            int icon=PlayerPrefs.GetInt(key+".icon",-1);
            if(RoomMember.ValidNickname(name) && icon>=0 && icon<RoomMember.AvatarCount)SetProfile(room,name,icon);
        }

        public async Task<bool> SaveProfileAsync(string name,int icon)
        {
            if(session==null || LobbyBusy || !connectedPublished || LobbyState!=LobbyPhase.Waiting ||
                !RoomMember.ValidNickname(name) || icon<0 || icon>=RoomMember.AvatarCount)return false;
            var current=session;
            lobbyPublishing=true;
            try
            {
                SetProfile(current,name,icon);
                await current.SaveCurrentPlayerDataAsync();
                if(current!=session)return false;
                var key="RoomProfile."+current.CurrentPlayer.Id;
                PlayerPrefs.SetString(key,name);
                PlayerPrefs.SetInt(key+".icon",icon);
                PlayerPrefs.Save();
                return true;
            }
            catch(Exception e){Debug.LogWarning("Profile save failed: "+e.GetType().Name);return false;}
            finally {lobbyPublishing=false;}
        }
    }
}
