namespace LifeHub.Models.SystemManagement;

/// <summary>
/// Log kỹ thuật / lỗi vận hành (khác SystemLog là nhật ký thao tác quản trị).
/// Được ghi tự động bởi DbLoggerProvider từ ILogger. Nội dung đã qua LogSanitizer, KHÔNG chứa
/// mật khẩu, token, thông tin xác thực hay dữ liệu cá nhân (email, số điện thoại).
/// </summary>
public class AppLog
{
    public long Id { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public AppLogLevel Level { get; set; } = AppLogLevel.Information;

    /// <summary>Nguồn phát sinh: tên logger (VD: LifeHub.Controllers.StudyController).</summary>
    public string Source { get; set; } = string.Empty;

    /// <summary>Module / thành phần rút gọn từ Source (VD: Study, AspNetCore).</summary>
    public string Module { get; set; } = string.Empty;

    public string Message { get; set; } = string.Empty;

    /// <summary>Mã tương quan của request (trùng "Request ID" trên trang lỗi). Null với log nền.</summary>
    public string? CorrelationId { get; set; }

    /// <summary>Đường dẫn request, không kèm query string (query có thể chứa token).</summary>
    public string? RequestPath { get; set; }

    /// <summary>Chi tiết kỹ thuật đã làm sạch: loại exception, thông điệp, stack trace rút gọn.</summary>
    public string? Details { get; set; }
}

public enum AppLogLevel
{
    Information = 0,
    Warning = 1,
    Error = 2,
    Critical = 3
}

public static class AppLogLabels
{
    public static string Label(AppLogLevel l) => l switch
    {
        AppLogLevel.Warning => "Warning",
        AppLogLevel.Error => "Error",
        AppLogLevel.Critical => "Critical",
        _ => "Information"
    };

    /// <summary>info / warn / bad / crit, khớp ad-pill-* trong admin.css.</summary>
    public static string Tone(AppLogLevel l) => l switch
    {
        AppLogLevel.Warning => "warn",
        AppLogLevel.Error => "bad",
        AppLogLevel.Critical => "crit",
        _ => "info"
    };

    public static string Key(AppLogLevel l) => l.ToString().ToLowerInvariant();

    /// <summary>Rút gọn mã W3C "00-{traceId}-{spanId}-01" thành 8 ký tự đầu của traceId; mã khác thì cắt 12 ký tự.</summary>
    public static string ShortId(string? id)
    {
        if (string.IsNullOrEmpty(id)) return "";
        var parts = id.Split('-');
        if (parts.Length == 4 && parts[1].Length == 32) return parts[1][..8] + "…";
        return id.Length <= 12 ? id : id[..12] + "…";
    }

    /// <summary>Tên module rút gọn từ tên logger.</summary>
    public static string ModuleFromCategory(string category)
    {
        if (string.IsNullOrWhiteSpace(category)) return "Hệ thống";
        if (category.StartsWith("LifeHub", StringComparison.Ordinal))
        {
            var last = category[(category.LastIndexOf('.') + 1)..];
            foreach (var suffix in new[] { "Controller", "Service", "Provider" })
                if (last.Length > suffix.Length && last.EndsWith(suffix, StringComparison.Ordinal))
                { last = last[..^suffix.Length]; break; }
            return last.Length == 0 ? "LifeHub" : last;
        }
        if (category.StartsWith("Microsoft.AspNetCore", StringComparison.Ordinal)) return "AspNetCore";
        if (category.StartsWith("Microsoft.Hosting", StringComparison.Ordinal)) return "Hosting";
        if (category.StartsWith("System.Net.Http", StringComparison.Ordinal)) return "HttpClient";
        var dot = category.IndexOf('.');
        return dot > 0 ? category[..dot] : category;
    }
}
