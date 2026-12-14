using System.ComponentModel.DataAnnotations;
using BeautySalon.Api.Auth;
using BeautySalon.Api.Common;
using BeautySalon.Api.Features.Portal;
using BeautySalon.Domain.Common;
using BeautySalon.Domain.Scheduling;
using BeautySalon.Domain.Settings;
using BeautySalon.Infrastructure.LegacyImport;
using BeautySalon.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace BeautySalon.Api.Features.Settings;

public sealed record SalonProfileResponse(
    string Name, string? Address, string? Phone, string? Email, string? BusinessId, string Currency,
    bool PricesIncludeTax, string? ReceiptFooter, string TimeZone, uint Version, string Language)
{
    public static SalonProfileResponse From(SalonProfile s, SalonTimeZone zone) =>
        new(s.Name, s.Address, s.Phone, s.Email, s.BusinessId, s.Currency, s.PricesIncludeTax, s.ReceiptFooter, zone.Zone.Id, s.Version, s.Language);
}

public sealed record UpdateSalonProfileRequest(
    [property: Required, StringLength(SalonProfile.NameMaxLength)] string Name,
    [property: StringLength(SalonProfile.AddressMaxLength)] string? Address,
    [property: StringLength(30)] string? Phone,
    [property: StringLength(254)] string? Email,
    [property: StringLength(SalonProfile.BusinessIdMaxLength)] string? BusinessId,
    [property: Required, StringLength(3, MinimumLength = 3)] string Currency,
    bool PricesIncludeTax,
    [property: StringLength(SalonProfile.FooterMaxLength)] string? ReceiptFooter,
    uint Version,
    [property: StringLength(Languages.MaxLength)] string? Language = null);

public sealed record TaxRateResponse(Guid Id, decimal Percent, DateOnly ValidFrom, bool IsCurrent, bool CanDelete);

public sealed record CreateTaxRateRequest([property: Range(0, 50)] decimal Percent, DateOnly ValidFrom);

public static class SettingsEndpoints
{
    public static IEndpointRouteBuilder MapSettingsEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/settings").WithTags("Settings").RequireAuthorization(Policies.BackOffice);
        group.MapGet("/salon", GetSalonAsync).WithName("GetSalonProfile");
        group.MapPut("/salon", UpdateSalonAsync).RequireAuthorization(Policies.SettingsManage).WithName("UpdateSalonProfile");
        group.MapGet("/tax-rates", ListTaxRatesAsync).WithName("ListTaxRates");
        group.MapPost("/tax-rates", CreateTaxRateAsync).RequireAuthorization(Policies.SettingsManage).WithName("CreateTaxRate");
        group.MapDelete("/tax-rates/{id:guid}", DeleteTaxRateAsync).RequireAuthorization(Policies.SettingsManage).WithName("DeleteTaxRate");
        group.MapGet("/online-booking", GetOnlineBookingAsync).WithName("GetOnlineBookingRules");
        group.MapPut("/online-booking", UpdateOnlineBookingAsync).RequireAuthorization(Policies.SettingsManage).WithName("UpdateOnlineBookingRules");
        group.MapGet("/data-import", LatestImportAsync).RequireAuthorization(Policies.SettingsManage).WithName("GetLatestLegacyImport");
        return app;
    }

    internal static async Task<Ok<OnlineBookingRulesResponse>> GetOnlineBookingAsync(AppDbContext db, CancellationToken ct) =>
        TypedResults.Ok(OnlineBookingRulesResponse.From(await db.OnlineBookingPolicies.AsNoTracking().FirstAsync(ct)));

    /// <summary>The owner's rules for the client portal (backlog E8-6).</summary>
    internal static async Task<Ok<OnlineBookingRulesResponse>> UpdateOnlineBookingAsync(
        UpdateOnlineBookingRequest request, AppDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var policy = await db.OnlineBookingPolicies.FirstAsync(ct);
        db.ExpectVersion(policy, request.Version);
        policy.Update(request.Enabled, request.MaxDaysAhead, request.MinNoticeMinutes, request.CancellationHours, request.RequiresApproval, clock);
        await db.SaveChangesAsync(ct);
        return TypedResults.Ok(OnlineBookingRulesResponse.From(policy));
    }

    /// <summary>Reconciliation report of the latest legacy import (ADR 0010), or 204 when there was none.</summary>
    internal static async Task<Results<Ok<ImportReport>, NoContent>> LatestImportAsync(AppDbContext db, CancellationToken ct) =>
        await LegacyImporter.LatestAsync(db, ct) is { } report ? TypedResults.Ok(report) : TypedResults.NoContent();

    internal static async Task<Ok<SalonProfileResponse>> GetSalonAsync(AppDbContext db, SalonTimeZone zone, CancellationToken ct) =>
        TypedResults.Ok(SalonProfileResponse.From(await db.SalonProfiles.AsNoTracking().FirstAsync(ct), zone));

    internal static async Task<Ok<SalonProfileResponse>> UpdateSalonAsync(
        UpdateSalonProfileRequest request, AppDbContext db, SalonTimeZone zone, TimeProvider clock, CancellationToken ct)
    {
        var profile = await db.SalonProfiles.FirstAsync(ct);
        db.ExpectVersion(profile, request.Version);
        profile.Update(new SalonProfileDetails(request.Name, request.Address, request.Phone, request.Email, request.BusinessId,
            request.Currency, request.PricesIncludeTax, request.ReceiptFooter, request.Language ?? profile.Language), clock);
        await db.SaveChangesAsync(ct);
        return TypedResults.Ok(SalonProfileResponse.From(profile, zone));
    }

    internal static async Task<Ok<List<TaxRateResponse>>> ListTaxRatesAsync(AppDbContext db, SalonTimeZone zone, TimeProvider clock, CancellationToken ct)
    {
        var today = zone.LocalDate(clock.GetUtcNow());
        var rates = await db.TaxRates.AsNoTracking().OrderByDescending(r => r.ValidFrom).ToListAsync(ct);
        var current = rates.FirstOrDefault(r => r.ValidFrom <= today);
        return TypedResults.Ok(rates.ConvertAll(r => new TaxRateResponse(r.Id, r.Percent, r.ValidFrom, r == current, r.ValidFrom > today)));
    }

    /// <summary>Rates can only be scheduled from today on: past periods are history and must not change.</summary>
    internal static async Task<Results<Created<TaxRateResponse>, ProblemHttpResult>> CreateTaxRateAsync(
        CreateTaxRateRequest request, AppDbContext db, SalonTimeZone zone, TimeProvider clock, CancellationToken ct)
    {
        var today = zone.LocalDate(clock.GetUtcNow());
        if (request.ValidFrom < today)
        {
            return Problem("tax.past_date", "A new VAT rate can start today at the earliest; past periods can't change.");
        }

        if (await db.TaxRates.AnyAsync(r => r.ValidFrom == request.ValidFrom, ct))
        {
            return Problems.Conflict("tax.duplicate_date", "There is already a VAT rate starting on that date.");
        }

        var rate = TaxRate.Create(request.Percent, request.ValidFrom, clock);
        db.TaxRates.Add(rate);
        await db.SaveChangesAsync(ct);
        return TypedResults.Created($"/api/v1/settings/tax-rates/{rate.Id}",
            new TaxRateResponse(rate.Id, rate.Percent, rate.ValidFrom, rate.ValidFrom == today, rate.ValidFrom > today));
    }

    internal static async Task<Results<NoContent, NotFound, ProblemHttpResult>> DeleteTaxRateAsync(
        Guid id, AppDbContext db, SalonTimeZone zone, TimeProvider clock, CancellationToken ct)
    {
        var rate = await db.TaxRates.FirstOrDefaultAsync(r => r.Id == id, ct);
        if (rate is null)
        {
            return TypedResults.NotFound();
        }

        if (rate.ValidFrom <= zone.LocalDate(clock.GetUtcNow()))
        {
            return Problem("tax.in_use", "Only future VAT rates can be deleted.");
        }

        db.TaxRates.Remove(rate);
        await db.SaveChangesAsync(ct);
        return TypedResults.NoContent();
    }

    private static ProblemHttpResult Problem(string code, string detail) =>
        TypedResults.Problem(detail, statusCode: StatusCodes.Status400BadRequest, extensions: new Dictionary<string, object?> { ["code"] = code });
}
