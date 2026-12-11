namespace ApiHost.Realtime;

// Browsers say which site's page is connecting (Origin), and don't apply the same-origin rule to
// WebSockets, so the hub checks it: the app's own address, App:ClientUrl or, in Development, this
// computer (the Vite dev server is on another port). Programs that aren't browsers send no Origin.
public static class HubOriginCheck
{
    public static void UseHubOriginCheck(this WebApplication app)
        => app.Use(async (context, next) =>
        {
            var origin = context.Request.Headers.Origin.ToString();
            if (context.Request.Path.StartsWithSegments(AppHub.Path, StringComparison.OrdinalIgnoreCase)
                && origin.Length > 0
                && !IsAllowed(origin, context.Request.Host.Value, app.Configuration["App:ClientUrl"], app.Environment.IsDevelopment()))
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                return;
            }

            await next(context);
        });

    public static bool IsAllowed(string origin, string? host, string? clientUrl, bool development)
    {
        if (!Uri.TryCreate(origin, UriKind.Absolute, out var from))
        {
            return false;
        }

        return (development && from.IsLoopback)
               // Read with the origin's scheme, so a default port matches however it's written.
               || SameAddress(from, $"{from.Scheme}://{host}")
               || SameAddress(from, clientUrl);
    }

    private static bool SameAddress(Uri from, string? address)
        => Uri.TryCreate(address, UriKind.Absolute, out var other)
           && string.Equals(from.Authority, other.Authority, StringComparison.OrdinalIgnoreCase);
}
