using EcoRoad.Iam.Infrastructure.Pipeline.Middleware.Extensions;
using EcoRoad.Iam.Domain.Model.ValueObjects;
using EcoRoad.Shared.Interfaces.Rest.Resources;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace EcoRoad.Iam.Infrastructure.Pipeline.Middleware.Attributes;

/// <summary>
/// Requires an authenticated user with active access. Responds with <c>401</c> otherwise.
/// </summary>
/// <remarks>
/// The authenticated user is resolved beforehand by the request authorization middleware.
/// </remarks>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class AuthorizeAttribute : Attribute, IAuthorizationFilter
{
    private readonly Permission? _permission;

    public AuthorizeAttribute() { }

    public AuthorizeAttribute(Permission permission) => _permission = permission;

    /// <inheritdoc />
    public void OnAuthorization(AuthorizationFilterContext context)
    {
        var allowAnonymous = context.ActionDescriptor.EndpointMetadata.OfType<AllowAnonymousAttribute>().Any();
        if (allowAnonymous)
        {
            return;
        }

        var user = context.HttpContext.FindAuthenticatedUser();
        if (user == null)
        {
            context.Result = new UnauthorizedObjectResult(
                new ErrorResource("UNAUTHENTICATED", "A valid session token is required."));
        }
        else if (_permission.HasValue && !user.HasPermission(_permission.Value))
        {
            context.Result = new ObjectResult(new ErrorResource("PERMISSION_REQUIRED", "The requested action is not allowed for this user."))
            {
                StatusCode = StatusCodes.Status403Forbidden
            };
        }
    }
}
