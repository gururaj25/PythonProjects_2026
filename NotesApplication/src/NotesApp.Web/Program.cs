using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using NotesApp.Application.Abstractions;
using NotesApp.Application.Admin;
using NotesApp.Application.Categories;
using NotesApp.Application.Notes;
using NotesApp.Application.Tags;
using NotesApp.Domain.Entities;
using NotesApp.Infrastructure.Admin;
using NotesApp.Infrastructure.Identity;
using NotesApp.Infrastructure.Persistence;
using NotesApp.Web.Middleware;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.HttpOverrides;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorPages(options =>
{
    options.Conventions.AuthorizeFolder("/");
    options.Conventions.AllowAnonymousToPage("/Account/Login");
    options.Conventions.AllowAnonymousToPage("/Account/Register");
    options.Conventions.AllowAnonymousToPage("/Account/AccessDenied");
    options.Conventions.AuthorizeFolder("/Admin", "Admin");
});

// ---- Database (SQL Server primary; MySQL/MariaDB via configuration) ----
var useMySql = builder.Configuration.GetValue<bool>("Database:UseMySql");
var connectionString = useMySql
    ? builder.Configuration.GetConnectionString("MySqlConnection")
    : builder.Configuration.GetConnectionString("DefaultConnection");
if (string.IsNullOrWhiteSpace(connectionString))
    throw new InvalidOperationException("Connection string not found. Set ConnectionStrings:DefaultConnection (or MySqlConnection when Database:UseMySql=true).");

builder.Services.AddDbContext<ApplicationDbContext>(options =>
{
    if (useMySql)
        options.UseMySql(connectionString, ServerVersion.AutoDetect(connectionString));
    else
        options.UseSqlServer(connectionString);
});

// ---- Identity: secure defaults, no custom password hashing ----
builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
{
    options.Password.RequiredLength = 8;
    options.Password.RequireDigit = true;
    options.Password.RequireLowercase = true;
    options.Password.RequireUppercase = true;
    options.Password.RequireNonAlphanumeric = true;
    options.Lockout.AllowedForNewUsers = true;
    options.Lockout.MaxFailedAccessAttempts = 5;
    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
    options.User.RequireUniqueEmail = true;
    options.SignIn.RequireConfirmedEmail = false; // verification architecture ready; enable later
})
.AddEntityFrameworkStores<ApplicationDbContext>()
.AddDefaultTokenProviders();

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.LogoutPath = "/Account/Logout";
    options.AccessDeniedPath = "/Account/AccessDenied";
    options.ExpireTimeSpan = TimeSpan.FromHours(8);
    options.SlidingExpiration = true;
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.SecurePolicy = builder.Environment.IsProduction()
        ? CookieSecurePolicy.Always
        : CookieSecurePolicy.SameAsRequest;
});

builder.Services.AddAuthorizationBuilder()
    .AddPolicy("Admin", policy => policy.RequireRole("Administrator"));

// ---- Layered DI: Web -> Application services -> Infrastructure repositories ----
builder.Services.AddScoped<INoteRepository, NoteRepository>();
builder.Services.AddScoped<ICategoryRepository, CategoryRepository>();
builder.Services.AddScoped<ITagRepository, TagRepository>();
builder.Services.AddScoped<IAdminRepository, AdminRepository>();

builder.Services.AddScoped<INoteService, NoteService>();
builder.Services.AddScoped<ICategoryService, CategoryService>();
builder.Services.AddScoped<ITagService, TagService>();
builder.Services.AddScoped<IAdminService, AdminService>();
builder.Services.AddScoped<IIdentityUserAdminPort, IdentityUserAdminPort>();
builder.Services.AddSingleton<IMarkdownService, MarkdownService>();

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<IRequestContext, HttpRequestContext>();
builder.Services.AddScoped<IAuditService, AuditService>();

if (!builder.Environment.IsEnvironment("Testing"))
    builder.Services.AddHostedService<TrashPurgeService>();

// ---- Rate limiting for anonymous auth endpoints (in addition to account lockout) ----
var authPermitLimit = builder.Configuration.GetValue<int?>("RateLimiting:AuthPermitLimit")
    ?? (builder.Environment.IsEnvironment("Testing") ? 10_000 : 20);
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("auth", httpContext => RateLimitPartition.GetFixedWindowLimiter(
        httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = authPermitLimit,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0
        }));
});

// Behind IIS/nginx/a load balancer the client IP arrives in X-Forwarded-For. Enable ONLY when the app is
// reachable exclusively through your proxy (see docs/DEPLOYMENT.md) — otherwise clients could spoof it.
if (builder.Configuration.GetValue<bool>("ForwardedHeaders:Enabled"))
{
    builder.Services.Configure<ForwardedHeadersOptions>(options =>
    {
        options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        options.KnownNetworks.Clear();
        options.KnownProxies.Clear();
    });
}

builder.Services.AddHealthChecks().AddDbContextCheck<ApplicationDbContext>("database");

builder.Services.AddDatabaseDeveloperPageExceptionFilter();

var app = builder.Build();

if (builder.Configuration.GetValue<bool>("ForwardedHeaders:Enabled"))
    app.UseForwardedHeaders();

app.UseMiddleware<SecurityHeadersMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.UseDeveloperExceptionPage();
    app.UseMigrationsEndPoint();
}
else
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

app.UseStatusCodePagesWithReExecute("/StatusCode", "?code={0}");
app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapRazorPages();
app.MapHealthChecks("/health").AllowAnonymous(); // liveness + DB connectivity; returns status text only

// ---- Migrations + seed (never manual table creation) ----
using (var scope = app.Services.CreateScope())
{
    var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("Startup");
    var config = scope.ServiceProvider.GetRequiredService<IConfiguration>();
    try
    {
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        if (app.Environment.IsEnvironment("Testing"))
        {
            // Test harness swaps in SQLite: applied migrations are SQL Server DDL,
            // so create the schema from the model instead.
            await db.Database.EnsureCreatedAsync();
        }
        else
        {
            await db.Database.MigrateAsync();
        }
        await DbSeeder.SeedAsync(scope.ServiceProvider, config, logger, app.Environment.IsDevelopment());
    }
    catch (Exception ex)
    {
        logger.LogError(ex, "Database initialization failed.");
        throw;
    }
}

app.Run();

// Exposed for WebApplicationFactory integration tests.
public partial class Program;
