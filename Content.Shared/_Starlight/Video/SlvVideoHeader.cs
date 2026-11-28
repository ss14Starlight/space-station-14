using System.Buffers.Binary;
using System.IO;

namespace Content.Shared._Starlight.Video;

/// <summary>
/// Header of an SLV(Starlight Video) video file. SLV is a lossless frame-based format made for cutscenes,
/// every frame is stored as four colour planes, filtered against the previous frame and/or with a PNG-style
/// Paeth predictor, and the whole payload is a single deflate stream.
/// Files from SS13 was converted into cutscenes via custom-made C# DMI converter.
/// For peoples who reads that: This was a hack since sandbox doesn't allow mostly all things from ImageSharp to correctly make this, so we re-invented APNG via "safe" code.
/// One of additional reasons why we not using just already existed Sprite system without loading sprites into Atlas, unpackaged frames take almostly ~150MB while packaged into SLV or DMI they get only ~5MB.
/// </summary>
public sealed class SlvVideoHeader
{
    public const int MaxDimension = 2048;

    // Not a u8 literal: those compile to a pointer-based span constructor that the client sandbox rejects.
    private static readonly byte[] Magic = { (byte) 'S', (byte) 'L', (byte) 'V', (byte) '1' };

    public readonly int Width;
    public readonly int Height;
    public readonly TimeSpan[] FrameDelays;
    public readonly TimeSpan Duration;

    private SlvVideoHeader(int width, int height, TimeSpan[] delays)
    {
        Width = width;
        Height = height;
        FrameDelays = delays;

        foreach (var delay in delays)
            Duration += delay;
    }

    public int FrameCount => FrameDelays.Length;

    /// <summary>
    /// Reads the header and leaves the stream positioned at the start of the compressed payload.
    /// </summary>
    public static SlvVideoHeader Read(Stream stream)
    {
        var fixedPart = new byte[10];
        ReadExactly(stream, fixedPart);

        if (!fixedPart.AsSpan(0, 4).SequenceEqual(Magic))
            throw new InvalidDataException("Not an SLV1 video.");

        var width = BinaryPrimitives.ReadUInt16LittleEndian(fixedPart.AsSpan(4));
        var height = BinaryPrimitives.ReadUInt16LittleEndian(fixedPart.AsSpan(6));
        var count = BinaryPrimitives.ReadUInt16LittleEndian(fixedPart.AsSpan(8));

        if (width == 0 || height == 0 || width > MaxDimension || height > MaxDimension || count == 0)
            throw new InvalidDataException($"Invalid SLV1 video size {width}x{height} with {count} frames.");

        var delayBytes = new byte[count * 2];
        ReadExactly(stream, delayBytes);

        var delays = new TimeSpan[count];
        for (var i = 0; i < count; i++)
            delays[i] = TimeSpan.FromMilliseconds(BinaryPrimitives.ReadUInt16LittleEndian(delayBytes.AsSpan(i * 2)));

        return new SlvVideoHeader(width, height, delays);
    }

    public static void ReadExactly(Stream stream, Span<byte> buffer)
    {
        while (buffer.Length > 0)
        {
            var read = stream.Read(buffer);
            if (read <= 0)
                throw new InvalidDataException("Unexpected end of SLV1 video.");

            buffer = buffer[read..];
        }
    }
}
