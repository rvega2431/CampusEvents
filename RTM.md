# CampusEvents — Requirements Traceability Matrix

| Requirement | Implementation | Verification and evidence | Status |
|---|---|---|---|
| UC-001 — Browse events | EventsController.Index and Details | Local catalog rendered. Verify search, filters, paging, and details on deployed URL. | Partially verified |
| UC-002 — Account access | AccountController and ParticipantController | Local account registration, sign-in, sign-out, and signed-in Participant Area verified. | Verified locally |
| UC-003 — Register for an event | RegistrationsController.Register and AddRegistrations migration | Local registration succeeded. Organizer roster showed 1 registration and 99 places available. Duplicate and last-seat cases pending. | Partially verified |
| UC-004 — Cancel registration | RegistrationsController.Mine and Cancel | Local registration and cancellation completed successfully. | Verified locally |
| UC-005 — Manage owned events | EventsController.Manage, Create, Edit, Publish, Cancel, and DeleteConfirmed | Local draft creation, editing, and publication verified. Verify event cancellation and draft deletion. | Partially verified |
| UC-006 — View event registrations | EventRegistrationsController.Index | Local roster for Capstone Demo Event showed 1 registration and 99 places available. Verify foreign-owner refusal. | Partially verified |
| UC-007 — Manage roles and categories | AdministrationController | Administration page loaded locally. Verify grant/remove and category create/edit/delete. | Partially verified |
| UC-008 — Administrator event oversight | AdminEventsController.Index and Cancel | Verify cross-owner listing, paging, and cancellation of an eligible test event. | Pending verification |
| AC-010 — Automated verification | tests/CampusEvents.Tests.csproj and CI workflow | Local dotnet test reported 4 passed, 0 failed, 0 skipped. These tests cover event input validation. Integration evidence pending. | Partially verified |
| AC-012 — Deployed application | CD workflow and deployment URL | Record deployed revision, URL, migration state, and live verification results. | Pending |
### AC-010 — Local test run

Command: `dotnet test CampusEvents.slnx`

Result: 10 passed, 0 failed, 0 skipped. This run covers four event-input validation cases and six HTTP access cases: five protected routes redirect anonymous users to login, and the login page is publicly accessible.

GitHub Actions evidence (commit fe9b89c): https://github.com/rvega2431/CampusEvents/actions/runs/48903279922

[Azure App Service F1 quota error](docs/evidence/azure-f1-quota.jpg)
