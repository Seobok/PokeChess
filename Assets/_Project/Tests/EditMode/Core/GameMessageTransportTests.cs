using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using PokeChess.Core.Match;

namespace PokeChess.Core.Tests
{
    public sealed class GameMessageTransportTests
    {
        static byte[] Noise(int size){var bytes=new byte[size];new System.Random(1234).NextBytes(bytes);return bytes;}
        [Test] public void LargeMessageRoundTripsWithReorderedAndDuplicateFragments()
        {
            var raw=Noise(240000);var packets=GameMessageWire.Encode(GameMessageKind.Combat,1,raw);Assert.That(packets.Length,Is.GreaterThan(16));
            var receiver=new GameMessageAssembler();byte[] result=null;int completions=0;
            foreach(var packet in packets.Reverse()){
                if(receiver.Add(packet,0,out var kind,out var decoded)){result=decoded;completions++;Assert.That(kind,Is.EqualTo(GameMessageKind.Combat));}
                Assert.That(receiver.Add(packet,0,out _,out _),Is.False);
            }
            CollectionAssert.AreEqual(raw,result);Assert.That(completions,Is.EqualTo(1));Assert.That(receiver.PendingCount,Is.Zero);
        }
        [Test] public void CompressedMessageRoundTripsAndRejectsDecompressionOverflow()
        {
            var raw=new byte[240000];var packets=GameMessageWire.Encode(GameMessageKind.Snapshot,1,raw);Assert.That(packets.Length,Is.EqualTo(1));
            Assert.That(new GameMessageAssembler().Add(packets[0],0,out _,out var result),Is.True);CollectionAssert.AreEqual(raw,result);
            // Header declares fewer decoded bytes than the compressed data actually expands to.
            Buffer.BlockCopy(BitConverter.GetBytes(10),0,packets[0],18,4);
            Assert.Throws<InvalidDataException>(()=>new GameMessageAssembler().Add(packets[0],0,out _,out _));
        }
        [Test] public void RejectsOversizedMessageAndMalformedFragment()
        {
            Assert.Throws<InvalidDataException>(()=>GameMessageWire.Encode(GameMessageKind.Combat,1,new byte[GameMessageWire.MaxBytes+1]));
            var packet=GameMessageWire.Encode(GameMessageKind.Combat,1,Noise(100))[0];Buffer.BlockCopy(BitConverter.GetBytes(int.MaxValue),0,packet,22,4);
            Assert.Throws<InvalidDataException>(()=>new GameMessageAssembler().Add(packet,0,out _,out _));
        }
        [Test] public void IncompleteFragmentsExpireWithoutApplyingPartialState()
        {
            var receiver=new GameMessageAssembler();var packet=GameMessageWire.Encode(GameMessageKind.Combat,1,Noise(10000))[0];
            Assert.That(receiver.Add(packet,0,out _,out _),Is.False);Assert.That(receiver.Expire(16),Is.True);Assert.That(receiver.PendingCount,Is.Zero);
        }
        [Test] public void PendingSnapshotsCoalesceButCommandsAndCombatStayOrdered()
        {
            var sender=new GameMessageOutbox();var receiver=new GameMessageAssembler();var kinds=new List<GameMessageKind>();var values=new List<int>();
            sender.Enqueue(GameMessageKind.Snapshot,new byte[]{1},0);sender.Enqueue(GameMessageKind.Snapshot,new byte[]{2},0);
            sender.Enqueue(GameMessageKind.Combat,new byte[]{3},0);sender.Enqueue(GameMessageKind.Combat,new byte[]{4},0);sender.Enqueue(GameMessageKind.Ack,new byte[]{5},0);
            for(int i=0;!sender.Empty&&i<100;i++)sender.Pump(i*.02,p=>{if(receiver.Add(p,i*.02,out var k,out var b)){kinds.Add(k);values.Add(b[0]);}});
            CollectionAssert.AreEqual(new[]{GameMessageKind.Ack,GameMessageKind.Snapshot,GameMessageKind.Combat,GameMessageKind.Combat},kinds);
            CollectionAssert.AreEqual(new[]{5,2,3,4},values);
        }
        [Test] public void EightConnectionsRespectBandwidthBudgetAndPreserveAllPayloads()
        {
            var boxes=Enumerable.Range(0,8).Select(_=>new GameMessageOutbox()).ToArray();var receivers=boxes.Select(_=>new GameMessageAssembler()).ToArray();var sent=new int[8];var completed=new int[8];var raw=Noise(90000);
            foreach(var box in boxes)for(int n=0;n<4;n++)box.Enqueue(GameMessageKind.Combat,raw,0);
            for(int tick=0;tick<600;tick++)for(int client=0;client<8;client++){
                int c=client;var receipts=new List<byte[]>();boxes[c].Pump(tick/60.0,p=>{receipts.Add(p);sent[c]+=p.Length;if(receivers[c].Add(p,tick/60.0,out _,out var data)){CollectionAssert.AreEqual(raw,data);completed[c]++;}});
                foreach(var packet in receipts)boxes[c].Acknowledge(BitConverter.ToInt64(packet,6),BitConverter.ToInt32(packet,22));
                Assert.That(sent[c],Is.LessThanOrEqualTo(16384+(tick/60.0)*GameMessageOutbox.BytesPerSecond+1));
            }
            Assert.That(completed.All(n=>n==4),Is.True);Assert.That(boxes.All(b=>b.Empty),Is.True);
        }
        [Test] public void SlowConnectionCannotGrowQueueIndefinitely()
        {
            var box=new GameMessageOutbox();var raw=Noise(900000);box.Enqueue(GameMessageKind.Combat,raw,0);box.Enqueue(GameMessageKind.Combat,raw,0);
            Assert.Throws<InvalidDataException>(()=>box.Enqueue(GameMessageKind.Combat,raw,0));
            Assert.Throws<InvalidDataException>(()=>box.Pump(13,_=>{}));Assert.That(box.QueuedBytes,Is.LessThanOrEqualTo(GameMessageOutbox.MaxQueuedBytes));
        }
        [Test] public void ReceiptsBoundOutstandingBytesAndAckCanPreemptLargeCombat()
        {
            var box=new GameMessageOutbox();box.Enqueue(GameMessageKind.Combat,Noise(200000),0);
            var packets=new List<byte[]>();for(int i=0;i<20;i++)box.Pump(i*.1,packets.Add);
            Assert.That(box.InFlightBytes,Is.LessThanOrEqualTo(32768));int previous=packets.Count;box.Pump(2,packets.Add);Assert.That(packets.Count,Is.EqualTo(previous));
            box.Enqueue(GameMessageKind.Ack,new byte[]{9},2);box.Pump(2.1,packets.Add);
            Assert.That((GameMessageKind)packets.Last()[4],Is.EqualTo(GameMessageKind.Ack));
            foreach(var packet in packets)box.Acknowledge(BitConverter.ToInt64(packet,6),BitConverter.ToInt32(packet,22));
            Assert.That(box.InFlightBytes,Is.Zero);box.Pump(2.2,packets.Add);Assert.That(box.InFlightBytes,Is.GreaterThan(0));
        }
        [Test] public void WindowKeepsAllEventsAndContiguousPresentationSequence()
        {
            var window=new CombatFrameWindow();
            for(int i=0;i<3;i++)Assert.That(window.Add(new CombatFrame{round=1,battleId="battle",tick=i,events=new[]{new CombatEventView{sequence=i+1}}}),Is.True);
            var first=window.Drain().Single();Assert.That(first.tick,Is.EqualTo(2));Assert.That(first.sequence,Is.EqualTo(1));CollectionAssert.AreEqual(new long[]{1,2,3},first.events.Select(e=>e.sequence));
            window.Add(new CombatFrame{round=1,battleId="battle",tick=3,events=Array.Empty<CombatEventView>()});Assert.That(window.Drain().Single().sequence,Is.EqualTo(2));
        }
    }
}
