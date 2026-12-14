# NotesApp

A multi-user structured notes & knowledge management web application built with **ASP.NET Core (Razor Pages)**, **Entity Framework Core**, and **ASP.NET Core Identity**.

MVP scope: secure registration/login, role-based authorization, private per-user notes with categories, tags, search, pagination, a clean dashboard, and an admin area — designed as a modular monolith that can later grow into AI-assisted, collaborative, and semantic-search knowledge management without redesigning the core.

---

## Features

- User registration, login, logout with securely hashed passwords (ASP.NET Core Identity, PBKDF2)
- Password policy + account lockout / brute-force protection
- Role-based authorization: `Administrator`, `User` (schema ready for `Editor`, `Moderator`, `Guest`, `SuperAdmin`)
- Dashboard with counts and recent notes
- Note CRUD: title, structured plain-text content, category, tags, pin/archive flags, timestamps
- Soft-delete architecture (`IsDeleted` / `DeletedDate`) ready for a future Trash UI
- Categories and tags management (user-scoped; global/admin categories can be added later)
- Server-side search across title, content, category, and tags, with pagination and sorting
- Admin area: stats, user list, create/deactivate users, change roles (with guard rails)
- Responsive UI (Bootstrap 5, mobile sidebar)
- Centralized error handling, friendly 404/403/500 pages, structured logging
- Environment-based configuration, no hard-coded secrets

## Technology Stack

| Layer | Technology |
|---|---|
| Backend | ASP.NET Core 8 (LTS), C#, Razor Pages, REST-ready service layer |
| Auth | ASP.NET Core Identity + cookie authentication |
| Data | EF Core 8, SQL Server (primary) / MySQL-MariaDB via Pomelo (supported) |
| Frontend | Razor views, Bootstrap 5, vanilla JS |
| Tests | xUnit, EF Core SQLite (in-memory), `Microsoft.AspNetCore.Mvc.Testing` |

> The solution targets `net8.0` (LTS). Retargeting to .NET 10 LTS later only requires changing `TargetFramework` and package versions.

## Prerequisites

- .NET 8 SDK (`dotnet --version` → 8.0.x)
- SQL Server (any edition), or MySQL/MariaDB if you switch provider
- (Optional) EF Core tools: `dotnet tool install --global dotnet-ef`

## Installation

```bash
git clone <repo-url> && cd NotesApp
dotnet restore
```

## Configuration

Configuration comes from `appsettings.json` + environment-specific files + environment variables. Copy `.env.example` for the variable names. Nothing secret is committed.

- `ConnectionStrings:DefaultConnection` — SQL Server connection string
- `Database:UseMySql` — set `true` + provide `ConnectionStrings:MySqlConnection` to use MySQL/MariaDB (see `docs/DATABASE.md`)
- `Seed:*` — development seeding (admin account, sample data); disabled in Production by default

## Database Setup

```bash
# from repo root; requires dotnet-ef
dotnet ef database update --project src/NotesApp.Infrastructure --startup-project src/NotesApp.Web
```

On startup the app also applies pending migrations automatically (`Database.MigrateAsync`), so a plain `dotnet run` against an empty database works too.

## Running Locally

```bash
dotnet run --project src/NotesApp.Web
# open https://localhost:7xxx (see console output)
```

## Testing

```bash
dotnet test
```

- `tests/NotesApp.UnitTests` — business rules: ownership, validation, tag normalization, search, soft delete
- `tests/NotesApp.IntegrationTests` — end-to-end HTTP tests: auth flow, note creation, **cross-user access blocked**, admin-only area

## Publishing

```bash
dotnet publish src/NotesApp.Web -c Release -o out
```

## Deployment

See `docs/DEPLOYMENT.md` for shared hosting / VPS / IIS / Linux instructions, HTTPS, backups, update and rollback.

## Default Development Users

Seeded automatically in the **Development** environment only — **never in Production**:

| Role | Username | Email | Password |
|---|---|---|---|
| Administrator | `admin` | `admin@notesapp.local` | `Admin123!` |
| User | `demo` | `demo@notesapp.local` | `User123!` |

Change or disable these before any shared deployment.

## Troubleshooting

| Problem | Fix |
|---|---|
| `Connection string not found` | Set `ConnectionStrings__DefaultConnection` |
| MySQL login error `caching_sha2_password` | Use a MySQL 8 client or set `ServerVersion` manually (see docs/DATABASE.md) |
| Port already in use | `dotnet run --urls http://localhost:5080` |
| Tests fail on first run | Ensure the .NET 8 SDK and the EF SQLite package restore cleanly |

## Documentation

- `docs/ARCHITECTURE.md` — layers, diagrams, key decisions
- `docs/REQUIREMENTS.md` — functional & non-functional requirements
- `docs/DATABASE.md` — schema, indexes, provider switch
- `docs/SECURITY.md` — threat model & controls
- `docs/DEPLOYMENT.md` — build/publish/host/backup/rollback
- `docs/API.md` — future REST API mapping
- `docs/TESTING.md` — test strategy
- `docs/FUTURE-ROADMAP.md` — planned extensions (Markdown, AI, sharing…)
- `docs/CHANGELOG.md` — version history

## Future Roadmap

Markdown rendering, full-text/semantic search, AI summaries & embeddings, sharing/collaboration, attachments, note version history, Trash UI, REST API, mobile clients. See `docs/FUTURE-ROADMAP.md`.
