# Barangay e-Serbisyo

Android app for a barangay's document requests, written entirely in C# (.NET 10 for Android).
Screens are built in C# code with Material 3 components; there are no XML layouts.

## Entities

```
Resident 1 ──── * ClearanceRequest * ──── 1 DocumentType
                        │
                        1
                        │
                        * PaymentRecord
```

| Table | Key columns |
|---|---|
| **Resident** | Id, FirstName, MiddleName, LastName, BirthDate, Sex, CivilStatus, Address, Purok, ContactNumber, ResidentSinceYear, IsVoter |
| **DocumentType** | Id, Name (unique), Description, Fee, ProcessingDays, ValidityMonths, Requirements, IsActive |
| **ClearanceRequest** | Id, ReferenceNo (unique), ResidentId → Resident, DocumentTypeId → DocumentType, Purpose, Copies, Status, Remarks, CreatedAt, UpdatedAt, ReleasedAt |
| **PaymentRecord** | Id, ClearanceRequestId → ClearanceRequest, Amount, Method, ReferenceNo, OrNumber (unique), Status, PaidAt, VerifiedBy |

The data is stored in SQLite on the phone (`barangay.db3`), with foreign keys and CHECK constraints.
The schema is in `BarangayPortal/Data/Db.cs`, and sample data is added on first launch.

## Request workflow

```
Submitted → Under review → For payment → Processing → Ready for pickup → Released
                 │               │
                 └→ Rejected     └→ (free documents skip payment)
Submitted / Under review / For payment → Cancelled (by the resident)
```

- Approving a free document (fee × copies = ₱0) records a waived payment and goes straight to Processing.
- GCash/Maya payments are saved as **To verify** until staff confirm them. Confirming issues an OR number.
- Cash paid at the window is recorded by staff, with an OR number right away.
- A resident can't have two open requests for the same document.
- Residents and document types that already have requests can't be deleted.

## Using the app

On the first screen, choose:

- **I'm a resident**: pick a name (or register), request a document, pay by GCash/Maya, track it, and show the claim stub with its QR code at pickup.
- **Barangay staff** (demo PIN **1234**): review requests, approve or reject, confirm payments, mark ready, release, and manage residents and document types.

## Build the APK

**Download:** every push to `main` builds a signed APK and publishes it on the [Releases](https://github.com/retniw000/brgy/releases/latest) page as `e-Serbisyo-1.0.N.apk`. All builds use the same signing key (`BarangayPortal/brgy-release.keystore`), so a new version installs over the old one. This key is public in the repo, so make a private one before distributing the app outside class.

**On your PC:**

```bash
dotnet workload install android
dotnet build BarangayPortal/BarangayPortal.csproj -t:Run -f net10.0-android   # runs on a connected phone or emulator
dotnet publish BarangayPortal/BarangayPortal.csproj -c Release -f net10.0-android -o out
```

Or open `BarangayPortal/BarangayPortal.csproj` in Visual Studio 2026 with the .NET Android workload.

## Project layout

```
BarangayPortal/
  MainActivity.cs        single Activity, back stack, bottom navigation, roles
  Data/Models.cs         the four entities + enums
  Data/Db.cs             SQLite schema (foreign keys) and sample data
  Data/Repo.cs           queries, validation, request workflow
  UI/Theme.cs            colors and the Bricolage Grotesque font
  UI/K.cs                C# UI kit (buttons, fields, rows, dialogs)
  UI/Drawables.cs        duotone icons, inabel weave band, QR code
  Screens/               every screen, built in code
```

Fonts: Bricolage Grotesque (SIL Open Font License, `Assets/fonts/OFL.txt`).
