using Content.Client._Starlight.Video;
using Content.Shared._Starlight.Cutscenes;
using Content.Shared._Starlight.Video;
using Robust.Client.Graphics;
using Robust.Shared.Audio;
using Robust.Shared.ContentPack;
using SixLabors.ImageSharp.PixelFormats;

namespace Content.Client._Starlight.Cutscenes;

public sealed class CutscenePlayer : IDisposable
{
    /// <summary>
    /// In segments with <see cref="CutsceneSegment.Interpolate"/>, frames at least this long blend into the next.
    /// Shorter frames already look smooth.
    /// </summary>
    private static readonly TimeSpan MinBlendDelay = TimeSpan.FromMilliseconds(150);

    private readonly CutscenePrototype _cutscene;
    private readonly IResourceManager _resources;
    private readonly IClyde _clyde;
    private readonly ISawmill _sawmill;
    private readonly Action<SoundSpecifier, TimeSpan> _playSound;

    private FrameSlot _current = new();
    private FrameSlot _next = new();

    private int _segment = -1;
    private SlvVideoDecoder? _decoder;
    private bool _framesLoaded;
    private int _frame;
    private TimeSpan _segmentTime;
    private TimeSpan _segmentEnd;
    private TimeSpan _frameStart;
    private TimeSpan _frameEnd;

    public Texture? Frame => _current.Valid ? _current.Texture : null;

    /// <summary>
    /// Drawn over <see cref="Frame"/> with <see cref="Blend"/> opacity.
    /// </summary>
    public Texture? NextFrame => Blend > 0f && _next.Valid ? _next.Texture : null;

    public float Blend { get; private set; }

    public bool Finished { get; private set; }

    /// <param name="startOffset">How far into the cutscene to start, for players who join while it plays.</param>
    /// <param name="playSound">Plays a segment sound, starting the given time into it.</param>
    public CutscenePlayer(
        CutscenePrototype cutscene,
        IResourceManager resources,
        IClyde clyde,
        ISawmill sawmill,
        Action<SoundSpecifier, TimeSpan> playSound,
        TimeSpan startOffset)
    {
        _cutscene = cutscene;
        _resources = resources;
        _clyde = clyde;
        _sawmill = sawmill;
        _playSound = playSound;

        NextSegment(startOffset);
        Advance();
    }

    public void Update(float frameTime)
    {
        if (Finished)
            return;

        _segmentTime += TimeSpan.FromSeconds(frameTime);
        Advance();
    }

    private void Advance()
    {
        while (!Finished)
        {
            // Segments that are already over are skipped without decoding a single frame.
            if (_segmentTime >= _segmentEnd)
            {
                NextSegment(_segmentTime - _segmentEnd);
                continue;
            }

            if (!_framesLoaded)
                LoadFirstFrames();

            while (_next.Valid && _segmentTime >= _frameEnd)
                ShiftFrame();

            break;
        }

        UpdateBlend();
        Upload(_current);
        Upload(_next);
    }

    private void NextSegment(TimeSpan carriedTime)
    {
        _decoder?.Dispose();
        _decoder = null;
        _framesLoaded = false;
        _next.Valid = false;

        _segment++;
        if (_segment >= _cutscene.Segments.Count)
        {
            Finished = true;
            return;
        }

        var segment = _cutscene.Segments[_segment];
        _segmentTime = carriedTime;
        _segmentEnd = segment.Hold;

        if (segment.Sound != null)
            _playSound(segment.Sound, carriedTime);

        try
        {
            _decoder = new SlvVideoDecoder(_resources.ContentFileRead(segment.Video));
            _segmentEnd += _decoder.Header.Duration;
        }
        catch (Exception e)
        {
            // The previous frame stays on screen for the hold time.
            _sawmill.Error($"Failed to open cutscene video {segment.Video}: {e}");
        }
    }

    private void LoadFirstFrames()
    {
        _framesLoaded = true;
        if (_decoder == null)
            return;

        var header = _decoder.Header;
        Prepare(_current, header);
        Prepare(_next, header);

        if (!TryDecode(_current))
            return;

        _frame = 0;
        _frameStart = TimeSpan.Zero;
        _frameEnd = header.FrameDelays[0];
        TryDecode(_next);
    }

    private void ShiftFrame()
    {
        (_current, _next) = (_next, _current);
        _frame++;
        _frameStart = _frameEnd;
        _frameEnd += _decoder!.Header.FrameDelays[_frame];
        _next.Valid = false;
        TryDecode(_next);
    }

    private void UpdateBlend()
    {
        Blend = 0f;
        if (Finished || !_cutscene.Segments[_segment].Interpolate || !_next.Valid)
            return;

        var length = _frameEnd - _frameStart;
        if (length < MinBlendDelay)
            return;

        Blend = Math.Clamp((float) ((_segmentTime - _frameStart) / length), 0f, 1f);
    }

    private void Prepare(FrameSlot slot, SlvVideoHeader header)
    {
        var count = header.Width * header.Height;
        if (slot.Pixels.Length != count)
            slot.Pixels = new Rgba32[count];

        if (slot.Texture == null || slot.Texture.Width != header.Width || slot.Texture.Height != header.Height)
        {
            slot.Texture?.Dispose();
            slot.Texture = _clyde.CreateBlankTexture<Rgba32>((header.Width, header.Height), $"cutscene-{_cutscene.ID}");
        }
    }

    private bool TryDecode(FrameSlot slot)
    {
        if (_decoder == null)
            return false;

        try
        {
            if (!_decoder.DecodeNext(slot.Pixels))
                return false;

            slot.Valid = true;
            slot.Dirty = true;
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

    private static void Upload(FrameSlot slot)
    {
        if (!slot.Dirty || !slot.Valid || slot.Texture is not { } texture || slot.Pixels.Length != texture.Width * texture.Height)
            return;

        texture.SetSubImage((0, 0), (texture.Width, texture.Height), new ReadOnlySpan<Rgba32>(slot.Pixels));
        slot.Dirty = false;
    }

    public void Dispose()
    {
        _decoder?.Dispose();
        _decoder = null;
        _current.Texture?.Dispose();
        _next.Texture?.Dispose();
        _current = new FrameSlot();
        _next = new FrameSlot();
    }

    private sealed class FrameSlot
    {
        public Rgba32[] Pixels = [];
        public OwnedTexture? Texture;

        /// <summary>
        /// The pixels hold a decoded frame of the current segment.
        /// </summary>
        public bool Valid;

        /// <summary>
        /// The pixels changed since they were last uploaded to <see cref="Texture"/>.
        /// </summary>
        public bool Dirty;
    }
}
