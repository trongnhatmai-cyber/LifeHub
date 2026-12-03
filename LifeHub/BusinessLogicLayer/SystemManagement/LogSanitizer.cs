using System.Text.RegularExpressions;

namespace LifeHub.BusinessLogicLayer.SystemManagement;

/// <summary>
/// Làm sạch văn bản trước khi lưu hoặc hiển thị log: che mật khẩu, token, thông tin xác thực,
/// chuỗi kết nối, email và số điện thoại. Chạy ở cả lúc ghi lẫn lúc đọc (phòng dòng log từ nguồn khác).
/// Đây là lớp phòng vệ theo mẫu nhận dạng; vẫn nên tránh đưa dữ liệu nhạy cảm vào thông điệp log.
/// </summary>
public static class LogSanitizer
{
    private const string Mask = "[đã ẩn]";
    private static readonly TimeSpan Timeout = TimeSpan.FromMilliseconds(200);
    private const RegexOptions Opt = RegexOptions.Compiled | RegexOptions.CultureInvariant;

    private static readonly Regex Jwt = new(@"eyJ[A-Za-z0-9_-]{8,}\.[A-Za-z0-9_-]{8,}\.[A-Za-z0-9_-]*", Opt, Timeout);
    private static readonly Regex AuthHeader = new(@"\b(Bearer|Basic)\s+[A-Za-z0-9\-._~+/=]{8,}", Opt | RegexOptions.IgnoreCase, Timeout);
    private static readonly Regex KeyValue = new(
        @"\b(password|passwd|pwd|secret|client_secret|token|access_token|refresh_token|id_token|api[_-]?key|authorization|cookie|set-cookie|otp|user\s*id|uid)\b([""']?\s*[:=]\s*)(""[^""]*""|'[^']*'|[^\s;,&]+)",
        Opt | RegexOptions.IgnoreCase, Timeout);
    private static readonly Regex Email = new(@"([A-Za-z0-9._%+-])[A-Za-z0-9._%+-]*@([A-Za-z0-9.-]+\.[A-Za-z]{2,})", Opt, Timeout);
    private static readonly Regex Phone = new(@"(?<!\d)(?:\+?84|0)(?:[\s.-]?\d){8,10}(?!\d)", Opt, Timeout);
    private static readonly Regex LongSecret = new(@"(?<![A-Za-z0-9_\-])(?=[A-Za-z_\-]*\d)[A-Za-z0-9_\-]{40,}(?![A-Za-z0-9_\-])", Opt, Timeout);

    public static string Clean(string? text, int maxLength = 4000)
    {
        if (string.IsNullOrEmpty(text)) return string.Empty;
        var s = text.Length > maxLength * 2 ? text[..(maxLength * 2)] : text;
        try
        {
            s = Jwt.Replace(s, Mask);
            s = AuthHeader.Replace(s, "$1 " + Mask);
            s = KeyValue.Replace(s, "$1$2" + Mask);
            s = Email.Replace(s, "$1***@$2");
            s = Phone.Replace(s, "[sđt đã ẩn]");
            s = LongSecret.Replace(s, Mask);
        }
        catch (RegexMatchTimeoutException)
        {
            // Không làm sạch được trong thời gian cho phép: thà không hiển thị còn hơn để lộ.
            return "[nội dung không hiển thị: không kiểm tra được dữ liệu nhạy cảm]";
        }
        return s.Length <= maxLength ? s : s[..maxLength] + "…";
    }
}
