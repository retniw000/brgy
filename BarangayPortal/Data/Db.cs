using SQLite;

namespace BarangayPortal.Data;

/// <summary>
/// Opens the on-device SQLite database, creates the four tables with real
/// foreign keys, and seeds sample data on first launch.
/// </summary>
public static class Db
{
    public static SQLiteConnection Conn { get; private set; }

    public static void Init(string path)
    {
        Conn = new SQLiteConnection(path);
        Conn.Execute("PRAGMA foreign_keys = ON");
        CreateSchema();

        if (Conn.ExecuteScalar<int>("SELECT COUNT(*) FROM DocumentType") == 0)
            Seed();
    }

    static void CreateSchema()
    {
        Conn.Execute(@"
CREATE TABLE IF NOT EXISTS Resident (
    Id                INTEGER PRIMARY KEY AUTOINCREMENT,
    FirstName         TEXT    NOT NULL,
    MiddleName        TEXT,
    LastName          TEXT    NOT NULL,
    BirthDate         INTEGER NOT NULL,
    Sex               TEXT    NOT NULL,
    CivilStatus       TEXT    NOT NULL,
    Address           TEXT    NOT NULL,
    Purok             TEXT    NOT NULL,
    ContactNumber     TEXT,
    ResidentSinceYear INTEGER NOT NULL,
    IsVoter           INTEGER NOT NULL DEFAULT 0,
    CreatedAt         INTEGER NOT NULL
)");

        Conn.Execute(@"
CREATE TABLE IF NOT EXISTS DocumentType (
    Id             INTEGER PRIMARY KEY AUTOINCREMENT,
    Name           TEXT    NOT NULL UNIQUE,
    Description    TEXT,
    Fee            REAL    NOT NULL DEFAULT 0 CHECK (Fee >= 0),
    ProcessingDays INTEGER NOT NULL DEFAULT 0 CHECK (ProcessingDays >= 0),
    ValidityMonths INTEGER NOT NULL DEFAULT 6 CHECK (ValidityMonths > 0),
    Requirements   TEXT,
    IsActive       INTEGER NOT NULL DEFAULT 1
)");

        Conn.Execute(@"
CREATE TABLE IF NOT EXISTS ClearanceRequest (
    Id             INTEGER PRIMARY KEY AUTOINCREMENT,
    ReferenceNo    TEXT    NOT NULL UNIQUE,
    ResidentId     INTEGER NOT NULL REFERENCES Resident(Id) ON DELETE RESTRICT,
    DocumentTypeId INTEGER NOT NULL REFERENCES DocumentType(Id) ON DELETE RESTRICT,
    Purpose        TEXT    NOT NULL,
    Copies         INTEGER NOT NULL DEFAULT 1 CHECK (Copies BETWEEN 1 AND 5),
    Status         INTEGER NOT NULL DEFAULT 0,
    Remarks        TEXT,
    CreatedAt      INTEGER NOT NULL,
    UpdatedAt      INTEGER NOT NULL,
    ReleasedAt     INTEGER
)");

        Conn.Execute(@"
CREATE TABLE IF NOT EXISTS PaymentRecord (
    Id                 INTEGER PRIMARY KEY AUTOINCREMENT,
    ClearanceRequestId INTEGER NOT NULL REFERENCES ClearanceRequest(Id) ON DELETE CASCADE,
    Amount             REAL    NOT NULL CHECK (Amount >= 0),
    Method             INTEGER NOT NULL,
    ReferenceNo        TEXT,
    OrNumber           TEXT    UNIQUE,
    Status             INTEGER NOT NULL DEFAULT 0,
    PaidAt             INTEGER NOT NULL,
    VerifiedBy         TEXT
)");

        Conn.Execute("CREATE INDEX IF NOT EXISTS IX_Request_Resident ON ClearanceRequest(ResidentId)");
        Conn.Execute("CREATE INDEX IF NOT EXISTS IX_Request_DocumentType ON ClearanceRequest(DocumentTypeId)");
        Conn.Execute("CREATE INDEX IF NOT EXISTS IX_Request_Status ON ClearanceRequest(Status)");
        Conn.Execute("CREATE INDEX IF NOT EXISTS IX_Payment_Request ON PaymentRecord(ClearanceRequestId)");
    }

    static void Seed()
    {
        var now = DateTime.Now;

        Conn.RunInTransaction(() =>
        {
            // Document types (sample fees; set your barangay's own in the app)
            var clearance = Doc("Barangay Clearance", "For employment, loans, travel and other transactions.", 50, 0, 6,
                "Valid ID\nProof of residency (bill or lease)\nCommunity tax certificate (cedula)");
            var residency = Doc("Certificate of Residency", "Proof that you live in the barangay.", 30, 0, 6,
                "Valid ID\nProof of residency (bill or lease)");
            var indigency = Doc("Certificate of Indigency", "For medical, burial and school assistance.", 0, 1, 3,
                "Valid ID\nProof of residency (bill or lease)");
            var business = Doc("Business Clearance", "Required for a new or renewed business permit.", 300, 3, 12,
                "DTI or SEC registration\nLease contract or proof of ownership\nCommunity tax certificate (cedula)");
            var brgyId = Doc("Barangay ID", "Valid ID for local transactions.", 75, 3, 12,
                "Valid ID or PSA birth certificate\n1x1 ID photo");
            var jobseeker = Doc("First-Time Jobseeker Certificate", "Free government documents for first-time job seekers (RA 11261).", 0, 1, 12,
                "Valid ID\nSigned oath of undertaking");

            // Residents
            var juan = Person("Juan", "Santos", "Dela Cruz", new DateTime(1992, 3, 14), "Male", "Married", "27 Sampaguita St.", "Purok 3", "09171234567", 2009, true);
            var maria = Person("Maria", "Lopez", "Santiago", new DateTime(2004, 7, 2), "Female", "Single", "12 Ilang-Ilang St.", "Purok 1", "09281112222", 2004, true);
            var nestor = Person("Nestor", "Ramos", "Aquino", new DateTime(1978, 11, 20), "Male", "Married", "5 Rizal Ave.", "Purok 5", "", 1985, true);
            var pedro = Person("Pedro", "Garcia", "Reyes", new DateTime(1988, 1, 9), "Male", "Single", "44 Mabini St.", "Purok 2", "09095556666", 2015, false);
            var carlo = Person("Carlo", "Mendoza", "Bautista", new DateTime(2003, 5, 30), "Male", "Single", "3 Gumamela St.", "Purok 4", "09175550000", 2003, true);
            var liza = Person("Liza", "Torres", "Mercado", new DateTime(1983, 9, 12), "Female", "Widowed", "88 Del Pilar St.", "Purok 6", "09998887777", 1999, true);
            var ana = Person("Ana", "Cruz", "Villanueva", new DateTime(1999, 12, 1), "Female", "Single", "19 Kalachuchi St.", "Purok 3", "", 2020, false);

            int seq = 0;
            string Ref() => $"{now.Year}-{++seq:0000}";

            // Requests in every stage of the workflow
            var r1 = Req(juan, residency, "Bank loan", 1, RequestStatus.Released, now.AddDays(-12), Ref());
            r1.ReleasedAt = now.AddDays(-10); r1.Remarks = "Released by R. Santos"; Conn.Update(r1);
            Pay(r1, 30, PaymentMethod.Cash, "", "4401", PaymentStatus.Paid, now.AddDays(-11));

            var r2 = Req(nestor, clearance, "Travel", 1, RequestStatus.Processing, now.AddDays(-2), Ref());
            Pay(r2, 50, PaymentMethod.GCash, "1029384001", "4402", PaymentStatus.Paid, now.AddDays(-1));

            var r3 = Req(carlo, jobseeker, "First job", 1, RequestStatus.ReadyForPickup, now.AddDays(-1).AddHours(-3), Ref());
            Pay(r3, 0, PaymentMethod.Cash, "", null, PaymentStatus.Waived, now.AddDays(-1));

            var r4 = Req(liza, business, "Sari-sari store renewal", 1, RequestStatus.ForPayment, now.AddDays(-1).AddHours(-1), Ref());

            var r5 = Req(ana, brgyId, "Valid ID", 1, RequestStatus.Rejected, now.AddDays(-1), Ref());
            r5.Remarks = "ID photo is blurry. Please send a clear photo."; Conn.Update(r5);

            var r6 = Req(pedro, residency, "Bank loan", 1, RequestStatus.ForPayment, now.AddMinutes(-64), Ref());
            Pay(r6, 30, PaymentMethod.GCash, "1029384756", null, PaymentStatus.PendingVerification, now.AddMinutes(-40));

            Req(maria, indigency, "Scholarship", 1, RequestStatus.Submitted, now.AddMinutes(-47), Ref());
            Req(juan, clearance, "Employment", 2, RequestStatus.UnderReview, now.AddMinutes(-20), Ref());
        });
    }

    static DocumentType Doc(string name, string desc, decimal fee, int days, int validity, string reqs)
    {
        var d = new DocumentType
        {
            Name = name, Description = desc, Fee = fee, ProcessingDays = days,
            ValidityMonths = validity, Requirements = reqs, IsActive = true
        };
        Conn.Insert(d);
        return d;
    }

    static Resident Person(string first, string middle, string last, DateTime birth, string sex, string civil,
        string address, string purok, string contact, int since, bool voter)
    {
        var r = new Resident
        {
            FirstName = first, MiddleName = middle, LastName = last, BirthDate = birth, Sex = sex,
            CivilStatus = civil, Address = address, Purok = purok, ContactNumber = contact,
            ResidentSinceYear = since, IsVoter = voter, CreatedAt = DateTime.Now
        };
        Conn.Insert(r);
        return r;
    }

    static ClearanceRequest Req(Resident who, DocumentType doc, string purpose, int copies, RequestStatus status,
        DateTime created, string refNo)
    {
        var r = new ClearanceRequest
        {
            ReferenceNo = refNo, ResidentId = who.Id, DocumentTypeId = doc.Id, Purpose = purpose,
            Copies = copies, Status = status, Remarks = "", CreatedAt = created, UpdatedAt = created
        };
        Conn.Insert(r);
        return r;
    }

    static void Pay(ClearanceRequest r, decimal amount, PaymentMethod method, string refNo, string orNo,
        PaymentStatus status, DateTime at)
    {
        Conn.Insert(new PaymentRecord
        {
            ClearanceRequestId = r.Id, Amount = amount, Method = method, ReferenceNo = refNo,
            OrNumber = orNo, Status = status, PaidAt = at,
            VerifiedBy = status is PaymentStatus.Paid or PaymentStatus.Waived ? "R. Santos" : ""
        });
    }
}
