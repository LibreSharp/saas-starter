using System.Security.Claims;

namespace ApiHost.Security;

// Security events in the logs, for spotting attacks and investigating them (OWASP ASVS V16.3):
// sign-ins, refused requests, and signs of stolen tokens. Each entry has the time, the trace ID
// and, through the request's scope, the path; these add the user and the client's address. Never
// log passwords, tokens or codes. docs/security.md lists them.
public sealed partial class SecurityEvents
{
    private SecurityEvents()
    {
    }

    [LoggerMessage(EventId = 1001, Level = LogLevel.Information, Message = "Signed in: user {UserId}, new session {SessionId}, through {Path}")]
    public static partial void SignedIn(ILogger logger, string userId, Guid sessionId, string path);

    [LoggerMessage(EventId = 1002, Level = LogLevel.Warning, Message = "Refused: {Method} {Path} answered {StatusCode} for user {UserId} from {RemoteAddress}")]
    public static partial void Refused(ILogger logger, string method, string path, int statusCode, string userId, string? remoteAddress);

    [LoggerMessage(EventId = 1003, Level = LogLevel.Warning, Message = "A replaced refresh token was used again, so every session of user {UserId} was ended")]
    public static partial void RefreshTokenReused(ILogger logger, string userId);
}

public static class SecurityEventLogging
{
    // Logs the API's refusals: failed sign-ins and other answers from /api/auth (401, 403),
    // requests refused for lack of permission (403) and rate limits (429). A 401 elsewhere is
    // usually an access token that expired, which the client refreshes, so it isn't logged.
    public static IApplicationBuilder UseSecurityEventLogging(this IApplicationBuilder app)
    {
        var logger = app.ApplicationServices.GetRequiredService<ILogger<SecurityEvents>>();
        return app.Use(async (context, next) =>
        {
            await next(context);

            var status = context.Response.StatusCode;
            var request = context.Request;
            var signingIn = request.Path.StartsWithSegments("/api/auth", StringComparison.OrdinalIgnoreCase)
                && status is StatusCodes.Status401Unauthorized or StatusCodes.Status403Forbidden;
            if (signingIn || status is StatusCodes.Status403Forbidden or StatusCodes.Status429TooManyRequests)
            {
                var user = context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? context.User.FindFirstValue("sub") ?? "(none)";
                SecurityEvents.Refused(logger, request.Method, request.Path.Value ?? "", status, user, context.Connection.RemoteIpAddress?.ToString());
            }
        });
    }
}
