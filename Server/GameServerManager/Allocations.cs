using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;

namespace PokeChess.Server.Manager;

public sealed class Allocations(ManagerOptions options,IUnityAuthority authority,ILogger<Allocations> log):BackgroundService
{
    sealed class Entry
    {
        public required string Room,Host,Path;
        public required MatchInfo Match;
        public required string[] Tokens;
        public required int Port;
        public Process? Process;
        public bool Ready;
        public DateTimeOffset Created=DateTimeOffset.UtcNow;
        public long Expiry;
        public TaskCompletionSource<Allocation> Completion=new(TaskCreationOptions.RunContinuationsAsynchronously);
    }
    readonly object gate=new();
    readonly Dictionary<string,Entry> entries=new();
    public static void ValidateStart(ManagerOptions options,string player,VerifiedRoom room,MatchInfo match)
    {
        if(!options.AllowAnyRoomHost&&!options.AllowedStarters.Contains(player))throw new ApiFault(403,"starter_not_allowed");
        if(!room.Players.Contains(player))throw new ApiFault(403,"starter_not_room_member");
        if(room.Host!=player)throw new ApiFault(403,"starter_not_room_host");
        if(!room.Ready)throw new ApiFault(403,"room_players_not_ready");
        if(!room.Locked)throw new ApiFault(403,"room_not_locked");
        if(room.Phase!="Starting")throw new ApiFault(403,"room_not_starting");
        if(match.players==null||match.players.Length<2||match.players.Length>8||match.players.Distinct().Count()!=match.players.Length||!room.Players.SequenceEqual(match.players)||!Guid.TryParseExact(match.matchId,"N",out _)||match.gameVersion!=options.GameVersion||room.Version!=options.GameVersion||match.ruleVersion!=options.RuleVersion)throw new ApiFault(409,"start_mismatch");
    }
    public async Task<Allocation> Start(string player,string bearer,string roomId,MatchInfo match,CancellationToken ct)
    {
        var room=await authority.GetRoom(bearer,roomId,ct);
        try{ValidateStart(options,player,room,match);}
        catch(ApiFault fault){log.LogWarning("Start rejected code={Code} room={Room} match={Match} player={Player} actualHost={Host} allowAnyRoomHost={AllowAny} listedStarter={Listed} ready={Ready} locked={Locked} phase={Phase}",fault.Message,roomId,match.matchId,player,room.Host,options.AllowAnyRoomHost,options.AllowedStarters.Contains(player),room.Ready,room.Locked,room.Phase);throw;}
        Entry entry;bool created=false;
        lock(gate){
            if(entries.TryGetValue(roomId,out var previous)){
                if(previous.Match.matchId!=match.matchId||!previous.Match.players.SequenceEqual(match.players))throw new ApiFault(409,"room_already_allocated");
                entry=previous;
            }else{
                if(entries.Values.Count(Active)>=options.MaxServers||entries.Count>=512)throw new ApiFault(503,"server_capacity");
                var used=entries.Values.Where(Active).Select(e=>e.Port).ToHashSet();int port=Enumerable.Range(options.FirstPort,options.PortCount).FirstOrDefault(p=>!used.Contains(p));
                if(port==0)throw new ApiFault(503,"port_capacity");
                var path=System.IO.Path.Combine(options.DataDirectory,match.matchId+".json");
                entry=new Entry{Room=roomId,Host=player,Match=match,Path=path,Port=port,Tokens=match.players.Select(_=>Convert.ToHexString(RandomNumberGenerator.GetBytes(32))).ToArray(),Expiry=DateTimeOffset.UtcNow.AddSeconds(120).ToUnixTimeSeconds()};
                entries.Add(roomId,entry);created=true;
            }
        }
        if(created)_=Launch(entry); // A canceled HTTP request must not orphan an untracked process.
        return await entry.Completion.Task.WaitAsync(ct);
    }
    async Task Launch(Entry e)
    {
        try{
            Directory.CreateDirectory(options.DataDirectory);
            await File.WriteAllTextAsync(e.Path,JsonSerializer.Serialize(new {start=e.Match,port=e.Port,tokens=e.Tokens.Select(t=>Convert.ToBase64String(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(t)))).ToArray(),readyPath=e.Path+".ready",listenAddress=options.ListenAddress,certificatePath=System.IO.Path.GetFullPath(options.ServerCertificatePath),privateKeyPath=System.IO.Path.GetFullPath(options.ServerPrivateKeyPath),admissionExpiresAt=e.Expiry,maxLifetimeSeconds=7200}));
            var start=new ProcessStartInfo(options.Executable){UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=System.IO.Path.GetDirectoryName(options.Executable)!};
            foreach(var arg in new[]{"-batchmode","-nographics","-pokechess-server",e.Path,"-logFile",e.Path+".log"})start.ArgumentList.Add(arg);
            lock(gate)e.Process=Process.Start(start)??throw new IOException("process_start_failed");
            for(int i=0;i<300;i++){
                if(e.Process.HasExited)throw new IOException("server_exited");
                try{if(File.Exists(e.Path+".ready")&&await File.ReadAllTextAsync(e.Path+".ready")==e.Match.matchId){e.Ready=true;e.Completion.TrySetResult(new Allocation(e.Match.matchId,options.AdvertisedAddress,e.Port));return;}}catch(IOException){}
                await Task.Delay(100);
            }
            throw new TimeoutException();
        }catch(Exception){Kill(e);e.Completion.TrySetException(new ApiFault(503,"server_start_failed"));log.LogWarning("Game server start failed for match {Match}",e.Match.matchId);}
    }
    public async Task<Admission> Ticket(string player,string bearer,string roomId,string matchId,CancellationToken ct)
    {
        var room=await authority.GetRoom(bearer,roomId,ct);
        lock(gate){
            if(!entries.TryGetValue(roomId,out var e)||!e.Ready||e.Match.matchId!=matchId||e.Process==null||e.Process.HasExited||room.Phase!="Started"||!room.Locked||room.Host!=e.Host||!room.Players.SequenceEqual(e.Match.players)||!room.Players.Contains(player))throw new ApiFault(403,"admission_denied");
            if(DateTimeOffset.UtcNow.ToUnixTimeSeconds()>=e.Expiry)throw new ApiFault(410,"admission_expired");
            int seat=Array.IndexOf(e.Match.players,player);if(seat<0)throw new ApiFault(403,"admission_denied");
            return new Admission(matchId,player,e.Tokens[seat],options.AdvertisedAddress,e.Port,e.Expiry);
        }
    }
    public async Task Cancel(string player,string bearer,string roomId,string matchId,CancellationToken ct)
    {
        var room=await authority.GetRoom(bearer,roomId,ct);
        if(room.Host!=player||room.Phase=="Started")throw new ApiFault(403,"cancel_denied");
        lock(gate){if(!entries.TryGetValue(roomId,out var e)||e.Host!=player||e.Match.matchId!=matchId)throw new ApiFault(403,"cancel_denied");if(File.Exists(e.Path+".ready.started")||DateTimeOffset.UtcNow-e.Created>TimeSpan.FromSeconds(90))throw new ApiFault(409,"match_already_running");Kill(e);}
    }
    static void Kill(Entry e){try{if(e.Process is {HasExited:false})e.Process.Kill(true);}catch(InvalidOperationException){} }
    static bool Active(Entry e)=>!e.Completion.Task.IsFaulted&&(e.Process==null||!e.Process.HasExited);
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try{while(!stoppingToken.IsCancellationRequested){await Task.Delay(1000,stoppingToken);lock(gate){foreach(var e in entries.Values.ToArray()){
            if(DateTimeOffset.UtcNow-e.Created>TimeSpan.FromHours(2)||new FileInfo(e.Path+".log") is {Exists:true,Length:>33554432})Kill(e);
            if(!Active(e)&&DateTimeOffset.UtcNow-e.Created>TimeSpan.FromMinutes(5)){
                e.Process?.Dispose();entries.Remove(e.Room);foreach(var path in new[]{e.Path,e.Path+".ready",e.Path+".ready.tmp",e.Path+".ready.started"})try{File.Delete(path);}catch(IOException){}
            }
        }}}}catch(OperationCanceledException){}finally{lock(gate)foreach(var e in entries.Values)Kill(e);}
    }
}
