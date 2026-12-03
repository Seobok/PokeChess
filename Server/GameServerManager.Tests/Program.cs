using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using PokeChess.Server.Manager;

// Subprocess fixture: exercise the real manager's fixed executable/argument launch path.
if(args.Contains("-pokechess-server")){
    var path=args[Array.IndexOf(args,"-pokechess-server")+1];using var data=JsonDocument.Parse(File.ReadAllText(path));
    File.WriteAllText(data.RootElement.GetProperty("readyPath").GetString()!,data.RootElement.GetProperty("start").GetProperty("matchId").GetString());
    await Task.Delay(60000);return;
}
int passed=0;
void Check(bool condition,string label){if(!condition)throw new Exception(label);passed++;Console.WriteLine("PASS "+label);}
void Denied(Action action,string label){try{action();throw new Exception("Expected denial: "+label);}catch(ApiFault){passed++;Console.WriteLine("PASS "+label);}}
async Task DeniedAsync(Func<Task> action,string label){try{await action();throw new Exception("Expected denial: "+label);}catch(ApiFault){passed++;Console.WriteLine("PASS "+label);}}
string B64(byte[] b)=>Convert.ToBase64String(b).TrimEnd('=').Replace('+','-').Replace('/','_');
using var rsa=RSA.Create(2048);var key=rsa.ExportParameters(false);
using var jwks=JsonDocument.Parse(JsonSerializer.Serialize(new{keys=new[]{new{kid="test",kty="RSA",n=B64(key.Modulus!),e=B64(key.Exponent!)}}}));
long now=DateTimeOffset.UtcNow.ToUnixTimeSeconds();
string Token(string project="project",string issuer="https://player-auth.services.api.unity.com",long? exp=null,string alg="RS256"){
    var h=B64(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new{alg,kid="test"})));
    var p=B64(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new{iss=issuer,project_id=project,sub="host",exp=exp??now+100,nbf=now-10})));
    return h+"."+p+"."+B64(rsa.SignData(Encoding.ASCII.GetBytes(h+"."+p),HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1));
}
Check(UnityAuthority.Validate(Token(),jwks.RootElement,"project")=="host","signed token accepted");
Denied(()=>UnityAuthority.Validate(Token(project:"other"),jwks.RootElement,"project"),"wrong project denied");
Denied(()=>UnityAuthority.Validate(Token(issuer:"other"),jwks.RootElement,"project"),"wrong issuer denied");
Denied(()=>UnityAuthority.Validate(Token(exp:now-1),jwks.RootElement,"project"),"expired token denied");
Denied(()=>UnityAuthority.Validate(Token(alg:"none"),jwks.RootElement,"project"),"algorithm substitution denied");
var original=Token().Split('.');original[1]=B64(Encoding.UTF8.GetBytes("{}"));Denied(()=>UnityAuthority.Validate(string.Join('.',original),jwks.RootElement,"project"),"tampered signature denied");
var options=new ManagerOptions{GameVersion="1.0",AllowedStarters=["host"],DataDirectory=Path.Combine(Path.GetTempPath(),"PokeChessManagerTests-"+Guid.NewGuid().ToString("N")),Executable=Path.Combine(AppContext.BaseDirectory,"GameServerManager.Tests.exe"),ServerCertificatePath="test.pem",ServerPrivateKeyPath="test.key",AdvertisedAddress="127.0.0.1",MaxServers=1,FirstPort=29777,PortCount=2};
var room=new VerifiedRoom("host",["host","peer"],true,"Starting",true,"1.0");var match=new MatchInfo(Guid.NewGuid().ToString("N"),"1.0",options.RuleVersion,["host","peer"]);
Allocations.ValidateStart(options,"host",room,match);Check(true,"ready leader allowed");
Denied(()=>Allocations.ValidateStart(options,"peer",room,match),"non-leader denied");
Denied(()=>Allocations.ValidateStart(options,"host",room with{Ready=false},match),"unready denied");
Denied(()=>Allocations.ValidateStart(options,"host",room,match with{players=["host","intruder"]}),"forged roster denied");
Denied(()=>Allocations.ValidateStart(options,"host",room,match with{ruleVersion="wrong"}),"wrong rules denied");
var authority=new FakeAuthority{Room=room};var manager=new Allocations(options,authority,NullLogger<Allocations>.Instance);
await manager.StartAsync(CancellationToken.None);
try{
    var results=await Task.WhenAll(manager.Start("host","not-a-real-token","room",match,default),manager.Start("host","not-a-real-token","room",match,default));
    Check(results[0]==results[1],"duplicate start returns same allocation");
    await DeniedAsync(()=>manager.Start("host","unused","other",match with{matchId=Guid.NewGuid().ToString("N")},default),"capacity enforced");
    await DeniedAsync(()=>manager.Ticket("peer","unused","room",match.matchId,default),"ticket unavailable before Started");
    authority.Room=room with{Phase="Started"};
    var a=await manager.Ticket("host","unused","room",match.matchId,default);var b=await manager.Ticket("peer","unused","room",match.matchId,default);
    Check(a.token!=b.token&&a.playerId=="host"&&b.playerId=="peer","each player receives own ticket");
    Check(!File.ReadAllText(Path.Combine(options.DataDirectory,match.matchId+".json")).Contains(a.token),"launch file contains token hashes only");
    await DeniedAsync(()=>manager.Ticket("intruder","unused","room",match.matchId,default),"non-member ticket denied");
    await DeniedAsync(()=>manager.Cancel("host","unused","room",match.matchId,default),"cannot cancel running match");
    File.WriteAllText(Path.Combine(options.DataDirectory,match.matchId+".json.ready.started"),match.matchId);
    authority.Room=room;
    await DeniedAsync(()=>manager.Cancel("host","unused","room",match.matchId,default),"lobby rollback cannot cancel started server");
}finally{await manager.StopAsync(default);manager.Dispose();}
Console.WriteLine($"{passed} checks passed");
sealed class FakeAuthority:IUnityAuthority
{
    public required VerifiedRoom Room;
    public Task<string> VerifyPlayer(string token,CancellationToken ct)=>Task.FromResult("host");
    public Task<VerifiedRoom> GetRoom(string token,string room,CancellationToken ct)=>Task.FromResult(Room);
}
