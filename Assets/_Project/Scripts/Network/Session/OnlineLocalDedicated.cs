using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using Unity.Netcode.Transports.UTP;

namespace PokeChess.Network.Session
{
    public sealed partial class OnlineConnection
    {
        public static bool UseLocalDedicatedServer {get;set;}=true;
        public bool MatchPresentationReady=>StartInfo!=null&&(StartInfo.localServerPort==0||(State==ConnectionState.Connected&&StateSynchronized));
        private bool localDedicated,localSwitching;
        private System.Diagnostics.Process launchedServer;
        private string launchPath;
        private double localConnectDeadline;
        private RemoteServerSettings remoteSettings;
        private string remotePreparedMatch;
        private readonly PokeChess.Core.Match.GameMessageAssembler gameAssembler=new PokeChess.Core.Match.GameMessageAssembler();
        private void OnFragmentedGameMessage(ulong sender,Unity.Netcode.FastBufferReader reader)
        {
            if(sender!=Unity.Netcode.NetworkManager.ServerClientId||IsHost)return;
            try{
                int size=reader.Length-reader.Position;if(size<1||size>PokeChess.Core.Match.GameMessageWire.HeaderSize+PokeChess.Core.Match.GameMessageWire.ChunkSize)throw new System.IO.InvalidDataException("InvalidGameFragment");
                var packet=new byte[size];reader.ReadBytesSafe(ref packet,size);
                bool complete=gameAssembler.Add(packet,Time.realtimeSinceStartupAsDouble,out var kind,out var raw);
                using(var receipt=new Unity.Netcode.FastBufferWriter(12,Unity.Collections.Allocator.Temp)){receipt.WriteValueSafe(BitConverter.ToInt64(packet,6));receipt.WriteValueSafe(BitConverter.ToInt32(packet,22));manager.CustomMessagingManager.SendNamedMessage(PokeChess.Core.Match.GameMessageWire.ReceiptName,sender,receipt,Unity.Netcode.NetworkDelivery.ReliableSequenced);}
                if(!complete)return;
                var json=new UTF8Encoding(false,true).GetString(raw);
                if(kind==PokeChess.Core.Match.GameMessageKind.Snapshot)ApplySnapshot(JsonUtility.FromJson<PokeChess.Core.Match.MatchStateSnapshot>(json));
                else if(kind==PokeChess.Core.Match.GameMessageKind.Ack)ReceiveAck(JsonUtility.FromJson<PokeChess.Core.Match.CommandAck>(json));
                else {var batch=JsonUtility.FromJson<PokeChess.Core.Match.CombatBatch>(json);if(batch?.protocol!=1||batch.frames==null||batch.frames.Length>3)throw new System.IO.InvalidDataException("InvalidCombatBatch");foreach(var frame in batch.frames)ApplyCombat(frame);}
            }catch(Exception e){Debug.LogWarning("Game receive failed match="+StartInfo?.matchId+" reason="+e.Message);Error="GameReceiveProtocolError";SyncFeedback=Error;State=ConnectionState.Failed;manager.Shutdown();gameAssembler.Clear();}
        }
        private async Task CancelPreparedRemoteServer()
        {
            if(remoteSettings==null||remotePreparedMatch==null||localDedicated||session==null)return;
            var match=remotePreparedMatch;remotePreparedMatch=null;
            try{await RemoteServerApi.Post<string>(remoteSettings,RemoteServerApi.RoomPath(session.Id)+"/matches/"+Uri.EscapeDataString(match)+"/cancel");}
            catch(Exception){Debug.LogWarning("Remote start cancellation could not be confirmed; server startup timeout will clean up.");}
        }
        private async void RecoverLocalHandoff()
        {
            localSwitching=true;
            try {
                await session.RefreshAsync();
                var info=JsonUtility.FromJson<MatchStartInfo>(SessionValue("matchStart")??"");
                if(LobbyState!=LobbyPhase.Started||info==null||info.localServerPort<=0||info.gameVersion!=Application.version||info.ruleVersion!=RulesVersion||!info.players.Contains(session.CurrentPlayer.Id))throw new InvalidOperationException("LocalHandoffUnavailable");
                await SwitchToLocalServer(info);
            }catch(Exception e){Error=e.Message;State=ConnectionState.Failed;}
            finally{localSwitching=false;}
        }
        private static string LocalDirectory=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PokeChess","LocalServers");
        private static string ServerExecutable=>Path.Combine(LocalDirectory,"Build","PokeChessServer.exe");

        private async Task PrepareLocalServer(MatchStartInfo info)
        {
            remoteSettings=RemoteServerSettings.Load();
            if(remoteSettings!=null){
                info.remoteServer=true;remotePreparedMatch=info.matchId;
                var allocation=await RemoteServerApi.Post<RemoteAllocation>(remoteSettings,RemoteServerApi.RoomPath(session.Id)+"/start",info);
                if(allocation==null||allocation.matchId!=info.matchId||allocation.port<1024||allocation.port>65535||allocation.address!=remoteSettings.serverCommonName)throw new InvalidOperationException("InvalidRemoteAllocation");
                info.localServerPort=allocation.port;info.serverAddress=allocation.address;return;
            }
            if(!File.Exists(ServerExecutable))throw new InvalidOperationException("LocalServerBuildMissing: "+ServerExecutable);
            Directory.CreateDirectory(LocalDirectory);
            int port;using(var socket=new UdpClient(new IPEndPoint(IPAddress.Loopback,0)))port=((IPEndPoint)socket.Client.LocalEndPoint).Port;
            info.localServerPort=port;
            launchPath=Path.Combine(LocalDirectory,info.matchId+".json");
            var data=new LocalServerLaunch{start=info,port=port,tokens=info.players.Select(_=>Guid.NewGuid().ToString("N")+Guid.NewGuid().ToString("N")).ToArray(),readyPath=launchPath+".ready"};
            File.WriteAllText(launchPath,JsonUtility.ToJson(data));
            launchedServer=System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo{FileName=ServerExecutable,Arguments="-batchmode -nographics -pokechess-server \""+launchPath+"\" -logFile \""+launchPath+".log\"",UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=Path.GetDirectoryName(ServerExecutable)});
            double deadline=Time.realtimeSinceStartupAsDouble+30;
            while(true){
                if(launchedServer==null||launchedServer.HasExited)throw new InvalidOperationException("LocalServerExited: "+launchPath+".log");
                try{if(File.Exists(data.readyPath)&&File.ReadAllText(data.readyPath)==info.matchId)break;}catch(IOException){}
                if(Time.realtimeSinceStartupAsDouble>deadline)throw new TimeoutException("LocalServerStartupTimeout");
                await Awaitable.NextFrameAsync();
            }
        }
        private async Task SwitchToLocalServer(MatchStartInfo info)
        {
            localSwitching=true;
            try {
                string address="127.0.0.1",token;
                if(info.remoteServer){
                    remoteSettings=RemoteServerSettings.Load()??throw new InvalidOperationException("RemoteServerSettingsMissing");
                    var admission=await RemoteServerApi.Post<RemoteAdmission>(remoteSettings,RemoteServerApi.RoomPath(session.Id)+"/matches/"+Uri.EscapeDataString(info.matchId)+"/ticket");
                    if(admission==null||admission.matchId!=info.matchId||admission.playerId!=session.CurrentPlayer.Id||admission.port!=info.localServerPort||admission.expiresAt<=DateTimeOffset.UtcNow.ToUnixTimeSeconds()||string.IsNullOrEmpty(admission.token)||admission.address!=remoteSettings.serverCommonName)throw new InvalidOperationException("InvalidRemoteAdmission");
                    address=admission.address;token=admission.token;
                }else{
                    var path=Path.Combine(LocalDirectory,info.matchId+".json");
                    var launch=JsonUtility.FromJson<LocalServerLaunch>(File.ReadAllText(path));
                    int seat=Array.IndexOf(launch.start.players,session.CurrentPlayer.Id);
                    if(seat<0||launch.start.matchId!=info.matchId||launch.port!=info.localServerPort)throw new InvalidOperationException("LocalServerAdmissionMissing");
                    token=launch.tokens[seat];
                }
                localDedicated=true;wasHosting=false;identityBound=false;State=ConnectionState.Connecting;
                UnregisterGameMessages();manager.Shutdown();while(manager.ShutdownInProgress)await Awaitable.NextFrameAsync();
                var transport=(UnityTransport)manager.NetworkConfig.NetworkTransport;
                transport.SetConnectionData(address,(ushort)info.localServerPort);
                transport.UseEncryption=info.remoteServer;
                if(info.remoteServer)transport.SetClientSecrets(remoteSettings.serverCommonName,remoteSettings.caCertificate);
                manager.NetworkConfig.ConnectionApproval=true;
                manager.NetworkConfig.ConnectionData=Encoding.UTF8.GetBytes(JsonUtility.ToJson(new LocalServerAdmission{playerId=session.CurrentPlayer.Id,token=token}));
                StartInfo=info;localConnectDeadline=Time.realtimeSinceStartupAsDouble+30;
                if(!manager.StartClient())throw new InvalidOperationException("LocalServerConnectFailed");
                RegisterGameMessages();
                remotePreparedMatch=null;
            }catch(Exception e){Error=e.Message;SyncFeedback=e.Message;State=ConnectionState.Failed;StopLocalServer();}
            finally{localSwitching=false;}
        }
        private void UpdateLocalServer()
        {
            if(localSwitching||!localDedicated)return;
            if(gameAssembler.Expire(Time.realtimeSinceStartupAsDouble)&&State==ConnectionState.Connected){Debug.LogWarning("Game reassembly timed out; requesting baseline match="+StartInfo?.matchId);if(PendingCommand!=null)_=RetryPendingCommandAsync();else _=RequestStateSyncAsync();}
            if(State==ConnectionState.Connecting){
                if(manager.IsConnectedClient){identityBound=true;State=ConnectionState.Connected;nextMatchSync=0;localConnectDeadline=Time.realtimeSinceStartupAsDouble+65;SyncFeedback="Waiting for players and initial server state…";}
                else if(Time.realtimeSinceStartupAsDouble>localConnectDeadline){Error="LocalServerConnectTimeout";SyncFeedback=Error;State=ConnectionState.Failed;manager.Shutdown();}
            }else if(State==ConnectionState.Connected&&!manager.IsConnectedClient){Error="LocalServerConnectionLost"+(string.IsNullOrEmpty(manager.DisconnectReason)?"":":"+manager.DisconnectReason);Debug.LogWarning("Game connection lost match="+StartInfo?.matchId+" reason="+manager.DisconnectReason);SyncFeedback=Error;State=ConnectionState.Failed;}
            else if(State==ConnectionState.Connected&&LocalMatchState==null&&Time.realtimeSinceStartupAsDouble>localConnectDeadline){Error="LocalServerInitialStateTimeout";SyncFeedback=Error;State=ConnectionState.Failed;manager.Shutdown();}
        }
        private void StopLocalServer()
        {
            // An established match belongs to the server, not the launching client.
            bool stopped=launchedServer==null;
            if(launchedServer!=null){
                try{if(!localDedicated&&!launchedServer.HasExited)launchedServer.Kill();stopped=launchedServer.HasExited;}
                catch(InvalidOperationException){stopped=true;}
                catch(System.ComponentModel.Win32Exception e){Debug.LogWarning("Local server cleanup: "+e.Message);}
                finally{launchedServer.Dispose();launchedServer=null;}
            }
            // Never delete credentials or readiness files while the process may still own them.
            if(!localDedicated&&stopped&&launchPath!=null){TryDeleteLocalFile(launchPath);TryDeleteLocalFile(launchPath+".ready");}
        }
        private static void TryDeleteLocalFile(string path){try{File.Delete(path);}catch(IOException e){Debug.LogWarning("Local server cleanup deferred: "+e.Message);}catch(UnauthorizedAccessException e){Debug.LogWarning("Local server cleanup deferred: "+e.Message);}}
    }
}
