using Android.Text;
using Android.Views;
using Android.Widget;
using BarangayPortal.Data;
using BarangayPortal.UI;

namespace BarangayPortal.Screens;

/// <summary>Staff inbox of ClearanceRequests, grouped by what needs doing.</summary>
public class StaffRequestsScreen : Screen
{
    static int filter;
    static string query = "";

    static readonly string[] FilterNames = { "Needs action", "Waiting on resident", "Ready", "Closed", "All" };

    static bool InFilter(RequestView v, int f) => f switch
    {
        0 => v.Request.Status is RequestStatus.Submitted or RequestStatus.UnderReview or RequestStatus.Processing
             || (v.Request.Status == RequestStatus.ForPayment && v.HasPendingPayment),
        1 => v.Request.Status == RequestStatus.ForPayment && !v.HasPendingPayment,
        2 => v.Request.Status == RequestStatus.ReadyForPickup,
        3 => !StatusText.IsOpen(v.Request.Status),
        _ => true
    };

    /// <summary>A short "what to do next" line for each row.</summary>
    static (string Text, Android.Graphics.Color Color) NextStep(RequestView v) => v.Request.Status switch
    {
        RequestStatus.Submitted => ("New", Palette.Primary),
        RequestStatus.UnderReview => ("For review", Palette.Tertiary),
        RequestStatus.ForPayment when v.HasPendingPayment => ("Confirm payment", Palette.Tertiary),
        RequestStatus.ForPayment => ("Unpaid", Palette.Secondary),
        RequestStatus.Processing => ("Print and sign", Palette.Primary),
        _ => (StatusText.Label(v.Request.Status), Palette.For(v.Request.Status))
    };

    public override View Build()
    {
        var all = Repo.Requests();
        var signOut = K.IconButton(Icons.SignOut, () => A.ShowWelcome());
        var page = K.Page("Requests", $"{all.Count(v => InFilter(v, 0))} need action", null, out var body, signOut);

        body.Put(K.Field("Search name or request no.", query, out var search));

        var chips = FilterNames.Select((name, i) =>
        {
            int count = all.Count(v => InFilter(v, i));
            string label = i == 4 ? name : $"{name} {count}";
            return (View)K.Chip(label, filter == i, () => { filter = i; A.Reload(); });
        }).ToArray();
        body.Put(K.ChipRow(chips));

        body.Put(K.Button("Walk-in request", Btn.Tonal, () =>
        {
            var docs = Repo.DocumentTypes(activeOnly: true);
            K.Choose("Which document?", docs.Select(d => d.Name).ToArray(),
                i => A.Push(new NewRequestScreen(docs[i].Id, staff: true)));
        }));

        var host = K.Col();
        body.Put(host);

        void Fill()
        {
            host.RemoveAllViews();
            var q = (query ?? "").Trim().ToLowerInvariant();
            var shown = all.Where(v => InFilter(v, filter) &&
                (q.Length == 0 || v.Resident.FullName.ToLowerInvariant().Contains(q) ||
                 v.Request.ReferenceNo.ToLowerInvariant().Contains(q) ||
                 v.Doc.Name.ToLowerInvariant().Contains(q))).ToList();

            if (shown.Count == 0) { host.Put(K.Empty("Nothing here right now.")); return; }

            var list = K.ListPanel();
            foreach (var v in shown)
            {
                int id = v.Request.Id;
                var (text, color) = NextStep(v);
                list.Put(K.ListRow(v.Resident.FullName, v.Doc.Name,
                    () => A.Push(new RequestDetailScreen(id, staff: true)),
                    overline: text, overlineColor: color, trailing: Short(v.Request.CreatedAt)));
            }
            host.Put(list);
        }

        search.TextChanged += (s, e) => { query = search.Text ?? ""; Fill(); };
        Fill();
        return page;
    }

    static string Short(DateTime t) => t.Date == DateTime.Today ? t.ToString("h:mm tt") : t.ToString("MMM d");
}

/// <summary>Resident directory (CRUD).</summary>
public class ResidentsScreen : Screen
{
    static string query = "";

    public override View Build()
    {
        var page = K.Page("Residents", $"{Repo.Residents().Count} on record", null, out var body);

        body.Put(K.Field("Search name, street or purok", query, out var search));
        body.Put(K.Button("Add resident", Btn.Tonal, () => A.Push(new ResidentFormScreen(0, _ => A.GoBack()))));

        var host = K.Col();
        body.Put(host);

        void Fill()
        {
            host.RemoveAllViews();
            var people = Repo.Residents(query);
            if (people.Count == 0) { host.Put(K.Empty("No residents match.")); return; }
            var list = K.ListPanel();
            foreach (var r in people)
            {
                int id = r.Id;
                list.Put(K.ListRow(r.FullName, r.FullAddress,
                    () => A.Push(new ResidentFormScreen(id, _ => A.GoBack(), allowDelete: true)),
                    Icons.Account, trailing: $"{r.Age}"));
            }
            host.Put(list);
        }

        search.TextChanged += (s, e) => { query = search.Text ?? ""; Fill(); };
        Fill();
        return page;
    }
}

/// <summary>Document types the barangay issues (CRUD).</summary>
public class DocumentTypesScreen : Screen
{
    public override View Build()
    {
        var page = K.Page("Documents", "What residents can request", null, out var body);
        body.Put(K.Button("Add document type", Btn.Tonal, () => A.Push(new DocumentTypeFormScreen(0))));

        var list = K.ListPanel();
        foreach (var d in Repo.DocumentTypes(activeOnly: false))
        {
            int id = d.Id;
            list.Put(K.ListRow(d.Name, $"{d.ProcessingText}, valid {d.ValidityMonths} months",
                () => A.Push(new DocumentTypeFormScreen(id)), Icons.Document,
                overline: d.IsActive ? null : "Turned off", overlineColor: Palette.Outline,
                trailing: d.FeeText));
        }
        body.Put(list);
        return page;
    }
}

public class DocumentTypeFormScreen : Screen
{
    readonly int docId;
    public DocumentTypeFormScreen(int docId) => this.docId = docId;

    public override View Build()
    {
        var d = docId > 0 ? Repo.GetDoc(docId) : new DocumentType { ValidityMonths = 6, IsActive = true };
        bool isNew = d.Id == 0;
        var page = K.Page(isNew ? "New document type" : d.Name, null, Back, out var body);

        body.Put(K.Field("Name", d.Name, out var name, InputTypes.ClassText | InputTypes.TextFlagCapWords));
        body.Put(K.Field("Short description", d.Description, out var desc));

        var row = K.Row(12);
        row.Put(K.Field("Fee (₱)", d.Fee == 0 ? "0" : d.Fee.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture),
            out var fee, InputTypes.ClassNumber | InputTypes.NumberFlagDecimal), 0, K.Wrap, 1);
        row.Put(K.Field("Days to process", d.ProcessingDays.ToString(), out var days, InputTypes.ClassNumber), 0, K.Wrap, 1);
        body.Put(row);

        body.Put(K.Field("Valid for (months)", d.ValidityMonths.ToString(), out var validity, InputTypes.ClassNumber));
        body.Put(K.Field("Requirements (one per line)", d.Requirements, out var reqs,
            InputTypes.ClassText | InputTypes.TextFlagMultiLine | InputTypes.TextFlagCapSentences));
        reqs.SetMinLines(3);
        var active = K.Check("Residents can request this", d.IsActive);
        body.Put(active);

        body.Put(K.Button(isNew ? "Save document type" : "Save changes", Btn.Filled, () =>
        {
            d.Name = name.Text;
            d.Description = desc.Text;
            d.Fee = decimal.TryParse(fee.Text, System.Globalization.NumberStyles.Number,
                System.Globalization.CultureInfo.InvariantCulture, out var f) ? f : -1;
            d.ProcessingDays = int.TryParse(days.Text, out var pd) ? pd : -1;
            d.ValidityMonths = int.TryParse(validity.Text, out var vm) ? vm : 0;
            d.Requirements = reqs.Text;
            d.IsActive = active.Checked;
            if (K.Try(() => Repo.SaveDoc(d), "Saved")) A.GoBack();
        }), K.Match, K.Wrap, 0, 4);

        if (!isNew)
            body.Put(K.Button("Delete", Btn.Danger, () =>
                K.Confirm("Delete document type?", $"{d.Name} will be removed.", "Delete", () =>
                {
                    if (K.Try(() => Repo.DeleteDoc(d.Id), "Deleted")) A.GoBack();
                })));
        return page;
    }
}

/// <summary>PaymentRecords: confirm online payments and see what was collected.</summary>
public class PaymentsScreen : Screen
{
    static int filter;
    static readonly string[] FilterNames = { "To confirm", "Paid", "All" };

    public override View Build()
    {
        var all = Repo.Payments();
        decimal today = all.Where(p => p.Payment.Status == PaymentStatus.Paid && p.Payment.PaidAt.Date == DateTime.Today)
            .Sum(p => p.Payment.Amount);
        var page = K.Page("Payments", $"Collected today {Money.Exact(today)}", null, out var body);

        bool Match(PaymentView p, int f) => f switch
        {
            0 => p.Payment.Status == PaymentStatus.PendingVerification,
            1 => p.Payment.Status == PaymentStatus.Paid,
            _ => true
        };

        var chips = FilterNames.Select((n, i) =>
            (View)K.Chip(i == 2 ? n : $"{n} {all.Count(p => Match(p, i))}", filter == i, () => { filter = i; A.Reload(); })).ToArray();
        body.Put(K.ChipRow(chips));

        var shown = all.Where(p => Match(p, filter)).ToList();
        if (shown.Count == 0) { body.Put(K.Empty("Nothing here right now.")); return page; }

        var list = K.ListPanel();
        foreach (var p in shown)
        {
            int requestId = p.Request.Request.Id;
            string detail = p.Payment.Status == PaymentStatus.Waived
                ? p.Request.Doc.Name
                : $"{p.Request.Doc.Name}, {StatusText.Label(p.Payment.Method)}" +
                  (string.IsNullOrEmpty(p.Payment.OrNumber) ? "" : $", OR {p.Payment.OrNumber}");
            list.Put(K.ListRow(p.Request.Resident.FullName, detail,
                () => A.Push(new RequestDetailScreen(requestId, staff: true)),
                overline: StatusText.Label(p.Payment.Status), overlineColor: Palette.For(p.Payment.Status),
                trailing: Money.Format(p.Payment.Amount)));
        }
        body.Put(list);
        return page;
    }
}
