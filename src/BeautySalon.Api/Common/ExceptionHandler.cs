using BeautySalon.Domain.Common;
using BeautySalon.Infrastructure.Persistence.Configurations;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace BeautySalon.Api.Common;

/// <summary>Turns known exceptions into RFC 9457 problem responses. Everything else becomes a 500 without internals.</summary>
internal sealed class ExceptionHandler(IProblemDetailsService problems) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext http, Exception exception, CancellationToken ct)
    {
        var (status, title, detail, code) = exception switch
        {
            DomainException e => (StatusCodes.Status400BadRequest, "Business rule violated", e.Message, e.Code),
            DbUpdateConcurrencyException => (StatusCodes.Status409Conflict, "Conflict",
                "This record was changed by someone else. Reload and try again.", "concurrency_conflict"),
            DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.ExclusionViolation } pg } =>
                pg.ConstraintName == AppointmentConstraints.CustomerNoOverlap
                    ? (StatusCodes.Status409Conflict, "Conflict", "The customer already has an appointment at that time.", "appointment.customer_busy")
                    : (StatusCodes.Status409Conflict, "Conflict", "That time is no longer available. Pick another slot.", "appointment.slot_taken"),
            DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: BillingConstraints.AppointmentInvoicedOnce } } =>
                (StatusCodes.Status409Conflict, "Conflict", "One of these appointments is already on another invoice.", "invoice.appointment_already_invoiced"),
            DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } } =>
                (StatusCodes.Status409Conflict, "Conflict", "A record with the same unique value already exists.", "unique_violation"),
            _ => (0, string.Empty, string.Empty, string.Empty),
        };

        if (status == 0)
        {
            return false; // fall back to the default 500 problem response
        }

        http.Response.StatusCode = status;
        return await problems.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = http,
            Exception = exception,
            ProblemDetails = new ProblemDetails
            {
                Status = status,
                Title = title,
                Detail = detail,
                Extensions = { ["code"] = code },
            },
        });
    }
}
