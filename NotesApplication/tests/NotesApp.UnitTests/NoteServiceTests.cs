using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NotesApp.Application.Abstractions;
using NotesApp.Application.Categories;
using NotesApp.Application.Notes;
using NotesApp.Application.Tags;
using NotesApp.Infrastructure.Persistence;
using Xunit;

namespace NotesApp.UnitTests;

public class NoteServiceTests
{
    private static (NoteService Service, TestDb Db) CreateSut()
    {
        var db = new TestDb();
        var service = new NoteService(
            new NoteRepository(db.Context),
            new TagRepository(db.Context));
        return (service, db);
    }

    private static NoteInput ValidInput(int? categoryId = null, string tags = "dotnet, arch") => new()
    {
        Title = "Test note",
        Content = "Some content",
        CategoryId = categoryId,
        TagsInput = tags
    };

    [Fact]
    public async Task Create_AssignsOwnership_AndTimestamps()
    {
        var (sut, db) = CreateSut();
        using var _ = db;
        var user = db.AddUser("u1");

        var result = await sut.CreateAsync(user.Id, ValidInput());

        Assert.True(result.Succeeded);
        Assert.Equal("Test note", result.Value!.Title);
        Assert.Equal(user.Id, (await db.Context.Notes.FindAsync(result.Value.Id))!.UserId);
        Assert.True((await db.Context.Notes.FindAsync(result.Value.Id))!.CreatedDate > DateTime.MinValue);
    }

    [Fact]
    public async Task Create_RejectsBlankTitle()
    {
        var (sut, db) = CreateSut();
        using var _ = db;
        var user = db.AddUser("u1");
        var input = ValidInput() with { Title = "   " };

        var result = await sut.CreateAsync(user.Id, input);

        Assert.False(result.Succeeded);
        Assert.Contains(result.Errors, e => e.Contains("Title"));
    }

    [Fact]
    public async Task Create_RejectsCategoryOwnedByAnotherUser()
    {
        var (sut, db) = CreateSut();
        using var _ = db;
        var owner = db.AddUser("owner");
        var other = db.AddUser("other");
        var foreignCategory = db.AddCategory(owner.Id, "Owner's category");

        var result = await sut.CreateAsync(other.Id, ValidInput(foreignCategory.Id));

        Assert.False(result.Succeeded); // mass-assignment / IDOR defense on CategoryId
    }

    [Fact]
    public async Task GetDetails_ReturnsFailure_ForOtherUsersNote()
    {
        var (sut, db) = CreateSut();
        using var _ = db;
        var owner = db.AddUser("owner");
        var other = db.AddUser("other");
        var created = await sut.CreateAsync(owner.Id, ValidInput());

        var result = await sut.GetDetailsAsync(other.Id, created.Value!.Id);

        Assert.False(result.Succeeded); // existence is not leaked — maps to 404 in UI
    }

    [Fact]
    public async Task Update_WorksForOwner_AndFailsForStranger()
    {
        var (sut, db) = CreateSut();
        using var _ = db;
        var owner = db.AddUser("owner");
        var stranger = db.AddUser("stranger");
        var created = await sut.CreateAsync(owner.Id, ValidInput());

        var update = ValidInput() with { Title = "New title", Content = "New content" };
        var ok = await sut.UpdateAsync(owner.Id, created.Value!.Id, update);
        var notOk = await sut.UpdateAsync(stranger.Id, created.Value.Id, update);

        Assert.True(ok.Succeeded);
        Assert.Equal("New title", ok.Value!.Title);
        Assert.False(notOk.Succeeded);
    }

    [Fact]
    public async Task Delete_SoftDeletes_AndHidesFromQueries()
    {
        var (sut, db) = CreateSut();
        using var _ = db;
        var user = db.AddUser("u1");
        var created = await sut.CreateAsync(user.Id, ValidInput());

        var deleted = await sut.DeleteAsync(user.Id, created.Value!.Id);
        var after = await sut.GetDetailsAsync(user.Id, created.Value.Id);

        Assert.True(deleted.Succeeded);
        Assert.False(after.Succeeded);
        Assert.True(db.Context.Notes.IgnoreQueryFilters().Single(n => n.Id == created.Value.Id).IsDeleted);
        Assert.NotNull(db.Context.Notes.IgnoreQueryFilters().Single(n => n.Id == created.Value.Id).DeletedDate);
    }

    [Fact]
    public async Task Tags_AreNormalized_Lowercased_Deduplicated()
    {
        var (sut, db) = CreateSut();
        using var _ = db;
        var user = db.AddUser("u1");

        var created = await sut.CreateAsync(user.Id, ValidInput(tags: " Krishna , BHAKTI,krishna ,  arch "));

        Assert.Equal(new[] { "arch", "bhakti", "krishna" }, created.Value!.Tags);
        Assert.Equal(3, db.Context.Tags.Count()); // "arch" was shared with ValidInput? no — per-test DB
    }

    [Fact]
    public async Task Update_ReplacesTags()
    {
        var (sut, db) = CreateSut();
        using var _ = db;
        var user = db.AddUser("u1");
        var created = await sut.CreateAsync(user.Id, ValidInput(tags: "one, two"));

        var updated = await sut.UpdateAsync(user.Id, created.Value!.Id, ValidInput(tags: "three"));

        Assert.True(updated.Succeeded);
        Assert.Equal(new[] { "three" }, updated.Value!.Tags);
    }

    [Fact]
    public async Task Search_FindsByTitleContentCategoryAndTag()
    {
        var (sut, db) = CreateSut();
        using var _ = db;
        var user = db.AddUser("u1");
        var cat = db.AddCategory(user.Id, "Scripture");
        await sut.CreateAsync(user.Id, ValidInput(cat.Id, "krishna") with { Title = "Gita study", Content = "verse 2.47" });
        await sut.CreateAsync(user.Id, ValidInput(tags: "dotnet") with { Title = "Programming", Content = "EF Core notes" });

        Assert.Equal(2, (await sut.SearchAsync(user.Id, new NoteQuery())).TotalCount);
        Assert.Equal(1, (await sut.SearchAsync(user.Id, new NoteQuery { Search = "gita" })).TotalCount);
        Assert.Equal(1, (await sut.SearchAsync(user.Id, new NoteQuery { Search = "verse" })).TotalCount);
        Assert.Equal(1, (await sut.SearchAsync(user.Id, new NoteQuery { Search = "scripture" })).TotalCount);
        Assert.Equal(1, (await sut.SearchAsync(user.Id, new NoteQuery { Search = "krishna" })).TotalCount);
    }

    [Fact]
    public async Task Search_FiltersByCategoryAndTag_AndPaginates()
    {
        var (sut, db) = CreateSut();
        using var _ = db;
        var user = db.AddUser("u1");
        var cat = db.AddCategory(user.Id, "Work");
        for (var i = 1; i <= 25; i++)
            await sut.CreateAsync(user.Id, ValidInput(cat.Id, i % 2 == 0 ? "even" : "odd") with { Title = $"Note {i:00}" });

        var page1 = await sut.SearchAsync(user.Id, new NoteQuery { Page = 1, PageSize = 10 });
        var page3 = await sut.SearchAsync(user.Id, new NoteQuery { Page = 3, PageSize = 10 });
        var byTag = await sut.SearchAsync(user.Id, new NoteQuery { TagId = db.Context.Tags.Single(t => t.Name == "even").Id });
        var byCategory = await sut.SearchAsync(user.Id, new NoteQuery { CategoryId = cat.Id });
        var byTitle = await sut.SearchAsync(user.Id, new NoteQuery { Sort = "title" });

        Assert.Equal(25, page1.TotalCount);
        Assert.Equal(3, page1.TotalPages);
        Assert.Equal(10, page1.Items.Count);
        Assert.Equal(5, page3.Items.Count);
        Assert.Equal(12, byTag.TotalCount);
        Assert.Equal(25, byCategory.TotalCount);
        Assert.Equal("Note 01", byTitle.Items[0].Title);
    }

    [Fact]
    public async Task Search_NeverReturnsOtherUsersNotes()
    {
        var (sut, db) = CreateSut();
        using var _ = db;
        var a = db.AddUser("a");
        var b = db.AddUser("b");
        await sut.CreateAsync(a.Id, ValidInput() with { Title = "A's secret note" });

        var result = await sut.SearchAsync(b.Id, new NoteQuery { Search = "secret" });

        Assert.Equal(0, result.TotalCount);
    }

    [Fact]
    public async Task Search_PinnedFirst_AndArchivedHiddenUnlessRequested()
    {
        var (sut, db) = CreateSut();
        using var _ = db;
        var user = db.AddUser("u1");
        await sut.CreateAsync(user.Id, ValidInput() with { Title = "Plain" });
        await sut.CreateAsync(user.Id, ValidInput() with { Title = "Pinned", IsPinned = true });
        await sut.CreateAsync(user.Id, ValidInput() with { Title = "Old", IsArchived = true });

        var byDefault = await sut.SearchAsync(user.Id, new NoteQuery { Sort = "title" });
        var withArchived = await sut.SearchAsync(user.Id, new NoteQuery { Sort = "title", IncludeArchived = true });

        Assert.Equal(new[] { "Pinned", "Plain" }, byDefault.Items.Select(i => i.Title));
        Assert.Equal(3, withArchived.TotalCount);
        Assert.Equal("Pinned", withArchived.Items[0].Title);
    }

    [Fact]
    public async Task Update_RejectsStaleEditor_ButAcceptsFreshOne()
    {
        var (sut, db) = CreateSut();
        using var _ = db;
        var user = db.AddUser("u1");
        var created = await sut.CreateAsync(user.Id, ValidInput());
        var loadedTicks = (await sut.GetDetailsAsync(user.Id, created.Value!.Id)).Value!.UpdatedDate.Ticks;

        await Task.Delay(20); // ensure a distinct UpdatedDate even on coarse clocks
        // Another tab saves first.
        await sut.UpdateAsync(user.Id, created.Value.Id, ValidInput() with { Title = "Tab B", ExpectedUpdatedTicks = loadedTicks });
        // Tab A still holds the old token.
        var stale = await sut.UpdateAsync(user.Id, created.Value.Id, ValidInput() with { Title = "Tab A", ExpectedUpdatedTicks = loadedTicks });
        var freshTicks = (await sut.GetDetailsAsync(user.Id, created.Value.Id)).Value!.UpdatedDate.Ticks;
        var fresh = await sut.UpdateAsync(user.Id, created.Value.Id, ValidInput() with { Title = "Tab A retry", ExpectedUpdatedTicks = freshTicks });

        Assert.False(stale.Succeeded);
        Assert.Contains(stale.Errors, e => e.Contains("changed elsewhere"));
        Assert.True(fresh.Succeeded);
        Assert.Equal("Tab A retry", fresh.Value!.Title);
    }

    [Fact]
    public async Task Notes_WriteAuditEntries_WithoutNoteContent()
    {
        using var db = new TestDb();
        var user = db.AddUser("u1");
        var audit = new AuditService(db.Context, new StubRequest("10.0.0.5"), NullLogger<AuditService>.Instance);
        var sut = new NoteService(new NoteRepository(db.Context), new TagRepository(db.Context), audit);

        var note = await sut.CreateAsync(user.Id, ValidInput() with { Content = "TOP-SECRET-BODY" });
        await sut.DeleteAsync(user.Id, note.Value!.Id);

        var entries = await audit.ListAsync(1, 50);
        Assert.Equal(new[] { "Note.Deleted", "Note.Created" }, entries.Items.Select(e => e.Action));
        Assert.All(entries.Items, e => Assert.Equal("10.0.0.5", e.IpAddress));
        Assert.DoesNotContain(entries.Items, e => (e.Detail ?? "").Contains("TOP-SECRET"));
    }

    [Fact]
    public async Task PurgeDeletedBefore_RemovesOnlyOldTrash()
    {
        var (sut, db) = CreateSut();
        using var _ = db;
        var user = db.AddUser("u1");
        var repo = new NoteRepository(db.Context);
        var oldNote = await sut.CreateAsync(user.Id, ValidInput() with { Title = "old" });
        var recent = await sut.CreateAsync(user.Id, ValidInput() with { Title = "recent" });
        var live = await sut.CreateAsync(user.Id, ValidInput() with { Title = "live" });
        await sut.DeleteAsync(user.Id, oldNote.Value!.Id);
        await sut.DeleteAsync(user.Id, recent.Value!.Id);
        db.Context.Notes.IgnoreQueryFilters().Single(n => n.Id == oldNote.Value.Id).DeletedDate = DateTime.UtcNow.AddDays(-40);
        db.Context.SaveChanges();

        var removed = await repo.PurgeDeletedBeforeAsync(DateTime.UtcNow.AddDays(-30));

        Assert.Equal(1, removed);
        var remaining = db.Context.Notes.IgnoreQueryFilters().Select(n => n.Title).ToList();
        Assert.Equal(2, remaining.Count);
        Assert.DoesNotContain("old", remaining);
        Assert.NotNull(live.Value);
    }

    [Fact]
    public async Task Search_ReturnsSnippet_AndTagIdsAlignedWithTagNames()
    {
        var (sut, db) = CreateSut();
        using var _ = db;
        var user = db.AddUser("u1");
        var longContent = new string('x', 300);
        await sut.CreateAsync(user.Id, ValidInput(tags: "zeta, alpha") with { Content = longContent });

        var item = (await sut.SearchAsync(user.Id, new NoteQuery())).Items.Single();

        Assert.Equal(161, item.Snippet.Length); // 160 chars + ellipsis
        Assert.Equal(new[] { "alpha", "zeta" }, item.Tags);
        Assert.Equal(item.Tags.Count, item.TagIds!.Count);
        Assert.Equal(db.Context.Tags.Single(t => t.Name == "alpha").Id, item.TagIds[0]);
        Assert.Equal(db.Context.Tags.Single(t => t.Name == "zeta").Id, item.TagIds[1]);
    }

    [Fact]
    public async Task Trash_ExposesDeletedDate()
    {
        var (sut, db) = CreateSut();
        using var _ = db;
        var user = db.AddUser("u1");
        var note = await sut.CreateAsync(user.Id, ValidInput());
        await sut.DeleteAsync(user.Id, note.Value!.Id);

        var trashed = (await sut.GetTrashAsync(user.Id)).Single();

        Assert.NotNull(trashed.DeletedDate);
    }

    [Fact]
    public async Task Trash_ListsOnlyOwnDeletedNotes_AndRestoreBringsNoteBack()
    {
        var (sut, db) = CreateSut();
        using var _ = db;
        var a = db.AddUser("a");
        var b = db.AddUser("b");
        var mine = await sut.CreateAsync(a.Id, ValidInput());
        var theirs = await sut.CreateAsync(b.Id, ValidInput());
        await sut.DeleteAsync(a.Id, mine.Value!.Id);
        await sut.DeleteAsync(b.Id, theirs.Value!.Id);

        var trash = await sut.GetTrashAsync(a.Id);
        var restored = await sut.RestoreAsync(a.Id, mine.Value.Id);

        Assert.Single(trash);
        Assert.True(restored.Succeeded);
        Assert.True((await sut.GetDetailsAsync(a.Id, mine.Value.Id)).Succeeded);
        Assert.Empty(await sut.GetTrashAsync(a.Id));
    }

    [Fact]
    public async Task Restore_AndPurge_FailForStrangerOrNonDeletedNote()
    {
        var (sut, db) = CreateSut();
        using var _ = db;
        var owner = db.AddUser("owner");
        var stranger = db.AddUser("stranger");
        var note = await sut.CreateAsync(owner.Id, ValidInput());

        Assert.False((await sut.RestoreAsync(owner.Id, note.Value!.Id)).Succeeded);          // not in trash
        await sut.DeleteAsync(owner.Id, note.Value.Id);
        Assert.False((await sut.RestoreAsync(stranger.Id, note.Value.Id)).Succeeded);        // IDOR
        Assert.False((await sut.PermanentlyDeleteAsync(stranger.Id, note.Value.Id)).Succeeded);
        Assert.Single(await sut.GetTrashAsync(owner.Id));
    }

    [Fact]
    public async Task PermanentlyDelete_RemovesNoteFromDatabase()
    {
        var (sut, db) = CreateSut();
        using var _ = db;
        var user = db.AddUser("u1");
        var note = await sut.CreateAsync(user.Id, ValidInput());
        await sut.DeleteAsync(user.Id, note.Value!.Id);

        var result = await sut.PermanentlyDeleteAsync(user.Id, note.Value.Id);

        Assert.True(result.Succeeded);
        Assert.Empty(db.Context.Notes.IgnoreQueryFilters().Where(n => n.Id == note.Value.Id));
    }

    [Fact]
    public async Task Duplicate_CopiesContentAndTags_ForOwnerOnly()
    {
        var (sut, db) = CreateSut();
        using var _ = db;
        var owner = db.AddUser("owner");
        var stranger = db.AddUser("stranger");
        var cat = db.AddCategory(owner.Id, "Work");
        var note = await sut.CreateAsync(owner.Id, ValidInput(cat.Id, "alpha, beta") with { IsPinned = true });

        var copy = await sut.DuplicateAsync(owner.Id, note.Value!.Id);
        var denied = await sut.DuplicateAsync(stranger.Id, note.Value.Id);

        Assert.True(copy.Succeeded);
        Assert.NotEqual(note.Value.Id, copy.Value!.Id);
        Assert.EndsWith("(Copy)", copy.Value.Title);
        Assert.Equal(new[] { "alpha", "beta" }, copy.Value.Tags);
        Assert.Equal(cat.Id, copy.Value.CategoryId);
        Assert.False(copy.Value.IsPinned);
        Assert.False(denied.Succeeded);
    }
}

public class CategoryServiceTests
{
    [Fact]
    public async Task DuplicateCategoryName_IsRejected()
    {
        using var db = new TestDb();
        var user = db.AddUser("u1");
        var sut = new CategoryService(new CategoryRepository(db.Context));

        await sut.CreateAsync(user.Id, new CategoryInput { Name = "Work" });
        var duplicate = await sut.CreateAsync(user.Id, new CategoryInput { Name = " Work " });

        Assert.False(duplicate.Succeeded);
    }

    [Fact]
    public async Task UserCannotEditAnotherUsersCategory()
    {
        using var db = new TestDb();
        var owner = db.AddUser("owner");
        var other = db.AddUser("other");
        var sut = new CategoryService(new CategoryRepository(db.Context));
        var created = await sut.CreateAsync(owner.Id, new CategoryInput { Name = "Mine" });

        var result = await sut.UpdateAsync(other.Id, created.Value!.Id, new CategoryInput { Name = "Hijacked" });

        Assert.False(result.Succeeded);
    }

    [Fact]
    public async Task DeletingCategory_KeepsNotesButUnassignsThem()
    {
        using var db = new TestDb();
        var user = db.AddUser("u1");
        var categories = new CategoryService(new CategoryRepository(db.Context));
        var notes = new NoteService(new NoteRepository(db.Context), new TagRepository(db.Context));
        var cat = await categories.CreateAsync(user.Id, new CategoryInput { Name = "Temp" });
        var note = await notes.CreateAsync(user.Id, new NoteInput { Title = "N", Content = "c", CategoryId = cat.Value!.Id });

        await categories.DeleteAsync(user.Id, cat.Value.Id);

        var after = await notes.GetDetailsAsync(user.Id, note.Value!.Id);
        Assert.True(after.Succeeded);
        Assert.Null(after.Value!.CategoryId);
    }
}

public class TagServiceTests
{
    [Fact]
    public async Task SameTagName_CreatesSeparateTagPerUser()
    {
        using var db = new TestDb();
        var a = db.AddUser("a", "alice");
        var b = db.AddUser("b", "bob");
        var notes = new NoteService(new NoteRepository(db.Context), new TagRepository(db.Context));

        await notes.CreateAsync(a.Id, new NoteInput { Title = "A", Content = "c", TagsInput = "shared" });
        await notes.CreateAsync(b.Id, new NoteInput { Title = "B", Content = "c", TagsInput = "shared" });

        var tags = db.Context.Tags.ToList();
        Assert.Equal(2, tags.Count);
        Assert.Equal(2, tags.Select(t => t.UserId).Distinct().Count());
    }

    [Fact]
    public async Task UserCannotDeleteAnotherUsersTag_AndTheirNotesKeepTheTag()
    {
        using var db = new TestDb();
        var owner = db.AddUser("owner", "owner");
        var attacker = db.AddUser("attacker", "attacker");
        var notes = new NoteService(new NoteRepository(db.Context), new TagRepository(db.Context));
        var tags = new TagService(new TagRepository(db.Context));
        var note = await notes.CreateAsync(owner.Id, new NoteInput { Title = "N", Content = "c", TagsInput = "keep" });
        var tagId = db.Context.Tags.Single().Id;

        var result = await tags.DeleteAsync(attacker.Id, tagId);

        Assert.False(result.Succeeded);
        Assert.Equal(new[] { "keep" }, (await notes.GetDetailsAsync(owner.Id, note.Value!.Id)).Value!.Tags);
    }

    [Fact]
    public async Task OwnerCanDeleteOwnTag_AndItIsRemovedFromNotes()
    {
        using var db = new TestDb();
        var owner = db.AddUser("owner", "owner");
        var notes = new NoteService(new NoteRepository(db.Context), new TagRepository(db.Context));
        var tags = new TagService(new TagRepository(db.Context));
        var note = await notes.CreateAsync(owner.Id, new NoteInput { Title = "N", Content = "c", TagsInput = "gone" });
        var tagId = db.Context.Tags.Single().Id;

        var result = await tags.DeleteAsync(owner.Id, tagId);

        Assert.True(result.Succeeded);
        Assert.Empty((await notes.GetDetailsAsync(owner.Id, note.Value!.Id)).Value!.Tags);
    }

    [Fact]
    public async Task CreateTag_IsScopedToUser()
    {
        using var db = new TestDb();
        var a = db.AddUser("a", "alice");
        var b = db.AddUser("b", "bob");
        var tags = new TagService(new TagRepository(db.Context));

        var first = await tags.CreateAsync(a.Id, new TagInput { Name = "Idea" });
        var second = await tags.CreateAsync(b.Id, new TagInput { Name = "idea" });

        Assert.NotEqual(first.Value!.Id, second.Value!.Id);
        Assert.Single(await tags.ListAsync(a.Id));
    }
}

internal sealed class StubRequest : IRequestContext
{
    public StubRequest(string? ip) => IpAddress = ip;
    public string? IpAddress { get; }
}
