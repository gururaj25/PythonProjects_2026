# Security

## Threat model highlights and controls

| Threat | Control |
|---|---|
| **Broken access control / IDOR** | Every note query includes `UserId` filter at the repository level; strangers receive 404 (existence never leaked). Category/tag mutations check ownership in the service. Admin pages require the `Admin` policy. |
| **CSRF** | Razor Pages auto-antiforgery on all POSTs (cookie + token pair); verified by integration test (`PostWithoutAntiforgeryToken_IsRejected`). |
| **XSS** | Razor HTML-encodes all output by default; note content renders inside a `white-space: pre-wrap` div (never `@Html.Raw`); Content Security Policy restricts scripts to self + pinned CDN. |
| **SQL injection** | 100% EF Core parameterized queries; `LIKE` terms are wildcard-escaped. |
| **Password attacks** | ASP.NET Core Identity PBKDF2 hashing (never custom); policy: 8+ chars, upper/lower/digit/symbol; lockout after 5 failures for 5 minutes; secure cookie (`HttpOnly`, `SameSite=Lax`, `Secure` in production, 8 h sliding). |
| **Brute force / credential stuffing** | Lockout above; generic "Invalid login attempt" message (no user enumeration); login accepts username or email but reveals nothing about existence. |
| **Session attacks** | Deactivation bumps the security stamp (all sessions die); logout is POST-only; cookie config above; `SignInManager` regenerates stamps on password change. |
| **Mass assignment / over-posting** | Pages bind only DTOs with explicitly declared properties; entities are never `[BindProperty]` targets; `CategoryId` is validated against the current user's categories server-side. |
| **Unvalidated redirects** | Login redirect uses `LocalRedirect` (open-redirect safe). |
| **Sensitive data exposure** | No stack traces/secrets in production (UseExceptionHandler → friendly pages); connection strings only in configuration; nothing secret in source control (`.env.example` documents variable names only); headers middleware strips information leakage. |

## What we intentionally do NOT do (MVP scope)

- **Email verification / password reset emails**: architecture is ready (`AddDefaultTokenProviders`, `EmailConfirmed` flag, `Seed:AdminEmail`, SMTP env vars in `.env.example`). Enforce with `options.SignIn.RequireConfirmedEmail = true` plus an `IEmailSender` implementation.
- **Two-factor authentication**: Identity supports it; enable per-user later.
- **HTTPS**: `UseHsts` + `UseHttpsRedirection` are on; production hosting must terminate TLS (see DEPLOYMENT.md).
- **Admin access to note content**: admins manage users only. There is deliberately no UI to read private notes.

## Secrets management

- Never hard-code: connection strings, passwords, API keys, SMTP credentials.
- Environment variables (double-underscore mapping) or a server-level `appsettings.Production.json` outside the publish folder.
- `.env` is gitignored; `.env.example` is the template.

## Logging policy

Logged: auth failures, lockouts, registration, admin actions (deactivation/role changes via `LogWarning`/`LogInformation`), startup, DB init failures.
Never logged: passwords, tokens, note content, secrets.

## Security review checklist (performed at MVP release)

- [x] AuthN: register/login/logout, hashed passwords, lockout, secure cookies — **tested**
- [x] AuthZ: role policy on `/Admin`; ownership on every note operation — **tested**
- [x] IDOR: cross-user read/edit/delete attempts — **tested (404)**
- [x] CSRF: missing token rejected — **tested (400)**
- [x] XSS: encoded output, CSP, no `@Html.Raw` on user content — reviewed
- [x] SQLi: all queries via EF parameterization — reviewed
- [x] Secrets: none in source; env-based config — reviewed
- [x] Error handling: centralized, no sensitive leakage — reviewed
