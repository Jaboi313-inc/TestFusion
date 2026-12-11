using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace TestFusion.Data.Extensions;

public static class ServiceCollectionExtensions {
    public static IServiceCollection AddTestFusionData(this IServiceCollection services, string connectionString) {
        return services.AddDbContextFactory<AppDbContext>(options => options.UseNpgsql(connectionString));
    }
}
