/* =====================================================================
   LIFEHUB.JS - tương tác giao diện dùng chung cho toàn hệ thống.
   Gồm: đổi chế độ Sáng / Tối, menu thả xuống (thông báo, tài khoản) và tìm kiếm toàn hệ thống (Ctrl + K).
   Không chứa nghiệp vụ và không tạo nguồn dữ liệu (dữ liệu do C# cung cấp).
   ===================================================================== */
(function () {
    "use strict";

    const THEME_KEY = "lifehub_theme";
    const root = document.documentElement;
    const toggle = document.getElementById("themeToggle");

    function readSavedTheme() {
        try { return localStorage.getItem(THEME_KEY); } catch (e) { return null; }
    }

    function applyTheme(theme, save) {
        const t = theme === "dark" ? "dark" : "light";
        root.setAttribute("data-theme", t);
        document.body.setAttribute("data-theme", t);

        if (save) {
            try { localStorage.setItem(THEME_KEY, t); } catch (e) { /* storage bị chặn: bỏ qua */ }
        }

        if (toggle) {
            // Nút là icon (mặt trăng / mặt trời do CSS đổi theo data-theme), chỉ cập nhật nhãn cho trình đọc màn hình.
            toggle.setAttribute("aria-pressed", String(t === "dark"));
            toggle.setAttribute("aria-label", t === "dark" ? "Chuyển sang chế độ sáng" : "Chuyển sang chế độ tối");
            toggle.title = t === "dark" ? "Chế độ sáng" : "Chế độ tối";
        }
    }

    // Cho trang Cài đặt > Giao diện dùng lại cùng cơ chế đổi theme (không cần reload).
    window.LifeHub = window.LifeHub || {};
    window.LifeHub.applyTheme = applyTheme;
    window.LifeHub.clearSavedTheme = function () {
        try { localStorage.removeItem(THEME_KEY); } catch (e) { /* bỏ qua */ }
    };

    // Ưu tiên lựa chọn đã lưu; chưa có thì theo cài đặt màu của hệ điều hành.
    const prefersDark = window.matchMedia && window.matchMedia("(prefers-color-scheme: dark)").matches;
    applyTheme(readSavedTheme() || (prefersDark ? "dark" : "light"), false);

    if (toggle) {
        toggle.addEventListener("click", function () {
            const current = root.getAttribute("data-theme") || "light";
            const next = current === "dark" ? "light" : "dark";
            applyTheme(next, true);

            // Nếu đang mở trang Cài đặt → Giao diện, đồng bộ luôn nút radio trên màn hình
            const appearanceForm = document.getElementById("appearanceForm");
            if (appearanceForm) {
                appearanceForm.setAttribute("data-saved-theme", next);
                const radio = appearanceForm.querySelector('input[name="ThemeMode"][value="' + next + '"]');
                if (radio) radio.checked = true;
            }

            const topbar = document.querySelector(".topbar");
            const themeUrl = topbar && topbar.getAttribute("data-url-theme");
            const tokenInput = document.querySelector("#lhTokenForm input[name='__RequestVerificationToken']");
            if (themeUrl && tokenInput) {
                const body = new URLSearchParams();
                body.set("themeMode", next);
                body.set("__RequestVerificationToken", tokenInput.value);
                fetch(themeUrl, {
                    method: "POST",
                    headers: { "Content-Type": "application/x-www-form-urlencoded; charset=UTF-8" },
                    body: body.toString(),
                    credentials: "same-origin",
                    keepalive: true
                }).catch(function () { /* bỏ qua lỗi mạng tạm thời */ });
            }
        });
    }
})();

/* Sidebar: bấm tên menu cha thì chuyển trang (không toggle); bấm mũi tên thì đóng/mở. */
(function () {
    "use strict";
    document.querySelectorAll(".app .menu-parent").forEach(function (summary) {
        summary.addEventListener("click", function (e) {
            if (e.target.closest(".menu-parent-link")) {
                e.stopPropagation();
            }
        });
        var link = summary.querySelector(".menu-parent-link");
        if (link) {
            link.addEventListener("click", function (e) {
                // chặn hành vi toggle mặc định của <summary>, vẫn cho thẻ <a> điều hướng
                e.stopPropagation();
            });
        }
    });

    // Accordion: mở một nhóm thì tự đóng các nhóm khác để sidebar không bị dài ra.
    var groups = document.querySelectorAll(".app .menu-group");
    groups.forEach(function (group) {
        group.addEventListener("toggle", function () {
            if (!group.open) return;
            groups.forEach(function (other) {
                if (other !== group && other.open) other.open = false;
            });
        });
    });
})();

/* =====================================================================
   TOPBAR: menu thả xuống, chuông thông báo, tìm kiếm toàn hệ thống (Ctrl + K)
   Dữ liệu lấy từ server qua các URL khai báo ở data-url-* của <header class="topbar">.
   Nội dung từ server luôn đưa vào bằng textContent, không dùng innerHTML.
   ===================================================================== */
(function () {
    "use strict";

    var bar = document.querySelector(".app .topbar");
    if (!bar) return;

    var URL_RECENT = bar.getAttribute("data-url-recent");
    var URL_MARK_READ = bar.getAttribute("data-url-markread");
    var URL_MARK_ALL = bar.getAttribute("data-url-markall");
    var URL_SEARCH = bar.getAttribute("data-url-search");
    var SVG_NS = "http://www.w3.org/2000/svg";

    function el(tag, cls, text) {
        var n = document.createElement(tag);
        if (cls) n.className = cls;
        if (text != null) n.textContent = text;
        return n;
    }
    function icon(name, cls) {
        var s = document.createElementNS(SVG_NS, "svg");
        s.setAttribute("class", "lh-ico" + (cls ? " " + cls : ""));
        var u = document.createElementNS(SVG_NS, "use");
        u.setAttribute("href", "#i-" + name);
        s.appendChild(u);
        return s;
    }
    function token() {
        var i = document.querySelector('#lhTokenForm input[name="__RequestVerificationToken"]');
        return i ? i.value : "";
    }
    function post(url, data) {
        var fd = new FormData();
        fd.append("__RequestVerificationToken", token());
        Object.keys(data || {}).forEach(function (k) { fd.append(k, data[k]); });
        return fetch(url, { method: "POST", body: fd, credentials: "same-origin", headers: { "X-Requested-With": "XMLHttpRequest" } });
    }
    function getJson(url) {
        return fetch(url, { credentials: "same-origin", redirect: "manual", headers: { "Accept": "application/json" } })
            .then(function (r) { return r.ok ? r.json() : null; })
            .catch(function () { return null; });
    }

    /* ---------- 1. Menu thả xuống (thông báo, tài khoản) ---------- */
    var menus = [
        { btn: document.getElementById("lhNotifBtn"), pop: document.getElementById("lhNotifPop") },
        { btn: document.getElementById("lhUserBtn"), pop: document.getElementById("lhUserPop") }
    ].filter(function (m) { return m.btn && m.pop; });

    function closeMenus(except) {
        menus.forEach(function (m) {
            if (m === except) return;
            m.pop.hidden = true;
            m.btn.setAttribute("aria-expanded", "false");
        });
    }
    menus.forEach(function (m) {
        m.btn.addEventListener("click", function (e) {
            e.stopPropagation();
            var open = m.pop.hidden;
            closeMenus(m);
            m.pop.hidden = !open;
            m.btn.setAttribute("aria-expanded", String(open));
            if (open && m.btn.id === "lhNotifBtn") loadNotifications();
        });
        m.pop.addEventListener("click", function (e) { e.stopPropagation(); });
    });
    document.addEventListener("click", function () { closeMenus(null); });

    /* ---------- 2. Thông báo ---------- */
    function setBadge(n) {
        document.querySelectorAll("[data-lh-unread]").forEach(function (b) {
            b.textContent = n > 99 ? "99+" : String(n);
            b.hidden = n <= 0;
        });
    }

    function renderNotifications(data) {
        var list = document.getElementById("lhNotifList");
        if (!list) return;
        list.textContent = "";
        if (!data || !data.items || data.items.length === 0) {
            list.appendChild(el("p", "lh-pop-empty", "Bạn chưa có thông báo nào."));
            return;
        }
        data.items.forEach(function (n) {
            var row = el("button", "lh-notif" + (n.unread ? " is-unread" : ""));
            row.type = "button";

            var tone = el("span", "lh-tone tone-" + n.tone);
            tone.appendChild(icon(n.icon));
            var body = el("div", "lh-notif-body");
            body.appendChild(el("strong", null, n.title));
            body.appendChild(el("span", null, n.message));
            body.appendChild(el("small", null, n.time));

            row.appendChild(tone);
            row.appendChild(body);
            if (n.unread) row.appendChild(el("span", "lh-notif-dot"));

            row.addEventListener("click", function () {
                var go = function () { if (n.url) window.location.href = n.url; else loadNotifications(); };
                if (n.unread && URL_MARK_READ) post(URL_MARK_READ, { id: n.id }).then(go, go);
                else go();
            });
            list.appendChild(row);
        });
    }

    function loadNotifications() {
        if (!URL_RECENT) return Promise.resolve();
        return getJson(URL_RECENT).then(function (data) {
            if (!data) return;
            setBadge(data.unread);
            renderNotifications(data);
        });
    }

    var readAll = document.getElementById("lhNotifReadAll");
    if (readAll && URL_MARK_ALL) {
        readAll.addEventListener("click", function () {
            post(URL_MARK_ALL, {}).then(loadNotifications, loadNotifications);
        });
    }

    // Số chưa đọc cập nhật ngay khi tải trang (không cần mở dropdown).
    if (URL_RECENT) {
        getJson(URL_RECENT).then(function (data) { if (data) setBadge(data.unread); });
    }

    /* ---------- 3. Tìm kiếm toàn hệ thống ---------- */
    var search = document.getElementById("lhSearch");
    var input = document.getElementById("lhSearchInput");
    var body = document.getElementById("lhSearchBody");
    var openBtn = document.getElementById("lhSearchOpen");
    var closeBtn = document.getElementById("lhSearchClose");
    if (!search || !input || !body || !openBtn) return;

    var HISTORY_KEY = "lifehub_search_history";
    var timer = null, seq = 0;

    function readHistory() {
        try { return JSON.parse(localStorage.getItem(HISTORY_KEY) || "[]").filter(function (x) { return typeof x === "string"; }); }
        catch (e) { return []; }
    }
    function writeHistory(list) {
        try { localStorage.setItem(HISTORY_KEY, JSON.stringify(list.slice(0, 6))); } catch (e) { /* bỏ qua */ }
    }
    function remember(q) {
        q = q.trim();
        if (q.length < 2) return;
        writeHistory([q].concat(readHistory().filter(function (x) { return x !== q; })));
    }

    function showHistory() {
        body.textContent = "";
        var h = readHistory();
        if (h.length === 0) {
            body.appendChild(el("p", "lh-search-empty", "Nhập từ khóa để tìm công việc, dự án, môn học, bài tập, ghi chú, tài liệu, sự kiện, mục tiêu, thói quen, giao dịch..."));
            return;
        }
        var label = el("div", "lh-search-label", "Tìm kiếm gần đây");
        var clear = el("button", null, "Xóa lịch sử");
        clear.type = "button";
        clear.addEventListener("click", function () { writeHistory([]); showHistory(); });
        label.appendChild(clear);
        body.appendChild(label);
        h.forEach(function (q) {
            var b = el("button", "lh-result");
            b.type = "button";
            b.appendChild(icon("history"));
            b.appendChild(el("b", null, q));
            b.addEventListener("click", function () { input.value = q; runSearch(); input.focus(); });
            body.appendChild(b);
        });
    }

    function renderResults(data, q) {
        body.textContent = "";
        if (!data || !data.groups || data.groups.length === 0) {
            body.appendChild(el("p", "lh-search-empty", "Không tìm thấy kết quả cho \u201C" + q + "\u201D."));
            return;
        }
        data.groups.forEach(function (g) {
            body.appendChild(el("div", "lh-search-label", g.label));
            g.items.forEach(function (it) {
                var a = el("a", "lh-result");
                a.href = it.url;
                a.appendChild(icon(g.icon));
                a.appendChild(el("b", null, it.title));
                if (it.meta) a.appendChild(el("small", null, it.meta));
                a.addEventListener("click", function () { remember(q); });
                body.appendChild(a);
            });
        });
        setActive(0);
    }

    function results() { return Array.prototype.slice.call(body.querySelectorAll("a.lh-result")); }
    function setActive(i) {
        var list = results();
        list.forEach(function (a, idx) { a.classList.toggle("is-active", idx === i); });
        if (list[i]) list[i].scrollIntoView({ block: "nearest" });
    }
    function activeIndex() {
        return results().findIndex(function (a) { return a.classList.contains("is-active"); });
    }

    function runSearch() {
        var q = input.value.trim();
        var mine = ++seq;
        if (q.length < 2) { showHistory(); return; }
        body.textContent = "";
        body.appendChild(el("p", "lh-search-empty", "Đang tìm..."));
        getJson(URL_SEARCH + "?q=" + encodeURIComponent(q)).then(function (data) {
            if (mine !== seq) return;              // bỏ kết quả cũ nếu người dùng đã gõ tiếp
            renderResults(data, q);
        });
    }

    function openSearch() {
        closeMenus(null);
        search.hidden = false;
        document.body.classList.add("lh-search-open");
        input.value = "";
        showHistory();
        input.focus();
    }
    function closeSearch() {
        if (search.hidden) return;
        search.hidden = true;
        document.body.classList.remove("lh-search-open");
        openBtn.focus();
    }

    openBtn.addEventListener("click", openSearch);
    if (closeBtn) closeBtn.addEventListener("click", closeSearch);
    search.addEventListener("click", function (e) { if (e.target === search) closeSearch(); });
    input.addEventListener("input", function () {
        clearTimeout(timer);
        timer = setTimeout(runSearch, 250);
    });
    input.addEventListener("keydown", function (e) {
        var list = results();
        if (e.key === "ArrowDown" && list.length) { e.preventDefault(); setActive(Math.min(activeIndex() + 1, list.length - 1)); }
        else if (e.key === "ArrowUp" && list.length) { e.preventDefault(); setActive(Math.max(activeIndex() - 1, 0)); }
        else if (e.key === "Enter") {
            var a = list[activeIndex()];
            if (a) { e.preventDefault(); remember(input.value); window.location.href = a.href; }
        }
    });

    document.addEventListener("keydown", function (e) {
        if ((e.ctrlKey || e.metaKey) && (e.key === "k" || e.key === "K")) {
            e.preventDefault();
            if (search.hidden) openSearch(); else closeSearch();
        } else if (e.key === "Escape") {
            if (!search.hidden) closeSearch();
            else closeMenus(null);
        }
    });
})();

/* =====================================================================
   THÔNG BÁO TOAST & KIỂM TRA TRƯỜNG BẮT BUỘC DÙNG CHUNG TOÀN HỆ THỐNG
   - window.LifeHub.toast(message, type, title): hiển thị thông báo thành công / thất bại rõ nguyên do.
   - window.LifeHub.markRequiredLabels(container): tự động gắn dấu * đỏ cho nhãn của input [required].
   - window.LifeHub.validateForm(form): kiểm tra toàn bộ trường bắt buộc & ràng buộc ngày/giờ/số trước khi gửi.
   ===================================================================== */
(function () {
    "use strict";

    window.LifeHub = window.LifeHub || {};

    function getStack() {
        var stack = document.getElementById("lhToastStack");
        if (!stack) {
            stack = document.createElement("div");
            stack.id = "lhToastStack";
            stack.className = "lh-toast-stack";
            stack.setAttribute("aria-live", "polite");
            stack.setAttribute("aria-atomic", "true");
            document.body.appendChild(stack);
        }
        return stack;
    }

    function scheduleDismiss(toastEl, isError) {
        var ms = isError ? 7000 : 4500;
        var timer = setTimeout(function () {
            if (toastEl && toastEl.parentNode) toastEl.remove();
        }, ms);
        var closeBtn = toastEl.querySelector("[data-lh-toast-close]");
        if (closeBtn) {
            closeBtn.addEventListener("click", function () {
                clearTimeout(timer);
                toastEl.remove();
            });
        }
    }

    // Tự động hẹn giờ đóng các toast được server render sẵn qua TempData
    document.querySelectorAll("[data-lh-toast]").forEach(function (t) {
        scheduleDismiss(t, t.classList.contains("is-error"));
    });

    // Hiển thị toast từ JavaScript (type: 'success' | 'error' | 'info')
    window.LifeHub.toast = function (message, type, customTitle) {
        if (!message) return;
        var kind = type === "error" || type === "danger" ? "error" : type === "info" ? "info" : "success";
        var stack = getStack();

        var item = document.createElement("div");
        item.className = "lh-toast is-" + kind;
        item.setAttribute("role", kind === "error" ? "alert" : "status");

        var ico = document.createElement("span");
        ico.className = "lh-toast-ico";
        ico.setAttribute("aria-hidden", "true");
        ico.textContent = kind === "error" ? "!" : kind === "info" ? "i" : "✓";

        var body = document.createElement("div");
        body.className = "lh-toast-body";
        var titleEl = document.createElement("strong");
        titleEl.textContent = customTitle || (kind === "error" ? "Thao tác thất bại" : kind === "info" ? "Thông báo" : "Thành công");
        var msgEl = document.createElement("span");
        msgEl.textContent = String(message);
        body.appendChild(titleEl);
        body.appendChild(msgEl);

        var close = document.createElement("button");
        close.type = "button";
        close.className = "lh-toast-close";
        close.setAttribute("data-lh-toast-close", "");
        close.setAttribute("aria-label", "Đóng thông báo");
        close.textContent = "×";

        item.appendChild(ico);
        item.appendChild(body);
        item.appendChild(close);
        stack.appendChild(item);

        scheduleDismiss(item, kind === "error");
    };

    // Tự động gắn dấu * đỏ vào label của những ô có thuộc tính required
    window.LifeHub.markRequiredLabels = function (root) {
        var scope = root || document;
        scope.querySelectorAll("form [required]").forEach(function (ctrl) {
            if (ctrl.type === "hidden") return;
            var label = null;
            if (ctrl.id) {
                label = scope.querySelector('label[for="' + CSS.escape(ctrl.id) + '"]');
            }
            if (!label) {
                var field = ctrl.closest(".field");
                if (field) label = field.querySelector("label");
            }
            if (!label || label.querySelector(".required, .lh-req")) return;
            var star = document.createElement("span");
            star.className = "required";
            star.setAttribute("aria-hidden", "true");
            star.textContent = " *";
            label.appendChild(star);
        });
    };

    function getFieldLabel(ctrl) {
        var label = null;
        if (ctrl.id) label = document.querySelector('label[for="' + CSS.escape(ctrl.id) + '"]');
        if (!label) {
            var field = ctrl.closest(".field");
            if (field) label = field.querySelector("label");
        }
        if (!label) return ctrl.getAttribute("aria-label") || ctrl.name || "Thông tin bắt buộc";
        return label.textContent.replace(/\*/g, "").trim();
    }

    function isCtrlVisible(ctrl) {
        if (ctrl.disabled || ctrl.type === "hidden") return false;
        var el = ctrl;
        while (el && el !== document.body) {
            if (el.hidden) return false;
            el = el.parentElement;
        }
        return true;
    }

    window.LifeHub.clearFormErrors = function (form) {
        if (!form) return;
        form.querySelectorAll(".is-invalid").forEach(function (el) { el.classList.remove("is-invalid"); });
        form.querySelectorAll(".lh-field-err").forEach(function (el) { el.remove(); });
        var box = form.querySelector(".form-error");
        if (box) { box.textContent = ""; box.hidden = true; }
    };

    // Kiểm tra dữ liệu form và báo rõ nguyên nhân nếu thiếu/sai
    window.LifeHub.validateForm = function (form) {
        if (!form) return true;
        window.LifeHub.clearFormErrors(form);

        var errors = [];
        var firstBad = null;

        function addErr(ctrl, msg) {
            if (!firstBad) firstBad = ctrl;
            if (ctrl) {
                ctrl.classList.add("is-invalid");
                var wrap = ctrl.closest(".field") || ctrl.parentElement;
                if (wrap && !wrap.querySelector(".lh-field-err")) {
                    var span = document.createElement("small");
                    span.className = "lh-field-err";
                    span.textContent = msg;
                    wrap.appendChild(span);
                }
            }
            errors.push(msg);
        }

        Array.from(form.elements).forEach(function (ctrl) {
            if (!ctrl.name || !isCtrlVisible(ctrl)) return;
            var label = getFieldLabel(ctrl);
            var val = typeof ctrl.value === "string" ? ctrl.value.trim() : "";

            if (ctrl.hasAttribute("required")) {
                if (ctrl.type === "checkbox" && !ctrl.checked) {
                    addErr(ctrl, "Vui lòng xác nhận mục \"" + label + "\".");
                    return;
                }
                if (ctrl.type === "file" && (!ctrl.files || ctrl.files.length === 0)) {
                    addErr(ctrl, "Vui lòng chọn tệp cho mục \"" + label + "\".");
                    return;
                }
                if (!val) {
                    addErr(ctrl, "Vui lòng nhập " + label + ".");
                    return;
                }
            }

            if (val && ctrl.type === "email" && !/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(val)) {
                addErr(ctrl, label + " chưa đúng định dạng email.");
                return;
            }
            if (val && ctrl.type === "url" && !/^https?:\/\/.+/i.test(val)) {
                addErr(ctrl, label + " phải bắt đầu bằng http:// hoặc https://.");
                return;
            }
            if (val && ctrl.type === "number") {
                var num = Number(val);
                if (Number.isNaN(num)) {
                    addErr(ctrl, label + " phải là số hợp lệ.");
                    return;
                }
                if (ctrl.min !== "" && num < Number(ctrl.min)) {
                    addErr(ctrl, label + " phải lớn hơn hoặc bằng " + ctrl.min + ".");
                    return;
                }
                if (ctrl.max !== "" && num > Number(ctrl.max)) {
                    addErr(ctrl, label + " không được vượt quá " + ctrl.max + ".");
                    return;
                }
            }
        });

        // Kiểm tra cặp ngày bắt đầu / kết thúc (nếu có)
        var dStart = form.querySelector("[data-date-start], [name='StartDate']");
        var dEnd = form.querySelector("[data-date-end], [name='EndDate'], [name='TargetDate'], [name='DueDate'], [name='ToDate']");
        if (dStart && dEnd && isCtrlVisible(dStart) && isCtrlVisible(dEnd) && dStart.value && dEnd.value && dEnd.value < dStart.value) {
            addErr(dEnd, "Ngày kết thúc/hạn chót không được nhỏ hơn ngày bắt đầu.");
        }

        // Kiểm tra cặp giờ bắt đầu / kết thúc (nếu có)
        var tStart = form.querySelector("[data-time-start], [name='Start'], [name='StartTime']");
        var tEnd = form.querySelector("[data-time-end], [name='End'], [name='EndTime']");
        if (tStart && tEnd && isCtrlVisible(tStart) && isCtrlVisible(tEnd) && tStart.value && tEnd.value && tEnd.value <= tStart.value) {
            addErr(tEnd, "Giờ kết thúc phải sau giờ bắt đầu.");
        }

        if (errors.length > 0) {
            var box = form.querySelector(".form-error");
            if (box) {
                box.textContent = errors[0];
                box.hidden = false;
            }
            window.LifeHub.toast(errors[0], "error", "Chưa thể thao tác");
            if (firstBad && typeof firstBad.focus === "function") firstBad.focus();
            return false;
        }
        return true;
    };

    document.addEventListener("DOMContentLoaded", function () {
        window.LifeHub.markRequiredLabels(document);
    });

    // Tự xóa trạng thái lỗi khi người dùng bắt đầu nhập lại
    document.addEventListener("input", function (e) {
        var t = e.target;
        if (t && t.classList && t.classList.contains("is-invalid")) {
            t.classList.remove("is-invalid");
            var field = t.closest(".field");
            var err = field && field.querySelector(".lh-field-err");
            if (err) err.remove();
        }
    });
})();
