namespace ImageGenerator.Settings;

using System.ComponentModel.DataAnnotations;

public sealed class ImageGeneratorSetting
{
    [Required]
    public string Endpoint { get; set; } = string.Empty;

    [Required]
    public string DeploymentName { get; set; } = string.Empty;

    [Required]
    public string ApiKey { get; set; } = string.Empty;

    [Required]
    public string OutputPath { get; set; } = "output";

    [Required]
    public string UploadPath { get; set; } = "./upload";

    public int MaxRetries { get; set; } = 5;

    public int RetentionDays { get; set; } = 7;
}
