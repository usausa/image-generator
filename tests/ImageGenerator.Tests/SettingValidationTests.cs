namespace ImageGenerator.Tests;

using ImageGenerator.Settings;

using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

using Xunit;

public sealed class SettingValidationTests
{
    [Theory]
    [InlineData("Endpoint", "")]
    [InlineData("Endpoint", "not-a-url")]
    [InlineData("Endpoint", "ftp://example.test")]
    [InlineData("DeploymentName", "")]
    [InlineData("ApiKey", " ")]
    [InlineData("OutputPath", "")]
    [InlineData("UploadPath", "")]
    public void InvalidConfigurationStopsStartup(string key, string value)
    {
        using var factory = new TestApplicationFactory(key, value);

        var exception = Record.Exception(factory.CreateClient);

        Assert.NotNull(FindValidationException(exception));
    }

    [Fact]
    public void ValidConfigurationStarts()
    {
        using var factory = new TestApplicationFactory();
        using var client = factory.CreateClient();
        var setting = factory.Services.GetRequiredService<IOptions<ImageGeneratorSetting>>().Value;
        Assert.Equal("https://example.test", setting.Endpoint);
    }

    private static OptionsValidationException? FindValidationException(Exception? exception)
    {
        while (exception is not null)
        {
            if (exception is OptionsValidationException validation)
            {
                return validation;
            }
            exception = exception.InnerException;
        }
        return null;
    }

    private sealed class TestApplicationFactory(string? key = null, string? value = null) : WebApplicationFactory<global::Program>
    {
        private readonly DirectoryInfo directory = Directory.CreateTempSubdirectory();

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseSetting("http_ports", string.Empty);
            builder.UseSetting("ImageGenerator:Endpoint", "https://example.test");
            builder.UseSetting("ImageGenerator:DeploymentName", "image-model");
            builder.UseSetting("ImageGenerator:ApiKey", "test-key");
            builder.UseSetting("ImageGenerator:OutputPath", Path.Combine(directory.FullName, "output"));
            builder.UseSetting("ImageGenerator:UploadPath", Path.Combine(directory.FullName, "upload"));
            builder.UseSetting("ImageGenerator:RetentionDays", "0");
            builder.ConfigureTestServices(services => services.AddDataProtection()
                .PersistKeysToFileSystem(directory.CreateSubdirectory("keys")).UseEphemeralDataProtectionProvider());
            if (key is not null)
            {
                builder.UseSetting("ImageGenerator:" + key, value);
            }
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing && Directory.Exists(directory.FullName))
            {
                directory.Delete(true);
            }
        }
    }
}
