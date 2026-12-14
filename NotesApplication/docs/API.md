# API

The MVP ships as a server-rendered Razor Pages app, but all business logic lives in the Application layer services — **no UI coupling**. A REST API can be added later without touching the domain or database code: add controllers, call the same services, return the same DTOs.

## Planned surface (future)

| Endpoint | Method | Purpose |
|---|---|---|
| `/api/auth/register` | POST | register (returns token or cookie) |
| `/api/auth/login` | POST | login, sets secure cookie / JWT |
| `/api/auth/logout` | POST | logout |
| `/api/users/me` | GET/PATCH | profile |
| `/api/notes` | GET | search/filter/paginate (`NoteQuery`) |
| `/api/notes` | POST | create (`NoteInput`) |
| `/api/notes/{id}` | GET | details (`NoteDetailsDto`) |
| `/api/notes/{id}` | PUT/PATCH | update |
| `/api/notes/{id}` | DELETE | soft delete |
| `/api/categories` | GET/POST | list/create |
| `/api/categories/{id}` | PUT/DELETE | update/delete (notes unassigned) |
| `/api/tags` | GET/POST | list/create |
| `/api/tags/{id}` | DELETE | delete |

The DTOs and query object already exist (`NoteInput`, `NoteQuery`, `NoteDetailsDto`, …), so the controllers are thin pass-throughs to `INoteService` etc.

## Conventions the API will follow

- Ownership enforced identically (services already filter by `userId`; controllers just pass `User.FindFirstValue(ClaimTypes.NameIdentifier)`).
- `ServiceResult` failures map to `400` (validation) / `404` (not found / not yours) — never 403 for foreign notes.
- Antiforgery stays for cookie clients; a JWT bearer option can be added alongside without changes to services.
- Versioning: `/api/v1/...` from day one.
