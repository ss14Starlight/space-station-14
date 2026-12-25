using Lidgren.Network;
using Robust.Shared.Network;
using Robust.Shared.Serialization;

namespace Content.Shared._Starlight.SuspiciousFiles;

public readonly record struct SuspiciousFileEntry(string Path, ExecutableFormat Format);

/// <summary>
/// Sent by client when its game data folder has executables in it.
/// </summary>
public sealed class MsgSuspiciousFiles : NetMessage
{
    public const int MaxFiles = 10;
    public const int MaxPathLength = 128;

    public override MsgGroups MsgGroup => MsgGroups.Command;

    public override NetDeliveryMethod DeliveryMethod => NetDeliveryMethod.ReliableUnordered;

    public List<SuspiciousFileEntry> Files = [];

    public override void ReadFromBuffer(NetIncomingMessage buffer, IRobustSerializer serializer)
    {
        Files = [];

        // Left empty, which server rejects.
        var count = buffer.ReadByte();
        if (count > MaxFiles)
            return;

        for (var i = 0; i < count; i++)
        {
            var path = buffer.ReadString();
            Files.Add(new SuspiciousFileEntry(path, (ExecutableFormat) buffer.ReadByte()));
        }
    }

    public override void WriteToBuffer(NetOutgoingMessage buffer, IRobustSerializer serializer)
    {
        buffer.Write((byte) Files.Count);
        foreach (var file in Files)
        {
            buffer.Write(file.Path);
            buffer.Write((byte) file.Format);
        }
    }
}
