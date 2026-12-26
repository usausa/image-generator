using ImageGenerator.Components;
using ImageGenerator.Localization;
using ImageGenerator.Services;
using ImageGenerator.Settings;

using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting.WindowsServices;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;

using Serilog;

//--------------------------------------------------------------------------------
// Configure builder
//--------------------------------------------------------------------------------

Directory.SetCurrentDirectory(AppContext.BaseDirectory);
var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    Args = args,
    ContentRootPath = WindowsServiceHelpers.IsWindowsService() ? AppContext.BaseDirectory : default
});

// Path
builder.Configuration.SetBasePath(AppContext.BaseDirectory);

// Service
builder.Host
    .UseWindowsService()
    .UseSystemd();

// Logging
builder.Logging.ClearProviders();
builder.Services.AddSerilog(options => options.ReadFrom.Configuration(builder.Configuration));

// App services
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

builder.Services.AddLocalization(options => options.ResourcesPath = "Resources");
builder.Services.AddSingleton<IStringLocalizerFactory, JsonStringLocalizerFactory>();

builder.Services.AddOptions<ImageGeneratorSetting>()
    .Bind(builder.Configuration.GetSection("ImageGenerator"))
    .ValidateDataAnnotations()
    .Validate(static setting => Uri.TryCreate(setting.Endpoint, UriKind.Absolute, out var endpoint) &&
        (endpoint.Scheme is "http" or "https"), "ImageGenerator:Endpoint must be an absolute HTTP(S) URL.")
    .ValidateOnStart();

builder.Services.AddHttpClient(nameof(ImageGeneratorService), client =>
{
    client.Timeout = Timeout.InfiniteTimeSpan;
});

builder.Services.AddSingleton<ImageGeneratorService>();
builder.Services.AddHostedService<FileRetentionService>();

//--------------------------------------------------------------------------------
// Configure request pipeline
//--------------------------------------------------------------------------------

var app = builder.Build();

// Ensure upload and output directories exist (relative to AppContext.BaseDirectory = CWD).
var setting = app.Services.GetRequiredService<IOptions<ImageGeneratorSetting>>().Value;
var uploadDir = Path.GetFullPath(setting.UploadPath);
var outputDir = Path.GetFullPath(setting.OutputPath);
Directory.CreateDirectory(uploadDir);
Directory.CreateDirectory(outputDir);

app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(uploadDir),
    RequestPath = "/uploads"
});
app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(outputDir),
    RequestPath = "/output"
});

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseRequestLocalization(options =>
{
#pragma warning disable CA1861
    var cultures = new[] { "en", "ja" };
    options.SetDefaultCulture("en")
        .AddSupportedCultures(cultures)
        .AddSupportedUICultures(cultures);
#pragma warning restore CA1861
});
app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
