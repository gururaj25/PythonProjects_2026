# Future Roadmap

The MVP is the foundation of a personal + multi-user knowledge platform. Each item below is an **extension**, not a rewrite — the seams already exist.

```mermaid
graph TD
    A[NotesApp MVP] --> N[Notes]
    A --> U[Users & Roles]
    A --> S[Search]
    N --> MD[Markdown / rich text<br/>ContentFormat field ready]
    N --> VH[Version history<br/>CreatedDate/UpdatedDate + future NoteRevisions table]
    N --> T[Trash & restore<br/>IsDeleted/DeletedDate ready]
    S --> FTS[Full-text search<br/>SQL Server FTS / MySQL FULLTEXT]
    S --> SEM[Semantic / vector search]
    A --> AI[AI Assistant]
    AI --> SM[Summarize / keywords / embeddings]
    AI --> QA[Ask questions over your notes]
    A --> COL[Collaboration]
    COL --> SH[Shared notes & teams<br/>future NoteShares table]
    COL --> CM[Comments]
    A --> ATT[Attachments<br/>future Attachments table + blob/file storage]
    A --> API[REST API /api/v1]
    A --> MOB[Mobile apps<br/>consume the API]
```

## Phase ideas (rough order)

1. **Polish**: Trash & restore UI (data already preserved), Markdown rendering (`ContentFormat = "markdown"` + a sanitizer pipeline), note duplication, export (PDF/DOCX/Markdown), import.
2. **Search**: full-text index on `Notes.Title/Content`; advanced filters (date range, archived, pinned); saved searches / smart folders.
3. **AI**: background pipeline `Notes → summarize → keywords → embeddings → vector store → semantic search`; "ask my notes" and related-notes UI. All additive — the domain model doesn't change.
4. **Collaboration**: sharing table (`NoteId, UserId, Permission`), public/private links, teams/groups, comments. Keep ownership checks and extend with permission checks in the service layer.
5. **Platform**: REST API (`/api/v1`, thin controllers over existing services), mobile clients, SignalR live updates.
6. **Ops**: audit-log table + admin UI, email verification + password reset (`IEmailSender`), two-factor auth, structured logging sink (Seq/OpenTelemetry).

## Architecture guarantees for the above

- Business logic lives only in Application services — every future UI (API, mobile) reuses it.
- Entities use surrogate keys and soft-delete — history/sharing tables join without migration pain.
- `ContentFormat`, `IsDeleted`, and the role system are already in the schema for their future features.
- Repositories are the only query path — swapping in Dapper/Elastic/vector stores for specific reads won't touch controllers or services' contracts.
