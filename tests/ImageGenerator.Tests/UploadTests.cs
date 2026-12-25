namespace ImageGenerator.Tests;

using ImageGenerator.Components.Pages;

using Xunit;

public sealed class UploadTests
{
    [Fact]
    public void UploadsInTheSameMillisecondHaveDifferentNames()
    {
        var timestamp = DateTime.UtcNow;
        var first = Generate.GetUploadName(timestamp, ".png");
        var second = Generate.GetUploadName(timestamp, ".png");

        Assert.NotEqual(first, second);
        Assert.EndsWith(".png", first, StringComparison.Ordinal);
    }
}
