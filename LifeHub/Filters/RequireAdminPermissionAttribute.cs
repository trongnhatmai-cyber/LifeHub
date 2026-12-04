using LifeHub.DataAccessLayer;
using LifeHub.Extensions;
using LifeHub.Models;
using LifeHub.Models.SystemManagement;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;

namespace LifeHub.Filters;

/// <summary>
/// Kiểm tra quyền chi tiết của Admin trực tiếp từ database ở mỗi request
/// để mọi thay đổi bật/tắt quyền do Super Admin thực hiện có hiệu lực ngay lập tức.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class RequireAdminPermissionAttribute : TypeFilterAttribute
{
    public RequireAdminPermissionAttribute(string permissionKey) : base(typeof(RequireAdminPermissionFilter))
    {
        Arguments = new object[] { permissionKey };
    }

    private sealed class RequireAdminPermissionFilter : IAsyncAuthorizationFilter
    {
        private readonly ApplicationDbContext _context;
        private readonly string _permissionKey;

        public RequireAdminPermissionFilter(ApplicationDbContext context, string permissionKey)
        {
            _context = context;
            _permissionKey = permissionKey;
        }

        public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
        {
            var userId = context.HttpContext.User.GetUserId();
            if (userId <= 0)
            {
                context.Result = new ForbidResult();
                return;
            }

            var account = await _context.Users
                .AsNoTracking()
                .Where(u => u.Id == userId)
                .Select(u => new { u.Active, u.Role, u.IsSuperAdmin, u.AdminPermissions })
                .FirstOrDefaultAsync();

            if (account == null || !account.Active || account.Role != UserRole.Admin)
            {
                context.Result = new ForbidResult();
                return;
            }

            if (!AdminPermissions.HasPermission(account.IsSuperAdmin, account.AdminPermissions, _permissionKey))
            {
                context.Result = new ForbidResult();
            }
        }
    }
}
