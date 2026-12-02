using LifeHub.DataAccessLayer;
using LifeHub.DataAccessLayer.MockData;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication;
using System.Security.Claims;
using LifeHub.BusinessLogicLayer.Services;
using LifeHub.BusinessLogicLayer.FinanceManagement;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllersWithViews();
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
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
});
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));


// Authentication - xác thực bằng Cookie
builder.Services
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

// Authorization - phân quyền
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("AdminOnly", policy =>
        policy.RequireRole("Admin"));

    options.AddPolicy("AuthenticatedUser", policy =>
        policy.RequireAuthenticatedUser());
});

builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<CategoryService>();
builder.Services.AddScoped<TransactionService>();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();
app.UseRateLimiter();

app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();


// Tài khoản Admin mặc định: có sẵn mỗi lần dotnet run (Development), không cần tham số.
await DefaultAccountSeeder.EnsureAsync(app.Services, app.Configuration, app.Environment, app.Logger);

// Dữ liệu mẫu cho khu vực Admin: CHỈ chạy ở môi trường Development và khi có tham số
// --MockData:Mode=seed | reset | remove  (xem AdminMockDataSeeder).
var mockMode = app.Configuration["MockData:Mode"];
if (app.Environment.IsDevelopment() && !string.IsNullOrWhiteSpace(mockMode))
{
    await AdminMockDataSeeder.RunAsync(app.Services, mockMode, app.Logger);
}

app.Run();
