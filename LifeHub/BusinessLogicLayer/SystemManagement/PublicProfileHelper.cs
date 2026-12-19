using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;

namespace LifeHub.BusinessLogicLayer.SystemManagement;

/// <summary>
/// Tiện ích dùng chung cho Ảnh đại diện (Avatar) và Quyền hiển thị Hồ sơ cộng tác
/// giữa trang Cài đặt cá nhân và trang xem hồ sơ đồng đội.
/// </summary>
public static class PublicProfileHelper
{
    public const long MaxAvatarBytes = 2 * 1024 * 1024; // 2 MB

    public sealed record PrivacyFlags(
        bool Enabled,
        bool ShowBio,
        bool ShowLevel,
        bool ShowAchievements,
        bool ShowEmail);

    public static PrivacyFlags ParsePrivacy(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return new PrivacyFlags(Enabled: true, ShowBio: true, ShowLevel: true, ShowAchievements: true, ShowEmail: false);

        var set = new HashSet<string>(
            raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries),
            StringComparer.OrdinalIgnoreCase);

        if (set.Contains("locked") || !set.Contains("enabled"))
            return new PrivacyFlags(Enabled: false, ShowBio: false, ShowLevel: false, ShowAchievements: false, ShowEmail: false);

        return new PrivacyFlags(
            Enabled: true,
            ShowBio: set.Contains("bio"),
            ShowLevel: set.Contains("level"),
            ShowAchievements: set.Contains("achievements"),
            ShowEmail: set.Contains("email"));
    }

    public static string SerializePrivacy(bool enabled, bool showBio, bool showLevel, bool showAchievements, bool showEmail)
    {
        if (!enabled) return "locked";

        var tokens = new List<string> { "enabled" };
        if (showBio) tokens.Add("bio");
        if (showLevel) tokens.Add("level");
        if (showAchievements) tokens.Add("achievements");
        if (showEmail) tokens.Add("email");
        return string.Join(",", tokens);
    }

    /// <summary>
    /// Kiểm tra định dạng ảnh thực tế qua phần mở rộng và chữ ký byte đầu tệp (magic bytes) để tránh giả mạo file.
    /// </summary>
    public static async Task<(bool Ok, string? NormalizedExt, string? Error)> ValidateAvatarFileAsync(IFormFile? file)
    {
        if (file == null || file.Length == 0)
            return (false, null, "Vui lòng chọn một tệp ảnh từ máy tính của bạn.");

        if (file.Length > MaxAvatarBytes)
            return (false, null, "Ảnh đại diện không được vượt quá 2 MB.");

        var ext = Path.GetExtension(file.FileName)?.ToLowerInvariant();
        if (ext is not (".jpg" or ".jpeg" or ".png" or ".webp"))
            return (false, null, "Chỉ hỗ trợ ảnh định dạng JPG, PNG hoặc WebP.");

        var header = new byte[12];
        using var stream = file.OpenReadStream();
        var read = await stream.ReadAsync(header.AsMemory(0, header.Length));

        // PNG: 89 50 4E 47 0D 0A 1A 0A
        var isPng = read >= 8
            && header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47
            && header[4] == 0x0D && header[5] == 0x0A && header[6] == 0x1A && header[7] == 0x0A;

        // JPEG: FF D8 FF
        var isJpeg = read >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF;

        // WebP: RIFF....WEBP
        var isWebp = read >= 12
            && header[0] == 'R' && header[1] == 'I' && header[2] == 'F' && header[3] == 'F'
            && header[8] == 'W' && header[9] == 'E' && header[10] == 'B' && header[11] == 'P';

        if (!isPng && !isJpeg && !isWebp)
            return (false, null, "Nội dung tệp không phải ảnh JPG, PNG hoặc WebP hợp lệ.");

        var canonicalExt = isPng ? ".png" : isWebp ? ".webp" : ".jpg";
        return (true, canonicalExt, null);
    }
}
