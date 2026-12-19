using System.Text.Json;
using Lumikey.Core.Models;

namespace Lumikey.Core.Tests;

[TestClass]
public sealed class RgbColorTests
{
    [TestMethod]
    [DataRow("#FF8800", (byte)255, (byte)136, (byte)0)]
    [DataRow("ff8800", (byte)255, (byte)136, (byte)0)]
    [DataRow("  #00a0FF ", (byte)0, (byte)160, (byte)255)]
    [DataRow("#F80", (byte)255, (byte)136, (byte)0)]
    public void TryParse_AcceptsCommonFormats(string text, byte r, byte g, byte b)
    {
        Assert.IsTrue(RgbColor.TryParse(text, out var color));
        Assert.AreEqual(new RgbColor(r, g, b), color);
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("#12345")]
    [DataRow("#GGHHII")]
    [DataRow("rot")]
    public void TryParse_RejectsInvalidInput(string? text)
    {
        Assert.IsFalse(RgbColor.TryParse(text, out _));
    }

    [TestMethod]
    public void ToHex_IsUppercaseWithHash()
    {
        Assert.AreEqual("#0A0BFF", new RgbColor(10, 11, 255).ToHex());
    }

    [TestMethod]
    public void Lerp_ReturnsEndpointsAndMiddle()
    {
        var a = new RgbColor(0, 0, 0);
        var b = new RgbColor(200, 100, 50);
        Assert.AreEqual(a, RgbColor.Lerp(a, b, 0));
        Assert.AreEqual(b, RgbColor.Lerp(a, b, 1));
        Assert.AreEqual(new RgbColor(100, 50, 25), RgbColor.Lerp(a, b, 0.5));
        Assert.AreEqual(b, RgbColor.Lerp(a, b, 7), "t wird auf 0..1 begrenzt");
    }

    [TestMethod]
    public void Scale_DimsColor()
    {
        Assert.AreEqual(new RgbColor(100, 50, 0), new RgbColor(200, 100, 0).Scale(0.5));
        Assert.AreEqual(RgbColor.Black, new RgbColor(200, 100, 0).Scale(0));
    }

    [TestMethod]
    [DataRow(0d, (byte)255, (byte)0, (byte)0)]
    [DataRow(120d, (byte)0, (byte)255, (byte)0)]
    [DataRow(240d, (byte)0, (byte)0, (byte)255)]
    [DataRow(360d, (byte)255, (byte)0, (byte)0)]
    [DataRow(-120d, (byte)0, (byte)0, (byte)255)]
    public void FromHsv_PrimaryHues(double hue, byte r, byte g, byte b)
    {
        Assert.AreEqual(new RgbColor(r, g, b), RgbColor.FromHsv(hue));
    }

    [TestMethod]
    public void Json_RoundTripsAsHexString()
    {
        var json = JsonSerializer.Serialize(new RgbColor(1, 2, 3));
        Assert.AreEqual("\"#010203\"", json);
        Assert.AreEqual(new RgbColor(1, 2, 3), JsonSerializer.Deserialize<RgbColor>(json));
    }
}
