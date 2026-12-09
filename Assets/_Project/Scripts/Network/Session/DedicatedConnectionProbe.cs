using System;
using System.IO;
using System.Text;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using PokeChess.Core.Match;

namespace PokeChess.Network.Session
{
    // Explicit integration-test entry point; never uses real player credentials.
    public sealed class DedicatedConnectionProbe:MonoBehaviour
    {
        [Serializable] public sealed class Settings{public string playerId,token,matchId,caPath,output;public int port;public bool requireLargeCombat;}
        [Serializable] sealed class Report{public bool success;public string message;}
        public static bool Requested=>Array.IndexOf(Environment.GetCommandLineArgs(),"-pokechess-connection-probe")>=0;
        Settings settings;NetworkManager network;bool sent,accepted,done,largeCombat,purchased;double deadline;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot(){if(Requested)new GameObject("DedicatedConnectionProbe").AddComponent<DedicatedConnectionProbe>();}
        void Start()
        {
            DontDestroyOnLoad(gameObject);Application.runInBackground=true;
            try{
                var args=Environment.GetCommandLineArgs();settings=JsonUtility.FromJson<Settings>(File.ReadAllText(args[Array.IndexOf(args,"-pokechess-connection-probe")+1]));
                network=gameObject.AddComponent<NetworkManager>();var transport=gameObject.AddComponent<UnityTransport>();
                transport.SetConnectionData("127.0.0.1",(ushort)settings.port);transport.UseEncryption=true;transport.SetClientSecrets("175.197.85.70",File.ReadAllText(settings.caPath));
                network.NetworkConfig=new NetworkConfig{NetworkTransport=transport,EnableSceneManagement=false,ForceSamePrefabs=false,ProtocolVersion=7,ConnectionApproval=true,ConnectionData=Encoding.UTF8.GetBytes(JsonUtility.ToJson(new LocalServerAdmission{playerId=settings.playerId,token=settings.token}))};
                if(!network.StartClient())throw new Exception("ClientStartFailed");
                network.CustomMessagingManager.RegisterNamedMessageHandler("PokeChess.StateSnapshot.v2",Snapshot);
                network.CustomMessagingManager.RegisterNamedMessageHandler("PokeChess.Ack.v1",Ack);deadline=Time.realtimeSinceStartupAsDouble+45;
                network.CustomMessagingManager.RegisterNamedMessageHandler(GameMessageWire.Name,Fragment);
            }catch(Exception e){Finish(false,e.Message);}
        }
        void Snapshot(ulong sender,FastBufferReader reader)
        {
            if(sender!=0)return;
            try{
                var owner=JsonUtility.FromJson<MatchStateSnapshot>(Read(reader)).ownerState;
                if(owner.playerId!=settings.playerId||owner.matchId!=settings.matchId)throw new Exception("WrongSnapshotOwner");
                if(!sent){sent=true;var command=new MatchCommand{protocol=1,matchId=settings.matchId,playerId=settings.playerId,commandId=Guid.NewGuid().ToString("N"),kind=MatchCommandKind.BuyXP,sequence=owner.nextSequence,round=owner.round,phase=owner.phase,playerRevision=owner.playerRevision,shopRevision=owner.shopRevision,placementRevision=owner.placementRevision,itemRevision=owner.itemRevision,evolutionRevision=owner.evolutionRevision};
                    var bytes=Encoding.UTF8.GetBytes(JsonUtility.ToJson(command));using(var writer=new FastBufferWriter(bytes.Length+4,Allocator.Temp)){writer.WriteValueSafe(bytes.Length);writer.WriteBytesSafe(bytes);network.CustomMessagingManager.SendNamedMessage("PokeChess.Command.v1",0,writer,NetworkDelivery.ReliableFragmentedSequenced);}
                }else if(accepted&&owner.gold==1){purchased=true;MaybeFinish();}
            }catch(Exception e){Finish(false,e.Message);}
        }
        void Ack(ulong sender,FastBufferReader reader){if(sender!=0)return;try{var ack=JsonUtility.FromJson<CommandAck>(Read(reader));if(!ack.accepted){Finish(false,ack.code);return;}accepted=true;}catch(Exception e){Finish(false,e.Message);}}
        readonly GameMessageAssembler assembler=new GameMessageAssembler();
        void Fragment(ulong sender,FastBufferReader reader)
        {
            if(sender!=0)return;try{var packet=new byte[reader.Length-reader.Position];reader.ReadBytesSafe(ref packet,packet.Length);bool complete=assembler.Add(packet,Time.realtimeSinceStartupAsDouble,out var kind,out var raw);
                using(var receipt=new FastBufferWriter(12,Allocator.Temp)){receipt.WriteValueSafe(BitConverter.ToInt64(packet,6));receipt.WriteValueSafe(BitConverter.ToInt32(packet,22));network.CustomMessagingManager.SendNamedMessage(GameMessageWire.ReceiptName,0,receipt,NetworkDelivery.ReliableSequenced);}if(!complete)return;
                if(kind==GameMessageKind.Combat){largeCombat|=raw.Length>65536;MaybeFinish();return;}
                using(var writer=new FastBufferWriter(raw.Length+4,Allocator.Temp)){writer.WriteValueSafe(raw.Length);writer.WriteBytesSafe(raw);using(var decoded=new FastBufferReader(writer,Allocator.Temp)){if(kind==GameMessageKind.Snapshot)Snapshot(sender,decoded);else if(kind==GameMessageKind.Ack)Ack(sender,decoded);}}
            }catch(Exception e){Finish(false,e.Message);}
        }
        void MaybeFinish(){if(purchased&&(!settings.requireLargeCombat||largeCombat))Finish(true,"Encrypted connection, owner snapshot, BuyXP accepted"+(largeCombat?", fragmented combat >64KiB":""));}
        void Update(){if(!done&&deadline>0&&Time.realtimeSinceStartupAsDouble>deadline)Finish(false,"Timeout: "+network.DisconnectReason);}
        void Finish(bool success,string message){if(done)return;done=true;if(settings!=null)File.WriteAllText(settings.output,JsonUtility.ToJson(new Report{success=success,message=message}));Application.Quit(success?0:1);}
        static string Read(FastBufferReader reader){reader.ReadValueSafe(out int size);if(size<0||size>65536||size>reader.Length-reader.Position)throw new ArgumentException();var bytes=new byte[size];reader.ReadBytesSafe(ref bytes,size);return Encoding.UTF8.GetString(bytes);}
    }
}
