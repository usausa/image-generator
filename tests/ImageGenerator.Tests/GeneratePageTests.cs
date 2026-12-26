namespace ImageGenerator.Tests;

using Bunit;

using ImageGenerator.Components.Pages;
using ImageGenerator.Services;
using ImageGenerator.Settings;

using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

using Xunit;

public sealed class GeneratePageTests
{
    [Fact]
    public void TooManyFilesAreReported()
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            using var handler = new ResponseHandler("{}");
            using var client = new HttpClient(handler);
            using var context = CreateContext(client, directory.FullName);
            var component = context.Render<Generate>();

            component.FindComponent<InputFile>().UploadFiles(Enumerable.Range(0, 21)
                .Select(static i => InputFileContent.CreateFromBinary([1], $"image-{i}.png", contentType: "image/png")).ToArray());

            component.WaitForAssertion(() => Assert.Contains("Error_UploadInvalidInput", component.Find(".fb-error-toast").TextContent, StringComparison.Ordinal));
            Assert.False(component.Find(".ig-prompt").HasAttribute("disabled"));
        }
        finally
        {
            directory.Delete(true);
        }
    }

    [Fact]
    public void UploadDirectoryFailureIsReported()
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            var blocked = Path.Combine(directory.FullName, "upload");
            File.WriteAllText(blocked, "blocked");
            using var handler = new ResponseHandler("{}");
            using var client = new HttpClient(handler);
            using var context = CreateContext(client, directory.FullName);
            var component = context.Render<Generate>();

            component.FindComponent<InputFile>().UploadFiles(InputFileContent.CreateFromBinary([1], "image.png", contentType: "image/png"));

            component.WaitForAssertion(() => Assert.Contains("Error_UploadIoError", component.Find(".fb-error-toast").TextContent, StringComparison.Ordinal));
        }
        finally
        {
            directory.Delete(true);
        }
    }

    [Fact]
    public void MissingReferenceImageIsReported()
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            using var handler = new ResponseHandler("{\"data\":[{\"b64_json\":\"AQID\"}]}");
            using var client = new HttpClient(handler);
            using var context = CreateContext(client, directory.FullName);
            var component = context.Render<Generate>();
            component.FindComponent<InputFile>().UploadFiles(InputFileContent.CreateFromBinary([1], "image.png", contentType: "image/png"));
            File.Delete(Assert.Single(Directory.GetFiles(Path.Combine(directory.FullName, "upload"))));
            component.Find(".ig-prompt").Input("test");

            component.Find(".ig-actions .btn-se-primary").Click();

            component.WaitForAssertion(() => Assert.Contains("Error_GenerationRequestFailed", component.Find(".fb-error-toast").TextContent, StringComparison.Ordinal));
            Assert.False(component.Find(".ig-actions .btn-se-primary").HasAttribute("disabled"));
        }
        finally
        {
            directory.Delete(true);
        }
    }

    [Fact]
    public void InvalidApiResponseIsReported()
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            using var handler = new ResponseHandler("not-json");
            using var client = new HttpClient(handler);
            using var context = CreateContext(client, directory.FullName);
            var component = context.Render<Generate>();
            component.Find(".ig-prompt").Input("test");

            component.Find(".ig-actions .btn-se-primary").Click();

            component.WaitForAssertion(() => Assert.Contains("Error_GenerationNoData", component.Find(".fb-error-toast").TextContent, StringComparison.Ordinal));
        }
        finally
        {
            directory.Delete(true);
        }
    }

    private static BunitContext CreateContext(HttpClient client, string directory)
    {
        var context = new BunitContext();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        context.Services.AddLogging();
        context.Services.AddLocalization();
        context.Services.AddSingleton<IHttpClientFactory>(new TestHttpClientFactory(client));
        context.Services.AddSingleton<ImageGeneratorService>();
        context.Services.AddSingleton(Options.Create(new ImageGeneratorSetting
        {
            Endpoint = "https://example.test",
            DeploymentName = "image-model",
            ApiKey = "test-key",
            OutputPath = Path.Combine(directory, "output"),
            UploadPath = Path.Combine(directory, "upload")
        }));
        return context;
    }
}
