using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using CampusEvents.Data;
using CampusEvents.Models;
using CampusEvents.Security;
using System.Collections.Generic;
using CampusEvents.Services;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
var databaseProvider = builder.Configuration["DatabaseProvider"];
if (string.IsNullOrWhiteSpace(databaseProvider))
{
    if (builder.Environment.IsProduction())
    {
        throw new InvalidOperationException(
            "DatabaseProvider must be configured in Production.");
    }

    databaseProvider = "Sqlite";
}

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException(
        "Connection string 'DefaultConnection' not found.");

if (databaseProvider.Equals("Sqlite", StringComparison.OrdinalIgnoreCase))
{
    builder.Services.AddDbContext<ApplicationDbContext>(options =>
        options.UseSqlite(connectionString));
}
else if (databaseProvider.Equals("SqlServer", StringComparison.OrdinalIgnoreCase))
{
    builder.Services.AddDbContext<SqlServerApplicationDbContext>(options =>
        options.UseSqlServer(connectionString));
    builder.Services.AddScoped<ApplicationDbContext>(services =>
        services.GetRequiredService<SqlServerApplicationDbContext>());
}
else
{
    throw new InvalidOperationException(
        $"Unsupported DatabaseProvider '{databaseProvider}'. Use Sqlite or SqlServer.");
}
if (builder.Environment.IsProduction() &&
    !databaseProvider.Equals("SqlServer", StringComparison.OrdinalIgnoreCase))
{
    throw new InvalidOperationException(
        "Production requires DatabaseProvider=SqlServer.");
}
builder.Services.AddDatabaseDeveloperPageExceptionFilter();

builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
{
    options.User.RequireUniqueEmail = true;

    options.Password.RequiredLength = 8;
    options.Password.RequireDigit = true;
    options.Password.RequireLowercase = true;
    options.Password.RequireUppercase = true;
    options.Password.RequireNonAlphanumeric = false;

    options.SignIn.RequireConfirmedAccount = false;
})
.AddEntityFrameworkStores<ApplicationDbContext>()
.AddDefaultTokenProviders();

builder.Services.AddControllersWithViews();
builder.Services.AddRazorPages();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<RegistrationService>();
builder.Services.AddScoped<AdministratorBootstrapper>();
builder.Services.AddRateLimiter(options =>
{
    options.AddPolicy("account-forms", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 10,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));
});

var app = builder.Build();
using (var scope = app.Services.CreateScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    if (!app.Environment.IsProduction())
    {
        await dbContext.Database.MigrateAsync();
    }

    var roleManager = scope.ServiceProvider
        .GetRequiredService<RoleManager<IdentityRole>>();
    var userManager = scope.ServiceProvider
            .GetRequiredService<UserManager<ApplicationUser>>();

    if (!await roleManager.RoleExistsAsync(RoleNames.Organizer))
    {
        await roleManager.CreateAsync(
            new IdentityRole(RoleNames.Organizer));
    }

    if (!await roleManager.RoleExistsAsync(RoleNames.Administrator))
    {
        await roleManager.CreateAsync(
            new IdentityRole(RoleNames.Administrator));
    }

    if (app.Environment.IsDevelopment())
    {
        var user = await userManager.FindByEmailAsync("Ntest@test.com");
        if (user != null &&
            !await userManager.IsInRoleAsync(user, RoleNames.Organizer))
        {
            await userManager.AddToRoleAsync(user, RoleNames.Organizer);
        }
    }

    if (app.Environment.IsProduction())
    {
        var bootstrapEmail = app.Configuration["BootstrapAdministrator:Email"];
        var bootstrapPassword = app.Configuration["BootstrapAdministrator:Password"];
        var bootstrapDisplayName = app.Configuration["BootstrapAdministrator:DisplayName"];
        var bootstrapSettingsProvided = new[]
        {
            bootstrapEmail,
            bootstrapPassword,
            bootstrapDisplayName
        }.Any(value => !string.IsNullOrWhiteSpace(value));

        if (bootstrapSettingsProvided)
        {
            if (string.IsNullOrWhiteSpace(bootstrapEmail) ||
                string.IsNullOrWhiteSpace(bootstrapPassword) ||
                string.IsNullOrWhiteSpace(bootstrapDisplayName))
            {
                throw new InvalidOperationException(
                    "BootstrapAdministrator:Email, Password, and DisplayName must all be configured together.");
            }

            var bootstrapper = scope.ServiceProvider
                .GetRequiredService<AdministratorBootstrapper>();
            await bootstrapper.EnsureAdministratorAsync(
                bootstrapEmail,
                bootstrapPassword,
                bootstrapDisplayName);
        }
    }
}
// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseMigrationsEndPoint();
}
else
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.MapRazorPages()
   .WithStaticAssets();

app.Run();

public partial class Program;