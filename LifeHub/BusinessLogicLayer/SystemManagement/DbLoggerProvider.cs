using System.Diagnostics;
using System.Text;
using System.Threading.Channels;
using LifeHub.DataAccessLayer;
using LifeHub.Models.SystemManagement;
using Microsoft.EntityFrameworkCore;

namespace LifeHub.BusinessLogicLayer.SystemManagement;

/// <summary>Hàng đợi trong bộ nhớ giữa logger (ghi nhanh, không chặn request) và AppLogWriter (ghi DB theo lô).</summary>
public class AppLogQueue
{
    // Đầy thì bỏ dòng cũ nhất: log không bao giờ được làm chậm hay làm sập ứng dụng.
    public Channel<AppLog> Channel { get; } = System.Threading.Channels.Channel.CreateBounded<AppLog>(
        new BoundedChannelOptions(5000) { FullMode = BoundedChannelFullMode.DropOldest, SingleReader = true });
}

/// <summary>
/// Ghi log kỹ thuật vào bảng app_logs.
/// Phạm vi: logger của LifeHub.* từ Information trở lên; logger khác (framework) từ Warning trở lên.
/// Bỏ qua Entity Framework và chính bộ ghi log để không tạo vòng lặp khi DB lỗi.
/// </summary>
public sealed class DbLoggerProvider : ILoggerProvider
{
    private readonly AppLogQueue _queue;
    private readonly IHttpContextAccessor _http;

    public DbLoggerProvider(AppLogQueue queue, IHttpContextAccessor http) { _queue = queue; _http = http; }

    public ILogger CreateLogger(string categoryName) => new DbLogger(categoryName, _queue, _http);
    public void Dispose() { }

    private sealed class DbLogger : ILogger
    {
        private readonly string _category;
        private readonly string _module;
        private readonly LogLevel _min;
        private readonly AppLogQueue _queue;
        private readonly IHttpContextAccessor _http;

        public DbLogger(string category, AppLogQueue queue, IHttpContextAccessor http)
        {
            _category = category; _queue = queue; _http = http;
            _module = AppLogLabels.ModuleFromCategory(category);
            _min = category.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.Ordinal)
                   || category.StartsWith("LifeHub.BusinessLogicLayer.SystemManagement", StringComparison.Ordinal)
                ? LogLevel.None
                : category.StartsWith("LifeHub", StringComparison.Ordinal) ? LogLevel.Information : LogLevel.Warning;
        }

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => _min != LogLevel.None && logLevel != LogLevel.None && logLevel >= _min;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
                                Func<TState, Exception?, string> formatter)
        {
            if (!IsEnabled(logLevel)) return;
            try
            {
                var http = _http.HttpContext;
                var message = formatter(state, exception);
                if (string.IsNullOrWhiteSpace(message) && exception != null) message = exception.GetType().Name;

                var details = new StringBuilder();
                if (http != null) details.Append("Request: ").Append(http.Request.Method).Append(' ').AppendLine(http.Request.Path.Value);
                if (exception != null) details.AppendLine(exception.GetType().FullName).AppendLine(exception.Message).Append(exception.StackTrace);

                _queue.Channel.Writer.TryWrite(new AppLog
                {
                    CreatedAt = DateTime.Now,
                    Level = logLevel switch
                    {
                        LogLevel.Critical => AppLogLevel.Critical,
                        LogLevel.Error => AppLogLevel.Error,
                        LogLevel.Warning => AppLogLevel.Warning,
                        _ => AppLogLevel.Information
                    },
                    Source = Cut(_category, 200) ?? string.Empty,
                    Module = Cut(_module, 60) ?? string.Empty,
                    Message = LogSanitizer.Clean(message, 1000),
                    CorrelationId = Cut(Activity.Current?.Id ?? http?.TraceIdentifier, 100),
                    RequestPath = http == null ? null : LogSanitizer.Clean(http.Request.Path.Value, 300),
                    Details = details.Length == 0 ? null : LogSanitizer.Clean(details.ToString(), 6000)
                });
            }
            catch
            {
                // Ghi log không bao giờ được ném lỗi ra ngoài.
            }
        }

        private static string Cut(string? s, int max) =>
            string.IsNullOrEmpty(s) ? string.Empty : s.Length <= max ? s : s[..max];
    }
}

/// <summary>Nền: gom log theo lô ghi vào DB và xóa log quá hạn (Logging:Database:RetentionDays, mặc định 30 ngày).</summary>
public sealed class AppLogWriter : BackgroundService
{
    private readonly AppLogQueue _queue;
    private readonly IServiceScopeFactory _scopes;
    private readonly int _retentionDays;

    public AppLogWriter(AppLogQueue queue, IServiceScopeFactory scopes, IConfiguration config)
    {
        _queue = queue; _scopes = scopes;
        _retentionDays = Math.Clamp(config.GetValue("Logging:Database:RetentionDays", 30), 7, 365);
    }

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        var batch = new List<AppLog>(200);
        var lastPurge = DateTime.MinValue;
        while (!ct.IsCancellationRequested)
        {
            try
            {
                if (!await _queue.Channel.Reader.WaitToReadAsync(ct)) break;
                await Task.Delay(500, ct); // gom lô
                batch.Clear();
                while (batch.Count < 200 && _queue.Channel.Reader.TryRead(out var e)) batch.Add(e);

                using var scope = _scopes.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                if (batch.Count > 0)
                {
                    db.AppLogs.AddRange(batch);
                    await db.SaveChangesAsync(ct);
                }
                if (DateTime.Now - lastPurge > TimeSpan.FromHours(6))
                {
                    var cutoff = DateTime.Now.AddDays(-_retentionDays);
                    await db.AppLogs.Where(l => l.CreatedAt < cutoff).ExecuteDeleteAsync(ct);
                    lastPurge = DateTime.Now;
                }
            }
            catch (OperationCanceledException) { break; }
            catch
            {
                // DB chưa sẵn sàng (VD: chưa chạy migration): bỏ lô này, thử lại sau, không làm sập ứng dụng.
                try { await Task.Delay(TimeSpan.FromSeconds(5), ct); } catch (OperationCanceledException) { break; }
            }
        }
    }
}
