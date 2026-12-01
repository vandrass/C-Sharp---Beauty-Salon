using BeautySalon.Domain.Identity;
using Microsoft.AspNetCore.Authorization;

namespace BeautySalon.Api.Auth;

/// <summary>Permission-style policies. Endpoints depend on policies, never on role names directly.</summary>
public static class Policies
{
    public const string CatalogManage = "catalog.manage";
    public const string CustomersManage = "customers.manage";
    public const string StaffManage = "staff.manage";
    public const string SchedulingManage = "scheduling.manage";
    public const string BillingManage = "billing.manage";
    public const string BillingVoid = "billing.void";
    public const string BillingRefund = "billing.refund";
    public const string SettingsManage = "settings.manage";

    public static void Configure(AuthorizationOptions options)
    {
        options.AddPolicy(CatalogManage, p => p.RequireRole(Roles.Owner, Roles.Manager));
        options.AddPolicy(CustomersManage, p => p.RequireRole(Roles.Owner, Roles.Manager, Roles.Receptionist));
        options.AddPolicy(StaffManage, p => p.RequireRole(Roles.Owner, Roles.Manager));
        options.AddPolicy(SchedulingManage, p => p.RequireRole(Roles.Owner, Roles.Manager, Roles.Receptionist));
        options.AddPolicy(BillingManage, p => p.RequireRole(Roles.Owner, Roles.Manager, Roles.Receptionist));
        options.AddPolicy(BillingVoid, p => p.RequireRole(Roles.Owner, Roles.Manager));
        options.AddPolicy(BillingRefund, p => p.RequireRole(Roles.Owner, Roles.Manager));
        options.AddPolicy(SettingsManage, p => p.RequireRole(Roles.Owner, Roles.Manager));
    }
}
