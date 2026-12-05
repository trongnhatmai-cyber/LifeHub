using System.Net;
using System.Net.Mail;
using System.Net.Mime;
using System.Text;
using Microsoft.Extensions.Options;

namespace LifeHub.BusinessLogicLayer.Services;

public sealed class EmailOptions
{
    public string Host { get; set; } = "smtp.gmail.com";
    public int Port { get; set; } = 587;
    public bool EnableSsl { get; set; } = true;
    public string SenderEmail { get; set; } = string.Empty;
    public string SenderName { get; set; } = "LifeHub";
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
}

public interface IEmailService
{
    Task<(bool Success, string? ErrorMessage)> SendOtpEmailAsync(
        string toEmail,
        string recipientName,
        string otpCode,
        string purpose,
        int expiresMinutes,
        CancellationToken cancellationToken = default);
}

public sealed class SmtpEmailService : IEmailService
{
    private readonly EmailOptions _options;
    private readonly ILogger<SmtpEmailService> _logger;

    public SmtpEmailService(IOptions<EmailOptions> options, ILogger<SmtpEmailService> logger)
    {
        _options = options.Value;
        _logger = logger;
    }

    public async Task<(bool Success, string? ErrorMessage)> SendOtpEmailAsync(
        string toEmail,
        string recipientName,
        string otpCode,
        string purpose,
        int expiresMinutes,
        CancellationToken cancellationToken = default)
    {
        var senderEmail = _options.SenderEmail?.Trim() ?? string.Empty;
        var username = string.IsNullOrWhiteSpace(_options.Username) ? senderEmail : _options.Username.Trim();
        var password = (_options.Password ?? string.Empty).Replace(" ", string.Empty).Trim();

        if (string.IsNullOrWhiteSpace(senderEmail) || string.IsNullOrWhiteSpace(password))
        {
            _logger.LogWarning("Chưa cấu hình Email:SenderEmail hoặc Email:Password (Gmail App Password) để gửi OTP.");
            return (false, "Hệ thống gửi email (Gmail SMTP) chưa được cấu hình. Vui lòng cấu hình Email:SenderEmail và Email:Password.");
        }

        var isRegister = string.Equals(purpose, "register", StringComparison.OrdinalIgnoreCase);
        var subject = isRegister
            ? "[LifeHub] Mã OTP xác nhận đăng ký tài khoản"
            : "[LifeHub] Mã OTP đặt lại mật khẩu";

        var displayName = string.IsNullOrWhiteSpace(recipientName) ? toEmail : WebUtility.HtmlEncode(recipientName.Trim());
        var encodedOtp = WebUtility.HtmlEncode(otpCode);
        var actionText = isRegister
            ? "hoàn tất đăng ký tài khoản LifeHub"
            : "xác nhận yêu cầu đặt lại mật khẩu tài khoản LifeHub";

        var htmlBody = $"""
            <div style="font-family: 'Segoe UI', Arial, sans-serif; max-width: 520px; margin: 0 auto; padding: 24px; background: #f8fafc; color: #0f172a;">
                <div style="background: #ffffff; border: 1px solid #e2e8f0; border-radius: 16px; padding: 28px;">
                    <div style="font-size: 12px; font-weight: 700; letter-spacing: 0.12em; color: #2563eb; margin-bottom: 8px;">LIFEHUB · XÁC THỰC BẢO MẬT</div>
                    <h2 style="margin: 0 0 12px; font-size: 20px; color: #0f172a;">Xin chào {displayName},</h2>
                    <p style="margin: 0 0 18px; font-size: 14px; line-height: 1.6; color: #475569;">
                        Đây là mã OTP gồm 6 chữ số để {actionText}:
                    </p>
                    <div style="text-align: center; margin: 22px 0; padding: 16px; background: #eff6ff; border: 1px dashed #93c5fd; border-radius: 12px;">
                        <span style="font-size: 32px; font-weight: 800; letter-spacing: 8px; color: #1d4ed8;">{encodedOtp}</span>
                    </div>
                    <p style="margin: 0 0 10px; font-size: 13px; line-height: 1.6; color: #475569;">
                        Mã có hiệu lực trong <strong>{expiresMinutes} phút</strong>. Tuyệt đối không chia sẻ mã này cho bất kỳ ai.
                    </p>
                    <p style="margin: 0; font-size: 12px; line-height: 1.6; color: #94a3b8;">
                        Nếu bạn không thực hiện yêu cầu này, hãy bỏ qua email này.
                    </p>
                </div>
            </div>
            """;

        var plainTextBody =
            $"Xin chao {(string.IsNullOrWhiteSpace(recipientName) ? toEmail : recipientName.Trim())},\n\n" +
            $"Ma OTP LifeHub cua ban la: {otpCode}\n" +
            $"Ma co hieu luc trong {expiresMinutes} phut. Khong chia se ma nay voi bat ky ai.\n\n" +
            "Neu ban khong thuc hien yeu cau nay, hay bo qua email nay.";

        using var message = new MailMessage
        {
            From = new MailAddress(senderEmail, string.IsNullOrWhiteSpace(_options.SenderName) ? "LifeHub" : _options.SenderName.Trim(), Encoding.UTF8),
            Subject = subject,
            SubjectEncoding = Encoding.UTF8,
            BodyEncoding = Encoding.UTF8,
            HeadersEncoding = Encoding.UTF8
        };
        message.To.Add(new MailAddress(toEmail.Trim()));
        message.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(plainTextBody, Encoding.UTF8, MediaTypeNames.Text.Plain));
        message.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(htmlBody, Encoding.UTF8, MediaTypeNames.Text.Html));

        using var client = new SmtpClient(_options.Host, _options.Port)
        {
            EnableSsl = _options.EnableSsl,
            UseDefaultCredentials = false,
            Credentials = new NetworkCredential(username, password),
            DeliveryMethod = SmtpDeliveryMethod.Network,
            Timeout = 15000
        };

        try
        {
            await client.SendMailAsync(message, cancellationToken);
            _logger.LogInformation("Đã gửi email OTP ({Purpose}) tới {Email}.", purpose, toEmail);
            return (true, null);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Gửi email OTP thất bại tới {Email}", toEmail);
            return (false, "Không thể gửi mã OTP tới Gmail của bạn lúc này. Vui lòng kiểm tra cấu hình SMTP hoặc thử lại sau.");
        }
    }
}
