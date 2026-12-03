using System;
using System.Text;
using System.Threading.Tasks;
using System.Security.Cryptography;
using Unity.Services.Authentication;
using UnityEngine;
using UnityEngine.Networking;

namespace PokeChess.Network.Session
{
    // Public configuration. The owner approved this API origin for Unity access-token verification.
    [Serializable] public sealed class RemoteServerSettings
    {
        public string apiUrl,serverCommonName,caCertificate,apiCertificateSha256;
        public static RemoteServerSettings Load()
        {
            var asset=Resources.Load<TextAsset>("RemoteServerSettings");if(asset==null)return null;
            var value=JsonUtility.FromJson<RemoteServerSettings>(asset.text);
            if(value==null||value.apiUrl!="https://175.197.85.70:18443"||value.serverCommonName!="175.197.85.70"||string.IsNullOrWhiteSpace(value.caCertificate)||value.apiCertificateSha256?.Length!=64)throw new InvalidOperationException("InvalidRemoteServerSettings");
            return value;
        }
    }
    [Serializable] internal sealed class RemoteAllocation {public string matchId,address;public int port;}
    [Serializable] internal sealed class RemoteAdmission {public string matchId,playerId,token,address;public int port;public long expiresAt;}
    internal static class RemoteServerApi
    {
        sealed class PinnedCertificate:CertificateHandler
        {
            readonly string expected;public PinnedCertificate(string expected){this.expected=expected;}
            protected override bool ValidateCertificate(byte[] certificateData){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(certificateData)).Replace("-","").Equals(expected,StringComparison.OrdinalIgnoreCase);}
        }
        public static async Task<T> Post<T>(RemoteServerSettings settings,string path,object body=null)
        {
            if(!AuthenticationService.Instance.IsAuthorized)throw new InvalidOperationException("NotAuthenticated");
            using(var request=new UnityWebRequest(settings.apiUrl+path,"POST")){
                request.uploadHandler=new UploadHandlerRaw(Encoding.UTF8.GetBytes(body==null?"{}":JsonUtility.ToJson(body)));
                request.downloadHandler=new DownloadHandlerBuffer();request.timeout=45;request.redirectLimit=0;
                request.certificateHandler=new PinnedCertificate(settings.apiCertificateSha256);
                request.SetRequestHeader("Content-Type","application/json");request.SetRequestHeader("Authorization","Bearer "+AuthenticationService.Instance.AccessToken);
                await request.SendWebRequest();
                if(request.result!=UnityWebRequest.Result.Success)throw new InvalidOperationException("RemoteServerRequestFailed:"+request.responseCode);
                if(typeof(T)==typeof(string))return default;
                return JsonUtility.FromJson<T>(request.downloadHandler.text);
            }
        }
        public static string RoomPath(string room)=>"/v1/rooms/"+Uri.EscapeDataString(room);
    }
}
