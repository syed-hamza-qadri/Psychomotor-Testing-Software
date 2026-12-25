# ARSL Psychomotor Testing — Workspace v7

Close v6, extract this package to a new folder, and run the following in
PowerShell from the Software folder. No new dependencies.

```powershell
Unblock-File -LiteralPath ".\.config\dotnet-tools.json"
dotnet tool restore
dotnet restore --locked-mode
dotnet build -c Debug
dotnet run --project .\PsychomotorTesting.Desktop -c Debug -- --verify-candidates
dotnet run --project .\PsychomotorTesting.Desktop -c Debug -- --auth-staging
```

Wait for the verification popup before running the final command. Use existing
test credentials on the same Windows account. On first startup, v6 encrypted
database upgrades additively from schema 3 to 4. Existing candidate/account
records retained. An encrypted accounts.db.pre-v7-*.backup copy is made.
Do not remove or copy the DPAPI key to a different PC; recovery is still pending.

## UI review checklist
- Candidates > New candidate: CNIC watermark XXXXX-XXXXXXX-X; type 13 digits
  and verify dashes after digits 5 and 12, deletion, paste and cursor editing.
  Check a short, malformed or duplicate CNIC: red outline and field-level error.
- Department: select published ARSL business units/functions. Other / External
  is a proposed fallback. Existing departments remain available when editing.
- Candidate details and registration/edit, hardware pre-check, report details:
  Back link appears at the top left. Logout asks for confirmation; No stays signed in.
  Automatic session expiry still forces logout without confirmation.
- About: Company and Manufacturer profiles within a single navigation page.
  Both roles can view; admin can save; operator cannot edit.
- Default company: Allied Rental Services Limited; phone +92-21-35066901,
  rental@aesl.com.pk, https://arsl.com.pk/, Plot # E1, F1, Eastern Industrial Zone,
  Port Qasim Authority, Karachi, Pakistan.
- Default manufacturer: Endura Logics, info@enduralogics.com,
  https://enduralogics.com/, Karachi, Pakistan. No unverified phone or street address.

Sources: https://arsl.com.pk/corporate-information/ ; https://arsl.com.pk/our-people/ ;
https://arsl.com.pk/contact-us/ ; Endura Logics Technical Clarification Report v1.0
and Client Queries and Detailed Responses v1.0. Department list is not a complete
verified internal HR list. Existing nonblank profile values are preserved.

## Verification limits
Migration SQL checked with standard SQLite; archive/XML checked. Windows WPF
build, UI interactions, SQLCipher diagnostics and DPAPI migration must be run on
the development PC. Continue using fictional records only; production key
recovery, security approval and assessment engines are not enabled.
