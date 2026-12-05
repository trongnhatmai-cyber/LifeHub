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

public sealed record EmailSendResult(
    bool Success,
    string? ErrorMessage,
    bool UsedDevOutbox = false,
    string? OutboxPath = null);

public sealed record EmailNotificationDigestItem(
    string Category,
    string Title,
    string Message,
    string? LinkUrl = null);

public interface IEmailService
{
    bool IsSmtpConfigured { get; }

    Task<EmailSendResult> SendOtpEmailAsync(
        string toEmail,
        string recipientName,
        string otpCode,
        string purpose,
        int expiresMinutes,
        CancellationToken cancellationToken = default);

    Task<EmailSendResult> SendNotificationEmailAsync(
        string toEmail,
        string recipientName,
        string title,
        string message,
        string? linkUrl = null,
        string categoryLabel = "Thông báo hệ thống",
        CancellationToken cancellationToken = default);

    Task<EmailSendResult> SendReminderDigestEmailAsync(
        string toEmail,
        string recipientName,
        IReadOnlyList<EmailNotificationDigestItem> items,
        CancellationToken cancellationToken = default);
}

public sealed class SmtpEmailService : IEmailService
{
    private readonly IOptionsMonitor<EmailOptions> _options;
    private readonly IWebHostEnvironment _env;
    private readonly ILogger<SmtpEmailService> _logger;

    public SmtpEmailService(
        IOptionsMonitor<EmailOptions> options,
        IWebHostEnvironment env,
        ILogger<SmtpEmailService> logger)
    {
        _options = options;
        _env = env;
        _logger = logger;
    }

    public bool IsSmtpConfigured
    {
        get
        {
            var cur = _options.CurrentValue;
            var sender = cur.SenderEmail?.Trim() ?? string.Empty;
            var password = (cur.Password ?? string.Empty).Replace(" ", string.Empty).Trim();
            return !string.IsNullOrWhiteSpace(sender) && !string.IsNullOrWhiteSpace(password);
        }
    }

    public Task<EmailSendResult> SendOtpEmailAsync(
        string toEmail,
        string recipientName,
        string otpCode,
        string purpose,
        int expiresMinutes,
        CancellationToken cancellationToken = default)
    {
        var (subject, eyebrow, actionText, devCategory) = purpose.Trim().ToLowerInvariant() switch
        {
            "register" => (
                "[LifeHub] Mã OTP xác nhận đăng ký tài khoản",
                "LIFEHUB · XÁC THỰC ĐĂNG KÝ",
                "hoàn tất đăng ký tài khoản LifeHub",
                "otp-register"),
            "verify_email" => (
                "[LifeHub] Mã OTP xác thực địa chỉ email",
                "LIFEHUB · XÁC THỰC EMAIL",
                "xác thực địa chỉ email cho tài khoản LifeHub",
                "otp-verify-email"),
            _ => (
                "[LifeHub] Mã OTP đặt lại mật khẩu",
                "LIFEHUB · KHÔI PHỤC MẬT KHẨU",
                "xác nhận yêu cầu đặt lại mật khẩu tài khoản LifeHub",
                "otp-reset")
        };

        var displayName = string.IsNullOrWhiteSpace(recipientName) ? toEmail : WebUtility.HtmlEncode(recipientName.Trim());
        var encodedOtp = WebUtility.HtmlEncode(otpCode);

        var htmlBody = $"""
            <div style="font-family: 'Segoe UI', Arial, sans-serif; max-width: 540px; margin: 0 auto; padding: 24px; background: #f8fafc; color: #0f172a;">
                <div style="background: #ffffff; border: 1px solid #e2e8f0; border-radius: 16px; padding: 28px;">
                    <div style="font-size: 12px; font-weight: 700; letter-spacing: 0.12em; color: #2563eb; margin-bottom: 8px;">{eyebrow}</div>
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

        return SendEmailCoreAsync(toEmail, subject, htmlBody, plainTextBody, devCategory, cancellationToken);
    }

    public Task<EmailSendResult> SendNotificationEmailAsync(
        string toEmail,
        string recipientName,
        string title,
        string message,
        string? linkUrl = null,
        string categoryLabel = "Thông báo hệ thống",
        CancellationToken cancellationToken = default)
    {
        var displayName = string.IsNullOrWhiteSpace(recipientName) ? toEmail : WebUtility.HtmlEncode(recipientName.Trim());
        var encodedCategory = WebUtility.HtmlEncode(categoryLabel);
        var encodedTitle = WebUtility.HtmlEncode(title.Trim());
        var encodedMessage = WebUtility.HtmlEncode(message.Trim()).Replace("\n", "<br/>");
        var subject = $"[LifeHub] {title.Trim()}";

        var linkBlock = string.IsNullOrWhiteSpace(linkUrl)
            ? string.Empty
            : $"<p style=\"margin: 16px 0 0; font-size: 13px; color: #2563eb;\">Mục liên quan trên LifeHub: <strong>{WebUtility.HtmlEncode(linkUrl)}</strong></p>";

        var htmlBody = $"""
            <div style="font-family: 'Segoe UI', Arial, sans-serif; max-width: 540px; margin: 0 auto; padding: 24px; background: #f8fafc; color: #0f172a;">
                <div style="background: #ffffff; border: 1px solid #e2e8f0; border-radius: 16px; padding: 28px;">
                    <div style="font-size: 12px; font-weight: 700; letter-spacing: 0.1em; color: #2563eb; margin-bottom: 8px; text-transform: uppercase;">LIFEHUB · {encodedCategory}</div>
                    <h2 style="margin: 0 0 10px; font-size: 20px; color: #0f172a;">{encodedTitle}</h2>
                    <p style="margin: 0 0 12px; font-size: 14px; color: #475569;">Xin chào <strong>{displayName}</strong>,</p>
                    <div style="padding: 16px; background: #f8fafc; border: 1px solid #e2e8f0; border-left: 4px solid #2563eb; border-radius: 10px; font-size: 14px; line-height: 1.65; color: #1e293b;">
                        {encodedMessage}
                    </div>
                    {linkBlock}
                    <p style="margin: 18px 0 0; font-size: 12px; color: #94a3b8;">
                        Bạn nhận được email này vì tài khoản đang bật nhận thông báo qua Email trong Cài đặt → Thông báo.
                    </p>
                </div>
            </div>
            """;

        var plainTextBody =
            $"Xin chao {(string.IsNullOrWhiteSpace(recipientName) ? toEmail : recipientName.Trim())},\n\n" +
            $"{title.Trim()}\n{message.Trim()}\n" +
            (string.IsNullOrWhiteSpace(linkUrl) ? "" : $"\nMuc lien quan: {linkUrl}\n");

        return SendEmailCoreAsync(toEmail, subject, htmlBody, plainTextBody, "notify", cancellationToken);
    }

    public Task<EmailSendResult> SendReminderDigestEmailAsync(
        string toEmail,
        string recipientName,
        IReadOnlyList<EmailNotificationDigestItem> items,
        CancellationToken cancellationToken = default)
    {
        if (items.Count == 0)
            return Task.FromResult(new EmailSendResult(true, null));

        var displayName = string.IsNullOrWhiteSpace(recipientName) ? toEmail : WebUtility.HtmlEncode(recipientName.Trim());
        var subject = $"[LifeHub] Nhắc nhở quan trọng hôm nay ({items.Count} mục)";

        var sbHtml = new StringBuilder();
        var sbPlain = new StringBuilder();
        sbPlain.AppendLine($"Xin chao {(string.IsNullOrWhiteSpace(recipientName) ? toEmail : recipientName.Trim())},");
        sbPlain.AppendLine($"Ban co {items.Count} nhac nho moi tren LifeHub:");
        sbPlain.AppendLine();

        foreach (var item in items)
        {
            sbHtml.Append($"""
                <div style="padding: 12px 14px; margin-bottom: 10px; background: #f8fafc; border: 1px solid #e2e8f0; border-left: 4px solid #2563eb; border-radius: 10px;">
                    <div style="font-size: 11px; font-weight: 700; color: #2563eb; text-transform: uppercase; margin-bottom: 4px;">{WebUtility.HtmlEncode(item.Category)}</div>
                    <div style="font-size: 14px; font-weight: 700; color: #0f172a; margin-bottom: 3px;">{WebUtility.HtmlEncode(item.Title)}</div>
                    <div style="font-size: 13px; color: #475569; line-height: 1.5;">{WebUtility.HtmlEncode(item.Message)}</div>
                </div>
                """);
            sbPlain.AppendLine($"- [{item.Category}] {item.Title}: {item.Message}");
        }

        var htmlBody = $"""
            <div style="font-family: 'Segoe UI', Arial, sans-serif; max-width: 560px; margin: 0 auto; padding: 24px; background: #f8fafc; color: #0f172a;">
                <div style="background: #ffffff; border: 1px solid #e2e8f0; border-radius: 16px; padding: 28px;">
                    <div style="font-size: 12px; font-weight: 700; letter-spacing: 0.1em; color: #2563eb; margin-bottom: 8px;">LIFEHUB · NHẮC NHỞ TỰ ĐỘNG</div>
                    <h2 style="margin: 0 0 10px; font-size: 20px; color: #0f172a;">Xin chào {displayName},</h2>
                    <p style="margin: 0 0 16px; font-size: 14px; line-height: 1.6; color: #475569;">
                        Dưới đây là <strong>{items.Count} nhắc nhở</strong> mới được LifeHub tổng hợp cho bạn hôm nay:
                    </p>
                    {sbHtml}
                    <p style="margin: 16px 0 0; font-size: 12px; color: #94a3b8;">
                        Bạn có thể tắt hoặc tùy chỉnh nhắc nhở email tại Cài đặt → Thông báo trên LifeHub.
                    </p>
                </div>
            </div>
            """;

        return SendEmailCoreAsync(toEmail, subject, htmlBody, sbPlain.ToString(), "digest", cancellationToken);
    }

    private async Task<EmailSendResult> SendEmailCoreAsync(
        string toEmail,
        string subject,
        string htmlBody,
        string plainTextBody,
        string devCategory,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(toEmail))
            return new EmailSendResult(false, "Địa chỉ email người nhận không hợp lệ.");

        var cur = _options.CurrentValue;
        var senderEmail = cur.SenderEmail?.Trim() ?? string.Empty;
        var username = string.IsNullOrWhiteSpace(cur.Username) ? senderEmail : cur.Username.Trim();
        var password = (cur.Password ?? string.Empty).Replace(" ", string.Empty).Trim();

        if (string.IsNullOrWhiteSpace(senderEmail) || string.IsNullOrWhiteSpace(password))
        {
            if (_env.IsDevelopment())
            {
                try
                {
                    var outboxDir = Path.Combine(_env.ContentRootPath, "App_Data", "EmailOutbox");
                    Directory.CreateDirectory(outboxDir);
                    var safeCat = string.Concat(devCategory.Where(c => char.IsLetterOrDigit(c) || c == '-'));
                    var fileName = $"{DateTime.Now:yyyyMMdd-HHmmssfff}_{safeCat}.html";
                    var fullPath = Path.Combine(outboxDir, fileName);
                    var previewDoc = $"""
                        <!DOCTYPE html>
                        <html lang="vi"><head><meta charset="utf-8" /><title>{WebUtility.HtmlEncode(subject)}</title></head>
                        <body style="margin:0;background:#eef2f7;font-family:'Segoe UI',Arial,sans-serif;">
                            <div style="max-width:560px;margin:16px auto 0;padding:12px 16px;background:#fffbeb;border:1px solid #fcd34d;border-radius:12px;font-size:13px;color:#78350f;">
                                <strong>Email Outbox (Development):</strong><br/>
                                Đến: <code>{WebUtility.HtmlEncode(toEmail)}</code><br/>
                                Tiêu đề: <strong>{WebUtility.HtmlEncode(subject)}</strong><br/>
                                Thời gian: {DateTime.Now:HH:mm:ss dd/MM/yyyy}
                            </div>
                            {htmlBody}
                        </body></html>
                        """;
                    await File.WriteAllTextAsync(fullPath, previewDoc, Encoding.UTF8, cancellationToken);
                    var relPath = Path.Combine("App_Data", "EmailOutbox", fileName);
                    _logger.LogInformation("SMTP chưa cấu hình; đã lưu email ({Category}) tới {Email} vào {OutboxPath}.", devCategory, toEmail, relPath);
                    return new EmailSendResult(true, null, UsedDevOutbox: true, OutboxPath: relPath);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Không thể ghi email vào App_Data/EmailOutbox");
                    return new EmailSendResult(false, "Hệ thống email chưa cấu hình SMTP và không thể ghi tệp thử nghiệm.");
                }
            }

            _logger.LogWarning("Chưa cấu hình Email:SenderEmail hoặc Email:Password (Gmail App Password).");
            return new EmailSendResult(false, "Hệ thống gửi email (Gmail SMTP) chưa được cấu hình. Vui lòng cấu hình Email:SenderEmail và Email:Password.");
        }

        using var message = new MailMessage
        {
            From = new MailAddress(senderEmail, string.IsNullOrWhiteSpace(cur.SenderName) ? "LifeHub" : cur.SenderName.Trim(), Encoding.UTF8),
            Subject = subject,
            SubjectEncoding = Encoding.UTF8,
            BodyEncoding = Encoding.UTF8,
            HeadersEncoding = Encoding.UTF8
        };
        message.To.Add(new MailAddress(toEmail.Trim()));
        message.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(plainTextBody, Encoding.UTF8, MediaTypeNames.Text.Plain));
        message.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(htmlBody, Encoding.UTF8, MediaTypeNames.Text.Html));

        using var client = new SmtpClient(cur.Host, cur.Port)
        {
            EnableSsl = cur.EnableSsl,
            UseDefaultCredentials = false,
            Credentials = new NetworkCredential(username, password),
            DeliveryMethod = SmtpDeliveryMethod.Network,
            Timeout = 15000
        };

        try
        {
            await client.SendMailAsync(message, cancellationToken);
            _logger.LogInformation("Đã gửi email ({Category}) tới {Email}.", devCategory, toEmail);
            return new EmailSendResult(true, null);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Gửi email ({Category}) thất bại tới {Email}", devCategory, toEmail);
            return new EmailSendResult(false, "Không thể gửi email tới Gmail lúc này. Vui lòng kiểm tra cấu hình SMTP (Host/Port/App Password) hoặc thử lại sau.");
        }
    }
}
