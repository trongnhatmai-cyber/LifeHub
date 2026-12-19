using LifeHub.DataAccessLayer;
using LifeHub.DataAccessLayer.MockData;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.HttpOverrides;
using System.Security.Claims;
using LifeHub.BusinessLogicLayer.Services;
using LifeHub.BusinessLogicLayer.FinanceManagement;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using LifeHub.BusinessLogicLayer;
using LifeHub.BusinessLogicLayer.AI;
using LifeHub.BusinessLogicLayer.HabitManagement;
using LifeHub.BusinessLogicLayer.KnowledgeManagement;
using LifeHub.BusinessLogicLayer.LifestyleManagement;
using LifeHub.BusinessLogicLayer.SystemManagement;

var builder = WebApplication.CreateBuilder(args);
const string GoogleExternalCookieScheme = "GoogleExternal";

// Add services to the container.
builder.Services.AddControllersWithViews();
builder.Services.AddDataProtection();
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromMinutes(10);
    options.Cookie.Name = "LifeHub.PendingGoogleSignup";
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
        ? CookieSecurePolicy.SameAsRequest
        : CookieSecurePolicy.Always;
    options.Cookie.SameSite = SameSiteMode.Lax;
});
builder.Services.AddRateLimiter(options =>
{
    options.AddPolicy("login", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 10,
            Window = TimeSpan.FromMinutes(5),
            QueueLimit = 0,
            AutoReplenishment = true
        }));
    // Hạn chế gọi AI theo tài khoản đăng nhập để một người không thể spam
    // và không ảnh hưởng người dùng khác dùng chung IP.
    options.AddPolicy("ai-requests", context =>
    {
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        var partitionKey = !string.IsNullOrWhiteSpace(userId)
            ? $"user:{userId}"
            : $"ip:{context.Connection.RemoteIpAddress?.ToString() ?? "unknown"}";

        return RateLimitPartition.GetFixedWindowLimiter(
            partitionKey,
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 20,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            });
    });
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (context, cancellationToken) =>
    {
        var policy = context.HttpContext.GetEndpoint()?.Metadata
            .GetMetadata<EnableRateLimitingAttribute>()?.PolicyName;
        if (policy == "ai-requests" || context.HttpContext.Request.Path.StartsWithSegments("/AI"))
        {
            context.HttpContext.Response.Redirect("/AI?tooManyRequests=true");
            return;
        }

        context.HttpContext.Response.ContentType = "text/plain; charset=utf-8";
        await context.HttpContext.Response.WriteAsync(
            "Bạn gửi yêu cầu quá nhanh. Vui lòng chờ rồi thử lại.", cancellationToken);
    };
});
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));


// Authentication - xác thực bằng Cookie (chỉ bật Google OAuth khi đã cấu hình đủ ClientId và ClientSecret)
var googleClientId = builder.Configuration["Authentication:Google:ClientId"];
var googleClientSecret = builder.Configuration["Authentication:Google:ClientSecret"];
var authBuilder = builder.Services
    .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Auth/Login";
        options.AccessDeniedPath = "/Auth/AccessDenied";

        options.ExpireTimeSpan = TimeSpan.FromHours(24);
        options.SlidingExpiration = true;

        options.Cookie.HttpOnly = true;
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        options.Cookie.SameSite = SameSiteMode.Lax;

        options.Events.OnValidatePrincipal = async context =>
        {
            var userId = context.Principal?
                .FindFirstValue(ClaimTypes.NameIdentifier);

            if (!int.TryParse(userId, out int id))
            {
                context.RejectPrincipal();
                await context.HttpContext.SignOutAsync(
                    CookieAuthenticationDefaults.AuthenticationScheme
                );
                return;
            }

            var dbContext = context.HttpContext.RequestServices
                .GetRequiredService<ApplicationDbContext>();

            // Đọc trạng thái và vai trò hiện tại trong database.
            // - Tài khoản bị khóa / không còn tồn tại: đăng xuất ngay.
            // - Vai trò trong cookie khác database (Admin vừa đổi vai trò): bắt đăng nhập lại,
            //   để việc hạ quyền Admin có hiệu lực ngay thay vì chờ cookie hết hạn.
            var current = await dbContext.Users
                .AsNoTracking()
                .Where(u => u.Id == id)
                .Select(u => new { u.Active, u.Role })
                .FirstOrDefaultAsync();

            var roleClaim = context.Principal?.FindFirstValue(ClaimTypes.Role);
            bool isActive = current != null
                && current.Active
                && current.Role.ToString() == roleClaim;

            if (!isActive)
            {
                context.RejectPrincipal();
                await context.HttpContext.SignOutAsync(
                    CookieAuthenticationDefaults.AuthenticationScheme
                );
            }
        };
    });

if (!string.IsNullOrWhiteSpace(googleClientId) && !string.IsNullOrWhiteSpace(googleClientSecret))
{
    authBuilder
        .AddCookie(GoogleExternalCookieScheme, options =>
        {
            options.Cookie.Name = "LifeHub.GoogleExternal";
            options.Cookie.HttpOnly = true;
            options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            options.Cookie.SameSite = SameSiteMode.Lax;
            options.ExpireTimeSpan = TimeSpan.FromMinutes(10);
        })
        .AddGoogle("Google", options =>
        {
            options.SignInScheme = GoogleExternalCookieScheme;
            options.ClientId = googleClientId;
            options.ClientSecret = googleClientSecret;
            options.CallbackPath = "/signin-google";
            options.SaveTokens = false;
            // Google UserInfo variants expose this as either email_verified (OIDC)
            // or verified_email (OAuth v2).
            options.ClaimActions.MapJsonKey("email_verified", "email_verified");
            options.ClaimActions.MapJsonKey("email_verified", "verified_email");
            options.ClaimActions.MapJsonKey("google_picture", "picture");
            options.Events.OnRemoteFailure = context =>
            {
                context.HandleResponse();
                context.Response.Redirect("/Auth/GoogleFailure");
                return Task.CompletedTask;
            };
        });
}

// Authorization - phân quyền
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("AdminOnly", policy =>
        policy.RequireRole("Admin"));

    options.AddPolicy("AuthenticatedUser", policy =>
        policy.RequireAuthenticatedUser());
});

// Hạ tầng dùng chung
builder.Services.AddMemoryCache();                 // SystemSettingsService cần IMemoryCache
builder.Services.AddHttpContextAccessor();
builder.Services.AddHttpClient();                  // GoogleDriveService cần IHttpClientFactory
builder.Services.AddHttpClient<IAiChatService, AiChatService>(client =>
{
    client.Timeout = TimeSpan.FromMinutes(2);
});  // AiChatService gọi Google Gemini API
builder.Services.AddSingleton<IMarkdownRenderer, MarkdownRenderer>();
builder.Services.AddSingleton<AppLogQueue>();
builder.Services.AddSingleton<ILoggerProvider, DbLoggerProvider>();
builder.Services.AddHostedService<AppLogWriter>();
builder.Services.AddHostedService<ReminderBackgroundService>();

// Dịch vụ nghiệp vụ
builder.Services.Configure<GeminiOptions>(builder.Configuration.GetSection("Gemini"));
builder.Services.AddScoped<AiAssistantToolService>();
builder.Services.Configure<EmailOptions>(builder.Configuration.GetSection("Email"));
builder.Services.AddScoped<IEmailService, SmtpEmailService>();
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<ActivityLogger>();      // <- thiếu cái này nên lỗi đăng nhập
builder.Services.AddScoped<SystemSettingsService>();
builder.Services.AddScoped<AchievementService>();
builder.Services.AddScoped<SmartReminderService>();
builder.Services.AddScoped<SearchService>();
builder.Services.AddScoped<DashboardService>();
builder.Services.AddScoped<HabitService>();
builder.Services.AddScoped<LifestyleService>();
builder.Services.AddScoped<KnowledgeService>();
builder.Services.AddScoped<GoogleDriveService>();

// Tài chính
builder.Services.AddScoped<CategoryService>();
builder.Services.AddScoped<TransactionService>();
builder.Services.AddScoped<WalletService>();
builder.Services.AddScoped<SavingGoalService>();
builder.Services.AddScoped<FinanceDashboardService>();

var app = builder.Build();

app.UseForwardedHeaders(new ForwardedHeadersOptions
{
    ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto
});

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStatusCodePagesWithReExecute("/Home/HttpStatus", "?code={0}");

var uploadsRoot = Path.Combine(
    app.Environment.WebRootPath ?? Path.Combine(app.Environment.ContentRootPath, "wwwroot"),
    "uploads");
Directory.CreateDirectory(uploadsRoot);
app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new Microsoft.Extensions.FileProviders.PhysicalFileProvider(uploadsRoot),
    RequestPath = "/uploads"
});

app.UseRouting();
app.UseSession();
app.UseAuthentication();
app.UseRateLimiter();

app.UseAuthorization();
app.UseMiddleware<MaintenanceMiddleware>();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();


// Đảm bảo schema các phân hệ & danh mục thành tựu tồn tại trước khi seed tài khoản và dữ liệu mẫu.
await AdminPermissionSchemaInitializer.EnsureAsync(app.Services, app.Logger);
await TourSchemaInitializer.EnsureAsync(app.Services, app.Logger);
await ProfileSchemaInitializer.EnsureAsync(app.Services, app.Logger);
await LifestylePlanSchemaInitializer.EnsureAsync(app.Services, app.Logger);
await TimeSchemaInitializer.EnsureAsync(app.Services, app.Logger);
await AchievementService.EnsureCatalogAsync(app.Services, app.Logger);

// Tài khoản Admin mặc định + bộ tài khoản mẫu @gmail.com và dữ liệu mẫu Admin/User: tự động tạo mỗi lần chạy ở Development.
await DefaultAccountSeeder.EnsureAsync(app.Services, app.Configuration, app.Environment, app.Logger);

var seedUserDemoEmail = app.Configuration["SeedUserDemo"];
if (app.Environment.IsDevelopment() && !string.IsNullOrWhiteSpace(seedUserDemoEmail))
{
    await UserDemoDataSeeder.SeedForEmailAsync(app.Services, seedUserDemoEmail, app.Logger);
}

app.Run();
