using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace ApiHost.Storage;

public static class StorageSetup
{
    // Registers IFileStorage for the provider in Storage:Provider (Local by default).
    public static IServiceCollection AddFileStorage(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<StorageOptions>(configuration.GetSection(StorageOptions.SectionName));
        services.AddDataProtection();
        services.TryAddSingleton(TimeProvider.System);
        // Its own registration, so the /api/files endpoints reach it even if IFileStorage is
        // wrapped (for example to add logging or metrics). Only created when Provider is Local.
        services.AddSingleton<LocalFileStorage>();
        services.AddSingleton<IFileStorage>(sp => sp.GetRequiredService<IOptions<StorageOptions>>().Value.Provider switch
        {
            StorageProvider.S3 => ActivatorUtilities.CreateInstance<S3FileStorage>(sp),
            StorageProvider.AzureBlob => ActivatorUtilities.CreateInstance<AzureBlobFileStorage>(sp),
            _ => sp.GetRequiredService<LocalFileStorage>(),
        });
        return services;
    }
}
