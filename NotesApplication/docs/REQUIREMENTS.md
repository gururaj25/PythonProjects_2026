# Requirements

## Functional (MVP — implemented)

- FR-1 Users can register with username, email, display name, password (policy-enforced).
- FR-2 Users can log in (username or email), log out; sessions are secure cookies.
- FR-3 Accounts lock for 5 minutes after 5 failed logins.
- FR-4 Two roles: `Administrator`, `User`; admins manage users (create, activate/deactivate, change role).
- FR-5 Authenticated users have a dashboard: note/category/tag counts + recent notes.
- FR-6 Users can create notes with title, structured plain-text content, optional category, optional tags, pin/archive flags.
- FR-7 Users can view, edit, and delete (soft) their own notes.
- FR-8 Users can list notes with server-side pagination, sorting (updated/created/title), and filters (category, tag).
- FR-9 Users can search their notes by title, content, category name, or tag name.
- FR-10 Users can manage their own categories (CRUD; deleting a category keeps its notes, unassigned).
- FR-11 Users can manage tags (create, delete; assignment happens from the note editor).
- FR-12 Users can view/edit their profile and change their password.
- FR-13 Every note operation is restricted to the owner server-side; foreign note access returns 404.
- FR-14 UI is responsive (desktop/tablet/mobile) and accessible (labels, focus, contrast, semantic HTML).

## Non-functional

- NFR-1 Supports thousands of notes and hundreds of users without architecture changes (pagination, indexes, async EF, projections).
- NFR-2 Deployable on shared hosting/VPS/IIS with a single relational database; migrations applied automatically.
- NFR-3 Defense against OWASP Top 10 basics: SQLi, XSS, CSRF, broken access control/IDOR, brute force, session theft, mass assignment, secret leakage.
- NFR-4 No plaintext passwords anywhere; no secrets in source control.
- NFR-5 Friendly error pages (404/403/500); technical details only in server logs.
- NFR-6 Async end-to-end; nullable reference types; layered, DI-based code.
- NFR-7 Automated unit + integration tests, including mandatory security tests.

## Explicitly out of scope for MVP (see FUTURE-ROADMAP.md)

Markdown rendering, attachments, sharing/collaboration, comments, version history, notifications, full-text/semantic/AI search, AI features, mobile apps, REST API, Trash/restore UI (data layer ready), email verification & password reset emails (architecture ready).
