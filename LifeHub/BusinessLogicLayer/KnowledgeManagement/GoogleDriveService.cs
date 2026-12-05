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
    private const string RootFolderName = "LifeHub";
    private const string FolderMimeType = "application/vnd.google-apps.folder";
    private readonly ApplicationDbContext _db;
    private readonly IHttpClientFactory _clients;
    private readonly IConfiguration _configuration;
    private readonly IDataProtector _protector;

    public static string BuildDriveViewUrl(string driveFileId)
        => $"https://drive.google.com/file/d/{Uri.EscapeDataString(driveFileId)}/view";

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

    public string BuildAuthorizationUrl(string state, string? redirectUri = null)
    {
        var clientId = GetClientId();
        var effectiveRedirect = ResolveRedirectUri(redirectUri);
        var query = new Dictionary<string, string>
        {
            ["client_id"] = clientId,
            ["redirect_uri"] = effectiveRedirect,
            ["response_type"] = "code",
            ["scope"] = DriveScope,
            ["access_type"] = "offline",
            ["prompt"] = "select_account consent",
            ["state"] = state
        };
        return "https://accounts.google.com/o/oauth2/v2/auth?" +
            string.Join("&", query.Select(x => $"{Uri.EscapeDataString(x.Key)}={Uri.EscapeDataString(x.Value)}"));
    }

    public async Task<bool> CompleteConnectionAsync(int userId, string code, string? redirectUri = null)
    {
        var response = await _clients.CreateClient().PostAsync("https://oauth2.googleapis.com/token",
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["code"] = code,
                ["client_id"] = GetClientId(),
                ["client_secret"] = GetClientSecret(),
                ["redirect_uri"] = ResolveRedirectUri(redirectUri),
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

    public async Task<string?> UploadAsync(int userId, string fileName, string mimeType, Stream content, string? folderName = null)
    {
        var accessToken = await GetAccessTokenAsync(userId);
        if (accessToken == null) return null;

        var parentFolderId = await ResolveTargetFolderIdAsync(accessToken, folderName);
        var metadataObj = string.IsNullOrWhiteSpace(parentFolderId)
            ? (object)new { name = fileName, description = "Tải lên từ LifeHub" }
            : new { name = fileName, description = "Tải lên từ LifeHub", parents = new[] { parentFolderId } };

        using var request = new HttpRequestMessage(HttpMethod.Post,
            "https://www.googleapis.com/upload/drive/v3/files?uploadType=multipart&fields=id,name,mimeType,size");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        var metadata = JsonSerializer.Serialize(metadataObj);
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

    public async Task<(byte[] Content, string? Name, string? MimeType)?> DownloadWithMetadataAsync(int userId, string driveFileId)
    {
        var accessToken = await GetAccessTokenAsync(userId);
        if (accessToken == null) return null;

        var client = _clients.CreateClient();
        string? driveName = null;
        string? driveMime = null;
        using (var metaReq = new HttpRequestMessage(HttpMethod.Get,
            $"https://www.googleapis.com/drive/v3/files/{Uri.EscapeDataString(driveFileId)}?fields=name,mimeType"))
        {
            metaReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
            using var metaRes = await client.SendAsync(metaReq);
            if (metaRes.IsSuccessStatusCode)
            {
                using var metaJson = JsonDocument.Parse(await metaRes.Content.ReadAsStreamAsync());
                driveName = metaJson.RootElement.TryGetProperty("name", out var n) ? n.GetString() : null;
                driveMime = metaJson.RootElement.TryGetProperty("mimeType", out var m) ? m.GetString() : null;
            }
        }

        using var req = new HttpRequestMessage(HttpMethod.Get,
            $"https://www.googleapis.com/drive/v3/files/{Uri.EscapeDataString(driveFileId)}?alt=media");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        using var res = await client.SendAsync(req);
        if (!res.IsSuccessStatusCode) return null;
        var bytes = await res.Content.ReadAsByteArrayAsync();
        return (bytes, driveName, driveMime);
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
                ["client_id"] = GetClientId(),
                ["client_secret"] = GetClientSecret(),
                ["refresh_token"] = refreshToken,
                ["grant_type"] = "refresh_token"
            }));
        if (!response.IsSuccessStatusCode) return null;
        using var json = JsonDocument.Parse(await response.Content.ReadAsStreamAsync());
        return json.RootElement.TryGetProperty("access_token", out var access) ? access.GetString() : null;
    }

    private async Task<string?> ResolveTargetFolderIdAsync(string accessToken, string? subFolderName)
    {
        try
        {
            var rootId = await EnsureFolderAsync(accessToken, RootFolderName, null);
            if (string.IsNullOrWhiteSpace(rootId)) return null;
            if (string.IsNullOrWhiteSpace(subFolderName)) return rootId;
            return await EnsureFolderAsync(accessToken, subFolderName.Trim(), rootId) ?? rootId;
        }
        catch (HttpRequestException)
        {
            return null;
        }
    }

    private async Task<string?> EnsureFolderAsync(string accessToken, string folderName, string? parentId)
    {
        var escapedName = folderName.Replace("'", "\\'");
        var query = string.IsNullOrWhiteSpace(parentId)
            ? $"name = '{escapedName}' and mimeType = '{FolderMimeType}' and trashed = false"
            : $"name = '{escapedName}' and mimeType = '{FolderMimeType}' and '{parentId}' in parents and trashed = false";

        var client = _clients.CreateClient();
        using (var searchReq = new HttpRequestMessage(HttpMethod.Get,
            $"https://www.googleapis.com/drive/v3/files?q={Uri.EscapeDataString(query)}&fields=files(id)&pageSize=1"))
        {
            searchReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
            using var searchRes = await client.SendAsync(searchReq);
            if (searchRes.IsSuccessStatusCode)
            {
                using var searchJson = JsonDocument.Parse(await searchRes.Content.ReadAsStreamAsync());
                if (searchJson.RootElement.TryGetProperty("files", out var files) &&
                    files.ValueKind == JsonValueKind.Array && files.GetArrayLength() > 0 &&
                    files[0].TryGetProperty("id", out var foundId))
                {
                    return foundId.GetString();
                }
            }
        }

        var payload = string.IsNullOrWhiteSpace(parentId)
            ? (object)new { name = folderName, mimeType = FolderMimeType }
            : new { name = folderName, mimeType = FolderMimeType, parents = new[] { parentId } };
        using var createReq = new HttpRequestMessage(HttpMethod.Post,
            "https://www.googleapis.com/drive/v3/files?fields=id");
        createReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        createReq.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
        using var createRes = await client.SendAsync(createReq);
        if (!createRes.IsSuccessStatusCode) return null;
        using var createJson = JsonDocument.Parse(await createRes.Content.ReadAsStreamAsync());
        return createJson.RootElement.TryGetProperty("id", out var createdId) ? createdId.GetString() : null;
    }

    private string GetClientId() => RequiredSettingWithFallback("GoogleDrive:ClientId", "Authentication:Google:ClientId");

    private string GetClientSecret() => RequiredSettingWithFallback("GoogleDrive:ClientSecret", "Authentication:Google:ClientSecret");

    private string ResolveRedirectUri(string? fallbackRedirectUri)
    {
        var configured = _configuration["GoogleDrive:RedirectUri"];
        if (!string.IsNullOrWhiteSpace(configured)) return configured;
        if (!string.IsNullOrWhiteSpace(fallbackRedirectUri)) return fallbackRedirectUri;
        throw new InvalidOperationException("Thiếu cấu hình GoogleDrive:RedirectUri.");
    }

    private string RequiredSettingWithFallback(string primaryKey, string fallbackKey)
    {
        var primary = _configuration[primaryKey];
        if (!string.IsNullOrWhiteSpace(primary)) return primary;
        var fallback = _configuration[fallbackKey];
        if (!string.IsNullOrWhiteSpace(fallback)) return fallback;
        throw new InvalidOperationException($"Thiếu cấu hình {primaryKey}.");
    }
}
