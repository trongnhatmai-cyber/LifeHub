
using System.Security.Cryptography;
using System.Text;
using LifeHub.DataAccessLayer;
using LifeHub.Models;
using LifeHub.Models.SystemManagement;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace LifeHub.BusinessLogicLayer.Services;

public sealed record GoogleAccountResult(User? User, string? ErrorMessage);
public sealed record PasswordResetOtpIssueResult(
    bool ShouldSendEmail,
    string FullName,
    string? OtpCode,
    int? TokenId,
    int CooldownRemainingSeconds);
public sealed record PasswordResetOtpVerifyResult(bool Succeeded, string? VerifiedResetToken, string? ErrorMessage);

public class AuthService
{
    private readonly ApplicationDbContext _context;
    private readonly PasswordHasher<User> _passwordHasher;

    public AuthService(ApplicationDbContext context)
    {
        _context = context;
        _passwordHasher = new PasswordHasher<User>();
    }

    public static bool IsGmailAddress(string? email) =>
        !string.IsNullOrWhiteSpace(email) &&
        email.Trim().EndsWith("@gmail.com", StringComparison.OrdinalIgnoreCase);

    public async Task<bool> EmailExistsAsync(string email)
    {
        var normalizedEmail = email.Trim().ToLowerInvariant();
        return await _context.Users.AnyAsync(u => u.Email == normalizedEmail);
    }

    public string HashPasswordForPendingRegistration(string email, string fullName, string password)
    {
        var user = new User { Email = email.Trim().ToLowerInvariant(), FullName = fullName.Trim() };
        return _passwordHasher.HashPassword(user, password);
    }

    public Task<User?> GetActiveUserAsync(int userId) =>
        _context.Users.FirstOrDefaultAsync(u => u.Id == userId && u.Active);

    public bool VerifyPassword(User user, string password) =>
        _passwordHasher.VerifyHashedPassword(user, user.PasswordHash, password) != PasswordVerificationResult.Failed;

    public const string ResetOtpTokenType = "ResetOtp";
    public const string ResetVerifiedTokenType = "ResetVerified";
    public const string EmailVerifyOtpTokenType = "verify_email";

    public static string GenerateOtpCode() =>
        RandomNumberGenerator.GetInt32(100000, 1_000_000).ToString("D6");

    public static string HashToken(string rawValue)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(rawValue.Trim()));
        return Convert.ToHexString(bytes);
    }

    public static bool VerifyTokenHash(string rawValue, string expectedHexHash)
    {
        if (string.IsNullOrWhiteSpace(rawValue) || string.IsNullOrWhiteSpace(expectedHexHash))
            return false;
        try
        {
            var actualBytes = SHA256.HashData(Encoding.UTF8.GetBytes(rawValue.Trim()));
            var expectedBytes = Convert.FromHexString(expectedHexHash);
            return actualBytes.Length == expectedBytes.Length &&
                   CryptographicOperations.FixedTimeEquals(actualBytes, expectedBytes);
        }
        catch (FormatException)
        {
            return false;
        }
    }

    public Task<GoogleAccountResult> CreateEmailVerifiedAccountAsync(
        string email, string fullName, string passwordHash) =>
        CreateVerifiedAccountInternalAsync(
            email,
            fullName,
            passwordHash,
            googleSubject: null,
            avatarUrl: null,
            duplicateError: "Gmail này vừa được đăng ký. Hãy đăng nhập.");

    public Task<GoogleAccountResult> CreateGoogleVerifiedAccountAsync(
        string email, string fullName, string passwordHash, string googleSubject, string? avatarUrl)
    {
        if (string.IsNullOrWhiteSpace(googleSubject))
            return Task.FromResult(new GoogleAccountResult(null, "Google không trả về mã tài khoản hợp lệ."));

        return CreateVerifiedAccountInternalAsync(
            email,
            fullName,
            passwordHash,
            googleSubject,
            avatarUrl,
            duplicateError: "Gmail này vừa được đăng ký. Hãy đăng nhập bằng Google.");
    }

    private async Task<GoogleAccountResult> CreateVerifiedAccountInternalAsync(
        string email,
        string fullName,
        string passwordHash,
        string? googleSubject,
        string? avatarUrl,
        string duplicateError)
    {
        email = email.Trim().ToLowerInvariant();
        fullName = NormalizeName(fullName, email);
        if (!IsGmailAddress(email)) return new(null, "Chỉ chấp nhận tài khoản Gmail (@gmail.com).");
        if (await _context.Users.AnyAsync(u => u.Email == email))
            return new(null, "Gmail này đã được dùng cho một tài khoản LifeHub.");

        var user = new User
        {
            Email = email,
            GoogleSubject = googleSubject,
            FullName = fullName,
            AvatarUrl = NormalizeAvatar(avatarUrl),
            PasswordHash = passwordHash,
            Role = UserRole.User,
            Active = true,
            EmailVerified = true,
            CreatedAt = DateTime.Now,
            LastLoginAt = DateTime.Now
        };

        _context.Users.Add(user);
        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            return new(null, duplicateError);
        }

        await AttachPendingInvitationsAsync(user);
        return new(user, null);
    }

    public async Task<GoogleAccountResult> SignInOrCreateWithGoogleAsync(
        string email, string fullName, string googleSubject, string? avatarUrl)
    {
        email = email.Trim().ToLowerInvariant();
        fullName = NormalizeName(fullName, email);
        if (!IsGmailAddress(email)) return new(null, "Chỉ chấp nhận tài khoản Gmail (@gmail.com).");
        if (string.IsNullOrWhiteSpace(googleSubject)) return new(null, "Google không trả về mã tài khoản hợp lệ.");

        var user = await _context.Users.FirstOrDefaultAsync(u => u.GoogleSubject == googleSubject);
        if (user != null)
        {
            if (!user.Active) return new(null, "Tài khoản LifeHub này đã bị vô hiệu hóa.");
            var emailOwner = await _context.Users.AnyAsync(u => u.Email == email && u.Id != user.Id);
            if (emailOwner) return new(null, "Gmail này đang được dùng bởi một tài khoản LifeHub khác.");
            user.Email = email;
            user.EmailVerified = true;
            user.LastLoginAt = DateTime.Now;
            if (string.IsNullOrWhiteSpace(user.FullName)) user.FullName = fullName;
            if (string.IsNullOrWhiteSpace(user.AvatarUrl)) user.AvatarUrl = NormalizeAvatar(avatarUrl);
            await _context.SaveChangesAsync();
            return new(user, null);
        }

        user = await _context.Users.FirstOrDefaultAsync(u => u.Email == email);
        if (user != null)
        {
            if (!user.Active) return new(null, "Tài khoản LifeHub này đã bị vô hiệu hóa.");
            if (!string.IsNullOrWhiteSpace(user.GoogleSubject))
                return new(null, "Gmail này đã được liên kết với một tài khoản Google khác.");

            // Không tự liên kết theo email: hộp thư được xác minh không chứng minh người đang
            // dùng Google cũng biết mật khẩu của tài khoản LifeHub đã tồn tại.
            return new(null, "Email này đã có tài khoản LifeHub. Hãy đăng nhập bằng mật khẩu, sau đó liên kết Google trong Cài đặt > Bảo mật.");
        }

        user = new User
        {
            Email = email,
            GoogleSubject = googleSubject,
            FullName = fullName,
            AvatarUrl = NormalizeAvatar(avatarUrl),
            PasswordHash = CreateUnusablePasswordHash(new User { Email = email, FullName = fullName }),
            Role = UserRole.User,
            Active = true,
            EmailVerified = true,
            CreatedAt = DateTime.Now,
            LastLoginAt = DateTime.Now
        };
        _context.Users.Add(user);
        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            return new(null, "Tài khoản Gmail này vừa được tạo. Hãy thử đăng nhập lại bằng Google.");
        }

        await AttachPendingInvitationsAsync(user);
        return new(user, null);
    }

    public async Task<GoogleAccountResult> LinkGoogleAccountAsync(
        int userId, string email, string googleSubject, string? avatarUrl)
    {
        email = email.Trim().ToLowerInvariant();
        if (!IsGmailAddress(email) || string.IsNullOrWhiteSpace(googleSubject))
            return new(null, "Google không trả về Gmail hoặc mã tài khoản hợp lệ.");

        var user = await _context.Users.FirstOrDefaultAsync(u => u.Id == userId && u.Active);
        if (user == null) return new(null, "Không tìm thấy tài khoản đang đăng nhập.");
        if (!string.Equals(user.Email, email, StringComparison.OrdinalIgnoreCase))
            return new(null, "Gmail Google phải trùng với Gmail của tài khoản LifeHub đang đăng nhập.");

        var otherOwner = await _context.Users.AnyAsync(u => u.GoogleSubject == googleSubject && u.Id != userId);
        if (otherOwner) return new(null, "Tài khoản Google này đã được liên kết với một tài khoản LifeHub khác.");
        if (!string.IsNullOrWhiteSpace(user.GoogleSubject) && user.GoogleSubject != googleSubject)
            return new(null, "Tài khoản LifeHub đã liên kết với một tài khoản Google khác.");

        user.GoogleSubject = googleSubject;
        user.EmailVerified = true;
        user.AvatarUrl ??= NormalizeAvatar(avatarUrl);
        user.UpdatedAt = DateTime.Now;
        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            return new(null, "Tài khoản Google này vừa được liên kết ở nơi khác. Hãy đăng nhập lại.");
        }
        return new(user, null);
    }

    private string CreateUnusablePasswordHash(User user) =>
        _passwordHasher.HashPassword(user, Convert.ToBase64String(RandomNumberGenerator.GetBytes(48)));

    private static string NormalizeName(string? name, string email)
    {
        var normalized = name?.Trim();
        if (string.IsNullOrWhiteSpace(normalized)) normalized = email.Split('@')[0];
        return normalized.Length > 100 ? normalized[..100] : normalized;
    }

    private static string? NormalizeAvatar(string? avatarUrl) =>
        string.IsNullOrWhiteSpace(avatarUrl) ? null : avatarUrl[..Math.Min(avatarUrl.Length, 255)];

    private async Task AttachPendingInvitationsAsync(User user)
    {
        // Liên kết lời mời dự án được gửi trước khi người dùng đăng ký.
        var pendingInvitations = await _context.ProjectInvitations
            .Where(i => i.InvitedUserId == null && i.InvitedEmail == user.Email && i.Status == "pending" &&
                        (!i.ExpiresAt.HasValue || i.ExpiresAt > DateTime.Now))
            .ToListAsync();
        if (pendingInvitations.Count > 0)
        {
            var projectIds = pendingInvitations.Select(i => i.ProjectId).Distinct().ToArray();
            var projectNames = await _context.Projects.AsNoTracking().Where(p => projectIds.Contains(p.Id))
                .ToDictionaryAsync(p => p.Id, p => p.Name);
            var inviterIds = pendingInvitations.Select(i => i.InvitedBy).Distinct().ToArray();
            var inviterNames = await _context.Users.AsNoTracking().Where(u => inviterIds.Contains(u.Id))
                .ToDictionaryAsync(u => u.Id, u => u.FullName);

            foreach (var invitation in pendingInvitations)
            {
                invitation.InvitedUserId = user.Id;
                var inviterName = inviterNames.GetValueOrDefault(invitation.InvitedBy, "Một thành viên");
                var projectName = projectNames.GetValueOrDefault(invitation.ProjectId, "dự án");
                _context.Notifications.Add(new Notification
                {
                    UserId = user.Id,
                    Title = "Lời mời tham gia dự án",
                    Message = $"{inviterName} đã mời bạn tham gia dự án “{projectName}”.",
                    LinkUrl = $"/Project/Details/{invitation.ProjectId}",
                    NotificationType = "project_invitation",
                    RefType = "project_invitation",
                    RefId = invitation.Id,
                    CreatedAt = DateTime.Now
                });
            }

            await _context.SaveChangesAsync();
        }
    }

    // Kiểm tra thông tin đăng nhập
    public async Task<User?> ValidateUserAsync(
        string email,
        string password)
    {
        email = email.Trim().ToLowerInvariant();

        var user = await _context.Users
            .FirstOrDefaultAsync(u => u.Email == email);

        if (user == null || !user.Active)
            return null;

        if (!VerifyPassword(user, password))
            return null;

        // Cập nhật thời gian đăng nhập
        user.LastLoginAt = DateTime.Now;

        await _context.SaveChangesAsync();

        return user;
    }

    public async Task<string?> GetLockedReasonIfPasswordMatchesAsync(string email, string password)
    {
        email = email.Trim().ToLowerInvariant();
        var user = await _context.Users.AsNoTracking()
            .FirstOrDefaultAsync(u => u.Email == email && !u.Active);
        if (user == null || !VerifyPassword(user, password))
            return null;

        var token = $"[user:{user.Id}]";
        var details = await _context.SystemLogs.AsNoTracking()
            .Where(l => l.Action == "admin.user.lock" && l.Details != null && l.Details.Contains(token))
            .OrderByDescending(l => l.CreatedAt)
            .Select(l => l.Details)
            .FirstOrDefaultAsync();

        const string marker = "Lý do:";
        if (!string.IsNullOrWhiteSpace(details))
        {
            var idx = details.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
            if (idx >= 0)
            {
                var reason = details[(idx + marker.Length)..].Trim();
                if (!string.IsNullOrEmpty(reason)) return reason;
            }
        }
        return "Tài khoản của bạn hiện đang bị tạm khóa bởi quản trị viên.";
    }

    public async Task<PasswordResetOtpIssueResult> CreatePasswordResetOtpAsync(
        string email, int cooldownSeconds = 60, int expireMinutes = 10)
    {
        var normalizedEmail = email.Trim().ToLowerInvariant();
        var user = await _context.Users
            .FirstOrDefaultAsync(u => u.Email == normalizedEmail && u.Active);
        if (user == null)
            return new(false, string.Empty, null, null, 0);

        var now = DateTime.Now;
        var latestSent = await _context.UserTokens.AsNoTracking()
            .Where(t => t.UserId == user.Id && t.TokenType == ResetOtpTokenType)
            .OrderByDescending(t => t.CreatedAt)
            .Select(t => (DateTime?)t.CreatedAt)
            .FirstOrDefaultAsync();

        if (latestSent.HasValue)
        {
            var elapsed = (int)(now - latestSent.Value).TotalSeconds;
            if (elapsed >= 0 && elapsed < cooldownSeconds)
                return new(false, user.FullName, null, null, cooldownSeconds - elapsed);
        }

        var oldTokens = await _context.UserTokens
            .Where(t => t.UserId == user.Id && t.TokenType == ResetOtpTokenType && t.UsedAt == null)
            .ToListAsync();
        foreach (var old in oldTokens)
            old.UsedAt = now;

        var otp = GenerateOtpCode();
        var token = new UserToken
        {
            UserId = user.Id,
            TokenType = ResetOtpTokenType,
            TokenHash = HashToken(otp),
            ExpiresAt = now.AddMinutes(expireMinutes),
            CreatedAt = now
        };
        _context.UserTokens.Add(token);
        await _context.SaveChangesAsync();

        return new(true, user.FullName, otp, token.Id, 0);
    }

    public async Task<PasswordResetOtpIssueResult> CreateEmailVerifyOtpAsync(
        int userId, int cooldownSeconds = 60, int expireMinutes = 10)
    {
        var user = await _context.Users
            .FirstOrDefaultAsync(u => u.Id == userId && u.Active);
        if (user == null)
            return new(false, string.Empty, null, null, 0);

        var now = DateTime.Now;
        var latestSent = await _context.UserTokens.AsNoTracking()
            .Where(t => t.UserId == user.Id && t.TokenType == EmailVerifyOtpTokenType)
            .OrderByDescending(t => t.CreatedAt)
            .Select(t => (DateTime?)t.CreatedAt)
            .FirstOrDefaultAsync();

        if (latestSent.HasValue)
        {
            var elapsed = (int)(now - latestSent.Value).TotalSeconds;
            if (elapsed >= 0 && elapsed < cooldownSeconds)
                return new(false, user.FullName, null, null, cooldownSeconds - elapsed);
        }

        var oldTokens = await _context.UserTokens
            .Where(t => t.UserId == user.Id && t.TokenType == EmailVerifyOtpTokenType && t.UsedAt == null)
            .ToListAsync();
        foreach (var old in oldTokens)
            old.UsedAt = now;

        var otp = GenerateOtpCode();
        var token = new UserToken
        {
            UserId = user.Id,
            TokenType = EmailVerifyOtpTokenType,
            TokenHash = HashToken(otp),
            ExpiresAt = now.AddMinutes(expireMinutes),
            CreatedAt = now
        };
        _context.UserTokens.Add(token);
        await _context.SaveChangesAsync();

        return new(true, user.FullName, otp, token.Id, 0);
    }

    public async Task<(bool Succeeded, string? ErrorMessage)> VerifyEmailOtpAsync(
        int userId, string otpCode, bool invalidateOnFailure)
    {
        var user = await _context.Users.FirstOrDefaultAsync(u => u.Id == userId && u.Active);
        if (user == null)
            return (false, "Không tìm thấy tài khoản.");

        var now = DateTime.Now;
        var activeToken = await _context.UserTokens
            .Where(t => t.UserId == user.Id && t.TokenType == EmailVerifyOtpTokenType && t.UsedAt == null)
            .OrderByDescending(t => t.CreatedAt)
            .FirstOrDefaultAsync();

        if (activeToken == null || activeToken.ExpiresAt <= now)
            return (false, "Mã OTP đã hết hạn hoặc không còn hiệu lực. Vui lòng bấm gửi mã mới.");

        if (!VerifyTokenHash(otpCode, activeToken.TokenHash))
        {
            if (invalidateOnFailure)
            {
                activeToken.UsedAt = now;
                await _context.SaveChangesAsync();
            }
            return (false, "Mã OTP không chính xác.");
        }

        activeToken.UsedAt = now;
        user.EmailVerified = true;
        user.UpdatedAt = now;
        await _context.SaveChangesAsync();
        return (true, null);
    }

    public async Task InvalidateUserTokenAsync(int tokenId)
    {
        var token = await _context.UserTokens.FirstOrDefaultAsync(t => t.Id == tokenId && t.UsedAt == null);
        if (token == null) return;
        token.UsedAt = DateTime.Now;
        await _context.SaveChangesAsync();
    }

    public async Task<PasswordResetOtpVerifyResult> VerifyPasswordResetOtpAsync(
        string email, string otpCode, bool invalidateOnFailure)
    {
        var normalizedEmail = email.Trim().ToLowerInvariant();
        var user = await _context.Users
            .FirstOrDefaultAsync(u => u.Email == normalizedEmail && u.Active);
        if (user == null)
            return new(false, null, "Mã OTP không đúng hoặc đã hết hạn.");

        var now = DateTime.Now;
        var activeToken = await _context.UserTokens
            .Where(t => t.UserId == user.Id && t.TokenType == ResetOtpTokenType && t.UsedAt == null)
            .OrderByDescending(t => t.CreatedAt)
            .FirstOrDefaultAsync();

        if (activeToken == null || activeToken.ExpiresAt <= now)
            return new(false, null, "Mã OTP đã hết hạn hoặc không còn hiệu lực. Vui lòng yêu cầu mã mới.");

        if (!VerifyTokenHash(otpCode, activeToken.TokenHash))
        {
            if (invalidateOnFailure)
            {
                activeToken.UsedAt = now;
                await _context.SaveChangesAsync();
            }
            return new(false, null, "Mã OTP không chính xác.");
        }

        activeToken.UsedAt = now;

        var oldVerified = await _context.UserTokens
            .Where(t => t.UserId == user.Id && t.TokenType == ResetVerifiedTokenType && t.UsedAt == null)
            .ToListAsync();
        foreach (var old in oldVerified)
            old.UsedAt = now;

        var rawResetToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        _context.UserTokens.Add(new UserToken
        {
            UserId = user.Id,
            TokenType = ResetVerifiedTokenType,
            TokenHash = HashToken(rawResetToken),
            ExpiresAt = now.AddMinutes(10),
            CreatedAt = now
        });
        await _context.SaveChangesAsync();

        return new(true, rawResetToken, null);
    }

    public async Task<bool> HasValidResetTokenAsync(string email, string rawResetToken)
    {
        var normalizedEmail = email.Trim().ToLowerInvariant();
        var userId = await _context.Users.AsNoTracking()
            .Where(u => u.Email == normalizedEmail && u.Active)
            .Select(u => (int?)u.Id)
            .FirstOrDefaultAsync();
        if (!userId.HasValue) return false;

        var now = DateTime.Now;
        var token = await _context.UserTokens.AsNoTracking()
            .Where(t => t.UserId == userId.Value && t.TokenType == ResetVerifiedTokenType && t.UsedAt == null && t.ExpiresAt > now)
            .OrderByDescending(t => t.CreatedAt)
            .FirstOrDefaultAsync();

        return token != null && VerifyTokenHash(rawResetToken, token.TokenHash);
    }

    public async Task<(bool Succeeded, string? ErrorMessage)> ResetPasswordWithTokenAsync(
        string email, string rawResetToken, string newPassword, string? ipAddress)
    {
        var normalizedEmail = email.Trim().ToLowerInvariant();
        var user = await _context.Users
            .FirstOrDefaultAsync(u => u.Email == normalizedEmail && u.Active);
        if (user == null)
            return (false, "Phiên đặt lại mật khẩu không hợp lệ hoặc tài khoản không tồn tại.");

        var now = DateTime.Now;
        var token = await _context.UserTokens
            .Where(t => t.UserId == user.Id && t.TokenType == ResetVerifiedTokenType && t.UsedAt == null && t.ExpiresAt > now)
            .OrderByDescending(t => t.CreatedAt)
            .FirstOrDefaultAsync();

        if (token == null || !VerifyTokenHash(rawResetToken, token.TokenHash))
            return (false, "Phiên đặt lại mật khẩu đã hết hạn. Vui lòng thực hiện lại.");

        user.PasswordHash = _passwordHasher.HashPassword(user, newPassword);
        user.EmailVerified = true;
        user.UpdatedAt = now;
        token.UsedAt = now;

        _context.SystemLogs.Add(new SystemLog
        {
            UserId = user.Id,
            Action = "security",
            Details = "Đặt lại mật khẩu qua mã OTP Gmail",
            IpAddress = ipAddress,
            CreatedAt = now
        });

        await _context.SaveChangesAsync();
        return (true, null);
    }
}
