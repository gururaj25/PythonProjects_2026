# Architecture

## Overview

NotesApp is a **modular monolith** — one deployable unit with strict internal layering. It is intentionally simple enough for one developer to maintain, but every layer is behind an interface so future modules (REST API, AI processing, background jobs) can be added without redesign.

```
User
  │
  ▼
┌────────────────────────────────────────────┐
│ Presentation   NotesApp.Web (Razor Pages)  │  thin controllers/pages, no business rules
├────────────────────────────────────────────┤
│ Application    NotesApp.Application        │  services + DTOs + ServiceResult
├────────────────────────────────────────────┤
│ Domain         NotesApp.Domain             │  entities + invariants, no dependencies
├────────────────────────────────────────────┤
│ Infrastructure NotesApp.Infrastructure     │  EF Core, repositories, Identity port, seeding
├────────────────────────────────────────────┤
│ Database       SQL Server / MySQL (EF Core)│
└────────────────────────────────────────────┘
```

Dependency rule: **Web → Application → Domain ← Infrastructure**. The Application layer never references Entity Framework or ASP.NET Core types; Infrastructure implements the repository/port interfaces defined in Application.

## Layer responsibilities

| Layer | Owns | Must not contain |
|---|---|---|
| Web | Razor pages, view models, auth pages, antiforgery, security headers | business rules, EF queries |
| Application | use cases: NoteService, CategoryService, TagService, AdminService; DTOs; validation | HTTP, EF, Identity types |
| Domain | Note, Category, Tag, NoteTag, ApplicationUser, field limits | anything |
| Infrastructure | ApplicationDbContext, repositories, migrations, Identity port, seeding | business decisions |

## Key decisions (ADR-style)

1. **ASP.NET Core Identity over hand-rolled auth.** Password hashing, lockout, and security stamps are security-critical; the framework implementation is battle-tested. We configure the policy (8+ chars, complexity, 5-attempt lockout) but never hash passwords ourselves.
2. **Ownership enforced in the repository query, not the controller.** Every note query includes `UserId == currentUserId` at the SQL level. Strangers get 404, not 403, so note existence is never leaked (IDOR-safe).
3. **Soft delete now, Trash UI later.** `IsDeleted`/`DeletedDate` plus a global EF query filter mean deleted notes vanish from the app immediately but remain recoverable in the database.
4. **Result objects instead of exceptions for expected failures.** `ServiceResult` carries validation/business errors to the UI; exceptions are reserved for truly unexpected faults.
5. **DTOs at the service boundary.** Razor pages never see entity types, which prevents over-posting/mass assignment (`[BindProperty]` only binds the DTO's fields).
6. **Identity admin work behind a port.** `IIdentityUserAdminPort` lets the admin service stay in Application and unit-testable while Identity stays in Infrastructure.
7. **Provider-agnostic content.** `Note.Content` is plain text today; `ContentFormat` ("plain" now, "markdown" later) allows a rendering upgrade without migrating data.

## Authentication flow

```
Login page ──► SignInManager.PasswordSignInAsync(lockoutOnFailure: true)
                    │ success                    │ locked out / invalid
                    ▼                            ▼
              user.IsActive? ──no──► sign out + error message
                    │ yes
                    ▼
              LastLoginDate updated; auth cookie issued
              (HttpOnly, SameSite=Lax, Secure in production, 8 h sliding)
```

## Authorization flow

- Roles: `Administrator`, `User` (seeded). The `Roles` table and policy system accept future roles (`Editor`, `Moderator`, `Guest`, `SuperAdmin`) with no code changes.
- `/Admin/**` requires the `Admin` authorization policy (`RequireRole("Administrator")`) applied via Razor Pages conventions in `Program.cs`.
- The sidebar hides the Admin link for non-admins — this is UX only; enforcement is the policy.
- Deactivating a user bumps their security stamp → existing sessions die immediately, and login checks `IsActive` afterwards.

## Note lifecycle

```
CREATE ──► NoteService.CreateAsync: validate (title/content/category-ownership/tag limit)
        │   resolve-or-create tags (normalized lowercase, deduped) ──► INSERT
        ▼
READ ────► GetDetails/Search: WHERE UserId = @me (+ filters, LIKE search, paging)
        ▼
UPDATE ──► load note WITH UserId filter (stranger ⇒ "not found") ──► replace tags, bump UpdatedDate
        ▼
DELETE ──► IsDeleted = true, DeletedDate = now (soft delete; data preserved for Trash)
```

## Entity relationships

```
ApplicationUser 1───* Note
ApplicationUser 1───* Category
Category        1───* Note        (FK SetNull: deleting a category never deletes notes)
Note            *───* Tag         (via NoteTag, cascade both ways)
```

## Request pipeline (Program.cs)

`SecurityHeadersMiddleware` → `DeveloperExceptionPage` (dev) / `ExceptionHandler("/Error")` (prod) → `StatusCodePagesWithReExecute("/StatusCode")` → `StaticFiles` → `Routing` → `Authentication` → `Authorization` → Razor Pages.

## Audit-ready design (future)

The Application services are the single choke point for mutations. Adding an `IAuditWriter` called from `NoteService`/`AdminService` (User, Action, Entity, EntityId, Timestamp, IP, Result) requires no architectural change; the table can be added via a normal EF migration.

## Deployment architecture

Single web app + single relational database. No message brokers, no microservices. Horizontal scale later = multiple stateless web instances behind a load balancer + the same database (cookies are stateless; nothing is stored in memory).
