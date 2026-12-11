# PYNX ERP — SQLite integration candidate
1. Extract ZIP, open PYNX.sln in Visual Studio on Windows with .NET desktop development and .NET Framework 4.8 targeting pack.
2. Restore NuGet packages (right-click solution), build, then F5. If prompted, set Pynx as startup project.
3. Login marketing@gmail.com / marketing123. Submit a requisition; sign out, login admin@gmail.com / admin123, approve it. Close completely and reopen; verify status persists. Other original demo logins are in ORIGINAL_UI_NOTES.md.
4. Database automatically created at %LOCALAPPDATA%\PYNX\pynx.db. Sample data is seeded only on first initialization. Back up this file before resetting; deleting it while app is closed resets all data.
5. Switch Visual Studio to Release and rebuild. Check Pynx\bin\Release includes System.Data.SQLite.dll and native SQLite.Interop.dll (often under x86). Run release Pynx.exe before packaging.
6. Install Inno Setup, open PYNX.iss and compile. Output: Installer\PYNX-Setup.exe. Test installer on another Windows user/PC with .NET Framework 4.8 installed. It initializes database during setup; confirm database file exists before opening the app.
7. Publish source to PYNX-App, create GitHub release v1.0.0 and attach installer. Keep documentation in PYNX-Docs.

Limitations: Windows build and runtime have not been tested in this environment. Existing mock workflows, sample products, hardcoded demo logins, Logistics and Supplier screens remain unchanged. Database persistence uses separate SQLite tables and transactional full-table snapshots, not direct per-record SQL CRUD or enforced foreign keys. Single-user desktop prototype; do not run simultaneous instances. .NET Framework 4.8 is a prerequisite. Original UI notes describe the old mock behavior, not this candidate.
