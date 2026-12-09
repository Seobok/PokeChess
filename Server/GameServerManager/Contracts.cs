namespace PokeChess.Server.Manager;

public sealed class ManagerOptions
{
    public string ProjectId {get;set;}="";
    public string EnvironmentId {get;set;}="";
    public string GameVersion {get;set;}="";
    public string RuleVersion {get;set;}="pokechess-alpha-v8-synergy-v12";
    public string Executable {get;set;}="";
    public string DataDirectory {get;set;}="data";
    public string AdvertisedAddress {get;set;}="";
    public string ListenAddress {get;set;}="0.0.0.0";
    public string ServerCertificatePath {get;set;}="";
    public string ServerPrivateKeyPath {get;set;}="";
    public int FirstPort {get;set;}=17777;
    public int PortCount {get;set;}=4;
    public int MaxServers {get;set;}=2;
    public string[] AllowedStarters {get;set;}=[];
    public bool AllowAnyRoomHost {get;set;}
    public void Validate()
    {
        if(!Guid.TryParse(ProjectId,out _)||!Guid.TryParse(EnvironmentId,out _)||string.IsNullOrWhiteSpace(GameVersion)||string.IsNullOrWhiteSpace(RuleVersion))throw new InvalidOperationException("Configure project, environment and versions.");
        if(!Path.IsPathFullyQualified(Executable)||!File.Exists(Executable)||!File.Exists(ServerCertificatePath)||!File.Exists(ServerPrivateKeyPath))throw new InvalidOperationException("Configure executable and game TLS PEM paths.");
        if(Uri.CheckHostName(AdvertisedAddress)==UriHostNameType.Unknown||!System.Net.IPAddress.TryParse(ListenAddress,out _))throw new InvalidOperationException("Configure server addresses.");
        if(FirstPort<1024||PortCount<1||PortCount>100||FirstPort+PortCount>65536||MaxServers<1||MaxServers>PortCount)throw new InvalidOperationException("Invalid server capacity.");
        if(!AllowAnyRoomHost&&AllowedStarters.Length==0)throw new InvalidOperationException("Configure AllowedStarters or explicitly enable AllowAnyRoomHost.");
        DataDirectory=Path.GetFullPath(DataDirectory);
    }
}
public sealed record MatchInfo(string matchId,string gameVersion,string ruleVersion,string[] players,int localServerPort=0,string serverAddress="",bool remoteServer=true);
public sealed record Allocation(string matchId,string address,int port);
public sealed record Admission(string matchId,string playerId,string token,string address,int port,long expiresAt);
public sealed record VerifiedRoom(string Host,string[] Players,bool Ready,string Phase,bool Locked,string Version);
public sealed class ApiFault(int status,string code,int retryAfterSeconds=0):Exception(code){public int Status=>status;public int RetryAfterSeconds=>retryAfterSeconds;}
public interface IUnityAuthority
{
    Task<string> VerifyPlayer(string token,CancellationToken ct);
    Task<VerifiedRoom> GetRoom(string token,string room,CancellationToken ct);
}
