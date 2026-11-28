namespace BeautySalon.Domain.Identity;

/// <summary>Application roles. Replaces the legacy boolean <c>if_boss</c>.</summary>
public static class Roles
{
    public const string Owner = "Owner";
    public const string Manager = "Manager";
    public const string Receptionist = "Receptionist";
    public const string Staff = "Staff";

    public static readonly IReadOnlyList<string> All = [Owner, Manager, Receptionist, Staff];
}
