using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using LifeHub.DataAccessLayer;
using LifeHub.Models.KnowledgeManagement;
using LifeHub.Models.SystemManagement;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

namespace LifeHub.BusinessLogicLayer.KnowledgeManagement;

public sealed class GoogleDriveService
{
    private const string DriveScope = "https://www.googleapis.com/auth/drive.file";
    private readonly ApplicationDbContext _db;
    private readonly IHttpClientFactory _clients;
    private readonly IConfiguration _configuration;
    private readonly IDataProtector _protector;

    public GoogleDriveService(ApplicationDbContext db, IHttpClientFactory clients,
        IConfiguration configuration, IDataProtectionProvider protectionProvider)
    {
        _db = db;
        _clients = clients;
        _configuration = configuration;
        _protector = protectionProvider.CreateProtector("LifeHub.GoogleDrive.RefreshToken.v1");
    }

    public Task<bool> IsConnectedAsync(int userId) =>
        _db.GoogleDriveConnections.AsNoTracking().AnyAsync(x => x.UserId == userId);

    public async Task<string> CreateStateAsync(int userId)
    {
        var oldStates = await _db.UserTokens.Where(x => x.UserId == userId && x.TokenType == "DriveState")
            .ToListAsync();
        _db.UserTokens.RemoveRange(oldStates);
        var state = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
            .TrimEnd('=').Replace('+', '-').Replace('/', '_');
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(state)));
        _db.UserTokens.Add(new UserToken
        {
            UserId = userId,
            TokenType = "DriveState",
            TokenHash = hash,
            ExpiresAt = DateTime.UtcNow.AddMinutes(10),
            CreatedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();
        return state;
    }

    public async Task<bool> ConsumeStateAsync(int userId, string? state)
    {
        if (string.IsNullOrWhiteSpace(state)) return false;
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(state)));
        var row = await _db.UserTokens.FirstOrDefaultAsync(x => x.UserId == userId &&
            x.TokenType == "DriveState" && x.TokenHash == hash && x.UsedAt == null && x.ExpiresAt > DateTime.UtcNow);
        if (row == null) return false;
        row.UsedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        return true;
    }

    public string BuildAuthorizationUrl(string state)
    {
        var clientId = RequiredSetting("GoogleDrive:ClientId");
        var redirectUri = RequiredSetting("GoogleDrive:RedirectUri");
        var query = new Dictionary<string, string>
        {
            ["client_id"] = clientId,
            ["redirect_uri"] = redirectUri,
            ["response_type"] = "code",
            ["scope"] = DriveScope,
            ["access_type"] = "offline",
            ["prompt"] = "consent",
            ["state"] = state
        };
        return "https://accounts.google.com/o/oauth2/v2/auth?" +
            string.Join("&", query.Select(x => $"{Uri.EscapeDataString(x.Key)}={Uri.EscapeDataString(x.Value)}"));
    }

    public async Task<bool> CompleteConnectionAsync(int userId, string code)
    {
        var response = await _clients.CreateClient().PostAsync("https://oauth2.googleapis.com/token",
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["code"] = code,
                ["client_id"] = RequiredSetting("GoogleDrive:ClientId"),
                ["client_secret"] = RequiredSetting("GoogleDrive:ClientSecret"),
                ["redirect_uri"] = RequiredSetting("GoogleDrive:RedirectUri"),
                ["grant_type"] = "authorization_code"
            }));
        if (!response.IsSuccessStatusCode) return false;
        using var json = JsonDocument.Parse(await response.Content.ReadAsStreamAsync());
        var refreshToken = json.RootElement.TryGetProperty("refresh_token", out var token)
            ? token.GetString() : null;
        var existing = await _db.GoogleDriveConnections.FirstOrDefaultAsync(x => x.UserId == userId);
        if (string.IsNullOrWhiteSpace(refreshToken) && existing == null) return false;
        var now = DateTime.UtcNow;
        if (existing == null)
        {
            _db.GoogleDriveConnections.Add(new GoogleDriveConnection
            {
                UserId = userId,
                EncryptedRefreshToken = _protector.Protect(refreshToken!),
                ConnectedAt = now,
                UpdatedAt = now
            });
        }
        else
        {
            if (!string.IsNullOrWhiteSpace(refreshToken))
                existing.EncryptedRefreshToken = _protector.Protect(refreshToken);
            existing.UpdatedAt = now;
        }
        await _db.SaveChangesAsync();
        return true;
    }

    public async Task<string?> UploadAsync(int userId, string fileName, string mimeType, Stream content)
    {
        var accessToken = await GetAccessTokenAsync(userId);
        if (accessToken == null) return null;

        using var request = new HttpRequestMessage(HttpMethod.Post,
            "https://www.googleapis.com/upload/drive/v3/files?uploadType=multipart&fields=id,name,mimeType,size");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        var metadata = JsonSerializer.Serialize(new { name = fileName, description = "Tải lên từ LifeHub" });
        var multipart = new MultipartContent("related");
        var metadataPart = new StringContent(metadata, Encoding.UTF8, "application/json");
        var filePart = new StreamContent(content);
        filePart.Headers.ContentType = MediaTypeHeaderValue.Parse(string.IsNullOrWhiteSpace(mimeType)
            ? "application/octet-stream" : mimeType);
        multipart.Add(metadataPart);
        multipart.Add(filePart);
        request.Content = multipart;
        using var response = await _clients.CreateClient().SendAsync(request);
        if (!response.IsSuccessStatusCode) return null;
        using var json = JsonDocument.Parse(await response.Content.ReadAsStreamAsync());
        return json.RootElement.TryGetProperty("id", out var id) ? id.GetString() : null;
    }

    public async Task<byte[]?> DownloadAsync(int userId, string driveFileId)
    {
        var accessToken = await GetAccessTokenAsync(userId);
        if (accessToken == null) return null;
        using var request = new HttpRequestMessage(HttpMethod.Get,
            $"https://www.googleapis.com/drive/v3/files/{Uri.EscapeDataString(driveFileId)}?alt=media");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        using var response = await _clients.CreateClient().SendAsync(request);
        if (!response.IsSuccessStatusCode) return null;
        return await response.Content.ReadAsByteArrayAsync();
    }

    public async Task<bool> DeleteFileAsync(int userId, string driveFileId)
    {
        var accessToken = await GetAccessTokenAsync(userId);
        if (accessToken == null) return false;
        using var request = new HttpRequestMessage(HttpMethod.Delete,
            $"https://www.googleapis.com/drive/v3/files/{Uri.EscapeDataString(driveFileId)}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        using var response = await _clients.CreateClient().SendAsync(request);
        return response.IsSuccessStatusCode || response.StatusCode == System.Net.HttpStatusCode.NotFound;
    }

    public async Task DisconnectAsync(int userId)
    {
        var connection = await _db.GoogleDriveConnections.FirstOrDefaultAsync(x => x.UserId == userId);
        if (connection == null) return;
        try
        {
            var refreshToken = _protector.Unprotect(connection.EncryptedRefreshToken);
            await _clients.CreateClient().PostAsync("https://oauth2.googleapis.com/revoke",
                new FormUrlEncodedContent(new Dictionary<string, string> { ["token"] = refreshToken }));
        }
        catch (Exception ex) when (ex is HttpRequestException or System.Security.Cryptography.CryptographicException)
        {
            // Ngắt liên kết trong LifeHub vẫn phải hoàn tất nếu Google đang tạm thời không truy cập được.
        }
        _db.GoogleDriveConnections.Remove(connection);
        await _db.SaveChangesAsync();
    }

    private async Task<string?> GetAccessTokenAsync(int userId)
    {
        var connection = await _db.GoogleDriveConnections.AsNoTracking()
            .FirstOrDefaultAsync(x => x.UserId == userId);
        if (connection == null) return null;
        var refreshToken = _protector.Unprotect(connection.EncryptedRefreshToken);
        var response = await _clients.CreateClient().PostAsync("https://oauth2.googleapis.com/token",
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["client_id"] = RequiredSetting("GoogleDrive:ClientId"),
                ["client_secret"] = RequiredSetting("GoogleDrive:ClientSecret"),
                ["refresh_token"] = refreshToken,
                ["grant_type"] = "refresh_token"
            }));
        if (!response.IsSuccessStatusCode) return null;
        using var json = JsonDocument.Parse(await response.Content.ReadAsStreamAsync());
        return json.RootElement.TryGetProperty("access_token", out var access) ? access.GetString() : null;
    }

    private string RequiredSetting(string key) =>
        !string.IsNullOrWhiteSpace(_configuration[key])
            ? _configuration[key]!
            : throw new InvalidOperationException($"Thiếu cấu hình {key}.");
}
