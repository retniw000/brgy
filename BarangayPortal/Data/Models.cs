using SQLite;

namespace BarangayPortal.Data;

// ─────────────────────────────────────────────────────────────
//  Entities (one class = one SQLite table)
//    Resident 1 ── * ClearanceRequest * ── 1 DocumentType
//    ClearanceRequest 1 ── * PaymentRecord
// ─────────────────────────────────────────────────────────────

public enum RequestStatus
{
    Submitted = 0,
    UnderReview = 1,
    ForPayment = 2,
    Processing = 3,
    ReadyForPickup = 4,
    Released = 5,
    Rejected = 6,
    Cancelled = 7
}

public enum PaymentMethod
{
    Cash = 0,
    GCash = 1,
    Maya = 2
}

public enum PaymentStatus
{
    PendingVerification = 0,
    Paid = 1,
    Rejected = 2,
    Waived = 3
}

[Table("Resident")]
public class Resident
{
    [PrimaryKey, AutoIncrement] public int Id { get; set; }
    public string FirstName { get; set; } = "";
    public string MiddleName { get; set; } = "";
    public string LastName { get; set; } = "";
    public DateTime BirthDate { get; set; }
    public string Sex { get; set; } = "";
    public string CivilStatus { get; set; } = "";
    public string Address { get; set; } = "";
    public string Purok { get; set; } = "";
    public string ContactNumber { get; set; } = "";
    public int ResidentSinceYear { get; set; }
    public bool IsVoter { get; set; }
    public DateTime CreatedAt { get; set; }

    [Ignore]
    public string FullName => string.IsNullOrWhiteSpace(MiddleName)
        ? $"{FirstName} {LastName}"
        : $"{FirstName} {MiddleName.Trim()[0]}. {LastName}";

    [Ignore]
    public int Age
    {
        get
        {
            var today = DateTime.Today;
            int age = today.Year - BirthDate.Year;
            if (BirthDate.Date > today.AddYears(-age)) age--;
            return age;
        }
    }

    [Ignore] public string FullAddress => string.IsNullOrWhiteSpace(Purok) ? Address : $"{Address}, {Purok}";
}

[Table("DocumentType")]
public class DocumentType
{
    [PrimaryKey, AutoIncrement] public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public decimal Fee { get; set; }
    public int ProcessingDays { get; set; }
    public int ValidityMonths { get; set; } = 6;
    /// <summary>One requirement per line.</summary>
    public string Requirements { get; set; } = "";
    public bool IsActive { get; set; } = true;

    [Ignore] public string FeeText => Money.Format(Fee);

    [Ignore]
    public string ProcessingText => ProcessingDays switch
    {
        0 => "Same day",
        1 => "1 day",
        _ => $"{ProcessingDays} days"
    };

    [Ignore]
    public string[] RequirementList => (Requirements ?? "")
        .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}

[Table("ClearanceRequest")]
public class ClearanceRequest
{
    [PrimaryKey, AutoIncrement] public int Id { get; set; }
    public string ReferenceNo { get; set; } = "";
    public int ResidentId { get; set; }
    public int DocumentTypeId { get; set; }
    public string Purpose { get; set; } = "";
    public int Copies { get; set; } = 1;
    public RequestStatus Status { get; set; }
    public string Remarks { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public DateTime? ReleasedAt { get; set; }

    [Ignore] public string ClaimNo => Id.ToString("0000");
}

[Table("PaymentRecord")]
public class PaymentRecord
{
    [PrimaryKey, AutoIncrement] public int Id { get; set; }
    public int ClearanceRequestId { get; set; }
    public decimal Amount { get; set; }
    public PaymentMethod Method { get; set; }
    /// <summary>GCash / Maya transaction reference typed by the resident.</summary>
    public string ReferenceNo { get; set; } = "";
    /// <summary>Official receipt number, issued when staff confirm the payment.</summary>
    public string OrNumber { get; set; }
    public PaymentStatus Status { get; set; }
    public DateTime PaidAt { get; set; }
    public string VerifiedBy { get; set; } = "";
}

/// <summary>A request joined with its resident, document type and payments (not a table).</summary>
public class RequestView
{
    public ClearanceRequest Request { get; }
    public Resident Resident { get; }
    public DocumentType Doc { get; }
    public List<PaymentRecord> Payments { get; }

    public RequestView(ClearanceRequest request, Resident resident, DocumentType doc, List<PaymentRecord> payments)
    {
        Request = request;
        Resident = resident;
        Doc = doc;
        Payments = payments;
    }

    public decimal AmountDue => Doc.Fee * Request.Copies;
    public bool HasPendingPayment => Payments.Any(p => p.Status == PaymentStatus.PendingVerification);
    public PaymentRecord SettledPayment => Payments.FirstOrDefault(p => p.Status is PaymentStatus.Paid or PaymentStatus.Waived);
}

/// <summary>A payment joined with the request it pays for (not a table).</summary>
public class PaymentView
{
    public PaymentRecord Payment { get; }
    public RequestView Request { get; }

    public PaymentView(PaymentRecord payment, RequestView request)
    {
        Payment = payment;
        Request = request;
    }
}

public static class Money
{
    static readonly System.Globalization.CultureInfo Ph = System.Globalization.CultureInfo.InvariantCulture;

    public static string Format(decimal amount) => amount == 0 ? "Free" : "₱" + amount.ToString("#,##0.00", Ph);
    public static string Exact(decimal amount) => "₱" + amount.ToString("#,##0.00", Ph);
}

public static class StatusText
{
    public static string Label(RequestStatus s) => s switch
    {
        RequestStatus.Submitted => "Submitted",
        RequestStatus.UnderReview => "Under review",
        RequestStatus.ForPayment => "For payment",
        RequestStatus.Processing => "Processing",
        RequestStatus.ReadyForPickup => "Ready for pickup",
        RequestStatus.Released => "Released",
        RequestStatus.Rejected => "Rejected",
        RequestStatus.Cancelled => "Cancelled",
        _ => s.ToString()
    };

    public static string Label(PaymentStatus s) => s switch
    {
        PaymentStatus.PendingVerification => "To verify",
        PaymentStatus.Paid => "Paid",
        PaymentStatus.Rejected => "Rejected",
        PaymentStatus.Waived => "Free",
        _ => s.ToString()
    };

    public static string Label(PaymentMethod m) => m switch
    {
        PaymentMethod.Cash => "Cash",
        PaymentMethod.GCash => "GCash",
        PaymentMethod.Maya => "Maya",
        _ => m.ToString()
    };

    public static bool IsOpen(RequestStatus s) =>
        s is not (RequestStatus.Released or RequestStatus.Rejected or RequestStatus.Cancelled);
}
