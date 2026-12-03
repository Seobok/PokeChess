using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using PokeChess.Core.Match;

namespace PokeChess.Network.Session
{
    // Local-machine development protocol. Credentials never go into session properties.
    [Serializable] public sealed class LocalServerLaunch
    {
        public MatchStartInfo start;
        public int port;
        public string[] tokens;
        public string readyPath;
        public string listenAddress,certificatePath,privateKeyPath;
        public long admissionExpiresAt;
        public int maxLifetimeSeconds;
    }
    [Serializable] public sealed class LocalServerAdmission { public string playerId,token; }

    public sealed class LocalDedicatedServer : MonoBehaviour
    {
        public static bool Requested => Array.IndexOf(Environment.GetCommandLineArgs(), "-pokechess-server") >= 0;
        private NetworkManager network;
        private LocalServerLaunch launch;
        private HostCommandProcessor commands;
        private OnlineCombatRuntime combat;
        private readonly Dictionary<ulong,string> players=new Dictionary<ulong,string>();
        private readonly Dictionary<ulong,string> watchers=new Dictionary<ulong,string>();
        private readonly Dictionary<string,CombatFrame> latest=new Dictionary<string,CombatFrame>();
        private readonly Dictionary<ulong,Queue<double>> rates=new Dictionary<ulong,Queue<double>>();
        private readonly List<CombatFrame> frames=new List<CombatFrame>();
        private bool begun;
        private readonly HashSet<string> admittedPlayers=new HashSet<string>();
        private double started,nextState,nextFrames,finishedAt;
        private MatchPhase deadlinePhase;
        private int deadlineRound;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Boot()
        {
            if(Requested)new GameObject("LocalDedicatedServer").AddComponent<LocalDedicatedServer>();
        }
        private void Start()
        {
            DontDestroyOnLoad(gameObject); Application.runInBackground=true; Application.targetFrameRate=60;
            try {
                var args=Environment.GetCommandLineArgs();int index=Array.IndexOf(args,"-pokechess-server");
                launch=JsonUtility.FromJson<LocalServerLaunch>(File.ReadAllText(args[index+1]));
                if(launch?.start?.players==null||launch.start.players.Length<2||launch.tokens?.Length!=launch.start.players.Length||launch.port<1024||launch.port>65535)throw new InvalidOperationException("Invalid local server launch");
                network=gameObject.AddComponent<NetworkManager>();var transport=gameObject.AddComponent<UnityTransport>();
                var listen=string.IsNullOrEmpty(launch.listenAddress)?"127.0.0.1":launch.listenAddress;
                bool remote=launch.admissionExpiresAt>0;
                if(!remote&&listen!="127.0.0.1")throw new InvalidOperationException("Remote server requires expiring admission and encryption");
                transport.SetConnectionData("127.0.0.1",(ushort)launch.port,listen);
                if(remote){transport.UseEncryption=true;transport.SetServerSecrets(File.ReadAllText(launch.certificatePath),File.ReadAllText(launch.privateKeyPath));}
                network.NetworkConfig=new NetworkConfig{NetworkTransport=transport,EnableSceneManagement=false,ForceSamePrefabs=false,ProtocolVersion=6,ConnectionApproval=true};
                network.ConnectionApprovalCallback=Approve;network.OnClientDisconnectCallback+=Disconnected;
                if(!network.StartServer())throw new InvalidOperationException("ServerStartFailed");
                var messages=network.CustomMessagingManager;
                messages.RegisterNamedMessageHandler("PokeChess.Command.v1",Command);
                messages.RegisterNamedMessageHandler("PokeChess.Watch.v1",Watch);
                started=Time.realtimeSinceStartupAsDouble;
                File.WriteAllText(launch.readyPath+".tmp",launch.start.matchId);
                File.Move(launch.readyPath+".tmp",launch.readyPath);
                Debug.Log("Dedicated server listening on "+listen+":"+launch.port);
            } catch(Exception e){Debug.LogException(e);Application.Quit(1);}
        }
        private void Approve(NetworkManager.ConnectionApprovalRequest request,NetworkManager.ConnectionApprovalResponse response)
        {
            response.Approved=false;response.CreatePlayerObject=false;response.Reason="InvalidAdmission";
            try {
                if(request.Payload.Length>2048)return;
                var proof=JsonUtility.FromJson<LocalServerAdmission>(Encoding.UTF8.GetString(request.Payload));
                if(proof==null||string.IsNullOrEmpty(proof.token)||proof.token.Length>128)return;
                int seat=Array.IndexOf(launch.start.players,proof.playerId);
                string supplied=proof.token;
                if(launch.admissionExpiresAt>0){
                    if(DateTimeOffset.UtcNow.ToUnixTimeSeconds()>=launch.admissionExpiresAt||admittedPlayers.Contains(proof.playerId))return;
                    using(var sha=System.Security.Cryptography.SHA256.Create())supplied=Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(supplied)));
                }
                if(seat<0||!SameToken(supplied,launch.tokens[seat])||players.Values.Contains(proof.playerId))return;
                if(begun){var reason=commands.Reconnect.Reconnect(proof.playerId,network.ServerTime.Time);if(reason!=null){response.Reason=reason;return;}}
                players[request.ClientNetworkId]=proof.playerId;admittedPlayers.Add(proof.playerId);response.Approved=true;response.Reason="";
            } catch(Exception){ }
        }
        private void Disconnected(ulong id)
        {
            if(players.TryGetValue(id,out var player)&&begun){commands.Reconnect.Disconnect(player,network.ServerTime.Time);commands.NotifyHostStateChanged();}
            players.Remove(id);watchers.Remove(id);rates.Remove(id);
        }
        private void Begin()
        {
            var catalog=PokeChess.Content.GameContent.CreateCatalog();
            var match=MatchStateFactory.CreateWithPool(launch.start.matchId,launch.start.players,catalog,PokeChess.Content.GameContent.CreateDefinitions().Select(d=>d.Id),rules:new MatchRules(enableWildRounds:true),matchSeed:(ulong)(Guid.NewGuid().GetHashCode()&int.MaxValue));
            match.TransitionTo(MatchPhase.Starting);match.TransitionTo(MatchPhase.Preparation);
            foreach(var player in launch.start.players)new ShopSystem().RefreshForRound(match,player);
            var rounds=new LocalRoundCoordinator(match,catalog,skillCatalog:PokeChess.Content.GameContent.CreateSkills(),statusCatalog:PokeChess.Content.GameContent.CreateStatuses());
            commands=new HostCommandProcessor(match,catalog,rounds);combat=new OnlineCombatRuntime(rounds,commands);
            combat.FrameProduced+=frame=>{frames.Add(frame);foreach(var id in frame.shadow?new[]{frame.one}:new[]{frame.one,frame.two})latest[id]=frame;};
            begun=true;
            if(launch.admissionExpiresAt>0)File.WriteAllText(launch.readyPath+".started",launch.start.matchId);
            Publish();
        }
        private void Update()
        {
            if(network==null||!network.IsServer)return;
            double now=Time.realtimeSinceStartupAsDouble;
            if(launch.maxLifetimeSeconds>0&&now-started>launch.maxLifetimeSeconds){Application.Quit();return;}
            try {
                if(!begun){if(players.Count==launch.start.players.Length&&players.Keys.All(id=>network.ConnectedClientsIds.Contains(id)))Begin();else if(now-started>60)Application.Quit(2);return;}
                if(commands.Reconnect.Expire(network.ServerTime.Time).Length>0)commands.NotifyHostStateChanged();
                combat.Advance(Time.unscaledDeltaTime);
                if(combat.Clock.Fault!=null)throw combat.Clock.Fault;
                var match=commands.Match;
                if(deadlinePhase!=match.Phase||deadlineRound!=match.RoundNumber){deadlinePhase=match.Phase;deadlineRound=match.RoundNumber;commands.SetPhaseDeadline(match.Phase==MatchPhase.Preparation||match.Phase==MatchPhase.Result?network.ServerTime.Time+combat.Clock.RemainingSeconds:(double?)null);}
                if(now>=nextState){nextState=now+.5;Publish();}
                if(now>=nextFrames){nextFrames=now+.1;foreach(var frame in frames)foreach(var pair in players)if(network.ConnectedClientsIds.Contains(pair.Key)&&Watches(pair.Key,pair.Value,frame))Send("PokeChess.Combat.v1",pair.Key,new CombatBatch{frames=new[]{frame}},65536);frames.Clear();}
                if(match.Phase==MatchPhase.Finished){if(finishedAt==0)finishedAt=now;if(now-finishedAt>15)Application.Quit();}
                else if(players.Count==0){if(finishedAt==0)finishedAt=now;if(now-finishedAt>125)Application.Quit();}else finishedAt=0;
            } catch(Exception e){Debug.LogException(e);Application.Quit(3);}
        }
        private bool Watches(ulong client,string owner,CombatFrame frame){string target=watchers.TryGetValue(client,out var selected)?selected:owner;return target==frame.one||(!frame.shadow&&target==frame.two);}
        private void Publish(){foreach(var pair in players)if(network.ConnectedClientsIds.Contains(pair.Key))Send("PokeChess.StateSnapshot.v2",pair.Key,commands.FullSnapshot(pair.Value),65536);}
        private bool Rate(ulong sender)
        {
            if(!rates.TryGetValue(sender,out var queue))rates[sender]=queue=new Queue<double>();double now=Time.realtimeSinceStartupAsDouble;
            while(queue.Count>0&&now-queue.Peek()>1)queue.Dequeue();if(queue.Count>=20){network.DisconnectClient(sender,"CommandRateLimit");return false;}queue.Enqueue(now);return true;
        }
        private void Command(ulong sender,FastBufferReader reader)
        {
            if(!players.TryGetValue(sender,out var player)||!Rate(sender))return;
            try{var command=JsonUtility.FromJson<MatchCommand>(Read(reader,4096));
                if(command==null)throw new ArgumentException("Missing command");
                if(!begun){Send("PokeChess.Ack.v1",sender,new CommandAck{matchId=launch.start.matchId,commandId=command.commandId,sequence=command.sequence,nextSequence=1,accepted=false,code="MatchNotReady",message="Waiting for all players to connect."},32768);return;}
                var ack=commands.Process(player,command);Send("PokeChess.Ack.v1",sender,ack,32768);combat.CaptureCommandEffects();Publish();if(command.kind==MatchCommandKind.Sync)Baseline(sender,player);}
            catch(Exception){network.DisconnectClient(sender,"MalformedCommand");}
        }
        [Serializable] private sealed class WatchRequest {public string matchId,playerId;}
        private void Watch(ulong sender,FastBufferReader reader)
        {
            if(!begun||!players.TryGetValue(sender,out var player)||!Rate(sender))return;
            try{var request=JsonUtility.FromJson<WatchRequest>(Read(reader,512));if(request.matchId!=launch.start.matchId||!launch.start.players.Contains(request.playerId))return;watchers[sender]=request.playerId;Baseline(sender,player);}catch(Exception){}
        }
        private void Baseline(ulong sender,string player){if(latest.TryGetValue(watchers.TryGetValue(sender,out var selected)?selected:player,out var frame))Send("PokeChess.Combat.v1",sender,new CombatBatch{frames=new[]{frame}},65536);}
        private void Send(string name,ulong recipient,object value,int limit)
        {
            var bytes=Encoding.UTF8.GetBytes(JsonUtility.ToJson(value));if(bytes.Length>limit)throw new InvalidOperationException("MessageTooLarge");
            using(var writer=new FastBufferWriter(bytes.Length+4,Allocator.Temp)){writer.WriteValueSafe(bytes.Length);writer.WriteBytesSafe(bytes);network.CustomMessagingManager.SendNamedMessage(name,recipient,writer,NetworkDelivery.ReliableFragmentedSequenced);}
        }
        private static string Read(FastBufferReader reader,int limit){reader.ReadValueSafe(out int length);if(length<0||length>limit||length>reader.Length-reader.Position)throw new ArgumentException();var bytes=new byte[length];reader.ReadBytesSafe(ref bytes,length);return new UTF8Encoding(false,true).GetString(bytes);}
        private static bool SameToken(string a,string b){if(a==null||b==null||a.Length!=b.Length)return false;int difference=0;for(int i=0;i<a.Length;i++)difference|=a[i]^b[i];return difference==0;}
        private void OnDestroy(){if(network!=null&&network.IsListening)network.Shutdown();try{if(launch!=null)File.Delete(launch.readyPath);}catch(IOException){}catch(UnauthorizedAccessException){}}
    }
}
