/* =====================================================================
   SYSTEM-SETTINGS.JS - các trang Cài đặt chung (Views/Settings/*)
   Chỉ xử lý tương tác ở trình duyệt: tìm mục cài đặt, xem thử và nhớ giao diện,
   lọc nhật ký, tự gửi form đổi quyền, xác nhận trước khi thu hồi, kiểm tra mật khẩu.
   Mọi dữ liệu và quyền hạn do server (SettingsController) quyết định.
   ===================================================================== */
(function () {
    "use strict";

    var page = document.getElementById("settingsPage");
    if (!page) return;

    function norm(s) {
        return (s || "").toString().toLowerCase().normalize("NFD").replace(/[\u0300-\u036f]/g, "").replace(/đ/g, "d");
    }

    /* ---------- Tổng quan: tìm mục cài đặt ---------- */
    var searchBox = document.getElementById("settingsSearch");
    var cards = Array.prototype.slice.call(page.querySelectorAll(".settings-link-card"));
    var noMatch = document.getElementById("settingsNoMatch");
    if (searchBox) {
        searchBox.addEventListener("input", function () {
            var q = norm(searchBox.value.trim());
            var shown = 0;
            cards.forEach(function (c) {
                var ok = !q || norm(c.getAttribute("data-keywords")).indexOf(q) !== -1;
                c.hidden = !ok;
                if (ok) shown++;
            });
            if (noMatch) noMatch.hidden = shown !== 0;
        });
    }

    /* ---------- Giao diện: xem thử ngay và nhớ lựa chọn trên trình duyệt ---------- */
    var appearance = document.getElementById("appearanceForm");
    if (appearance) {
        var saved = appearance.getAttribute("data-saved-theme") === "dark" ? "dark" : "light";
        var api = window.LifeHub || {};

        // Máy chủ là nguồn đúng: đồng bộ lại localStorage theo giá trị đã lưu trong tài khoản.
        if (api.applyTheme) api.applyTheme(saved, true);

        appearance.querySelectorAll('input[name="ThemeMode"]').forEach(function (r) {
            r.addEventListener("change", function () {
                if (api.applyTheme) api.applyTheme(r.value, false);   // xem thử, chưa lưu
            });
        });

        appearance.addEventListener("submit", function () {
            var picked = appearance.querySelector('input[name="ThemeMode"]:checked');
            if (picked && api.applyTheme) api.applyTheme(picked.value, true);
        });
    }

    /* ---------- Nhật ký: lọc theo loại, thời gian, từ khóa ---------- */
    var logTable = document.getElementById("logTable");
    if (logTable) {
        var rows = Array.prototype.slice.call(logTable.querySelectorAll("tbody tr"));
        var logSearch = document.getElementById("logSearch");
        var logRange = document.getElementById("logRange");
        var logNoMatch = document.getElementById("logNoMatch");
        var chips = Array.prototype.slice.call(page.querySelectorAll(".settings-chip"));
        var group = "all";

        var applyLog = function () {
            var q = norm(logSearch ? logSearch.value.trim() : "");
            var days = parseFloat(logRange ? logRange.value : "0") || 0;
            var shown = 0;
            rows.forEach(function (tr) {
                var ok = (group === "all" || tr.getAttribute("data-group") === group) &&
                         (!days || parseFloat(tr.getAttribute("data-age")) <= days) &&
                         (!q || norm(tr.getAttribute("data-search")).indexOf(q) !== -1);
                tr.hidden = !ok;
                if (ok) shown++;
            });
            if (logNoMatch) logNoMatch.hidden = shown !== 0;
        };

        chips.forEach(function (c) {
            c.addEventListener("click", function () {
                group = c.getAttribute("data-group");
                chips.forEach(function (x) {
                    var on = x === c;
                    x.classList.toggle("active", on);
                    x.setAttribute("aria-pressed", on ? "true" : "false");
                });
                applyLog();
            });
        });
        if (logSearch) logSearch.addEventListener("input", applyLog);
        if (logRange) logRange.addEventListener("change", applyLog);
    }

    /* ---------- Chia sẻ: đổi quyền tự gửi form, thu hồi có xác nhận ---------- */
    page.querySelectorAll("select[data-autosubmit]").forEach(function (s) {
        s.addEventListener("change", function () { s.form.submit(); });
    });
    page.querySelectorAll("form[data-confirm]").forEach(function (f) {
        f.addEventListener("submit", function (e) {
            if (!window.confirm(f.getAttribute("data-confirm"))) e.preventDefault();
        });
    });

    /* ---------- Kiểm tra hợp lệ chuẩn LifeHub cho toàn bộ form Cài đặt ---------- */
    if (window.LifeHub && typeof window.LifeHub.markRequiredLabels === "function") {
        window.LifeHub.markRequiredLabels(page);
    }
    page.querySelectorAll("form.settings-form").forEach(function (form) {
        form.addEventListener("submit", function (e) {
            if (window.LifeHub && typeof window.LifeHub.validateForm === "function" && !window.LifeHub.validateForm(form)) {
                e.preventDefault();
            }
        });
    });

    /* ---------- Bảo mật: kiểm tra nhanh trước khi gửi (server vẫn kiểm tra lại) ---------- */
    var pwForm = document.getElementById("passwordForm");
    if (pwForm) {
        var errBox = document.getElementById("passwordError");
        pwForm.addEventListener("submit", function (e) {
            var a = document.getElementById("NewPassword").value;
            var b = document.getElementById("ConfirmPassword").value;
            var msg = "";
            if (a.length < 8) msg = "Mật khẩu mới phải có ít nhất 8 ký tự.";
            else if (a !== b) msg = "Mật khẩu nhập lại chưa trùng khớp.";
            if (msg) {
                e.preventDefault();
                errBox.textContent = msg;
                errBox.hidden = false;
                if (window.LifeHub && window.LifeHub.toast) window.LifeHub.toast(msg, "error");
            }
        });
    }

    /* ---------- Trợ giúp: Góp ý & Báo lỗi (server vẫn kiểm tra lại) ---------- */
    var fbForm = document.getElementById("feedbackForm");
    if (fbForm) {
        var fbTitle = document.getElementById("FeedbackTitle");
        var fbContent = document.getElementById("FeedbackContent");
        var fbCount = document.getElementById("feedbackCount");
        var fbError = document.getElementById("feedbackError");
        fbContent.addEventListener("input", function () { fbCount.textContent = fbContent.value.length; });
        fbForm.addEventListener("submit", function (e) {
            var msg = "";
            if (fbTitle.value.trim().length < 5) msg = "Tiêu đề cần có ít nhất 5 ký tự.";
            else if (fbContent.value.trim().length < 10) msg = "Nội dung chi tiết cần có ít nhất 10 ký tự.";
            if (msg) {
                e.preventDefault();
                fbError.textContent = msg;
                fbError.hidden = false;
                if (window.LifeHub && window.LifeHub.toast) window.LifeHub.toast(msg, "error");
            }
        });
    }

    /* Trợ giúp: mở sẵn phản hồi được trỏ tới bằng #feedback-ID (liên kết từ thông báo) */
    (function () {
        var m = /^#feedback-(\d+)$/.exec(location.hash);
        var el = m && document.getElementById("feedback-" + m[1]);
        if (el && el.tagName === "DETAILS") { el.open = true; el.scrollIntoView({ block: "center" }); }
    })();

    /* ---------- Thành tựu: nhấp vào thẻ huy hiệu hoặc thẻ cấp bậc để xem chi tiết ---------- */
    var achModal = document.getElementById("achievementDetailModal");
    var rankModal = document.getElementById("rankTiersModal");
    if (achModal || rankModal) {
        var mTitle = document.getElementById("achModalTitle");
        var mDesc = document.getElementById("achModalDesc");
        var mIcon = document.getElementById("achModalIcon");
        var mPoints = document.getElementById("achModalPoints");
        var mStatus = document.getElementById("achModalStatus");
        var mBar = document.getElementById("achModalBar");

        document.addEventListener("click", function (e) {
            if (rankModal && e.target.closest("[data-open-ranks]")) {
                rankModal.hidden = false;
                return;
            }
            if (rankModal && e.target.closest("[data-rank-close]")) {
                rankModal.hidden = true;
                return;
            }
            var card = achModal ? e.target.closest("[data-ach-detail]") : null;
            if (card) {
                if (mTitle) mTitle.textContent = card.dataset.title || "—";
                if (mDesc) mDesc.textContent = card.dataset.desc || "—";
                if (mIcon) mIcon.textContent = card.dataset.icon || "★";
                if (mPoints) mPoints.textContent = card.dataset.points || "+0 điểm";
                if (mStatus) mStatus.textContent = card.dataset.status || "—";
                if (mBar) mBar.style.width = (card.dataset.progress || "0") + "%";
                achModal.hidden = false;
                return;
            }
            if (achModal && e.target.closest("[data-ach-close]")) {
                achModal.hidden = true;
            }
        });
        document.addEventListener("keydown", function (e) {
            if (e.key !== "Escape") return;
            if (achModal && !achModal.hidden) achModal.hidden = true;
            if (rankModal && !rankModal.hidden) rankModal.hidden = true;
        });
    }
})();
