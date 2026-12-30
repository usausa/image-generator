namespace ImageGenerator.Tests;

using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

using ImageGenerator.Models;
using ImageGenerator.Services;
using ImageGenerator.Settings;

using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using Xunit;

public sealed class GenerationRequestTests
{
    private static readonly byte[] ImageBytes = [1, 2, 3];

    [Theory]
    [InlineData("png")]
    [InlineData("jpeg")]
    public Task TextGenerationSendsJson(string format) => GenerateAsync(false, format, false);

    [Fact]
    public Task ReferenceImageUsesMultipart() => GenerateAsync(true, "png", false);

    [Fact]
    public Task RetriedTextGenerationKeepsJson() => GenerateAsync(false, "jpeg", true);

    private static async Task GenerateAsync(bool edit, string format, bool retry)
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            using var handler = new ContractHandler(edit, format, retry);
            using var client = new HttpClient(handler);
            var setting = new ImageGeneratorSetting
            {
                Endpoint = "https://example.test", DeploymentName = "image-model", ApiKey = "test-key",
                OutputPath = directory.FullName, MaxRetries = retry ? 1 : 0
            };
            var service = new ImageGeneratorService(NullLogger<ImageGeneratorService>.Instance, new TestHttpClientFactory(client), Options.Create(setting));
            var references = new List<UploadedImage>();
            if (edit)
            {
                var path = Path.Combine(directory.FullName, "reference.png");
                await File.WriteAllBytesAsync(path, ImageBytes, TestContext.Current.CancellationToken).ConfigureAwait(true);
                references.Add(new UploadedImage { Name = "reference.png", FilePath = path, WebUrl = "/upload/reference.png", ContentType = "image/png" });
            }
            var result = await service.GenerateImagesAsync("test prompt", 1, references,
                new ImageGenerationParameters { OutputFormat = format, OutputCompression = 75 },
                new SilentProgress(), static _ => { }, TestContext.Current.CancellationToken).ConfigureAwait(true);

            Assert.Equal(ImageBytes, await File.ReadAllBytesAsync(Assert.Single(result).FilePath, TestContext.Current.CancellationToken).ConfigureAwait(true));
            Assert.Equal(retry ? 2 : 1, handler.Attempts);
        }
        finally
        {
            directory.Delete(true);
        }
    }

    private sealed class SilentProgress : IProgress<ProgressState>
    {
        public void Report(ProgressState value)
        {
        }
    }

    private sealed class ContractHandler(bool edit, string format, bool retry) : HttpMessageHandler
    {
        public int Attempts { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Attempts++;
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal(edit ? "/openai/deployments/image-model/images/edits" : "/openai/deployments/image-model/images/generations", request.RequestUri!.AbsolutePath);
            Assert.Equal("test-key", Assert.Single(request.Headers.GetValues("api-key")));
            Assert.NotNull(request.Content);
            if (edit)
            {
                var content = Assert.IsType<MultipartFormDataContent>(request.Content);
                var image = Assert.Single(content, part => part.Headers.ContentDisposition?.Name?.Trim('"') == "image[]");
                Assert.Equal("reference.png", image.Headers.ContentDisposition!.FileName!.Trim('"'));
                Assert.Equal("image/png", image.Headers.ContentType!.MediaType);
                Assert.Equal(ImageBytes, await image.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(true));
            }
            else
            {
                Assert.Equal("application/json", request.Content.Headers.ContentType!.MediaType);
                using var document = JsonDocument.Parse(await request.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(true));
                var body = document.RootElement;
                Assert.Equal("test prompt", body.GetProperty("prompt").GetString());
                Assert.Equal("image-model", body.GetProperty("model").GetString());
                Assert.Equal("1024x1024", body.GetProperty("size").GetString());
                Assert.Equal("low", body.GetProperty("quality").GetString());
                Assert.Equal(format, body.GetProperty("output_format").GetString());
                Assert.Equal(1, body.GetProperty("n").GetInt32());
                if (format == "jpeg")
                {
                    Assert.Equal(75, body.GetProperty("output_compression").GetInt32());
                }
                else
                {
                    Assert.False(body.TryGetProperty("output_compression", out _));
                }
            }
            if (retry && (Attempts == 1))
            {
                var response = new HttpResponseMessage(HttpStatusCode.TooManyRequests) { Content = new StringContent("retry") };
                response.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromMilliseconds(1));
                return response;
            }
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{\"data\":[{\"b64_json\":\"AQID\"}]}") };
        }
    }
}
