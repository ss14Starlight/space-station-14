using System.IO;
using System.IO.Compression;
using Content.Shared._Starlight.Video;
using SixLabors.ImageSharp.PixelFormats;

namespace Content.Client._Starlight.Video;

/// <summary>
/// Streams frames out of an SLV video one by one, so only the current frame is ever kept in memory.
/// </summary>
public sealed class SlvVideoDecoder : IDisposable
{
    public readonly SlvVideoHeader Header;

    private readonly DeflateStream _payload;
    private byte[] _current;
    private byte[] _scratch;

    public SlvVideoDecoder(Stream stream)
    {
        try
        {
            Header = SlvVideoHeader.Read(stream);
        }
        catch
        {
            stream.Dispose();
            throw;
        }

        _payload = new DeflateStream(stream, CompressionMode.Decompress);
        _current = new byte[Header.Width * Header.Height * 4];
        _scratch = new byte[_current.Length];
    }

    public int DecodedFrames { get; private set; }

    /// <summary>
    /// Decodes the next frame into <paramref name="output"/>, which must hold width * height pixels.
    /// </summary>
    /// <returns>False when every frame has already been decoded.</returns>
    public bool DecodeNext(Rgba32[] output)
    {
        if (DecodedFrames >= Header.FrameCount)
            return false;

        var filter = _payload.ReadByte();
        if (filter is < 0 or > 2)
            throw new InvalidDataException($"Invalid SLV1 frame filter {filter}.");

        SlvVideoHeader.ReadExactly(_payload, _scratch);

        if (filter is 1 or 2)
            UnPaeth(_scratch, Header.Width, Header.Height);

        if (filter is 0 or 2)
        {
            for (var i = 0; i < _scratch.Length; i++)
                _scratch[i] += _current[i];
        }

        (_current, _scratch) = (_scratch, _current);
        DecodedFrames++;

        var n = Header.Width * Header.Height;
        for (var i = 0; i < n; i++)
            output[i] = new Rgba32(_current[i], _current[n + i], _current[(2 * n) + i], _current[(3 * n) + i]);

        return true;
    }

    private static void UnPaeth(byte[] data, int width, int height)
    {
        var n = width * height;
        for (var plane = 0; plane < 4; plane++)
        {
            var start = plane * n;

            // The first row only has a left neighbour, the first column only an upper one.
            for (var x = 1; x < width; x++)
                data[start + x] += data[start + x - 1];

            for (var y = 1; y < height; y++)
            {
                var row = start + (y * width);
                data[row] += data[row - width];

                for (var x = 1; x < width; x++)
                {
                    var i = row + x;
                    int a = data[i - 1];
                    int b = data[i - width];
                    int c = data[i - width - 1];
                    var p = a + b - c;
                    var pa = Math.Abs(p - a);
                    var pb = Math.Abs(p - b);
                    var pc = Math.Abs(p - c);
                    data[i] += (byte) (pa <= pb && pa <= pc ? a : pb <= pc ? b : c);
                }
            }
        }
    }

    public void Dispose() => _payload.Dispose();
}
