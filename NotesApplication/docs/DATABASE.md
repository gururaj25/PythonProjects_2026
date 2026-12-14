# Database

## Provider strategy

- **Primary: SQL Server** (LocalDB, Express, or full — any edition).
- **Alternative: MySQL / MariaDB** via [Pomelo.EntityFrameworkCore.MySql](https://github.com/PomeloFoundation/Pomelo.EntityFrameworkCore.MySql).

The application uses **no database-specific SQL in code** — all queries are LINQ/EF Core. Provider DDL lives only in migrations. Switching providers:

```bash
# 1. Set provider + connection string (env vars shown; .env.example has these)
export Database__UseMySql=true
export ConnectionStrings__MySqlConnection="Server=...;Database=notesapp;User=...;Password=..."

# 2. Regenerate migrations for the new provider
rm src/NotesApp.Infrastructure/Migrations/*
dotnet ef migrations add InitialCreate \
  --project src/NotesApp.Infrastructure --startup-project src/NotesApp.Web
dotnet ef database update \
  --project src/NotesApp.Infrastructure --startup-project src/NotesApp.Web
```

Why regenerate: EF migrations embed provider-specific type names (`nvarchar` vs `varchar`). One migration set per provider is the standard EF approach.

## Schema

| Table | Purpose | Notable constraints |
|---|---|---|
| `AspNetUsers` | Identity users + `DisplayName`, `IsActive`, `CreatedDate`, `LastLoginDate` | unique `NormalizedUserName`, `NormalizedEmail` |
| `AspNetRoles` / `AspNetUserRoles` / claims / logins / tokens | Identity plumbing | standard |
| `Categories` | user-scoped categories | **unique (UserId, Name)** |
| `Notes` | note content | FK User → cascade; FK Category → **SetNull** |
| `Tags` | normalized tag names | unique `Name` |
| `NoteTags` | M:N join | composite PK, cascades |

## Indexes (chosen for the hot queries)

- `IX_Notes_UserId_IsDeleted_UpdatedDate` — composite, `UpdatedDate DESC`: "my notes, newest first" and search pagination.
- `IX_Notes_CategoryId`, `IX_Notes_Title`, `IX_Notes_UserId` — filtering/joins.
- `IX_Categories_UserId_Name` unique — duplicate-name prevention at the DB level (service also checks).
- `IX_Tags_Name` unique — tag dedupe at the DB level.
- `IX_NoteTags_TagId` — reverse lookup (notes by tag).

## Migrations

Checked into `src/NotesApp.Infrastructure/Migrations`. Applied automatically at startup (`Database.MigrateAsync`), so a fresh deploy only needs a valid connection string. Manual apply:

```bash
dotnet ef database update --project src/NotesApp.Infrastructure --startup-project src/NotesApp.Web
dotnet ef migrations add <Name> --project src/NotesApp.Infrastructure --startup-project src/NotesApp.Web
```

Rollback a migration: `dotnet ef database update <previous-migration-name>`.

## Seed data

`DbSeeder` runs at every startup (idempotent):
- Ensures roles `Administrator` and `User` exist.
- Creates the admin account **only** when `Seed:AdminPassword` is set (Production) or in Development (default `Admin123!`, documented).
- Development-only demo user (`demo`/`User123!`) with sample notes, categories, tags — controlled by `Seed:DevelopmentData` / Development environment.

**No insecure default credentials are ever shipped for Production.**

## Performance notes

- All list endpoints are server-side paginated (default 10/page, max 50).
- Search uses parameterized `EF.Functions.Like` with wildcard escaping (no SQL injection surface).
- Projections (`Select` into DTOs) mean list pages never load full note bodies.
- No N+1: tag lists/counts are computed with subquery projections.
- Sized for thousands of notes / hundreds of users comfortably; full-text indexes or a search engine can be added later (see FUTURE-ROADMAP.md).
