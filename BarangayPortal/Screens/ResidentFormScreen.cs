using Android.App;
using Android.Text;
using Android.Views;
using BarangayPortal.Data;
using BarangayPortal.UI;

namespace BarangayPortal.Screens;

/// <summary>Add or edit a Resident. Used for registration, the resident's profile and the staff directory.</summary>
public class ResidentFormScreen : Screen
{
    static readonly string[] SexOptions = { "Female", "Male" };
    static readonly string[] CivilOptions = { "Single", "Married", "Widowed", "Separated" };
    static readonly string[] PurokOptions = { "Purok 1", "Purok 2", "Purok 3", "Purok 4", "Purok 5", "Purok 6", "Purok 7" };

    readonly int residentId;
    readonly Action<int> onSaved;
    readonly bool allowDelete;
    Resident draft;

    public ResidentFormScreen(int residentId, Action<int> onSaved, bool allowDelete = false)
    {
        this.residentId = residentId;
        this.onSaved = onSaved;
        this.allowDelete = allowDelete;
    }

    public override View Build()
    {
        draft ??= residentId > 0
            ? Repo.GetResident(residentId)
            : new Resident { ResidentSinceYear = DateTime.Today.Year };
        var r = draft;
        bool isNew = r.Id == 0;

        var page = K.Page(isNew ? "New resident" : r.FullName, isNew ? null : $"Resident since {r.ResidentSinceYear}", Back, out var body);

        body.Put(K.Field("First name", r.FirstName, out var first, InputTypes.ClassText | InputTypes.TextFlagCapWords));
        body.Put(K.Field("Middle name", r.MiddleName, out var middle, InputTypes.ClassText | InputTypes.TextFlagCapWords));
        body.Put(K.Field("Last name", r.LastName, out var last, InputTypes.ClassText | InputTypes.TextFlagCapWords));

        TextInputEditTextHolder birth = new();
        body.Put(K.TapField("Birth date", r.BirthDate == default ? "" : r.BirthDate.ToString("MMMM d, yyyy"), () =>
        {
            var start = r.BirthDate == default ? new DateTime(2000, 1, 1) : r.BirthDate;
            var dialog = new DatePickerDialog(A, (s, e) =>
            {
                r.BirthDate = e.Date;
                birth.Edit.Text = e.Date.ToString("MMMM d, yyyy");
            }, start.Year, start.Month - 1, start.Day);
            dialog.DatePicker.MaxDate = Java.Lang.JavaSystem.CurrentTimeMillis();
            dialog.Show();
        }, out birth.Edit));

        var row = K.Row(12);
        row.Put(K.Picker("Sex", SexOptions, Array.IndexOf(SexOptions, r.Sex), i => r.Sex = SexOptions[i], out _), 0, K.Wrap, 1);
        row.Put(K.Picker("Civil status", CivilOptions, Array.IndexOf(CivilOptions, r.CivilStatus), i => r.CivilStatus = CivilOptions[i], out _), 0, K.Wrap, 1);
        body.Put(row);

        body.Put(K.Field("House no. and street", r.Address, out var address, InputTypes.ClassText | InputTypes.TextFlagCapWords));
        body.Put(K.Picker("Purok", PurokOptions, Array.IndexOf(PurokOptions, r.Purok), i => r.Purok = PurokOptions[i], out _));
        body.Put(K.Field("Mobile number", r.ContactNumber, out var contact, InputTypes.ClassPhone));
        body.Put(K.Field("Living here since (year)", r.ResidentSinceYear > 0 ? r.ResidentSinceYear.ToString() : "", out var since, InputTypes.ClassNumber));
        var voter = K.Check("Registered voter in this barangay", r.IsVoter);
        body.Put(voter);

        body.Put(K.Button(isNew ? "Save resident" : "Save changes", Btn.Filled, () =>
        {
            r.FirstName = first.Text;
            r.MiddleName = middle.Text;
            r.LastName = last.Text;
            r.Address = address.Text;
            r.ContactNumber = contact.Text;
            r.ResidentSinceYear = int.TryParse(since.Text, out var y) ? y : 0;
            r.IsVoter = voter.Checked;
            if (K.Try(() => Repo.SaveResident(r), isNew ? "Resident saved" : "Changes saved"))
                onSaved?.Invoke(r.Id);
        }), K.Match, K.Wrap, 0, 4);

        if (!isNew && allowDelete)
        {
            body.Put(K.Button("Delete resident", Btn.Danger, () =>
                K.Confirm("Delete resident?", $"{r.FullName} will be removed from the records.", "Delete", () =>
                {
                    if (K.Try(() => Repo.DeleteResident(r.Id), "Resident deleted")) A.GoBack();
                })));
        }
        return page;
    }

    /// <summary>Lets the date picker callback update a field created after it.</summary>
    class TextInputEditTextHolder
    {
        public Google.Android.Material.TextField.TextInputEditText Edit;
    }
}
