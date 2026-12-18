using LifeHub.BusinessLogicLayer.SystemManagement;
using LifeHub.DataAccessLayer;
using LifeHub.Extensions;
using LifeHub.Models.ViewModels.SystemManagement;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LifeHub.Controllers;

/// <summary>
/// Trang xem Hồ sơ cộng tác giới hạn quyền riêng tư của thành viên chung Dự án hoặc Chia sẻ tài liệu.
/// Tách biệt hoàn toàn với trang /Settings/Profile cá nhân; chỉ hiển thị các mục chủ tài khoản cho phép.
/// </summary>
[Authorize]
[Route("Profile")]
public sealed class MemberProfileController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly AchievementService _achievements;

    public MemberProfileController(ApplicationDbContext context, AchievementService achievements)
    {
        _context = context;
        _achievements = achievements;
    }

    // GET: /Profile/Member/5
    [HttpGet("Member/{id:int}")]
    public async Task<IActionResult> Member(int id)
    {
        if (id <= 0) return NotFound();

        var viewerId = User.GetUserId();
        var isSelf = viewerId == id;
        var isAdmin = User.IsInRole("Admin");

        var target = await _context.Users.AsNoTracking()
            .Where(u => u.Id == id)
            .Select(u => new
            {
                u.Id,
                u.FullName,
                u.Email,
                u.AvatarUrl,
                u.Bio,
                u.Active,
                u.CreatedAt
            })
            .FirstOrDefaultAsync();

        if (target == null || (!target.Active && !isSelf && !isAdmin))
            return NotFound();

        // Chỉ cho phép xem hồ sơ của nhau nếu là chính mình, Admin, hoặc có Dự án / Mục chia sẻ chung
        var sharedProjectNames = new List<string>();
        var sharedItemCount = 0;

        if (!isSelf)
        {
            sharedProjectNames = await _context.Projects.AsNoTracking()
                .Where(p =>
                    (p.CreatedBy == viewerId || _context.ProjectMembers.Any(pm => pm.ProjectId == p.Id && pm.UserId == viewerId)) &&
                    (p.CreatedBy == id || _context.ProjectMembers.Any(pm => pm.ProjectId == p.Id && pm.UserId == id)))
                .OrderBy(p => p.Name)
                .Select(p => p.Name)
                .Distinct()
                .ToListAsync();

            sharedItemCount = await _context.SharedItems.AsNoTracking()
                .CountAsync(s =>
                    (s.OwnerId == viewerId && s.SharedWithUserId == id) ||
                    (s.OwnerId == id && s.SharedWithUserId == viewerId));
        }

        var canAccess = isSelf || isAdmin || sharedProjectNames.Count > 0 || sharedItemCount > 0;

        var rawPrivacy = await _context.UserSettings.AsNoTracking()
            .Where(s => s.UserId == id)
            .Select(s => s.PublicProfileOptions)
            .FirstOrDefaultAsync();
        var flags = PublicProfileHelper.ParsePrivacy(rawPrivacy);

        var vm = new CollaboratorProfileViewModel
        {
            TargetUserId = target.Id,
            FullName = target.FullName,
            AvatarUrl = target.AvatarUrl,
            MemberSince = target.CreatedAt,
            IsSelfPreview = isSelf,
            CanAccessProfile = canAccess,
            IsProfileLocked = !flags.Enabled,
            SharedProjectNames = sharedProjectNames,
            SharedItemCount = sharedItemCount
        };

        // Nếu chưa từng cộng tác hoặc chủ hồ sơ đã khóa hồ sơ cộng tác -> dừng ở mức tối giản
        if (canAccess && flags.Enabled)
        {
            vm.ShowBio = flags.ShowBio;
            vm.Bio = flags.ShowBio ? target.Bio : null;

            vm.ShowEmail = flags.ShowEmail;
            vm.Email = flags.ShowEmail ? target.Email : null;

            if (flags.ShowLevel || flags.ShowAchievements)
            {
                var ach = await _achievements.BuildPageViewModelAsync(id);
                if (flags.ShowLevel)
                {
                    vm.ShowLevel = true;
                    vm.RankLevel = ach.RankLevel;
                    vm.RankTitle = ach.RankTitle;
                    vm.RankIcon = ach.RankIcon;
                    vm.TotalPoints = ach.TotalPoints;
                    vm.CheckinStreak = ach.CheckinStreak;
                }
                if (flags.ShowAchievements)
                {
                    vm.ShowAchievements = true;
                    vm.EarnedBadges = ach.Items.Where(i => i.IsEarned).ToList();
                }
            }
        }

        ViewData["Title"] = isSelf ? "Xem trước Hồ sơ cộng tác" : $"Hồ sơ cộng tác · {target.FullName}";
        ViewData["ActivePage"] = isSelf ? "Settings" : "Project";
        return View("~/Views/Settings/MemberProfile.cshtml", vm);
    }
}
