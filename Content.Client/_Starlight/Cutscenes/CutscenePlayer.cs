using Content.Client._Starlight.Video;
using Content.Shared._Starlight.Cutscenes;
using Robust.Client.Graphics;
using Robust.Shared.Audio;
using Robust.Shared.ContentPack;
using SixLabors.ImageSharp.PixelFormats;

namespace Content.Client._Starlight.Cutscenes;

public sealed class CutscenePlayer : IDisposable
{
    private readonly CutscenePrototype _cutscene;
    private readonly IResourceManager _resources;
    private readonly IClyde _clyde;
    private readonly ISawmill _sawmill;
    private readonly Action<SoundSpecifier> _playSound;

    private int _segment = -1;
    private SlvVideoDecoder? _decoder;
    private Rgba32[] _pixels = [];
    private TimeSpan _segmentTime;
    private TimeSpan _frameEnd;
    private TimeSpan _segmentEnd;

    public OwnedTexture? Texture { get; private set; }

    public bool Finished { get; private set; }

    public CutscenePlayer(
        CutscenePrototype cutscene,
        IResourceManager resources,
        IClyde clyde,
        ISawmill sawmill,
        Action<SoundSpecifier> playSound)
    {
        _cutscene = cutscene;
        _resources = resources;
        _clyde = clyde;
        _sawmill = sawmill;
        _playSound = playSound;
        NextSegment();
    }

    public void Update(float frameTime)
    {
        if (Finished)
            return;

        _segmentTime += TimeSpan.FromSeconds(frameTime);

        var dirty = false;
        while (!Finished)
        {
            if (_decoder != null && _segmentTime >= _frameEnd && _decoder.DecodedFrames < _decoder.Header.FrameCount)
            {
                if (!TryDecodeFrame())
                    continue;

                dirty = true;
                continue;
            }

            if (_segmentTime >= _segmentEnd)
            {
                if (dirty)
                    Upload();

                dirty = false;
                NextSegment();
                continue;
            }

            break;
        }

        if (dirty)
            Upload();
    }

    private void NextSegment()
    {
        _decoder?.Dispose();
        _decoder = null;

        _segment++;
        if (_segment >= _cutscene.Segments.Count)
        {
            Finished = true;
            return;
        }

        var segment = _cutscene.Segments[_segment];
        _segmentTime = TimeSpan.Zero;
        _frameEnd = TimeSpan.Zero;
        _segmentEnd = segment.Hold;

        if (segment.Sound != null)
            _playSound(segment.Sound);

        try
        {
            _decoder = new SlvVideoDecoder(_resources.ContentFileRead(segment.Video));
        }
        catch (Exception e)
        {
            _sawmill.Error($"Failed to open cutscene video {segment.Video}: {e}");
            return;
        }

        var header = _decoder.Header;
        _segmentEnd = header.Duration + segment.Hold;

        if (_pixels.Length != header.Width * header.Height)
            _pixels = new Rgba32[header.Width * header.Height];

        if (Texture == null || Texture.Width != header.Width || Texture.Height != header.Height)
        {
            Texture?.Dispose();
            Texture = _clyde.CreateBlankTexture<Rgba32>((header.Width, header.Height), $"cutscene-{_cutscene.ID}");
        }

        TryDecodeFrame();
        Upload();
    }

    private bool TryDecodeFrame()
    {
        if (_decoder == null)
            return false;

        try
        {
            var index = _decoder.DecodedFrames;
            if (!_decoder.DecodeNext(_pixels))
                return false;

            _frameEnd += _decoder.Header.FrameDelays[index];
            return true;
        }
        catch (Exception e)
        {
            // Keep the last good frame on screen for the rest of the segment.
            _sawmill.Error($"Failed to decode cutscene video {_cutscene.Segments[_segment].Video}: {e}");
            _decoder.Dispose();
            _decoder = null;
            return false;
        }
    }

    private void Upload()
    {
        if (Texture != null && _pixels.Length == Texture.Width * Texture.Height)
            Texture.SetSubImage((0, 0), (Texture.Width, Texture.Height), new ReadOnlySpan<Rgba32>(_pixels));
    }

    public void Dispose()
    {
        _decoder?.Dispose();
        _decoder = null;
        Texture?.Dispose();
        Texture = null;
    }
}
