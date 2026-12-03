using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;

namespace localmarket_preordersystem.Services;

// A jogosultságot az AuthorizeRouteView ellenőrzi, az endpoint-szintű [Authorize] ne indítson challenge-et.
public sealed class PassThroughAuthorizationHandler : IAuthorizationMiddlewareResultHandler
{
    public Task HandleAsync(RequestDelegate next, HttpContext context, AuthorizationPolicy policy, PolicyAuthorizationResult authorizeResult)
        => next(context);
}
