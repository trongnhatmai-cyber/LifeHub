
using LifeHub.DataAccessLayer;
using LifeHub.Models;
using LifeHub.Models.SystemManagement;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Data.SqlClient;
using System.Security.Cryptography;

namespace LifeHub.BusinessLogicLayer.Services;

public sealed record GoogleAccountResult(User? User, string? ErrorMessage);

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

    public async Task<GoogleAccountResult> CreateGoogleVerifiedAccountAsync(
        string email, string fullName, string passwordHash, string googleSubject, string? avatarUrl)
    {
        email = email.Trim().ToLowerInvariant();
        fullName = NormalizeName(fullName, email);
        if (!IsGmailAddress(email)) return new(null, "Chỉ chấp nhận tài khoản Gmail (@gmail.com).");
        if (string.IsNullOrWhiteSpace(googleSubject)) return new(null, "Google không trả về mã tài khoản hợp lệ.");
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
            return new(null, "Gmail này vừa được đăng ký. Hãy đăng nhập bằng Google.");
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
}
