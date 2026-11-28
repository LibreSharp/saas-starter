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
        services.AddSingleton<IFileStorage>(sp => sp.GetRequiredService<IOptions<StorageOptions>>().Value.Provider switch
        {
            StorageProvider.S3 => ActivatorUtilities.CreateInstance<S3FileStorage>(sp),
            StorageProvider.AzureBlob => ActivatorUtilities.CreateInstance<AzureBlobFileStorage>(sp),
            _ => ActivatorUtilities.CreateInstance<LocalFileStorage>(sp),
        });
        return services;
    }
}
