using System.Globalization;
using Microsoft.AspNetCore.Localization;
using Microsoft.Extensions.Options;

namespace ApiHost.Localization;

public static class LocalizationSetup
{
    public static IServiceCollection AddAppLocalization(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<LocalizationOptions>(configuration.GetSection(LocalizationOptions.SectionName));
        return services;
    }

    // Each request is in the language the client asks for (its Accept-Language header, which the
    // client sends from the language its person chose), when it's one of Localization:Languages;
    // otherwise the first of them. Loads the texts in Locales/ too.
    public static WebApplication UseAppLocalization(this WebApplication app)
    {
        Texts.LoadFrom(Path.Combine(AppContext.BaseDirectory, "Locales"));
        var options = app.Services.GetRequiredService<IOptions<LocalizationOptions>>().Value;
        Texts.DefaultLanguage = options.DefaultLanguage;
        var cultures = options.Available.Select(language => new CultureInfo(language)).ToList();
        app.UseRequestLocalization(new RequestLocalizationOptions
        {
            DefaultRequestCulture = new RequestCulture(options.DefaultLanguage),
            SupportedCultures = cultures,
            SupportedUICultures = cultures,
            // Only the header: no cookie or query string to set a language from outside.
            RequestCultureProviders = [new AcceptLanguageHeaderRequestCultureProvider()],
        });
        return app;
    }
}
