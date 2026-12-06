using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;

namespace CakeShop.IntegrationTests;

public sealed class TestHostEnvironment : IHostEnvironment
{
    public string EnvironmentName { get; set; } = Environments.Development;
    public string ApplicationName { get; set; } = "CakeShop.IntegrationTests";
    public string ContentRootPath { get; set; } = Path.GetTempPath();
    public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
}
