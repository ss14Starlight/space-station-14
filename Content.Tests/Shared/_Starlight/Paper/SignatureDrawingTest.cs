using System.Linq;
using Content.Shared._Starlight.Paper;
using NUnit.Framework;

namespace Content.Tests.Shared._Starlight.Paper;

[TestFixture]
public sealed class SignatureDrawingTest
{
    [Test]
    public void RoundTripsValidDrawing()
    {
        const string drawing = "1,2 3,4 5,6;10,10";
        Assert.That(SignatureDrawing.Sanitize(drawing), Is.EqualTo(drawing));
    }

    [Test]
    public void ClampsAndDropsMalformedPoints()
    {
        Assert.That(SignatureDrawing.Sanitize("-5,999 abc 7,x 7,7;;junk"), Is.EqualTo($"0,{SignatureDrawing.Height} 7,7"));
    }

    [Test]
    public void RejectsOversizedDrawing()
    {
        var huge = string.Join(' ', Enumerable.Repeat("100,50", SignatureDrawing.MaxLength));
        Assert.That(SignatureDrawing.Sanitize(huge), Is.Empty);
    }

    [Test]
    public void RejectsTooManyPoints()
    {
        var drawing = string.Join(' ', Enumerable.Repeat("1,1", SignatureDrawing.MaxPoints + 1));
        Assert.That(SignatureDrawing.Sanitize(drawing), Is.Empty);
    }

    [Test]
    public void MaxPointsAlwaysFits()
    {
        var points = Enumerable.Repeat($"{SignatureDrawing.Width},{SignatureDrawing.Height}", SignatureDrawing.MaxPoints);
        var drawing = string.Join(';', points);
        Assert.That(SignatureDrawing.Sanitize(drawing), Is.EqualTo(drawing));
        Assert.That(SignatureDrawing.Sanitize(drawing).Length, Is.LessThanOrEqualTo(SignatureDrawing.MaxLength));
    }
}
