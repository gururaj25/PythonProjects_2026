# Testing

```bash
dotnet test        # runs unit + integration suites
```

## Unit tests — `tests/NotesApp.UnitTests`

Real services over real repositories, backed by **SQLite in-memory** (one fresh database per test). Covers business rules:

- Create assigns ownership + timestamps
- Blank title rejected; over-long content rejected
- **Foreign category rejected** (mass-assignment defense)
- **GetDetails fails for another user's note** (IDOR)
- Update works for owner / fails for stranger
- **Delete soft-deletes** and hides from queries
- Tag normalization (lowercase, dedupe, trim)
- Update replaces tag set
- Search matches title / content / category / tag
- Category + tag filters, sorting, **pagination math**
- Search never returns other users' notes
- Duplicate category name rejected; cross-user category edit rejected; deleting a category keeps its notes

## Integration tests — `tests/NotesApp.IntegrationTests`

Full HTTP pipeline via `WebApplicationFactory<Program>` with SQLite swapped in for SQL Server (the app's startup falls back to `EnsureCreated` in the `Testing` environment). The test client handles cookies and scrapes Razor's antiforgery tokens from real forms.

- Anonymous user redirected to login
- Register → create → read → edit → search → delete note (happy path)
- **User cannot read/edit/delete another user's note (404), even with valid antiforgery tokens**
- Cross-user search returns nothing
- **POST without antiforgery token → 400**
- Admin area requires the Administrator role (anonymous → login; plain user → access denied; admin → dashboard + user list)
- **Deactivated user: sessions invalidated, re-login refused**

## Manual smoke test (before a release)

1. Register two users in two browsers.
2. User A creates a categorized, tagged note; pins it.
3. User B: confirm the note id appears nowhere (list, search, direct URL → 404).
4. Admin: deactivate A → A's session dies; re-login blocked.
5. Admin cannot view A's note content anywhere (by design).
6. Check pagination past page 1 with >10 notes.
7. Resize to 480 px: sidebar collapses to offcanvas; tables scroll.

## Adding tests

- New business rule → unit test against the service with `TestDb`.
- New page/endpoint behavior → integration test using the antiforgery helpers in `SecurityAndFlowTests.cs`.
