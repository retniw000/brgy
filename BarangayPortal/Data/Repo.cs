using SQLite;

namespace BarangayPortal.Data;

/// <summary>Thrown when an action breaks a business rule. The message is shown to the user.</summary>
public class RuleException : Exception
{
    public RuleException(string message) : base(message) { }
}

/// <summary>
/// All reads and writes for the four entities, plus the request workflow:
/// Submitted → Under review → For payment → Processing → Ready for pickup → Released
/// (or Rejected / Cancelled).
/// </summary>
public static class Repo
{
    static SQLiteConnection C => Db.Conn;

    // ───────────────────────── Residents ─────────────────────────

    public static List<Resident> Residents(string search = null)
    {
        var all = C.Table<Resident>().ToList()
            .OrderBy(r => r.LastName).ThenBy(r => r.FirstName).ToList();
        if (string.IsNullOrWhiteSpace(search)) return all;

        var s = search.Trim().ToLowerInvariant();
        return all.Where(r =>
            r.FullName.ToLowerInvariant().Contains(s) ||
            (r.LastName ?? "").ToLowerInvariant().Contains(s) ||
            (r.FullAddress ?? "").ToLowerInvariant().Contains(s)).ToList();
    }

    public static Resident GetResident(int id) => C.Find<Resident>(id);

    public static void SaveResident(Resident r)
    {
        r.FirstName = (r.FirstName ?? "").Trim();
        r.MiddleName = (r.MiddleName ?? "").Trim();
        r.LastName = (r.LastName ?? "").Trim();
        r.Address = (r.Address ?? "").Trim();
        r.ContactNumber = new string((r.ContactNumber ?? "").Where(char.IsDigit).ToArray());

        if (r.FirstName.Length == 0 || r.LastName.Length == 0) throw new RuleException("Enter the first and last name.");
        if (r.BirthDate == default) throw new RuleException("Choose a birth date.");
        if (r.BirthDate.Date > DateTime.Today) throw new RuleException("Birth date can't be in the future.");
        if (string.IsNullOrWhiteSpace(r.Sex)) throw new RuleException("Choose sex.");
        if (string.IsNullOrWhiteSpace(r.CivilStatus)) throw new RuleException("Choose civil status.");
        if (r.Address.Length == 0) throw new RuleException("Enter the house no. and street.");
        if (string.IsNullOrWhiteSpace(r.Purok)) throw new RuleException("Choose a purok.");
        if (r.ResidentSinceYear < r.BirthDate.Year || r.ResidentSinceYear > DateTime.Today.Year)
            throw new RuleException($"Resident since must be between {r.BirthDate.Year} and {DateTime.Today.Year}.");
        if (r.ContactNumber.Length > 0 && !(r.ContactNumber.Length == 11 && r.ContactNumber.StartsWith("09")))
            throw new RuleException("Contact number should look like 09171234567.");

        if (r.Id == 0)
        {
            r.CreatedAt = DateTime.Now;
            C.Insert(r);
        }
        else C.Update(r);
    }

    public static void DeleteResident(int id)
    {
        int used = C.ExecuteScalar<int>("SELECT COUNT(*) FROM ClearanceRequest WHERE ResidentId = ?", id);
        if (used > 0) throw new RuleException($"This resident has {used} request(s) on file and can't be deleted.");
        C.Delete<Resident>(id);
    }

    // ─────────────────────── Document types ───────────────────────

    public static List<DocumentType> DocumentTypes(bool activeOnly)
    {
        var list = C.Table<DocumentType>().ToList().OrderBy(d => d.Name).ToList();
        return activeOnly ? list.Where(d => d.IsActive).ToList() : list;
    }

    public static DocumentType GetDoc(int id) => C.Find<DocumentType>(id);

    public static void SaveDoc(DocumentType d)
    {
        d.Name = (d.Name ?? "").Trim();
        d.Description = (d.Description ?? "").Trim();
        d.Requirements = string.Join("\n", d.RequirementList);

        if (d.Name.Length == 0) throw new RuleException("Enter the document name.");
        if (d.Fee < 0) throw new RuleException("Fee can't be negative.");
        if (d.ProcessingDays < 0 || d.ProcessingDays > 30) throw new RuleException("Processing time must be 0 to 30 days.");
        if (d.ValidityMonths < 1 || d.ValidityMonths > 24) throw new RuleException("Validity must be 1 to 24 months.");

        bool taken = C.Table<DocumentType>().ToList()
            .Any(x => x.Id != d.Id && string.Equals(x.Name, d.Name, StringComparison.OrdinalIgnoreCase));
        if (taken) throw new RuleException("A document type with this name already exists.");

        if (d.Id == 0) C.Insert(d);
        else C.Update(d);
    }

    public static void DeleteDoc(int id)
    {
        int used = C.ExecuteScalar<int>("SELECT COUNT(*) FROM ClearanceRequest WHERE DocumentTypeId = ?", id);
        if (used > 0) throw new RuleException($"Used by {used} request(s). Turn it off instead of deleting.");
        C.Delete<DocumentType>(id);
    }

    // ───────────────────────── Requests ─────────────────────────

    /// <summary>Loads requests joined with resident, document type and payments, newest first.</summary>
    public static List<RequestView> Requests(Func<ClearanceRequest, bool> filter = null)
    {
        var requests = C.Table<ClearanceRequest>().ToList();
        if (filter != null) requests = requests.Where(filter).ToList();
        if (requests.Count == 0) return new List<RequestView>();

        var residents = C.Table<Resident>().ToList().ToDictionary(r => r.Id);
        var docs = C.Table<DocumentType>().ToList().ToDictionary(d => d.Id);
        var payments = C.Table<PaymentRecord>().ToList().ToLookup(p => p.ClearanceRequestId);

        return requests
            .OrderByDescending(r => r.CreatedAt)
            .Select(r => new RequestView(r, residents[r.ResidentId], docs[r.DocumentTypeId],
                payments[r.Id].OrderBy(p => p.PaidAt).ToList()))
            .ToList();
    }

    public static RequestView GetRequest(int id) => Requests(r => r.Id == id).FirstOrDefault();

    public static ClearanceRequest Submit(int residentId, int docTypeId, string purpose, int copies)
    {
        var resident = GetResident(residentId) ?? throw new RuleException("Choose a resident.");
        var doc = GetDoc(docTypeId) ?? throw new RuleException("Choose a document.");
        if (!doc.IsActive) throw new RuleException($"{doc.Name} isn't available right now.");
        if (string.IsNullOrWhiteSpace(purpose)) throw new RuleException("Choose a purpose.");
        if (copies < 1 || copies > 5) throw new RuleException("You can request 1 to 5 copies.");

        bool hasOpen = C.Table<ClearanceRequest>().ToList()
            .Any(r => r.ResidentId == resident.Id && r.DocumentTypeId == doc.Id && StatusText.IsOpen(r.Status));
        if (hasOpen) throw new RuleException($"There's already an open {doc.Name} request for {resident.FirstName}.");

        var now = DateTime.Now;
        var request = new ClearanceRequest
        {
            ReferenceNo = NextReference(now.Year),
            ResidentId = resident.Id,
            DocumentTypeId = doc.Id,
            Purpose = purpose.Trim(),
            Copies = copies,
            Status = RequestStatus.Submitted,
            Remarks = "",
            CreatedAt = now,
            UpdatedAt = now
        };
        C.Insert(request);
        return request;
    }

    public static void StartReview(int id)
    {
        var r = Load(id);
        Expect(r, RequestStatus.Submitted);
        SetStatus(r, RequestStatus.UnderReview);
    }

    /// <summary>Approves a request. Free documents skip payment and go straight to processing.</summary>
    public static void Approve(int id, string staff)
    {
        var r = Load(id);
        Expect(r, RequestStatus.Submitted, RequestStatus.UnderReview);
        decimal due = GetDoc(r.DocumentTypeId).Fee * r.Copies;

        if (due == 0)
        {
            C.RunInTransaction(() =>
            {
                C.Insert(new PaymentRecord
                {
                    ClearanceRequestId = r.Id, Amount = 0, Method = PaymentMethod.Cash, ReferenceNo = "",
                    Status = PaymentStatus.Waived, PaidAt = DateTime.Now, VerifiedBy = staff
                });
                SetStatus(r, RequestStatus.Processing);
            });
        }
        else SetStatus(r, RequestStatus.ForPayment);
    }

    public static void Reject(int id, string reason)
    {
        var r = Load(id);
        Expect(r, RequestStatus.Submitted, RequestStatus.UnderReview);
        if (string.IsNullOrWhiteSpace(reason)) throw new RuleException("Give a reason so the resident knows what to fix.");
        SetStatus(r, RequestStatus.Rejected, reason.Trim());
    }

    public static void Cancel(int id)
    {
        var r = Load(id);
        Expect(r, RequestStatus.Submitted, RequestStatus.UnderReview, RequestStatus.ForPayment);
        if (PaymentsFor(id).Any(p => p.Status == PaymentStatus.PendingVerification))
            throw new RuleException("A payment is still being checked. Ask the barangay to cancel it.");
        SetStatus(r, RequestStatus.Cancelled, "Cancelled by resident");
    }

    public static void MarkReady(int id)
    {
        var r = Load(id);
        Expect(r, RequestStatus.Processing);
        SetStatus(r, RequestStatus.ReadyForPickup);
    }

    public static void Release(int id, string staff)
    {
        var r = Load(id);
        Expect(r, RequestStatus.ReadyForPickup);
        SetStatus(r, RequestStatus.Released, $"Released by {staff}");
    }

    // ───────────────────────── Payments ─────────────────────────

    public static List<PaymentRecord> PaymentsFor(int requestId) =>
        C.Table<PaymentRecord>().Where(p => p.ClearanceRequestId == requestId).ToList();

    public static List<PaymentView> Payments(Func<PaymentRecord, bool> filter = null)
    {
        var views = Requests().ToDictionary(v => v.Request.Id);
        var list = C.Table<PaymentRecord>().ToList();
        if (filter != null) list = list.Where(filter).ToList();
        return list
            .OrderByDescending(p => p.PaidAt)
            .Select(p => new PaymentView(p, views[p.ClearanceRequestId]))
            .ToList();
    }

    /// <summary>Resident sends a GCash/Maya reference number; staff verify it later.</summary>
    public static void SubmitOnlinePayment(int requestId, PaymentMethod method, string referenceNo)
    {
        var r = Load(requestId);
        Expect(r, RequestStatus.ForPayment);
        if (method == PaymentMethod.Cash) throw new RuleException("Cash is paid at the barangay hall.");

        var digits = new string((referenceNo ?? "").Where(char.IsDigit).ToArray());
        if (digits.Length < 8 || digits.Length > 20) throw new RuleException("Enter the reference number from your receipt.");
        if (PaymentsFor(requestId).Any(p => p.Status == PaymentStatus.PendingVerification))
            throw new RuleException("Your last payment is still being checked.");

        C.Insert(new PaymentRecord
        {
            ClearanceRequestId = r.Id,
            Amount = GetDoc(r.DocumentTypeId).Fee * r.Copies,
            Method = method,
            ReferenceNo = digits,
            Status = PaymentStatus.PendingVerification,
            PaidAt = DateTime.Now,
            VerifiedBy = ""
        });
        Touch(r);
    }

    /// <summary>Staff receive cash at the window and issue an official receipt.</summary>
    public static PaymentRecord RecordCash(int requestId, string staff)
    {
        var r = Load(requestId);
        Expect(r, RequestStatus.ForPayment);
        if (PaymentsFor(requestId).Any(p => p.Status == PaymentStatus.PendingVerification))
            throw new RuleException("Check the online payment first.");

        var p = new PaymentRecord
        {
            ClearanceRequestId = r.Id,
            Amount = GetDoc(r.DocumentTypeId).Fee * r.Copies,
            Method = PaymentMethod.Cash,
            ReferenceNo = "",
            Status = PaymentStatus.Paid,
            PaidAt = DateTime.Now,
            VerifiedBy = staff
        };
        C.RunInTransaction(() =>
        {
            p.OrNumber = NextOrNumber();
            C.Insert(p);
            SetStatus(r, RequestStatus.Processing);
        });
        return p;
    }

    public static void VerifyPayment(int paymentId, string staff)
    {
        var p = C.Find<PaymentRecord>(paymentId) ?? throw new RuleException("Payment not found.");
        if (p.Status != PaymentStatus.PendingVerification) throw new RuleException("This payment was already checked.");
        var r = Load(p.ClearanceRequestId);
        Expect(r, RequestStatus.ForPayment);

        C.RunInTransaction(() =>
        {
            p.Status = PaymentStatus.Paid;
            p.OrNumber = NextOrNumber();
            p.VerifiedBy = staff;
            C.Update(p);
            SetStatus(r, RequestStatus.Processing);
        });
    }

    public static void RejectPayment(int paymentId, string staff)
    {
        var p = C.Find<PaymentRecord>(paymentId) ?? throw new RuleException("Payment not found.");
        if (p.Status != PaymentStatus.PendingVerification) throw new RuleException("This payment was already checked.");
        p.Status = PaymentStatus.Rejected;
        p.VerifiedBy = staff;
        C.Update(p);
        Touch(Load(p.ClearanceRequestId));
    }

    // ───────────────────────── Helpers ─────────────────────────

    static ClearanceRequest Load(int id) => C.Find<ClearanceRequest>(id) ?? throw new RuleException("Request not found.");

    static void Expect(ClearanceRequest r, params RequestStatus[] allowed)
    {
        if (!allowed.Contains(r.Status))
            throw new RuleException($"Not allowed while the request is {StatusText.Label(r.Status).ToLowerInvariant()}.");
    }

    static void SetStatus(ClearanceRequest r, RequestStatus status, string remarks = null)
    {
        r.Status = status;
        r.UpdatedAt = DateTime.Now;
        if (remarks != null) r.Remarks = remarks;
        if (status == RequestStatus.Released) r.ReleasedAt = r.UpdatedAt;
        C.Update(r);
    }

    static void Touch(ClearanceRequest r)
    {
        r.UpdatedAt = DateTime.Now;
        C.Update(r);
    }

    static string NextReference(int year)
    {
        string prefix = year + "-";
        int max = C.Table<ClearanceRequest>().ToList()
            .Select(r => r.ReferenceNo)
            .Where(x => x != null && x.StartsWith(prefix))
            .Select(x => int.TryParse(x.Substring(prefix.Length), out var n) ? n : 0)
            .DefaultIfEmpty(0)
            .Max();
        return $"{prefix}{max + 1:0000}";
    }

    static string NextOrNumber()
    {
        int max = C.Table<PaymentRecord>().ToList()
            .Select(p => int.TryParse(p.OrNumber, out var n) ? n : 0)
            .DefaultIfEmpty(0)
            .Max();
        return Math.Max(max + 1, 4401).ToString();
    }
}
