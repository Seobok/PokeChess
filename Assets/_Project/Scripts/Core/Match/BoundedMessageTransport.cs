using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;

namespace PokeChess.Core.Match
{
    public enum GameMessageKind:byte { Snapshot=1, Ack=2, Combat=3 }

    // Application-level framing is independent of NGO's packet fragmentation.
    public static class GameMessageWire
    {
        public const string Name="PokeChess.Game.Fragment.v1";
        public const string ReceiptName="PokeChess.Game.Receipt.v1";
        public const int ChunkSize=4096,HeaderSize=30,MaxBytes=1048576,MaxEncodedBytes=1048576;
        public static byte[][] Encode(GameMessageKind kind,long id,byte[] raw)
        {
            if(id<=0||raw==null||raw.Length==0||raw.Length>MaxBytes||!ValidKind(kind))throw new InvalidDataException("GameMessageSizeLimit");
            byte[] encoded;
            using(var stream=new MemoryStream()){
                using(var compressor=new DeflateStream(stream,CompressionLevel.Fastest,true))compressor.Write(raw,0,raw.Length);
                encoded=stream.ToArray();
            }
            bool compressed=encoded.Length<raw.Length;if(!compressed)encoded=raw;
            int count=(encoded.Length+ChunkSize-1)/ChunkSize;
            var packets=new byte[count][];
            for(int i=0;i<count;i++)using(var stream=new MemoryStream())using(var writer=new BinaryWriter(stream)){
                writer.Write(0x50434731);writer.Write((byte)kind);writer.Write(compressed);writer.Write(id);
                writer.Write(encoded.Length);writer.Write(raw.Length);writer.Write(i);writer.Write(count);
                writer.Write(encoded,i*ChunkSize,Math.Min(ChunkSize,encoded.Length-i*ChunkSize));packets[i]=stream.ToArray();
            }
            return packets;
        }
        internal static bool ValidKind(GameMessageKind kind)=>kind==GameMessageKind.Snapshot||kind==GameMessageKind.Ack||kind==GameMessageKind.Combat;
    }

    public sealed class GameMessageAssembler
    {
        sealed class Pending {public GameMessageKind Kind;public bool Compressed;public int Raw,Count,Received;public byte[] Bytes;public bool[] Parts;public double Started;}
        readonly Dictionary<long,Pending> pending=new Dictionary<long,Pending>();
        readonly HashSet<long> completed=new HashSet<long>();
        readonly Queue<long> completionOrder=new Queue<long>();
        long completedFloor;
        public int PendingCount=>pending.Count;
        public void Clear(){pending.Clear();completed.Clear();completionOrder.Clear();completedFloor=0;}
        public bool Expire(double now){var old=pending.Where(p=>now-p.Value.Started>15).Select(p=>p.Key).ToArray();foreach(var id in old)pending.Remove(id);return old.Length>0;}
        public bool Add(byte[] packet,double now,out GameMessageKind kind,out byte[] result)
        {
            kind=default;result=null;
            if(packet==null||packet.Length<=GameMessageWire.HeaderSize||packet.Length>GameMessageWire.HeaderSize+GameMessageWire.ChunkSize)throw new InvalidDataException("InvalidFragmentSize");
            using(var stream=new MemoryStream(packet,false))using(var reader=new BinaryReader(stream)){
                if(reader.ReadInt32()!=0x50434731)throw new InvalidDataException("InvalidFragmentProtocol");
                kind=(GameMessageKind)reader.ReadByte();byte codec=reader.ReadByte();long id=reader.ReadInt64();
                int encoded=reader.ReadInt32(),raw=reader.ReadInt32(),index=reader.ReadInt32(),count=reader.ReadInt32();
                if(!GameMessageWire.ValidKind(kind)||codec>1||id<=0||encoded<1||encoded>GameMessageWire.MaxEncodedBytes||raw<1||raw>GameMessageWire.MaxBytes||count!=(encoded+GameMessageWire.ChunkSize-1)/GameMessageWire.ChunkSize||index<0||index>=count||(!Convert.ToBoolean(codec)&&raw!=encoded))throw new InvalidDataException("InvalidFragmentHeader");
                int length=Math.Min(GameMessageWire.ChunkSize,encoded-index*GameMessageWire.ChunkSize);
                if(stream.Length-stream.Position!=length)throw new InvalidDataException("InvalidFragmentLength");
                if(!pending.TryGetValue(id,out var state)){
                    // Only very old completed IDs can be ignored; concurrent priority lanes may complete out of order.
                    if(id<=completedFloor||completed.Contains(id))return false;
                    if(pending.Count>=8||pending.Values.Sum(p=>p.Bytes.Length)+encoded>4*GameMessageWire.MaxEncodedBytes)throw new InvalidDataException("ReassemblyCapacity");
                    state=new Pending{Kind=kind,Compressed=codec==1,Raw=raw,Count=count,Bytes=new byte[encoded],Parts=new bool[count],Started=now};pending.Add(id,state);
                }
                if(state.Kind!=kind||state.Compressed!=(codec==1)||state.Raw!=raw||state.Count!=count||state.Bytes.Length!=encoded)throw new InvalidDataException("FragmentConflict");
                if(state.Parts[index]){for(int i=0;i<length;i++)if(state.Bytes[index*GameMessageWire.ChunkSize+i]!=packet[GameMessageWire.HeaderSize+i])throw new InvalidDataException("DuplicateFragmentConflict");return false;}
                Buffer.BlockCopy(packet,GameMessageWire.HeaderSize,state.Bytes,index*GameMessageWire.ChunkSize,length);state.Parts[index]=true;state.Received++;
                if(state.Received!=count)return false;
                pending.Remove(id);
                if(!state.Compressed)result=state.Bytes;
                else using(var source=new MemoryStream(state.Bytes,false))using(var inflater=new DeflateStream(source,CompressionMode.Decompress)){
                    result=new byte[raw];int offset=0;
                    while(offset<raw){int read=inflater.Read(result,offset,raw-offset);if(read==0)throw new InvalidDataException("TruncatedCompressedMessage");offset+=read;}
                    if(inflater.ReadByte()!=-1)throw new InvalidDataException("DecompressionSizeLimit");
                }
                // Keep a bounded duplicate window without rejecting other in-flight messages.
                completed.Add(id);completionOrder.Enqueue(id);while(completionOrder.Count>512)completed.Remove(completionOrder.Dequeue());
                completedFloor=Math.Max(completedFloor,id-512);return true;
            }
        }
    }

    public sealed class GameMessageOutbox
    {
        sealed class Item {public long Id;public GameMessageKind Kind;public byte[][] Packets;public int Index;public double Created;public int Remaining=>Packets.Skip(Index).Sum(p=>p.Length);}
        readonly Queue<Item> control=new Queue<Item>(),combat=new Queue<Item>();
        Item snapshot,active,paused;
        long nextId;
        readonly Dictionary<(long,int),(int Bytes,double Sent)> inFlight=new Dictionary<(long,int),(int,double)>();
        public int InFlightBytes {get;private set;}
        double tokens=16384,lastPump=-1;
        public const int BytesPerSecond=131072,MaxQueuedBytes=2097152;
        public int QueuedBytes {get;private set;}
        public int PeakQueuedBytes {get;private set;}
        public bool Empty=>QueuedBytes==0;
        public void Enqueue(GameMessageKind kind,byte[] raw,double now)
        {
            var item=new Item{Id=++nextId,Kind=kind,Packets=GameMessageWire.Encode(kind,nextId,raw),Created=now};
            // Owner snapshots can replace only completely unsent snapshots. Acks/events are never discarded.
            int replaced=kind==GameMessageKind.Snapshot&&snapshot!=null?snapshot.Remaining:0;
            if(QueuedBytes-replaced+item.Remaining>MaxQueuedBytes)throw new InvalidDataException("SendBackpressureLimit");
            QueuedBytes-=replaced;QueuedBytes+=item.Remaining;PeakQueuedBytes=Math.Max(PeakQueuedBytes,QueuedBytes);
            if(kind==GameMessageKind.Snapshot)snapshot=item;else if(kind==GameMessageKind.Ack)control.Enqueue(item);else combat.Enqueue(item);
        }
        public int Pump(double now,Action<byte[]> send)
        {
            if(inFlight.Values.Any(p=>now-p.Sent>12))throw new InvalidDataException("FragmentReceiptTimeout");
            if(lastPump>=0)tokens=Math.Min(16384,tokens+Math.Max(0,now-lastPump)*BytesPerSecond);lastPump=now;
            int sent=0;
            while(sent<4){
                if(active!=null&&active.Kind!=GameMessageKind.Ack&&control.Count>0){paused=active;active=control.Dequeue();}
                if(active==null){if(control.Count>0)active=control.Dequeue();else if(paused!=null){active=paused;paused=null;}else if(snapshot!=null){active=snapshot;snapshot=null;}else if(combat.Count>0)active=combat.Dequeue();else break;}
                if(now-active.Created>12)throw new InvalidDataException("SendBackpressureTimeout");
                var packet=active.Packets[active.Index];if(tokens<packet.Length||InFlightBytes+packet.Length>(active.Kind==GameMessageKind.Ack?40960:32768))break;
                send(packet);inFlight[(active.Id,active.Index)]=(packet.Length,now);InFlightBytes+=packet.Length;tokens-=packet.Length;QueuedBytes-=packet.Length;active.Index++;sent++;
                if(active.Index==active.Packets.Length)active=null;
            }
            return sent;
        }
        public void Acknowledge(long id,int index){if(inFlight.TryGetValue((id,index),out var sent)){inFlight.Remove((id,index));InFlightBytes-=sent.Bytes;}}
    }

    public sealed class CombatFrameWindow
    {
        sealed class Window {public CombatFrame Latest;public readonly List<CombatEventView> Events=new List<CombatEventView>();}
        readonly Dictionary<string,Window> pending=new Dictionary<string,Window>();
        readonly Dictionary<string,long> sequences=new Dictionary<string,long>();
        int round=-1;
        public bool Add(CombatFrame frame)
        {
            if(frame.round!=round){pending.Clear();sequences.Clear();round=frame.round;}
            if(!pending.TryGetValue(frame.battleId,out var window)){if(pending.Count>=8)return false;pending[frame.battleId]=window=new Window();}
            if(window.Events.Count+(frame.events?.Length??0)>2048){pending.Remove(frame.battleId);return false;}
            window.Latest=frame;if(frame.events!=null)window.Events.AddRange(frame.events);return true;
        }
        public CombatFrame[] Drain()
        {
            var result=new List<CombatFrame>();
            foreach(var pair in pending){sequences.TryGetValue(pair.Key,out long sequence);sequences[pair.Key]=++sequence;result.Add(pair.Value.Latest.ForTransmission(sequence,pair.Value.Events.ToArray()));}
            pending.Clear();return result.ToArray();
        }
    }
}
