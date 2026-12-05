using BeautySalon.Domain.Identity;
using Microsoft.AspNetCore.Authorization;

namespace BeautySalon.Api.Auth;

/// <summary>Permission-style policies. Endpoints depend on policies, never on role names directly.</summary>
public static class Policies
{
    /// <summary>
    /// Any salon employee. Back-office reads use this instead of "signed in", so future customer accounts
    /// (client portal, Epic E8) can never read staff data.
    /// </summary>
    public const string BackOffice = "backoffice";

    public const string CatalogManage = "catalog.manage";
    public const string CustomersManage = "customers.manage";
    public const string StaffManage = "staff.manage";
    public const string SchedulingManage = "scheduling.manage";
    public const string BillingManage = "billing.manage";
    public const string BillingVoid = "billing.void";
    public const string BillingRefund = "billing.refund";
    public const string SettingsManage = "settings.manage";
    public const string ReportsView = "reports.view";

    /// <summary>A client-portal customer (ADR 0011). Never combined with back-office access.</summary>
    public const string Portal = "portal";
    public const string CustomersPrivacy = "customers.privacy";

    public static void Configure(AuthorizationOptions options)
    {
        options.AddPolicy(BackOffice, p => p.RequireRole(Roles.Owner, Roles.Manager, Roles.Receptionist, Roles.Staff));
        options.AddPolicy(CatalogManage, p => p.RequireRole(Roles.Owner, Roles.Manager));
        options.AddPolicy(CustomersManage, p => p.RequireRole(Roles.Owner, Roles.Manager, Roles.Receptionist));
        options.AddPolicy(StaffManage, p => p.RequireRole(Roles.Owner, Roles.Manager));
        options.AddPolicy(SchedulingManage, p => p.RequireRole(Roles.Owner, Roles.Manager, Roles.Receptionist));
        options.AddPolicy(BillingManage, p => p.RequireRole(Roles.Owner, Roles.Manager, Roles.Receptionist));
        options.AddPolicy(BillingVoid, p => p.RequireRole(Roles.Owner, Roles.Manager));
        options.AddPolicy(BillingRefund, p => p.RequireRole(Roles.Owner, Roles.Manager));
        options.AddPolicy(SettingsManage, p => p.RequireRole(Roles.Owner, Roles.Manager));
        options.AddPolicy(Portal, p => p.RequireRole(Roles.Customer));
        options.AddPolicy(ReportsView, p => p.RequireRole(Roles.Owner, Roles.Manager));
        options.AddPolicy(CustomersPrivacy, p => p.RequireRole(Roles.Owner));
    }
}
