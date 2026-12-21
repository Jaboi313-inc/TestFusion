using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using TestFusion.Core.Interfaces;
using TestFusion.Services.Extensions;

namespace TestFusion.Tests.Services;

public class SharedDataProtectionTests {
    [Fact]
    public void StandaloneDataProtection_SharesCredentialsWithHostedDataProtection() {
        var keysDirectory = Directory.CreateTempSubdirectory("TestFusion-keys-");
        try {
            var configuration = new ConfigurationBuilder().Build();
            var hostedServices = new ServiceCollection();
            hostedServices.AddLogging();
            hostedServices.AddSingleton<IHostEnvironment>(new TestHostEnvironment(keysDirectory.FullName));
            hostedServices.AddTestFusionServices(configuration, keysDirectory.FullName);

            using var hostedProvider = hostedServices.BuildServiceProvider();
            using var hostedScope = hostedProvider.CreateScope();
            var hostedProtector = hostedScope.ServiceProvider.GetRequiredService<ISecretProtector>();
            var hostedPayload = hostedProtector.Protect("hosted-test-credential");

            var desktopServices = new ServiceCollection();
            desktopServices.AddLogging();
            desktopServices.AddSingleton<IHostEnvironment>(new TestHostEnvironment(null));
            desktopServices.AddTestFusionServices(configuration, keysDirectory.FullName, useStandaloneDataProtection: true);

            using var desktopProvider = desktopServices.BuildServiceProvider();
            using var desktopScope = desktopProvider.CreateScope();
            var desktopProtector = desktopScope.ServiceProvider.GetRequiredService<ISecretProtector>();

            Assert.Equal("hosted-test-credential", desktopProtector.Unprotect(hostedPayload));
            Assert.Equal("desktop-test-credential", hostedProtector.Unprotect(desktopProtector.Protect("desktop-test-credential")));
        } finally {
            keysDirectory.Delete(recursive: true);
        }
    }

    private sealed class TestHostEnvironment(string? contentRootPath) : IHostEnvironment {
        public string EnvironmentName { get; set; } = "Development";
        public string ApplicationName { get; set; } = "TestFusion";
        public string ContentRootPath {
            get => contentRootPath ?? throw new NotImplementedException();
            set => contentRootPath = value;
        }
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
