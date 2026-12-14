using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using NotesApp.Domain.Entities;
using NotesApp.Infrastructure.Persistence;

namespace NotesApp.UnitTests;

/// <summary>SQLite in-memory database, one per test — fast and SQL-faithful.</summary>
public sealed class TestDb : IDisposable
{
    private readonly SqliteConnection _connection;

    public ApplicationDbContext Context { get; }

    public TestDb()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(_connection)
            .Options;
        Context = new ApplicationDbContext(options);
        Context.Database.EnsureCreated();
    }

    public ApplicationUser AddUser(string id, string name = "user")
    {
        var user = new ApplicationUser { Id = id, UserName = name, Email = $"{name}@test.local", DisplayName = name };
        Context.Users.Add(user);
        Context.SaveChanges();
        return user;
    }

    public Category AddCategory(string userId, string name)
    {
        var category = new Category { UserId = userId, Name = name };
        Context.Categories.Add(category);
        Context.SaveChanges();
        return category;
    }

    public void Dispose()
    {
        Context.Dispose();
        _connection.Dispose();
    }
}
