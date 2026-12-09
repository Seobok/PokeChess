using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace PokeChess.Server.Manager;

// Only the fixed Unity origin is contacted. Caller-supplied URLs and JWKS URLs are never used.
public sealed class UnityAuthority(HttpClient http,ManagerOptions options,ILogger<UnityAuthority>? logger=null,Func<TimeSpan,CancellationToken,Task>? delay=null):IUnityAuthority
{
    readonly SemaphoreSlim roomQueries=new(1,1);
    Task Wait(TimeSpan time,CancellationToken ct)=>(delay??Task.Delay)(time,ct);
    readonly SemaphoreSlim refresh=new(1,1);
    JsonElement keys;
    DateTime nextRefresh=DateTime.MinValue;
    public static byte[] Decode(string input)=>Convert.FromBase64String(input.Replace('-','+').Replace('_','/')+new string('=',(4-input.Length%4)%4));
    public async Task<string> VerifyPlayer(string token,CancellationToken ct)
    {
        try {
            if(token.Length>8192)throw new ApiFault(401,"invalid_token");
            var parts=token.Split('.');if(parts.Length!=3)throw new ApiFault(401,"invalid_token");
            using var header=JsonDocument.Parse(Decode(parts[0]));using var payload=JsonDocument.Parse(Decode(parts[1]));
            if(header.RootElement.GetProperty("alg").GetString()!="RS256")throw new ApiFault(401,"invalid_token");
            await refresh.WaitAsync(ct);
            try{if(DateTime.UtcNow>=nextRefresh){using var doc=JsonDocument.Parse(await http.GetStringAsync("https://player-auth.services.api.unity.com/.well-known/jwks.json",ct));keys=doc.RootElement.Clone();nextRefresh=DateTime.UtcNow.AddMinutes(10);}}
            finally{refresh.Release();}
            var player=Validate(token,keys,options.ProjectId);
            using var claims=JsonDocument.Parse(Decode(parts[1]));
            if(!claims.RootElement.TryGetProperty("aud",out var audience)||audience.ValueKind!=JsonValueKind.Array||!audience.EnumerateArray().Any(a=>a.GetString()=="envId:"+options.EnvironmentId))throw new ApiFault(401,"wrong_environment");
            return player;
        }catch(ApiFault){throw;}catch(HttpRequestException){throw new ApiFault(503,"identity_unavailable");}
        catch(OperationCanceledException){throw;}catch{throw new ApiFault(401,"invalid_token");}
    }
    public static string Validate(string token,JsonElement jwks,string project)
    {
        try {
            var p=token.Split('.');if(p.Length!=3||token.Length>8192)throw new FormatException();
            using var h=JsonDocument.Parse(Decode(p[0]));using var b=JsonDocument.Parse(Decode(p[1]));
            if(h.RootElement.GetProperty("alg").GetString()!="RS256")throw new FormatException();
            var kid=h.RootElement.GetProperty("kid").GetString();
            var key=jwks.GetProperty("keys").EnumerateArray().Single(k=>k.GetProperty("kid").GetString()==kid&&k.GetProperty("kty").GetString()=="RSA");
            using var rsa=RSA.Create();rsa.ImportParameters(new RSAParameters{Modulus=Decode(key.GetProperty("n").GetString()!),Exponent=Decode(key.GetProperty("e").GetString()!)});
            if(!rsa.VerifyData(Encoding.ASCII.GetBytes(p[0]+"."+p[1]),Decode(p[2]),HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1))throw new FormatException();
            var claims=b.RootElement;long now=DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            if(claims.GetProperty("iss").GetString()!="https://player-auth.services.api.unity.com"||claims.GetProperty("project_id").GetString()!=project||claims.GetProperty("exp").GetInt64()<=now||(claims.TryGetProperty("nbf",out var nbf)&&nbf.GetInt64()>now))throw new FormatException();
            var player=claims.GetProperty("sub").GetString();if(player==null||!Regex.IsMatch(player,"\\A[a-zA-Z0-9_-]{1,128}\\z"))throw new FormatException();return player;
        }catch{throw new ApiFault(401,"invalid_token");}
    }
    public async Task<VerifiedRoom> GetRoom(string token,string room,CancellationToken ct)
    {
        if(!Regex.IsMatch(room,"\\A[a-zA-Z0-9_-]{1,64}\\z"))throw new ApiFault(400,"invalid_room");
        await roomQueries.WaitAsync(ct);
        try{
        // Includes a quiet interval after the caller's SDK RefreshAsync. No cached authorization.
        await Wait(TimeSpan.FromMilliseconds(1250),ct);
        for(int attempt=1;;attempt++){
        using var request=new HttpRequestMessage(HttpMethod.Get,"https://lobby.services.api.unity.com/v1/"+room);
        request.Headers.Authorization=new AuthenticationHeaderValue("Bearer",token);
        using var response=await http.SendAsync(request,ct);
        logger?.LogInformation("Unity room query room={Room} attempt={Attempt} status={Status}",room,attempt,(int)response.StatusCode);
        if(response.StatusCode==System.Net.HttpStatusCode.TooManyRequests){
            var requested=response.Headers.RetryAfter?.Delta?.TotalSeconds??(response.Headers.RetryAfter?.Date-DateTimeOffset.UtcNow)?.TotalSeconds??1.25*attempt;
            int retry=(int)Math.Ceiling(Math.Max(1.25,requested));
            logger?.LogWarning("Unity room rate limit room={Room} attempt={Attempt} retryAfterSeconds={Retry}",room,attempt,retry);
            if(attempt>=3||retry>5)throw new ApiFault(429,"unity_room_rate_limited",retry);
            await Wait(TimeSpan.FromSeconds(retry),ct);continue;
        }
        if(!response.IsSuccessStatusCode)throw new ApiFault((int)response.StatusCode>=500?503:403,(int)response.StatusCode>=500?"unity_room_unavailable":"room_access_denied");
        using var doc=JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));var data=doc.RootElement;
        if(data.GetProperty("upid").GetString()!=options.ProjectId||data.GetProperty("environmentId").GetString()!=options.EnvironmentId)throw new ApiFault(403,"wrong_project_environment");
        string host=data.GetProperty("hostId").GetString()!;
        var roster=data.GetProperty("players").EnumerateArray().ToArray();
        string Value(JsonElement value,string key)=>value.TryGetProperty("data",out var properties)&&properties.TryGetProperty(key,out var item)?item.GetProperty("value").GetString()??"":"";
        return new VerifiedRoom(host,roster.Select(p=>p.GetProperty("id").GetString()!).OrderBy(p=>p==host?0:1).ThenBy(p=>p,StringComparer.Ordinal).ToArray(),roster.All(p=>Value(p,"connected")=="1"&&(p.GetProperty("id").GetString()==host||Value(p,"ready")=="1")),Value(data,"lobbyPhase"),data.GetProperty("isLocked").GetBoolean(),Value(data,"gameVersion"));
        }
        }finally{roomQueries.Release();}
    }
}
