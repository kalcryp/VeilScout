using System.Buffers;

namespace VeilScout.Abstractions;

public interface IPhotonReceiver
{
    void ReceivePacket(byte[] payload);
    void ReceivePacket(ReadOnlySpan<byte> payload);
    void ReceivePacket(ReadOnlySequence<byte> payload);
}