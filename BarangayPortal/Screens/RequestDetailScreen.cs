using Android.Text;
using Android.Views;
using Android.Widget;
using BarangayPortal.Data;
using BarangayPortal.UI;

namespace BarangayPortal.Screens;

/// <summary>
/// One ClearanceRequest with its resident, document type and PaymentRecords.
/// Residents can pay, cancel and show the claim stub; staff move it through the workflow.
/// </summary>
public class RequestDetailScreen : Screen
{
    readonly int requestId;
    readonly bool staff;

    public RequestDetailScreen(int requestId, bool staff)
    {
        this.requestId = requestId;
        this.staff = staff;
    }

    public override View Build()
    {
        var v = Repo.GetRequest(requestId);
        if (v == null)
        {
            var missing = K.Page("Request", null, Back, out var b);
            b.Put(K.Empty("This request no longer exists."));
            return missing;
        }

        var req = v.Request;
        var page = K.Page(v.Doc.Name, $"No. {req.ReferenceNo}", Back, out var body);

        // Status + progress
        var statusRow = K.Row(8);
        statusRow.Put(K.Status(req.Status), 0, K.Wrap, 1);
        statusRow.Put(K.Muted($"Updated {When(req.UpdatedAt)}", 13), K.Wrap, K.Wrap);
        body.Put(statusRow);

        if (req.Status is RequestStatus.Rejected or RequestStatus.Cancelled)
        {
            var note = K.Panel(14, 4);
            note.Background = K.Shape(req.Status == RequestStatus.Rejected ? Palette.ErrorContainer : Palette.SurfaceContainer, 12);
            note.Put(K.Text(req.Status == RequestStatus.Rejected ? "Not approved" : "Cancelled", 15, 600));
            if (!string.IsNullOrWhiteSpace(req.Remarks)) note.Put(K.Text(req.Remarks, 15));
            body.Put(note);
        }
        else body.Put(K.Progress(req.Status));

        // Claim stub for the resident when the document is ready
        if (!staff && req.Status == RequestStatus.ReadyForPickup) body.Put(ClaimStub(v));

        // Resident (staff view)
        if (staff)
        {
            var who = K.Panel(16, 8);
            who.Put(K.SectionTitle("Resident"));
            who.Put(K.Info("Name", v.Resident.FullName));
            who.Put(K.Info("Address", v.Resident.FullAddress));
            who.Put(K.Info("Age", v.Resident.Age.ToString()));
            who.Put(K.Info("Living here since", v.Resident.ResidentSinceYear.ToString()));
            who.Put(K.Info("Mobile", v.Resident.ContactNumber));
            int residentId = v.Resident.Id;
            who.Put(K.Button("Open resident record", Btn.Text, () =>
                A.Push(new ResidentFormScreen(residentId, _ => A.GoBack(), allowDelete: true))), K.Wrap, K.Wrap);
            body.Put(who);
        }

        // Request
        var details = K.Panel(16, 8);
        details.Put(K.SectionTitle("Request"));
        details.Put(K.Info("Purpose", req.Purpose));
        details.Put(K.Info("Copies", req.Copies.ToString()));
        details.Put(K.Info("Amount", Money.Format(v.AmountDue)));
        details.Put(K.Info("Sent", req.CreatedAt.ToString("MMM d, yyyy, h:mm tt")));
        if (req.ReleasedAt.HasValue) details.Put(K.Info("Released", req.ReleasedAt.Value.ToString("MMM d, yyyy, h:mm tt")));
        if (!string.IsNullOrWhiteSpace(req.Remarks) && req.Status is not (RequestStatus.Rejected or RequestStatus.Cancelled))
            details.Put(K.Info("Remarks", req.Remarks));
        body.Put(details);

        // Payments
        if (v.AmountDue > 0 || v.Payments.Count > 0) body.Put(PaymentPanel(v));

        // Actions
        var actions = K.Col(8);
        if (staff) StaffActions(v, actions); else ResidentActions(v, actions);
        if (actions.ChildCount > 0) body.Put(actions, K.Match, K.Wrap, 0, 4);

        return page;
    }

    // ───────────── Sections ─────────────

    View PaymentPanel(RequestView v)
    {
        var p = K.Panel(16, 10);
        p.Put(K.SectionTitle("Payment"));
        if (v.Payments.Count == 0) p.Put(K.Muted(v.Request.Status == RequestStatus.ForPayment ? "Not paid yet" : "Payment comes after approval"));

        foreach (var pay in v.Payments)
        {
            var row = K.Col(2);
            var top = K.Row(8);
            string what = pay.Status == PaymentStatus.Waived ? "No fee" : $"{Money.Exact(pay.Amount)} by {StatusText.Label(pay.Method)}";
            top.Put(K.Text(what, 16, 600), 0, K.Wrap, 1);
            top.Put(K.Text(StatusText.Label(pay.Status), 14, 600, Palette.For(pay.Status)), K.Wrap, K.Wrap);
            row.Put(top);

            var bits = new List<string>();
            if (!string.IsNullOrEmpty(pay.ReferenceNo)) bits.Add($"Ref. {pay.ReferenceNo}");
            if (!string.IsNullOrEmpty(pay.OrNumber)) bits.Add($"OR no. {pay.OrNumber}");
            bits.Add(pay.PaidAt.ToString("MMM d, h:mm tt"));
            row.Put(K.Muted(string.Join("   ", bits), 13));

            if (staff && pay.Status == PaymentStatus.PendingVerification)
            {
                int payId = pay.Id;
                var buttons = K.Row(8);
                buttons.SetPadding(0, K.Dp(6), 0, 0);
                buttons.Put(K.Button("Confirm payment", Btn.Filled, () =>
                {
                    if (K.Try(() => Repo.VerifyPayment(payId, AppState.StaffName), "Payment confirmed. OR issued.")) A.Reload();
                }), K.Wrap, K.Wrap);
                buttons.Put(K.Button("Not received", Btn.Danger, () =>
                    K.Confirm("Mark as not received?", "The resident will be asked to pay again.", "Mark", () =>
                    {
                        if (K.Try(() => Repo.RejectPayment(payId, AppState.StaffName), "Marked as not received")) A.Reload();
                    })), K.Wrap, K.Wrap);
                row.Put(buttons);
            }
            p.Put(row);
        }
        return p;
    }

    View ClaimStub(RequestView v)
    {
        var stub = K.Col();
        stub.Background = K.Shape(Palette.SurfaceLowest, 14, Palette.OutlineVariant);
        stub.ClipToOutline = true;
        stub.Elevation = K.Dp(2);

        var top = K.Col(10);
        top.SetPadding(K.Dp(20), K.Dp(18), K.Dp(20), K.Dp(16));

        var numbers = K.Row(8);
        numbers.SetGravity(GravityFlags.Bottom);
        var left = K.Col();
        left.Put(K.Muted("Claim no.", 13));
        left.Put(K.Text(v.Request.ClaimNo, 44, 700, Palette.Primary));
        numbers.Put(left, 0, K.Wrap, 1);
        var right = K.Col();
        right.SetGravity(GravityFlags.End);
        var goTo = K.Muted("Go to", 13);
        goTo.Gravity = GravityFlags.End;
        right.Put(goTo);
        right.Put(K.Text("Window 2", 22, 600));
        numbers.Put(right, K.Wrap, K.Wrap);
        top.Put(numbers);

        var paid = v.SettledPayment;
        top.Put(K.Info("Document", $"{v.Doc.Name}, {v.Request.Copies} {(v.Request.Copies == 1 ? "copy" : "copies")}"));
        top.Put(K.Info("Paid", paid == null ? "—" : paid.Status == PaymentStatus.Waived ? "No fee" : $"{Money.Exact(paid.Amount)}, OR no. {paid.OrNumber}"));
        top.Put(K.Info("Bring", "Any valid ID with your photo"));
        stub.Put(top);

        stub.Put(new DashedLine(K.Ctx), K.Match, K.Dp(8));

        var bottom = K.Row(16);
        bottom.SetPadding(K.Dp(20), K.Dp(14), K.Dp(20), K.Dp(18));
        var qr = new ImageView(K.Ctx);
        qr.SetImageDrawable(new QrDrawable($"BRGY-MALIGAYA|{v.Request.ReferenceNo}|{v.Request.ClaimNo}"));
        bottom.Put(qr, K.Dp(96), K.Dp(96));
        var help = K.Col(2);
        help.Put(K.Text("Show at the counter", 16, 600));
        help.Put(K.Muted("Staff scan this to release your document.", 13));
        bottom.Put(help, 0, K.Wrap, 1);
        stub.Put(bottom);
        return stub;
    }

    // ───────────── Actions ─────────────

    void ResidentActions(RequestView v, LinearLayout actions)
    {
        var s = v.Request.Status;
        int id = v.Request.Id;

        if (s == RequestStatus.ForPayment && !v.HasPendingPayment)
            actions.Put(K.Button($"Pay {Money.Exact(v.AmountDue)}", Btn.Filled, () => A.Push(new PaymentScreen(id))));

        if (s is RequestStatus.Submitted or RequestStatus.UnderReview or RequestStatus.ForPayment && !v.HasPendingPayment)
            actions.Put(K.Button("Cancel request", Btn.Danger, () =>
                K.Confirm("Cancel this request?", "You can send a new one anytime.", "Cancel request", () =>
                {
                    if (K.Try(() => Repo.Cancel(id), "Request cancelled")) A.Reload();
                })));

        if (s is RequestStatus.Rejected or RequestStatus.Cancelled)
        {
            int docId = v.Doc.Id;
            actions.Put(K.Button("Request again", Btn.Outlined, () => A.Replace(new NewRequestScreen(docId, staff: false))));
        }
    }

    void StaffActions(RequestView v, LinearLayout actions)
    {
        int id = v.Request.Id;
        string me = AppState.StaffName;

        void Act(string label, Btn kind, Action work, string done) =>
            actions.Put(K.Button(label, kind, () => { if (K.Try(work, done)) A.Reload(); }));

        switch (v.Request.Status)
        {
            case RequestStatus.Submitted:
                Act("Start review", Btn.Tonal, () => Repo.StartReview(id), "Moved to review");
                goto case RequestStatus.UnderReview;

            case RequestStatus.UnderReview:
                Act(v.AmountDue == 0 ? "Approve (no fee)" : $"Approve, ask for {Money.Exact(v.AmountDue)}", Btn.Filled,
                    () => Repo.Approve(id, me), "Approved");
                actions.Put(K.Button("Reject", Btn.Danger, () =>
                    K.Prompt("Reason for rejecting", "What should the resident fix?",
                        InputTypes.ClassText | InputTypes.TextFlagCapSentences, "Reject", reason =>
                        {
                            if (K.Try(() => Repo.Reject(id, reason), "Request rejected")) A.Reload();
                        })));
                break;

            case RequestStatus.ForPayment:
                if (!v.HasPendingPayment)
                    actions.Put(K.Button($"Received {Money.Exact(v.AmountDue)} cash", Btn.Filled, () =>
                        K.Confirm("Record cash payment?", $"{Money.Exact(v.AmountDue)} from {v.Resident.FullName}. An OR number will be issued.", "Record", () =>
                        {
                            if (K.Try(() => Repo.RecordCash(id, me), "Cash recorded. OR issued.")) A.Reload();
                        })));
                break;

            case RequestStatus.Processing:
                Act("Printed and signed, ready for pickup", Btn.Filled, () => Repo.MarkReady(id), "Marked ready. Resident notified.");
                break;

            case RequestStatus.ReadyForPickup:
                actions.Put(K.Button("Release to resident", Btn.Filled, () =>
                    K.Confirm("Release document?", $"Check {v.Resident.FirstName}'s valid ID before handing it over.", "Release", () =>
                    {
                        if (K.Try(() => Repo.Release(id, me), "Released")) A.Reload();
                    })));
                break;
        }
    }

    static string When(DateTime t)
    {
        if (t.Date == DateTime.Today) return t.ToString("h:mm tt");
        if (t.Date == DateTime.Today.AddDays(-1)) return "yesterday";
        return t.ToString("MMM d");
    }
}
