namespace VeilScout.Network;

public interface IPacketHandler
{
    Task HandleAsync(object request);
}