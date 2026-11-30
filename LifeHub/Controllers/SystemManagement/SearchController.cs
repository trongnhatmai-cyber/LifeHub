using LifeHub.BusinessLogicLayer.SystemManagement;
using LifeHub.Extensions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LifeHub.Controllers
{
    /// <summary>
    /// Tìm kiếm toàn hệ thống (Ctrl + K trên Topbar). Trả JSON chia theo nhóm,
    /// mỗi nhóm tối đa 5 kết quả và chỉ gồm dữ liệu thuộc về người dùng đang đăng nhập.
    /// </summary>
    [Authorize]
    public class SearchController : Controller
    {
        private readonly SearchService _searchService;
        public SearchController(SearchService searchService) => _searchService = searchService;

        // GET /Search/Query?q=...
        [HttpGet]
        public async Task<IActionResult> Query(string? q)
        {
            var groups = await _searchService.SearchAsync(User.GetUserId(), q);
            return Json(new { groups });
        }
    }
}
