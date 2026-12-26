namespace ImageGenerator.Tests;

using ImageGenerator.Errors;
using ImageGenerator.Models;
using ImageGenerator.Services;
using ImageGenerator.Settings;

using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using Xunit;

public sealed class GenerationTests
{
    [Theory]
    [InlineData("not-json")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("{\"data\":null}")]
    [InlineData("{\"data\":[]}")]
    [InlineData("{\"data\":[null]}")]
    [InlineData("{\"data\":[{\"b64_json\":1}]}")]
    [InlineData("{\"data\":[{\"b64_json\":null}]}")]
    [InlineData("{\"data\":[{\"b64_json\":\" \"}]}")]
    [InlineData("{\"data\":[{\"b64_json\":\"%invalid\"}]}")]
    public async Task InvalidResponseIsAnApplicationError(string body)
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            using var handler = new ResponseHandler(body);
            using var client = new HttpClient(handler);
            var service = CreateService(client, directory.FullName);

            var exception = await Assert.ThrowsAsync<AppException>(() => service.GenerateImagesAsync(
                "test", 1, [], new(), new SilentProgress(), static _ => { }, TestContext.Current.CancellationToken));

            Assert.Equal(AppErrorCode.GenerationNoData, exception.Code);
            Assert.Empty(Directory.GetFiles(directory.FullName));
        }
        finally
        {
            directory.Delete(true);
        }
    }

    [Fact]
    public async Task ValidResponseSavesImage()
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            using var handler = new ResponseHandler("{\"data\":[{\"b64_json\":\"AQID\"}]}");
            using var client = new HttpClient(handler);
            var service = CreateService(client, directory.FullName);
            var images = await service.GenerateImagesAsync(
                "test", 1, [], new(), new SilentProgress(), static _ => { }, TestContext.Current.CancellationToken);

            Assert.Equal(new byte[] { 1, 2, 3 }, await File.ReadAllBytesAsync(Assert.Single(images).FilePath, TestContext.Current.CancellationToken));
        }
        finally
        {
            directory.Delete(true);
        }
    }

    private static ImageGeneratorService CreateService(HttpClient client, string output) =>
        new(NullLogger<ImageGeneratorService>.Instance, new TestHttpClientFactory(client),
            Options.Create(new ImageGeneratorSetting { Endpoint = "https://example.test", DeploymentName = "image-model", ApiKey = "test-key", OutputPath = output }));

    private sealed class SilentProgress : IProgress<ProgressState>
    {
        public void Report(ProgressState value)
        {
        }
    }
}
