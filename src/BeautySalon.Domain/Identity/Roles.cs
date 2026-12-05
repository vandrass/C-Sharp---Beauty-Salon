namespace BeautySalon.Domain.Identity;

/// <summary>Application roles. Replaces the legacy boolean <c>if_boss</c>.</summary>
public static class Roles
{
    public const string Owner = "Owner";
    public const string Manager = "Manager";
    public const string Receptionist = "Receptionist";
    public const string Staff = "Staff";

    /// <summary>A client who signed up in the client portal (ADR 0011). Never has access to the back office.</summary>
    public const string Customer = "Customer";

    /// <summary>Roles of salon employees (back office). Invitations may only grant these.</summary>
    public static readonly IReadOnlyList<string> StaffRoles = [Owner, Manager, Receptionist, Staff];

    public static readonly IReadOnlyList<string> All = [.. StaffRoles, Customer];
}
