namespace BeautySalon.Domain.Billing;

public enum InvoiceStatus
{
    /// <summary>Being prepared; can still change or be deleted. Has no number.</summary>
    Draft,

    /// <summary>Has a legal number; amounts are frozen. Accepts payments.</summary>
    Issued,

    /// <summary>Cancelled after issue (number stays used, appointments can be invoiced again).</summary>
    Void,
}

public enum PaymentStatus
{
    Unpaid,
    PartiallyPaid,
    Paid,

    /// <summary>Everything paid was given back.</summary>
    Refunded,
}

public enum DiscountType
{
    None,
    Percent,
    Amount,
}

public enum PaymentMethod
{
    Cash,
    Card,
    BankTransfer,
    Other,
}
