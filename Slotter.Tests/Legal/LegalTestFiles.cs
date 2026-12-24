using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Slotter.Configuration;

namespace Slotter.Tests.Legal;

/// <summary>A temporary content root with Markdown files and a service provider over the "Legal" settings.</summary>
public sealed class LegalTestFiles : IDisposable
{
    public string Root { get; } = Directory.CreateTempSubdirectory("slotter-legal-").FullName;

    public string Write(string name, string markdown)
    {
        File.WriteAllText(Path.Combine(Root, name), markdown);
        return name;
    }

    public ServiceProvider Build(Dictionary<string, string?> values)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(values).Build();
        var environment = new TestHostEnvironment { ContentRootPath = Root, ContentRootFileProvider = new NullFileProvider() };
        return new ServiceCollection().AddSingleton<IHostEnvironment>(environment).AddAppSettings(configuration).BuildServiceProvider();
    }

    public void Dispose() => Directory.Delete(Root, recursive: true);

    private sealed class TestHostEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Test";
        public string ApplicationName { get; set; } = "Slotter";
        public string ContentRootPath { get; set; } = "";
        public IFileProvider ContentRootFileProvider { get; set; } = default!;
    }
}
