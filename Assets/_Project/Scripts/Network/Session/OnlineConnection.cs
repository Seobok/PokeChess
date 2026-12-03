using System;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Authentication;
using Unity.Services.Multiplayer;

namespace PokeChess.Network.Session
{
    public enum ConnectionState { Idle, Creating, Joining, Connecting, Connected, Leaving, Failed, DisconnectedGrace, Reconnecting, Recovering }

    public sealed partial class OnlineConnection : MonoBehaviour
    {
        private const ushort ProtocolVersion = 6;
        public static bool RequireAccountAdmission { get; set; } = true;
        // Account readiness plus server-issued, nonce-bound peer admission (protocol v6).
        public static Func<bool> AccountAccessAllowed { get; set; } = () => false;
        public static Func<string,string,Task<string>> RequestAccountAdmission { get; set; } = (room,nonce)=>Task.FromResult<string>(null);
        public static Func<string,string,string,string,Task<bool?>> VerifyAccountAdmission { get; set; } = (room,nonce,player,ticket)=>Task.FromResult<bool?>(false);
        public static Func<string,Task<bool>> ValidateAccountHost { get; set; } = player=>Task.FromResult(false);
        private const string RequestMessage = "PokeChess.Connection.Request.v1", ReplyMessage = "PokeChess.Connection.Reply.v1";
        private static OnlineConnection instance;
        public static OnlineConnection Instance
        {
            get { if(instance == null) instance = new GameObject("OnlineConnection").AddComponent<OnlineConnection>(); return instance; }
        }
        private NetworkManager manager;
        private ISession session;
        private Task operation;
        private double sentAt;
        private int sequence;
        private bool messagesRegistered;
        public ConnectionState State { get; private set; }
        public string Error { get; private set; }
        public string Code => session?.Code;
        public string SessionId => session?.Id;
        public RoomSnapshot Room => session == null ? null : new RoomSnapshot(session.Name,session.MaxPlayers,session.IsPrivate,session.Code,
            session.Players.Select(p=>new RoomMember(p.Id,p.Id==session.Host,PlayerFlag(p,"ready"),PlayerFlag(p,"connected"))).ToArray());
        public bool IsHost => manager != null && manager.IsHost;
        public int ConnectedPlayers => manager != null && manager.IsServer ? manager.ConnectedClientsIds.Count : (State == ConnectionState.Connected ? session?.Players.Count ?? 0 : 0);
        public int RequestsReceived { get; private set; }
        public int RepliesReceived { get; private set; }
        public double LastRoundTripMilliseconds { get; private set; }
        public bool IsBusy => operation != null && !operation.IsCompleted;
        private void Awake()
        {
            instance = this; DontDestroyOnLoad(gameObject);
            var obj = new GameObject("NetworkManager"); DontDestroyOnLoad(obj);
            var transport = obj.AddComponent<UnityTransport>(); manager = obj.AddComponent<NetworkManager>();
            manager.NetworkConfig = new NetworkConfig();
            manager.NetworkConfig.NetworkTransport = transport;
            manager.NetworkConfig.EnableSceneManagement = false;
            manager.NetworkConfig.ForceSamePrefabs = false;
            manager.NetworkConfig.ProtocolVersion = ProtocolVersion;
            manager.OnClientDisconnectCallback+=ClientDisconnected;
        }
        private void OnDestroy()
        {
            if(instance == this) instance=null;
            if(manager!=null)manager.OnClientDisconnectCallback-=ClientDisconnected;
            if(manager != null) { if(manager.IsListening)manager.Shutdown(); if(Application.isPlaying)Destroy(manager.gameObject);else DestroyImmediate(manager.gameObject); }
        }
        public Task CreateAsync() => Run(() => ConnectAsync(null));
        public Task CreateRoomAsync(string name,int capacity,bool isPrivate) => Run(()=>ConnectAsync(null,new RoomCreation(name,capacity,isPrivate)));
        public Task JoinAsync(string code) => Run(() => ConnectAsync((code ?? "").Trim().ToUpperInvariant()));
        public Task JoinByIdAsync(string id) => Run(()=>ConnectAsync(id ?? "",byId:true));
        public Task LeaveAsync()
        {
            if(recoveryActive){recoveryGeneration++;recoveryActive=false;networkHandler?.Cancel();operation=LeaveCoreAsync();return operation;}
            return Run(()=>LeaveCoreAsync());
        }
        private Task Run(Func<Task> action)
        {
            if(IsBusy) return operation;
            operation = action(); return operation;
        }
        private async Task ConnectAsync(string code,RoomCreation room=null,bool byId=false)
        {
            if(session != null || manager.IsListening) { Error = "AlreadyConnected"; return; }
            Error = null; RequestsReceived = RepliesReceived = sequence = 0;
            try
            {
                if(!AccountAccessAllowed()) throw new InvalidOperationException("AccountLoginRequired");
                if(!AuthenticationService.Instance.IsAuthorized) throw new InvalidOperationException("NotAuthenticated");
                if(code != null && (code.Length == 0 || code.Length > (byId?128:32))) throw new ArgumentException(byId?"InvalidRoomId":"InvalidJoinCode");
                if(room != null)room.Validate();
                State = code == null ? ConnectionState.Creating : ConnectionState.Joining;
                wasHosting=code==null;networkHandler=new ResumableNetworkHandler(manager,wasHosting);
                if(code == null)
                    session = await MultiplayerService.Instance.CreateSessionAsync(new SessionOptions {
                        Name=room?.Name??"PokeChess connection test", MaxPlayers=room?.Capacity??8, IsPrivate=room?.IsPrivate??true,
                        SessionProperties=new Dictionary<string,SessionProperty> {
                            {"gameVersion",new SessionProperty(Application.version,VisibilityPropertyOptions.Public,PropertyIndex.String1)},
                            {"roomKind",new SessionProperty(RoomBrowser.RoomKind,VisibilityPropertyOptions.Public,PropertyIndex.String2)}
                        }
                    }.WithRelayNetwork().WithNetworkHandler(networkHandler));
                else session = byId ? await MultiplayerService.Instance.JoinSessionByIdAsync(code,new JoinSessionOptions().WithNetworkHandler(networkHandler)) : await MultiplayerService.Instance.JoinSessionByCodeAsync(code,new JoinSessionOptions().WithNetworkHandler(networkHandler));
                if (!AccountAccessAllowed()) throw new InvalidOperationException("AccountLoginRequired");
                if(session.Properties.TryGetValue("roomKind",out var kind)==false || kind.Value!=RoomBrowser.RoomKind) throw new InvalidOperationException("RoomAuthenticationModeMismatch");
                if(session.CurrentPlayer.Id!=AuthenticationService.Instance.PlayerId || (RequireAccountAdmission && !await ValidateAccountHost(session.Host))) throw new InvalidOperationException("AccountHostNotVerified");
                if (!AccountAccessAllowed()) throw new InvalidOperationException("AccountLoginRequired");
                session.Deleted += SessionEnded; session.RemovedFromSession += SessionEnded;
                ResetLobby();
                State = ConnectionState.Connecting;
                manager.CustomMessagingManager.RegisterNamedMessageHandler(RequestMessage, OnRequest);
                manager.CustomMessagingManager.RegisterNamedMessageHandler(ReplyMessage, OnReply);
                RegisterGameMessages();
                messagesRegistered = true;
                if(manager.IsHost) State = ConnectionState.Connected;
                else SendProbe();
            }
            catch(Exception error)
            {
                Error = error is SessionException failure ? failure.Error.ToString() : error is InvalidOperationException || error is ArgumentException ? error.Message : error.GetType().Name;
                await CleanupAsync(); State = ConnectionState.Failed;
            }
        }
        public void SendProbe()
        {
            if(manager == null || !manager.IsConnectedClient || manager.IsHost) return;
            using(var writer = new FastBufferWriter(1024, Allocator.Temp))
            {
                writer.WriteValueSafe(ProtocolVersion); writer.WriteValueSafe(Application.version); writer.WriteValueSafe(++sequence);
                sentAt = Time.realtimeSinceStartupAsDouble;
                manager.CustomMessagingManager.SendNamedMessage(RequestMessage,NetworkManager.ServerClientId,writer,NetworkDelivery.ReliableSequenced);
            }
        }
        private void OnRequest(ulong sender, FastBufferReader reader)
        {
            if(State == ConnectionState.Leaving || !manager.IsServer || sender == NetworkManager.ServerClientId) return;
            try
            {
                reader.ReadValueSafe(out ushort version); reader.ReadValueSafe(out string gameVersion); reader.ReadValueSafe(out int id);
                if(version != ProtocolVersion || gameVersion != Application.version) { manager.DisconnectClient(sender,"VersionMismatch"); return; }
                RequestsReceived++; verifiedPeers.Add(sender);
                IssueBindingChallenge(sender);
                using(var writer = new FastBufferWriter(1024,Allocator.Temp))
                {
                    writer.WriteValueSafe(version); writer.WriteValueSafe(gameVersion); writer.WriteValueSafe(id);
                    manager.CustomMessagingManager.SendNamedMessage(ReplyMessage,sender,writer,NetworkDelivery.ReliableSequenced);
                }
            }
            catch(Exception) { manager.DisconnectClient(sender,"InvalidHandshake"); }
        }
        private void OnReply(ulong sender, FastBufferReader reader)
        {
            if(State == ConnectionState.Leaving || manager.IsServer || sender != NetworkManager.ServerClientId) return;
            try
            {
                reader.ReadValueSafe(out ushort version); reader.ReadValueSafe(out string gameVersion); reader.ReadValueSafe(out int id);
                if(version != ProtocolVersion || gameVersion != Application.version) { Error="VersionMismatch"; SessionEnded(); return; }
                if(id != sequence) return;
                RepliesReceived++; LastRoundTripMilliseconds=(Time.realtimeSinceStartupAsDouble-sentAt)*1000;
                State=recoveryActive?ConnectionState.Recovering:ConnectionState.Connected;
            }
            catch(Exception) { Error="InvalidHandshake"; SessionEnded(); }
        }
        private void Update()
        {
            if(localDedicated||localSwitching){UpdateLocalServer();if(!localSwitching&&State==ConnectionState.Connected){UpdateGameCommands();Combat.Advance(Time.unscaledDeltaTime);}return;}
            UpdateReconnect();
            UpdateLobby();
            UpdateGameCommands();
            if(!recoveryActive)Combat.Advance(Time.unscaledDeltaTime);
            if(recoveryActive)return;
            if(session == null || IsBusy || State == ConnectionState.Leaving) return;
            if(!manager.IsListening) { HandleConnectionLoss("ConnectionLost"); }
            else if(State == ConnectionState.Connecting && Time.realtimeSinceStartupAsDouble-sentAt > 15) { Error="HandshakeTimeout"; SessionEnded(); }
        }
        private async void SessionEnded()
        {
            if(localDedicated||localSwitching)return;
            if(IsBusy || State == ConnectionState.Leaving) return;
            if(StartInfo!=null||recoveryActive){await EndRecoveryAsync("HostLost");return;}
            if(Error == null) Error="SessionEnded";
            await LeaveAsync();
        }
        private async Task LeaveCoreAsync() {recoveryGeneration++;ClearRecoveryTicket();recoveryActive=false;State=ConnectionState.Leaving;await CleanupAsync();State=ConnectionState.Idle;}
        private async Task CleanupAsync()
        {
            await CancelPreparedRemoteServer();
            StopLocalServer();localDedicated=false;localSwitching=false;
            networkHandler?.Cancel();
            var old=session; session=null; ResetLobby();
            if(old != null)
            {
                old.Deleted-=SessionEnded; old.RemovedFromSession-=SessionEnded;
                try { if(old.IsHost) await ((IHostSession)old).DeleteAsync(); else await old.LeaveAsync(); }
                catch(Exception error) { Error=Error ?? "Cleanup: " + error.GetType().Name; }
            }
            if(messagesRegistered && manager.CustomMessagingManager != null)
            {
                manager.CustomMessagingManager.UnregisterNamedMessageHandler(RequestMessage);
                manager.CustomMessagingManager.UnregisterNamedMessageHandler(ReplyMessage);
            }
            messagesRegistered=false;
            UnregisterGameMessages();
            if(manager.IsListening) manager.Shutdown();
            // NGO shutdown finishes on a subsequent frame before another connection can start.
            while(manager.ShutdownInProgress) await Task.Yield();
            manager.NetworkConfig.ConnectionApproval=false;
            manager.NetworkConfig.ConnectionData=Array.Empty<byte>();
            ((UnityTransport)manager.NetworkConfig.NetworkTransport).UseEncryption=false;
        }
    }
}
