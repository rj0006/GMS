using System.Threading.RateLimiting;
using Dapper;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;
using Npgsql;
using Gms.Data;
using Gms.Infrastructure;
using Gms.Infrastructure.Auth;
using Gms.Infrastructure.Filters;
using Gms.Models.Dto;
using Gms.Services;

var builder = WebApplication.CreateBuilder(args);
var config = builder.Configuration;

// Local dev secrets (git-ignored, never published). Production uses environment variables.
if (builder.Environment.IsDevelopment())
    config.AddJsonFile("appsettings.Local.json", optional: true, reloadOnChange: true);

var authSettings = config.GetSection(AuthSettings.Section).Get<AuthSettings>() ?? new AuthSettings();
if (authSettings.JwtSigningKey.Length < 32)
    throw new InvalidOperationException(
        "Auth:JwtSigningKey is missing or shorter than 32 characters. Set it in appsettings.Local.json (dev) or the Auth__JwtSigningKey environment variable (prod).");
builder.Services.Configure<AuthSettings>(config.GetSection(AuthSettings.Section));
builder.Services.AddSingleton(config.GetSection(AppSettings.Section).Get<AppSettings>() ?? new AppSettings());

var connectionString = config.GetConnectionString("Default")
    ?? throw new InvalidOperationException(
        "ConnectionStrings:Default is missing. Set it in appsettings.Local.json (dev) or the ConnectionStrings__Default environment variable (prod). It must use the gms_app role.");

// ---- data ----
DapperConfig.Configure();
var appDataSource = NpgsqlDataSource.Create(connectionString);
builder.Services.AddSingleton(appDataSource);
builder.Services.Configure<SmtpSettings>(config.GetSection(SmtpSettings.Section));
builder.Services.AddHostedService<ReminderWorker>();
builder.Services.AddScoped<IDbSession, DbSession>();
builder.Services.AddScoped<IClientDbSession, ClientDbSession>();
builder.Services.AddScoped<ICurrentClient, CurrentClient>();
builder.Services.AddScoped<ClientAuthRepository>();
builder.Services.AddScoped<ClientRepository>();
builder.Services.AddScoped<ClientGymRepository>();
builder.Services.AddScoped<ClientTrackingRepository>();
builder.Services.AddScoped<ClientMealRepository>();
builder.Services.AddScoped<ClientSummaryRepository>();
builder.Services.AddScoped<ExerciseRepository>();
builder.Services.AddScoped<FoodRepository>();
builder.Services.AddScoped<DietPlanRepository>();
builder.Services.AddScoped<ClientDietPlanRepository>();
builder.Services.AddScoped<WorkoutPlanRepository>();
builder.Services.AddScoped<ClientWorkoutRepository>();
builder.Services.AddScoped<ClientWorkoutLogRepository>();
builder.Services.AddScoped<MemberProgressRepository>();
builder.Services.AddScoped<AuthRepository>();
builder.Services.AddScoped<LookupRepository>();
builder.Services.AddScoped<ErrorLogRepository>();
builder.Services.AddScoped<UserRepository>();
builder.Services.AddScoped<RoleRepository>();
builder.Services.AddScoped<PermissionRepository>();
builder.Services.AddScoped<PlanRepository>();
builder.Services.AddScoped<MemberRepository>();
builder.Services.AddScoped<PaymentRepository>();
builder.Services.AddScoped<AttendanceRepository>();
builder.Services.AddScoped<DashboardRepository>();
builder.Services.AddScoped<CompanyRepository>();
builder.Services.AddScoped<StaffRepository>();
builder.Services.AddScoped<EquipmentRepository>();
builder.Services.AddScoped<LeadRepository>();
builder.Services.AddScoped<StaffAttendanceRepository>();
builder.Services.AddSingleton<FileStorageService>();

// ---- services ----
builder.Services.AddHttpContextAccessor();
builder.Services.AddMemoryCache();
builder.Services.AddScoped<ICurrentUser, CurrentUser>();
builder.Services.AddScoped<PermissionService>();
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<UserService>();
builder.Services.AddScoped<RoleService>();
builder.Services.AddScoped<ShellService>();
builder.Services.AddScoped<PlanService>();
builder.Services.AddScoped<MemberService>();
builder.Services.AddScoped<AttendanceService>();
builder.Services.AddScoped<StaffService>();
builder.Services.AddScoped<EquipmentService>();
builder.Services.AddScoped<LeadService>();
builder.Services.AddScoped<WorkoutPlanService>();
builder.Services.AddScoped<ClientWorkoutPlanService>();
builder.Services.AddScoped<DietPlanService>();
builder.Services.AddScoped<ClientDietPlanService>();
builder.Services.AddScoped<ClientTargetsService>();
builder.Services.AddScoped<StaffAttendanceService>();
builder.Services.AddSingleton<JwtTokenService>();
builder.Services.AddSingleton<MailSender>();
builder.Services.AddScoped<ClientAuthService>();

// ---- hosting behind Nginx ----
builder.Services.Configure<ForwardedHeadersOptions>(o =>
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto);

// Keys persisted outside the app folder in production, so restarts do not log everyone out.
var keysPath = config["DataProtection:KeysPath"] ?? "App_Data/keys";
builder.Services.AddDataProtection()
    .SetApplicationName("Gms")
    .PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(builder.Environment.ContentRootPath, keysPath)));

// ---- authentication: cookie for the browser, JWT for API/mobile, same claims ----
const string SmartScheme = "CookieOrJwt";
builder.Services.AddScoped<AppCookieEvents>();
builder.Services
    .AddAuthentication(o =>
    {
        o.DefaultScheme = SmartScheme;
        o.DefaultChallengeScheme = SmartScheme;
    })
    .AddPolicyScheme(SmartScheme, "Cookie or JWT", o =>
        o.ForwardDefaultSelector = ctx =>
            ctx.Request.Headers.Authorization.ToString().StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
                ? JwtBearerDefaults.AuthenticationScheme
                : CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(o =>
    {
        o.Cookie.Name = ApiAntiforgeryFilter.AuthCookieName;
        o.Cookie.HttpOnly = true;
        o.Cookie.SameSite = SameSiteMode.Lax;
        o.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
            ? CookieSecurePolicy.SameAsRequest
            : CookieSecurePolicy.Always;
        o.LoginPath = "/login";
        o.AccessDeniedPath = "/Account/AccessDenied";
        o.ExpireTimeSpan = TimeSpan.FromHours(authSettings.SessionHours);
        o.SlidingExpiration = true;
        o.EventsType = typeof(AppCookieEvents);
    })
    .AddJwtBearer(o =>
    {
        o.MapInboundClaims = false;
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidIssuer = authSettings.JwtIssuer,
            ValidAudience = authSettings.JwtAudience,
            IssuerSigningKey = JwtTokenService.CreateKey(authSettings.JwtSigningKey),
            ValidateIssuerSigningKey = true,
            ClockSkew = TimeSpan.FromSeconds(30),
            NameClaimType = AppClaims.DisplayName,
            RoleClaimType = AppClaims.Role
        };
        o.Events = new JwtBearerEvents
        {
            OnChallenge = ctx =>
            {
                ctx.HandleResponse();
                return AppCookieEvents.WriteJson(ctx.Response, StatusCodes.Status401Unauthorized, "Please sign in again.");
            },
            OnForbidden = ctx =>
                AppCookieEvents.WriteJson(ctx.Response, StatusCodes.Status403Forbidden, "You do not have permission for this action.")
        };
    });

// Everything requires a signed-in user unless marked [AllowAnonymous].
builder.Services.AddAuthorizationBuilder()
    .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser()
        .RequireAssertion(ctx => !ctx.User.HasClaim(AppClaims.Actor, AppClaims.ActorClient)).Build())
    .AddPolicy(AppClaims.ClientPolicy, p => p.RequireAuthenticatedUser().RequireClaim(AppClaims.Actor, AppClaims.ActorClient));

builder.Services.AddAntiforgery(o => o.HeaderName = "X-CSRF-TOKEN");

// Per-IP limits on login and registration, on top of the per-account lockout.
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.OnRejected = (ctx, _) => new ValueTask(AppCookieEvents.WriteJson(ctx.HttpContext.Response,
        StatusCodes.Status429TooManyRequests, "Too many attempts. Please wait a minute and try again."));
    o.AddPolicy("login", ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 20, Window = TimeSpan.FromMinutes(1) }));
    o.AddPolicy("clientauth", ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 20, Window = TimeSpan.FromMinutes(1) }));
    o.AddPolicy("signup", ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 5, Window = TimeSpan.FromHours(1) }));
});

builder.Services
    .AddControllersWithViews(o =>
    {
        o.Filters.Add<GlobalExceptionFilter>();
        o.Filters.Add<ApiAntiforgeryFilter>();
    })
    .ConfigureApiBehaviorOptions(o =>
        o.InvalidModelStateResponseFactory = ctx =>
        {
            var errors = ctx.ModelState.Values.SelectMany(v => v.Errors)
                .Select(e => string.IsNullOrEmpty(e.ErrorMessage) ? "Invalid value." : e.ErrorMessage)
                .Distinct();
            return new BadRequestObjectResult(ApiResponse.Fail(string.Join(" ", errors)));
        });

var app = builder.Build();

await CheckDatabaseRoleAsync(app, () => appDataSource.OpenConnectionAsync(), "gms_app");

// ---- pipeline ----
app.UseForwardedHeaders();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/health", () => Results.Text("ok")).AllowAnonymous();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();

// The connection may not bypass RLS: refuse to start as a superuser, a BYPASSRLS role or a table owner.
static async Task CheckDatabaseRoleAsync(WebApplication app, Func<ValueTask<NpgsqlConnection>> open, string expectedRole)
{
    try
    {
        await using var cn = await open();
        var unsafeRole = await cn.ExecuteScalarAsync<bool>(
            """
            SELECT r.rolsuper OR r.rolbypassrls
                   OR EXISTS (SELECT 1 FROM pg_tables t WHERE t.schemaname = 'public' AND t.tableowner = current_user)
            FROM pg_roles r WHERE r.rolname = current_user
            """);
        if (unsafeRole)
            throw new InvalidOperationException(
                "The database connection uses a superuser, BYPASSRLS or table-owner role, which skips Row-Level " +
                $"Security. Connect as {expectedRole}.");
    }
    catch (NpgsqlException ex)
    {
        app.Logger.LogWarning(ex, "Could not verify the {Role} database role at startup (database unreachable?).", expectedRole);
    }
}
