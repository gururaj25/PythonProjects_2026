# Changelog

## [1.0.0] — 2026-09-24

Initial MVP release.

### Added
- ASP.NET Core 8 Razor Pages app with layered architecture (Web / Application / Domain / Infrastructure).
- ASP.NET Core Identity: registration, login (username or email), logout, password policy, account lockout (5 attempts / 5 min), secure cookies (HttpOnly, SameSite=Lax, Secure in production).
- Roles: `Administrator`, `User` (+ role-management UI for admins; schema ready for future roles).
- Dashboard: note/category/tag counts, recent notes, quick search.
- Notes: create (title, content, category, tags, pin/archive), edit, view, soft delete with confirmation; server-side pagination, sorting, category/tag filters; search across title/content/category/tags.
- Categories: CRUD scoped per user; deleting a category keeps notes (set null).
- Tags: normalized (lowercase, deduped), create/delete, per-user usage counts.
- Admin area: dashboard stats, user list, create users, activate/deactivate (session invalidation), change roles (last-admin guard, no self-demotion).
- Profile: view account info, update display name, change password.
- Security headers middleware (CSP, nosniff, frame-deny, referrer-policy), antiforgery everywhere, friendly 404/403/500 pages, centralized error handling, structured logging.
- EF Core 8 with SQL Server (Pomelo MySQL/MariaDB switch documented); automatic migrations at startup; hand-checked `InitialCreate` migration + snapshot.
- Development seeding: admin account + demo user with sample notes (Development only; no production defaults).
- Tests: 13 unit tests (ownership, validation, search, pagination, soft delete) and 8 end-to-end integration tests via `WebApplicationFactory` (auth flow, note lifecycle, IDOR blocked, CSRF rejected, admin gating, deactivation).
- Documentation: README + ARCHITECTURE, REQUIREMENTS, DATABASE, SECURITY, DEPLOYMENT, API, TESTING, FUTURE-ROADMAP.
