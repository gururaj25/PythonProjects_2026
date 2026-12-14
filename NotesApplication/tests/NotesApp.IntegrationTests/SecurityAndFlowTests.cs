using Microsoft.AspNetCore.Mvc.Testing;
using System.Net;
using System.Text.RegularExpressions;
using Xunit;

namespace NotesApp.IntegrationTests;

/// <summary>
/// End-to-end tests over the real HTTP pipeline: authentication,
/// authorization, note lifecycle, and the cross-user access (IDOR) defenses.
/// </summary>
public class SecurityAndFlowTests : IClassFixture<NotesAppFactory>, IAsyncLifetime
{
    private readonly NotesAppFactory _factory;

    public SecurityAndFlowTests(NotesAppFactory factory) => _factory = factory;

    public async Task InitializeAsync() => await _factory.InitializeAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    private HttpClient CreateClient() => _factory.CreateClient(new WebApplicationFactoryClientOptions
    {
        AllowAutoRedirect = true,
        HandleCookies = true,
        MaxAutomaticRedirections = 10
    });

    // ---- antiforgery-aware form helpers ----

    private static async Task<FormContext> GetFormAsync(HttpClient client, string url)
    {
        var response = await client.GetAsync(url);
        var html = await response.Content.ReadAsStringAsync();
        var token = Regex.Match(html,
            "<input[^>]*name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"",
            RegexOptions.IgnoreCase).Groups[1].Value;
        Assert.False(string.IsNullOrEmpty(token), $"Antiforgery token missing on {url}");

        var cookie = "";
        if (response.Headers.TryGetValues("Set-Cookie", out var setCookies))
        {
            var match = setCookies.FirstOrDefault(c => c.StartsWith(".AspNetCore.AntiForgery", StringComparison.OrdinalIgnoreCase));
            if (match != null) cookie = match.Split(';')[0];
        }

        if (string.IsNullOrEmpty(cookie) && client.DefaultRequestHeaders.TryGetValues("Cookie", out var existingCookies))
        {
            var match = existingCookies.SelectMany(c => c.Split(';')).Select(c => c.Trim())
                .FirstOrDefault(c => c.StartsWith(".AspNetCore.AntiForgery", StringComparison.OrdinalIgnoreCase));
            if (match != null) cookie = match;
        }

        return new FormContext(token, cookie);
    }

    private static FormUrlEncodedContent Form(params (string Key, string Value)[] fields)
        => new(fields.Select(f => new KeyValuePair<string, string>(f.Key, f.Value)));

    private static async Task RegisterAsync(HttpClient client, string userName)
    {
        var form = await GetFormAsync(client, "/Account/Register");
        if (!string.IsNullOrEmpty(form.Cookie) && !client.DefaultRequestHeaders.Contains("Cookie"))
            client.DefaultRequestHeaders.Add("Cookie", form.Cookie);
        var content = Form(
            ("Input.UserName", userName),
            ("Input.Email", $"{userName}@test.local"),
            ("Input.DisplayName", userName),
            ("Input.Password", "Str0ng!Passw0rd"),
            ("Input.ConfirmPassword", "Str0ng!Passw0rd"),
            ("__RequestVerificationToken", form.Token));
        var response = await client.PostAsync("/Account/Register", content);
        response.EnsureSuccessStatusCode();
    }

    private static async Task LoginAsync(HttpClient client, string userName, string password)
    {
        var form = await GetFormAsync(client, "/Account/Login");
        if (!string.IsNullOrEmpty(form.Cookie) && !client.DefaultRequestHeaders.Contains("Cookie"))
            client.DefaultRequestHeaders.Add("Cookie", form.Cookie);
        var content = Form(
            ("Input.UserName", userName),
            ("Input.Password", password),
            ("Input.RememberMe", "false"),
            ("returnUrl", ""),
            ("__RequestVerificationToken", form.Token));
        var response = await client.PostAsync("/Account/Login", content);
        response.EnsureSuccessStatusCode();
        Assert.Contains("/Dashboard", response.RequestMessage!.RequestUri!.AbsolutePath, StringComparison.OrdinalIgnoreCase);
    }

    private static async Task<string> CreateNoteAsync(HttpClient client, string title)
    {
        var form = await GetFormAsync(client, "/Notes/Create");
        var content = Form(
            ("Input.Title", title),
            ("Input.Content", "Integration test content about architecture."),
            ("Input.TagsInput", "test, integration"),
            ("Input.CategoryId", ""),
            ("Input.IsPinned", "false"),
            ("Input.IsArchived", "false"),
            ("__RequestVerificationToken", form.Token));
        var response = await client.PostAsync("/Notes/Create?action=save", content);
        response.EnsureSuccessStatusCode();
        var match = Regex.Match(response.RequestMessage!.RequestUri!.AbsolutePath, @"/Notes/Details/(\d+)");
        Assert.True(match.Success, "Expected redirect to the note details page.");
        return match.Groups[1].Value;
    }

    private record FormContext(string Token, string Cookie);

    // ---- tests ----

    [Fact]
    public async Task AnonymousUser_IsRedirectedToLogin()
    {
        using var client = CreateClient();
        var response = await client.GetAsync("/Notes");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("/Account/Login", response.RequestMessage!.RequestUri!.AbsolutePath, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Register_Then_CreateReadUpdateDelete_Note()
    {
        var name = $"user-{Guid.NewGuid():N}"[..20];
        using var client = CreateClient();
        await RegisterAsync(client, name);

        var id = await CreateNoteAsync(client, "My first note");

        var details = await client.GetStringAsync($"/Notes/Details/{id}");
        Assert.Contains("My first note", details);
        Assert.Contains("test", details); // tag rendered

        // Edit
        var form = await GetFormAsync(client, $"/Notes/Edit/{id}");
        var content = Form(
            ("Input.Title", "Renamed note"),
            ("Input.Content", "Updated content"),
            ("Input.TagsInput", "edited"),
            ("Input.CategoryId", ""),
            ("Input.IsPinned", "true"),
            ("Input.IsArchived", "false"),
            ("__RequestVerificationToken", form.Token));
        var editResponse = await client.PostAsync($"/Notes/Edit/{id}?action=save", content);
        editResponse.EnsureSuccessStatusCode();
        var afterEdit = await client.GetStringAsync($"/Notes/Details/{id}");
        Assert.Contains("Renamed note", afterEdit);

        // Search finds it
        var list = await client.GetStringAsync("/Notes?search=renamed");
        Assert.Contains("Renamed note", list);

        // Delete (confirmation page -> POST)
        var deleteForm = await GetFormAsync(client, $"/Notes/Delete/{id}");
        var deleteContent = Form(("__RequestVerificationToken", deleteForm.Token));
        var deleteResponse = await client.PostAsync($"/Notes/Delete/{id}", deleteContent);
        deleteResponse.EnsureSuccessStatusCode();
        var gone = await client.GetAsync($"/Notes/Details/{id}");
        Assert.Equal(HttpStatusCode.NotFound, gone.StatusCode);
    }

    [Fact]
    public async Task User_CannotAccess_AnotherUsersNote()
    {
        var ownerName = $"owner-{Guid.NewGuid():N}"[..20];
        var strangerName = $"stranger-{Guid.NewGuid():N}"[..20];

        using var owner = CreateClient();
        await RegisterAsync(owner, ownerName);
        var noteId = await CreateNoteAsync(owner, "Owner's private note");

        using var stranger = CreateClient();
        await RegisterAsync(stranger, strangerName);

        // Read
        var read = await stranger.GetAsync($"/Notes/Details/{noteId}");
        Assert.Equal(HttpStatusCode.NotFound, read.StatusCode);

        // Edit page
        var edit = await stranger.GetAsync($"/Notes/Edit/{noteId}");
        Assert.Equal(HttpStatusCode.NotFound, edit.StatusCode);

        // Delete page
        var deletePage = await stranger.GetAsync($"/Notes/Delete/{noteId}");
        Assert.Equal(HttpStatusCode.NotFound, deletePage.StatusCode);

        // Delete POST (with valid antiforgery tokens, still rejected)
        var form = await GetFormAsync(stranger, "/Notes/Create");
        var content = Form(("__RequestVerificationToken", form.Token));
        var delete = await stranger.PostAsync($"/Notes/Delete/{noteId}", content);
        Assert.Equal(HttpStatusCode.NotFound, delete.StatusCode);

        // Owner's note is intact
        var ownerView = await owner.GetStringAsync($"/Notes/Details/{noteId}");
        Assert.Contains("Owner's private note", WebUtility.HtmlDecode(ownerView));

        // Stranger's list/search never shows it
        var list = await stranger.GetStringAsync("/Notes?search=private");
        Assert.DoesNotContain("Owner's private note", list);
    }

    [Fact]
    public async Task PostWithoutAntiforgeryToken_IsRejected()
    {
        var name = $"csrf-{Guid.NewGuid():N}"[..20];
        using var client = CreateClient();
        await RegisterAsync(client, name);

        // Authenticated session, but no antiforgery token -> 400 from the antiforgery filter.
        var content = Form(("Input.Title", "x"), ("Input.Content", "y"));
        var response = await client.PostAsync("/Notes/Create?action=save", content);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task AdminArea_RequiresAdministratorRole()
    {
        var userName = $"plain-{Guid.NewGuid():N}"[..20];
        using var user = CreateClient();
        await RegisterAsync(user, userName);

        // Plain user: challenged -> AccessDenied page
        var denied = await user.GetAsync("/Admin");
        Assert.Contains("Access denied", await denied.Content.ReadAsStringAsync());

        // Anonymous: redirected to login
        using var anon = CreateClient();
        var loginRedirect = await anon.GetAsync("/Admin");
        Assert.Contains("/Account/Login", loginRedirect.RequestMessage!.RequestUri!.AbsolutePath, StringComparison.OrdinalIgnoreCase);

        // Admin: full access
        using var admin = CreateClient();
        await LoginAsync(admin, NotesAppFactory.AdminUserName, NotesAppFactory.AdminPassword);
        var adminPage = await admin.GetStringAsync("/Admin");
        Assert.Contains("Admin Dashboard", adminPage);
        var usersPage = await admin.GetStringAsync("/Admin/Users");
        Assert.Contains(userName, usersPage);
    }

    [Fact]
    public async Task DeactivatedUser_CannotLogin()
    {
        var name = $"deact-{Guid.NewGuid():N}"[..20];
        using var client = CreateClient();
        await RegisterAsync(client, name);

        // Admin deactivates the user
        using var admin = CreateClient();
        await LoginAsync(admin, NotesAppFactory.AdminUserName, NotesAppFactory.AdminPassword);
        var users = await admin.GetStringAsync("/Admin/Users");
        var idMatch = Regex.Match(users, $"data-user=\"([^\"]+)\"[^>]*data-username=\"{name}\"");
        Assert.True(idMatch.Success, "User row with data attributes not found.");
        var userId = idMatch.Groups[1].Value;

        var form = await GetFormAsync(admin, "/Admin/Users");
        var content = Form(("userId", userId), ("__RequestVerificationToken", form.Token));
        var toggle = await admin.PostAsync("/Admin/Users?handler=ToggleActive", content);
        toggle.EnsureSuccessStatusCode();

        // User's old session is dead (security stamp bumped) and re-login is refused
        using var reLogin = CreateClient();
        var loginForm = await GetFormAsync(reLogin, "/Account/Login");
        var loginContent = Form(
            ("Input.UserName", name),
            ("Input.Password", "Str0ng!Passw0rd"),
            ("Input.RememberMe", "false"),
            ("returnUrl", ""),
            ("__RequestVerificationToken", loginForm.Token));
        var response = await reLogin.PostAsync("/Account/Login", loginContent);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("deactivated", body);
    }
}
