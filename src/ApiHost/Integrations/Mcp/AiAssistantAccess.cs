using ApiHost.Billing;
using ApiHost.Organisations;
using Microsoft.AspNetCore.Authorization;

namespace ApiHost.Integrations.Mcp;

// Whether AI assistants may reach an organisation's data: integrations are in its plan (or turned
// on for it in the back office's feature flags; PlanFeatures.Integrations), and its owner hasn't
// turned them off (Organisation.BlockAiAssistants). Checked on every /mcp request and before
// anyone connects an app, so turning either off works at once.
public static class AiAssistantAccess
{
    public const string TurnedOff = "AI assistants are turned off for this organisation.";

    public static async Task<bool> AllowedAsync(Guid organisationId, Entitlements entitlements, IOrganisationStore organisations, CancellationToken cancellationToken)
        => await entitlements.IsEnabledAsync(organisationId, PlanFeatures.Integrations, cancellationToken)
            && await organisations.FindAsync(organisationId, cancellationToken) is { BlockAiAssistants: false };

    // For /mcp's authorization policy: the organisation of the request's key or token.
    public static async Task<bool> AllowedAsync(AuthorizationHandlerContext context)
        => context is { Resource: HttpContext http, User.Identity.IsAuthenticated: true }
            && await AllowedAsync(
                context.User.GetOrganisationId(),
                http.RequestServices.GetRequiredService<Entitlements>(),
                http.RequestServices.GetRequiredService<IOrganisationStore>(),
                http.RequestAborted);
}
