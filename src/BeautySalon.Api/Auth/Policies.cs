using BeautySalon.Domain.Identity;
using Microsoft.AspNetCore.Authorization;

namespace BeautySalon.Api.Auth;

/// <summary>Permission-style policies. Endpoints depend on policies, never on role names directly.</summary>
public static class Policies
{
    public const string CatalogManage = "catalog.manage";

    public static void Configure(AuthorizationOptions options)
    {
        options.AddPolicy(CatalogManage, p => p.RequireRole(Roles.Owner, Roles.Manager));
    }
}
