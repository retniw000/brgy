using Android.Text;
using Android.Views;
using BarangayPortal.Data;
using BarangayPortal.UI;

namespace BarangayPortal.Screens;

/// <summary>Resident home: the request in progress, then the list of documents to request.</summary>
public class ResidentHomeScreen : Screen
{
    public override View Build()
    {
        var me = Repo.GetResident(AppState.ResidentId);
        var page = K.Page($"Hi, {me.FirstName}", "Barangay Maligaya", null, out var body);

        var open = Repo.Requests(r => r.ResidentId == me.Id && StatusText.IsOpen(r.Status)).FirstOrDefault();
        if (open != null) body.Put(CurrentCard(open));

        body.Put(K.SectionTitle("Request a document"), K.Match, K.Wrap, 0, open != null ? 8 : 0);
        var list = K.ListPanel();
        foreach (var d in Repo.DocumentTypes(activeOnly: true))
        {
            var id = d.Id;
            list.Put(K.ListRow(d.Name, d.ProcessingText, () => A.Push(new NewRequestScreen(id, staff: false)),
                Icons.Document, trailing: d.FeeText));
        }
        body.Put(list);
        return page;
    }

    View CurrentCard(RequestView v)
    {
        var card = K.Panel(18, 6);
        card.Put(K.Status(v.Request.Status));
        card.Put(K.Text(v.Doc.Name, 22, 600));

        string line = v.Request.Status switch
        {
            RequestStatus.ReadyForPickup => "Window 2, Monday to Friday, 8 AM to 5 PM",
            RequestStatus.ForPayment when v.HasPendingPayment => "Payment sent. We're checking it.",
            RequestStatus.ForPayment => $"Pay {Money.Exact(v.AmountDue)} to continue",
            RequestStatus.Processing => "Being printed and signed",
            _ => $"No. {v.Request.ReferenceNo}"
        };
        card.Put(K.Muted(line));

        var actions = K.Row(8);
        actions.SetPadding(0, K.Dp(8), 0, 0);
        int id = v.Request.Id;
        if (v.Request.Status == RequestStatus.ForPayment && !v.HasPendingPayment)
            actions.Put(K.Button("Pay now", Btn.Filled, () => A.Push(new PaymentScreen(id))), K.Wrap, K.Wrap);
        actions.Put(K.Button(v.Request.Status == RequestStatus.ReadyForPickup ? "Claim stub" : "Details",
            v.Request.Status == RequestStatus.ReadyForPickup ? Btn.Filled : Btn.Outlined,
            () => A.Push(new RequestDetailScreen(id, staff: false))), K.Wrap, K.Wrap);
        card.Put(actions);
        return card;
    }
}

/// <summary>Fill in a new ClearanceRequest. Staff use it for walk-ins (with a resident picker).</summary>
public class NewRequestScreen : Screen
{
    static readonly string[] Purposes =
        { "Employment", "Scholarship", "Bank loan", "Business", "Travel", "School requirement", "Medical assistance", "Other" };
    static readonly string[] CopyOptions = { "1", "2", "3", "4", "5" };

    readonly int docTypeId;
    readonly bool staff;
    int residentId;
    int purpose = -1;
    int copies = 1;

    public NewRequestScreen(int docTypeId, bool staff)
    {
        this.docTypeId = docTypeId;
        this.staff = staff;
        residentId = staff ? 0 : AppState.ResidentId;
    }

    public override View Build()
    {
        var doc = Repo.GetDoc(docTypeId);
        var page = K.Page(doc.Name, staff ? "Walk-in request" : doc.Description, Back, out var body);

        var info = K.Panel(16, 8);
        info.Put(K.Info("Fee", doc.Fee == 0 ? "Free" : $"{Money.Exact(doc.Fee)} per copy"));
        info.Put(K.Info("Ready in", doc.ProcessingText));
        info.Put(K.Info("Valid for", $"{doc.ValidityMonths} months"));
        info.Put(K.Info("Bring", string.Join("\n", doc.RequirementList)));
        body.Put(info);

        if (staff)
        {
            var residents = Repo.Residents();
            var names = residents.Select(r => $"{r.FullName}, {r.Purok}").ToArray();
            body.Put(K.Picker("Resident", names, residents.FindIndex(r => r.Id == residentId),
                i => residentId = residents[i].Id, out _));
        }

        body.Put(K.Picker("Purpose", Purposes, purpose, i => purpose = i, out _));

        var total = K.Text("", 18, 600);
        void UpdateTotal() => total.Text = $"Total {Money.Format(doc.Fee * copies)}";
        body.Put(K.Picker("Copies", CopyOptions, copies - 1, i => { copies = i + 1; UpdateTotal(); }, out _));
        UpdateTotal();
        body.Put(total, K.Match, K.Wrap, 0, 4);

        body.Put(K.Button("Send request", Btn.Filled, () =>
        {
            ClearanceRequest created = null;
            if (K.Try(() => created = Repo.Submit(residentId, doc.Id, purpose >= 0 ? Purposes[purpose] : "", copies), "Request sent"))
                A.Replace(new RequestDetailScreen(created.Id, staff));
        }));
        return page;
    }
}

/// <summary>The resident's own requests.</summary>
public class MyRequestsScreen : Screen
{
    public override View Build()
    {
        var page = K.Page("My requests", null, null, out var body);
        var mine = Repo.Requests(r => r.ResidentId == AppState.ResidentId);

        if (mine.Count == 0)
        {
            body.Put(K.Empty("No requests yet."));
            body.Put(K.Button("Request a document", Btn.Filled, () => A.SelectTab(0)));
            return page;
        }

        var list = K.ListPanel();
        foreach (var v in mine)
        {
            int id = v.Request.Id;
            list.Put(K.ListRow(v.Doc.Name, $"No. {v.Request.ReferenceNo}, {v.Request.CreatedAt:MMM d}",
                () => A.Push(new RequestDetailScreen(id, staff: false)),
                overline: StatusText.Label(v.Request.Status), overlineColor: Palette.For(v.Request.Status),
                trailing: Money.Format(v.AmountDue)));
        }
        body.Put(list);
        return page;
    }
}

/// <summary>Resident sends a GCash or Maya payment reference (creates a PaymentRecord to verify).</summary>
public class PaymentScreen : Screen
{
    static readonly string[] Methods = { "GCash", "Maya" };
    readonly int requestId;
    int method;

    public PaymentScreen(int requestId) => this.requestId = requestId;

    public override View Build()
    {
        var v = Repo.GetRequest(requestId);
        var page = K.Page("Pay", $"{v.Doc.Name}, no. {v.Request.ReferenceNo}", Back, out var body);

        var amount = K.Panel(18, 2);
        amount.Put(K.Muted("Amount due"));
        amount.Put(K.Text(Money.Exact(v.AmountDue), 34, 600, Palette.Primary));
        amount.Put(K.Muted($"{v.Request.Copies} × {Money.Exact(v.Doc.Fee)}"));
        body.Put(amount);

        body.Put(K.Picker("Paid with", Methods, method, i => method = i, out _));
        body.Put(K.Muted("Send to 0917 555 0123 (Barangay Maligaya)"));
        body.Put(K.Field("Reference number", "", out var reference, InputTypes.ClassNumber));

        body.Put(K.Button("Send payment", Btn.Filled, () =>
        {
            var m = method == 0 ? PaymentMethod.GCash : PaymentMethod.Maya;
            if (K.Try(() => Repo.SubmitOnlinePayment(requestId, m, reference.Text), "Payment sent. We'll check it soon."))
                A.GoBack();
        }));
        body.Put(K.Muted("Prefer cash? Pay at Window 1 of the barangay hall."));
        return page;
    }
}

/// <summary>The signed-in resident's record.</summary>
public class ProfileScreen : Screen
{
    public override View Build()
    {
        var r = Repo.GetResident(AppState.ResidentId);
        var page = K.Page("Account", null, null, out var body);

        var p = K.Panel(16, 10);
        p.Put(K.Text(r.FullName, 20, 600));
        p.Put(K.Info("Birth date", $"{r.BirthDate:MMMM d, yyyy} ({r.Age})"));
        p.Put(K.Info("Sex", r.Sex));
        p.Put(K.Info("Civil status", r.CivilStatus));
        p.Put(K.Info("Address", r.FullAddress));
        p.Put(K.Info("Mobile", r.ContactNumber));
        p.Put(K.Info("Living here since", r.ResidentSinceYear.ToString()));
        p.Put(K.Info("Voter", r.IsVoter ? "Yes" : "No"));
        body.Put(p);

        body.Put(K.Button("Edit details", Btn.Outlined, () => A.Push(new ResidentFormScreen(r.Id, _ => A.GoBack()))));
        body.Put(K.Button("Switch user", Btn.Text, () => A.ShowWelcome()));
        return page;
    }
}
