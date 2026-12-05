/* =====================================================================
   LIFEHUB - TIME MANAGEMENT (QUẢN LÝ THỜI GIAN)  |  wwwroot/js/time.js   (MỘT FILE DUY NHẤT)

   Mọi View trong Views/Time nạp đúng một dòng:
     <script src="~/js/time.js" asp-append-version="true"></script>

   VAI TRÒ: chỉ xử lý tương tác giao diện (không chứa dữ liệu, không tính toán nghiệp vụ):
     1. Toast.   2. Mở / đóng modal, điền sẵn form.   3. Modal chi tiết sự kiện (sửa được / chỉ xem).
     4. Form mô phỏng: kiểm tra rồi báo rõ "chưa lưu" (KHÔNG báo thành công giả).
     5. Tự gửi form lọc / chọn ngày.   6. Bộ lọc nguồn và loại sự kiện trên lịch.
     7. Bộ đếm Pomodoro (chạy ở trình duyệt, chưa lưu phiên).

   QUY ƯỚC HTML (giống study.js / habit.js)
   - Nút mở modal: data-open="<id>" data-mode="create|edit|detail|duplicate|delete" data-title="Tiêu đề modal"
     Các data-* còn lại tự điền vào ô input có name trùng (không phân biệt hoa thường).
     data-evtitle -> ô name="Title" (vì data-title đã dùng cho tiêu đề modal).
   - Chữ trong modal: <strong data-text="evtitle"> được điền từ data-evtitle của nút mở (trống thì hiện "—").
   - Modal chi tiết: [data-if-editable] chỉ hiện khi data-editable="true"; [data-if-readonly] hiện khi không sửa được;
     [data-origin-link] nhận href từ data-originurl; [data-banner] nhận màu từ data-color.
   - Bộ lọc nguồn: nút [data-source-filter="study"] (aria-pressed); phần tử sự kiện mang data-source / data-type.
   - Pomodoro: #pomoTime, #pomoState, #pomoProgress, [data-pomo="start|reset|skip"], [data-pomo-mode="focus|short|long"].
   LƯU Ý CSS: modal và toast là con trực tiếp của .time-page.
===================================================================== */

document.addEventListener("DOMContentLoaded", () => {
    "use strict";

    const page = document.querySelector(".time-page");
    if (!page) return;

    // ================================================================ 1. TOAST (Dùng toast toàn cục chuẩn LifeHub)
    const toastEl = document.getElementById("timeToast");
    let toastTimer = null;
    function toast(message, type = "info") {
        if (!message) return;
        if (window.LifeHub && typeof window.LifeHub.toast === "function") {
            window.LifeHub.toast(message, type);
            return;
        }
        if (!toastEl) return;
        toastEl.textContent = message;
        toastEl.hidden = false;
        clearTimeout(toastTimer);
        toastTimer = setTimeout(() => { toastEl.hidden = true; }, 4500);
    }
    if (toastEl && !toastEl.hidden && toastEl.textContent.trim()) {
        toast(toastEl.textContent.trim(), "info");
        toastEl.hidden = true;
    }

    const SERVER_UNAVAILABLE = "Không thể lưu thay đổi: phân hệ Quản lý thời gian chưa kết nối API lưu/xóa sự kiện trên máy chủ.";

    // ================================================================ 2. MODAL THỐNG NHẤT (#eventModal & #pomoDetailModal)
    // Ánh xạ ID cũ từ ViewModel sang modal thống nhất #eventModal (detail / form / delete)
    const MODAL_ALIAS = {
        eventDetailModal: "eventModal",
        eventFormModal: "eventModal",
        eventDeleteModal: "eventModal"
    };

    function resolveModal(id) {
        return document.getElementById(MODAL_ALIAS[id] || id);
    }

    function openModal(modal) {
        modal.hidden = false;
        document.body.classList.add("time-modal-open");
        const activeSection = modal.querySelector("[data-time-section]:not([hidden])") || modal;
        const first = activeSection.querySelector("input:not([type=hidden]):not(:disabled), select:not(:disabled), textarea:not(:disabled)");
        if (first) first.focus();
    }

    function closeModal(modal) {
        modal.hidden = true;
        if (!document.querySelector(".time-modal:not([hidden])")) document.body.classList.remove("time-modal-open");
    }

    // Tự đánh dấu * đỏ cho nhãn bắt buộc nếu View chưa chèn sẵn <span class="required">*</span>
    if (window.LifeHub && typeof window.LifeHub.markRequiredLabels === "function") {
        window.LifeHub.markRequiredLabels(page);
    }
    document.addEventListener("input", e => {
        const f = e.target.closest && e.target.closest(".field.invalid");
        if (f) f.classList.remove("invalid");
    });

    const RESERVED = new Set(["open", "mode", "action", "title", "detailtitle", "editable", "originurl", "text", "status"]);
    const ALIAS = { evtitle: "title", evcolor: "color", goaltitle: "title" };
    let lastTrigger = null;   // nút/dòng đã mở modal chi tiết, dùng khi bấm Sửa / Xóa trong modal

    function fillText(modal, data) {
        modal.querySelectorAll("[data-text]").forEach(el => {
            const v = data[el.dataset.text];
            el.textContent = v && v.trim() ? v : "—";
        });
    }

    function switchSection(modal, targetSection) {
        const sections = modal.querySelectorAll("[data-time-section]");
        if (!sections.length) return;
        sections.forEach(sec => { sec.hidden = sec.dataset.timeSection !== targetSection; });
    }

    function prepareForm(modal, trigger, mode) {
        const sectionKey = mode === "delete" ? "delete" : "form";
        switchSection(modal, sectionKey);
        const section = modal.querySelector(`[data-time-section="${sectionKey}"]`) || modal;
        const form = section.querySelector("form");
        const titleEl = modal.querySelector("[data-modal-title]");
        if (titleEl) {
            const isGoal = modal.id === "pomoGoalModal";
            titleEl.textContent = trigger.dataset.title || (
                mode === "edit" ? (isGoal ? "Chỉnh sửa Pomodoro" : "Chỉnh sửa sự kiện") :
                mode === "delete" ? (isGoal ? "Xác nhận xóa Pomodoro" : "Xác nhận xóa sự kiện") :
                (isGoal ? "Thêm Pomodoro" : "Thêm sự kiện mới")
            );
        }
        fillText(modal, trigger.dataset);
        if (!form) return;

        form.reset();
        if (window.LifeHub && typeof window.LifeHub.clearFormErrors === "function") {
            window.LifeHub.clearFormErrors(form);
        }
        const idInput = form.querySelector('[name="Id"]') || form.querySelector('[name="id"]');
        if (idInput) {
            idInput.disabled = !(mode === "edit" || mode === "delete");
            if (mode === "create") idInput.value = "";
        }

        const fields = Array.from(form.elements);
        Object.entries(trigger.dataset).forEach(([raw, value]) => {
            if (RESERVED.has(raw)) return;
            const key = ALIAS[raw] || raw;
            const field = fields.find(f => f.name && f.name.toLowerCase() === key);
            if (field) field.value = value;
        });
        form.querySelectorAll(".field.invalid").forEach(f => f.classList.remove("invalid"));
        const err = form.querySelector(".form-error");
        if (err) err.hidden = true;
    }

    // ================================================================ 3. MODAL CHI TIẾT
    function prepareDetail(modal, trigger) {
        lastTrigger = trigger;
        switchSection(modal, "detail");
        const titleEl = modal.querySelector("[data-modal-title]");
        const d = trigger.dataset;
        if (titleEl) {
            titleEl.textContent = d.detailtitle || (modal.id === "pomoGoalModal" ? "Chi tiết Pomodoro" : "Chi tiết sự kiện");
        }
        fillText(modal, d);
        const editable = d.editable === "true";
        const isDone = d.status === "done";
        modal.querySelectorAll("[data-if-editable]").forEach(el => { el.hidden = !editable; });
        modal.querySelectorAll("[data-if-readonly]").forEach(el => { el.hidden = editable; });
        modal.querySelectorAll("[data-status-complete-form]").forEach(el => { el.hidden = !editable || isDone; });
        modal.querySelectorAll("[data-status-uncomplete-form]").forEach(el => { el.hidden = !editable || !isDone; });
        modal.querySelectorAll("[data-pomo-toggle-btn]").forEach(btn => {
            btn.textContent = isDone ? "Chưa hoàn thành" : "Hoàn thành";
        });
        modal.querySelectorAll("[data-origin-link]").forEach(a => {
            a.hidden = !d.originurl;
            if (d.originurl) a.href = d.originurl;
        });
        modal.querySelectorAll("[data-banner]").forEach(el => el.style.setProperty("--ev-color", d.color || ""));
        modal.querySelectorAll("[data-time-id-input]").forEach(inp => { inp.value = d.id || ""; });
    }

    document.addEventListener("click", event => {
        const opener = event.target.closest("[data-open]");
        if (opener) {
            const isRowOrCard = opener.tagName === "TR" || opener.classList.contains("pomo-goal-item");
            if (isRowOrCard && event.target.closest("button, a, form, input, select, label")) {
                return;
            }
            const modal = resolveModal(opener.dataset.open);
            if (modal) {
                const mode = opener.dataset.mode || "create";
                if (mode === "detail") prepareDetail(modal, opener);
                else prepareForm(modal, opener, mode);
                openModal(modal);
            }
            return;
        }

        // Chỉnh sửa từ modal chi tiết
        const edit = event.target.closest("[data-edit-detail]");
        if (edit && lastTrigger) {
            const modal = edit.closest(".time-modal");
            const fake = document.createElement("i");
            Object.entries(lastTrigger.dataset).forEach(([k, v]) => { fake.dataset[k] = v; });
            fake.dataset.title = modal.id === "pomoGoalModal" ? "Chỉnh sửa Pomodoro" : "Chỉnh sửa sự kiện";
            prepareForm(modal, fake, "edit");
            openModal(modal);
            return;
        }

        // Xóa từ modal chi tiết -> chuyển sang màn xác nhận xóa
        const del = event.target.closest("[data-delete-detail]");
        if (del && lastTrigger) {
            const modal = del.closest(".time-modal");
            const fake = document.createElement("i");
            Object.entries(lastTrigger.dataset).forEach(([k, v]) => { fake.dataset[k] = v; });
            fake.dataset.title = modal.id === "pomoGoalModal" ? "Xác nhận xóa Pomodoro" : "Xác nhận xóa sự kiện";
            prepareForm(modal, fake, "delete");
            openModal(modal);
            return;
        }

        // Quay lại chi tiết từ màn xác nhận xóa
        const back = event.target.closest("[data-back-detail]");
        if (back && lastTrigger) {
            const modal = back.closest(".time-modal");
            prepareDetail(modal, lastTrigger);
            openModal(modal);
            return;
        }

        const closer = event.target.closest("[data-close]");
        if (closer) { const m = closer.closest(".time-modal"); if (m) closeModal(m); return; }
        if (event.target.classList.contains("time-modal") || event.target.classList.contains("time-modal-backdrop")) {
            const m = event.target.closest(".time-modal");
            if (m) closeModal(m);
            return;
        }

        // Nút thao tác nhanh trong modal chi tiết chưa có API lưu trên máy chủ
        if (event.target.closest("[data-simulate-action]")) {
            toast(SERVER_UNAVAILABLE, "error");
        }
    });

    document.addEventListener("keydown", e => {
        if (e.key === "Escape") {
            document.querySelectorAll(".time-modal:not([hidden])").forEach(closeModal);
            return;
        }
        if ((e.key === "Enter" || e.key === " ") && e.target.classList && e.target.classList.contains("is-clickable") && e.target.hasAttribute("data-open")) {
            e.preventDefault();
            e.target.click();
        }
    });

    // ================================================================ 4. KIỂM TRA DỮ LIỆU & GỬI FORM SỰ KIỆN
    document.querySelectorAll(".time-modal form").forEach(form => {
        form.addEventListener("submit", event => {
            if (form.classList.contains("inline-form") || !form.querySelector('[name="Title"]')) {
                if (form.hasAttribute("data-simulate")) { event.preventDefault(); toast(SERVER_UNAVAILABLE, "error"); }
                return;
            }
            let box = form.querySelector(".form-error");
            if (!box) {
                box = document.createElement("p");
                box.className = "form-error";
                box.setAttribute("role", "alert");
                box.hidden = true;
                form.insertBefore(box, form.querySelector(".time-modal-foot"));
            }

            // Kiểm tra các trường bắt buộc (đánh dấu * đỏ) bằng helper dùng chung
            if (window.LifeHub && typeof window.LifeHub.validateForm === "function") {
                const valid = window.LifeHub.validateForm(form);
                if (!valid) {
                    event.preventDefault();
                    box.textContent = "Vui lòng điền đầy đủ và chính xác các trường bắt buộc được đánh dấu (*).";
                    box.hidden = false;
                    return;
                }
            }

            const s = form.querySelector('[name="StartTime"]');
            const e = form.querySelector('[name="EndTime"]');
            if (s && e && s.value && e.value && e.value <= s.value) {
                event.preventDefault();
                box.textContent = "Thao tác không hợp lệ: Giờ kết thúc phải sau giờ bắt đầu.";
                box.hidden = false;
                const field = e.closest(".field");
                if (field) field.classList.add("invalid");
                toast("Giờ kết thúc phải sau giờ bắt đầu.", "error");
                return;
            }

            box.hidden = true;
            if (form.hasAttribute("data-simulate")) {
                event.preventDefault();
                toast(SERVER_UNAVAILABLE, "error");
            }
        });
    });

    // ================================================================ 5. TỰ GỬI FORM LỌC
    document.querySelectorAll("[data-autosubmit]").forEach(el => {
        el.addEventListener("change", () => { if (el.form) el.form.requestSubmit(); });
    });

    // ================================================================ 6. BỘ LỌC NGUỒN VÀ LOẠI TRÊN LỊCH
    const srcButtons = Array.from(document.querySelectorAll("[data-source-filter]"));
    const typeSelect = document.querySelector("[data-type-filter]");
    function applyCalendarFilters() {
        const on = new Set(srcButtons.filter(b => b.getAttribute("aria-pressed") === "true").map(b => b.dataset.sourceFilter));
        const type = typeSelect ? typeSelect.value : "all";
        document.querySelectorAll("[data-source]").forEach(el => {
            const okSource = !srcButtons.length || on.has(el.dataset.source);
            const okType = type === "all" || el.dataset.type === type;
            el.hidden = !(okSource && okType);
        });
    }
    srcButtons.forEach(b => b.addEventListener("click", () => {
        b.setAttribute("aria-pressed", b.getAttribute("aria-pressed") === "true" ? "false" : "true");
        b.classList.toggle("active");
        applyCalendarFilters();
    }));
    if (typeSelect) typeSelect.addEventListener("change", applyCalendarFilters);

    // ================================================================ 7. POMODORO
    const timeEl = document.getElementById("pomoTime");
    if (timeEl) {
        const stateEl = document.getElementById("pomoState");
        const ring = document.getElementById("pomoProgress");
        const startBtn = document.querySelector('[data-pomo="start"]');
        const doneEl = document.getElementById("pomoDone");
        const cfg = { focus: document.getElementById("pomoFocus"), short: document.getElementById("pomoShort"), long: document.getElementById("pomoLong") };
        const NAMES = { focus: "Đang tập trung", short: "Nghỉ ngắn", long: "Nghỉ dài" };
        const CIRC = 2 * Math.PI * 45;
        if (ring) { ring.style.strokeDasharray = String(CIRC); }

        const originalTitle = document.title;
        let mode = "focus", total = 0, remaining = 0, running = false, endAt = 0, tick = null, doneFocus = 0;

        const minutes = m => Math.max(1, Math.min(180, parseInt(cfg[m].value, 10) || 25));
        const fmt = s => String(Math.floor(s / 60)).padStart(2, "0") + ":" + String(s % 60).padStart(2, "0");

        function render() {
            timeEl.textContent = fmt(remaining);
            if (ring) ring.style.strokeDashoffset = String(CIRC * (1 - (total ? remaining / total : 0)));
            if (stateEl) stateEl.textContent = running ? NAMES[mode] : (remaining < total && remaining > 0 ? "Đã tạm dừng" : (mode === "focus" ? "Sẵn sàng tập trung" : NAMES[mode]));
            if (startBtn) startBtn.textContent = running ? "Tạm dừng" : (remaining < total && remaining > 0 ? "Tiếp tục" : "Bắt đầu");
            document.querySelectorAll("[data-pomo-mode]").forEach(b => {
                const on = b.dataset.pomoMode === mode;
                b.classList.toggle("active", on);
                b.setAttribute("aria-pressed", on ? "true" : "false");
            });
            document.title = running ? fmt(remaining) + " · " + NAMES[mode] : originalTitle;
        }
        function stop() { running = false; clearInterval(tick); tick = null; }
        function setMode(m) {
            stop();
            mode = m;
            total = remaining = minutes(m) * 60;
            render();
        }
        function saveSession(durMin) {
            const saveUrl = page.getAttribute("data-pomo-save-url");
            const tokenEl = document.querySelector("#pomoSaveTokenForm input[name='__RequestVerificationToken']");
            const targetEl = document.getElementById("pomoTarget");
            const targetVal = targetEl ? targetEl.value : "";
            const targetLabel = targetEl && targetEl.selectedIndex >= 0
                ? targetEl.options[targetEl.selectedIndex].text
                : "Tập trung tự do";

            if (!saveUrl || !tokenEl) {
                toast("Hoàn thành một phiên tập trung.");
                return;
            }

            const body = new URLSearchParams();
            body.set("target", targetVal);
            body.set("durationMinutes", String(durMin));
            body.set("__RequestVerificationToken", tokenEl.value);

            fetch(saveUrl, {
                method: "POST",
                headers: { "Content-Type": "application/x-www-form-urlencoded; charset=UTF-8" },
                body: body.toString(),
                credentials: "same-origin"
            })
            .then(r => r.ok ? r.json() : Promise.reject())
            .then(res => {
                toast("Hoàn thành và đã lưu phiên tập trung vào lịch sử.", "success");
                const list = document.getElementById("pomoHistoryList");
                const empty = document.getElementById("pomoEmptyState");
                if (empty) empty.remove();
                if (list) {
                    const completedLabel = res.completedLabel || "Vừa xong";
                    const durText = (res.durationMinutes || durMin) + " phút";
                    const row = document.createElement("button");
                    row.type = "button";
                    row.className = "history-item is-clickable";
                    row.dataset.open = "pomoDetailModal";
                    row.dataset.mode = "detail";
                    row.dataset.pomotarget = targetLabel;
                    row.dataset.pomoduration = durText;
                    row.dataset.pomotime = completedLabel;

                    const left = document.createElement("div");
                    const strong = document.createElement("strong");
                    strong.textContent = targetLabel;
                    const small = document.createElement("small");
                    small.textContent = completedLabel;
                    left.appendChild(strong);
                    left.appendChild(small);
                    const badge = document.createElement("span");
                    badge.className = "summary-badge";
                    badge.textContent = durText;
                    row.appendChild(left);
                    row.appendChild(badge);
                    const heading = list.querySelector(".section-heading");
                    if (heading && heading.nextSibling) list.insertBefore(row, heading.nextSibling);
                    else if (typeof list.prepend === "function") list.prepend(row);
                    else list.appendChild(row);
                }
            })
            .catch(() => toast("Hoàn thành phiên nhưng chưa lưu được vào lịch sử máy chủ.", "error"));
        }
        function finish() {
            stop();
            remaining = 0;
            if (mode === "focus") {
                const durMin = minutes("focus");
                doneFocus += 1;
                if (doneEl) doneEl.textContent = String(doneFocus);
                saveSession(durMin);
                setMode(doneFocus % 4 === 0 ? "long" : "short");
            } else {
                toast("Hết giờ nghỉ. Sẵn sàng cho phiên tiếp theo.", "info");
                setMode("focus");
            }
        }
        function loop() {
            remaining = Math.max(0, Math.round((endAt - Date.now()) / 1000));
            render();
            if (remaining <= 0) finish();
        }
        function toggle() {
            if (running) { stop(); render(); return; }
            if (remaining <= 0) remaining = total;
            endAt = Date.now() + remaining * 1000;
            running = true;
            tick = setInterval(loop, 250);
            render();
        }

        document.querySelector('[data-pomo="start"]').addEventListener("click", toggle);
        document.querySelector('[data-pomo="reset"]').addEventListener("click", () => setMode(mode));
        document.querySelector('[data-pomo="skip"]').addEventListener("click", () => setMode(mode === "focus" ? "short" : "focus"));
        document.querySelectorAll("[data-pomo-mode]").forEach(b => b.addEventListener("click", () => setMode(b.dataset.pomoMode)));
        Object.entries(cfg).forEach(([m, input]) => input.addEventListener("change", () => { if (!running && mode === m) setMode(m); }));
        setMode("focus");

        // Chọn Pomodoro từ Danh sách Pomodoro để tập trung
        function selectPomodoroPreset(targetValue, minutesVal, label, autoStart) {
            const targetEl = document.getElementById("pomoTarget");
            if (targetEl && targetValue) targetEl.value = targetValue;
            if (cfg.focus && minutesVal) {
                const m = Math.max(1, Math.min(180, parseInt(minutesVal, 10) || 25));
                cfg.focus.value = String(m);
            }
            setMode("focus");
            const timerCard = document.querySelector(".pomo-timer-card");
            if (timerCard) timerCard.scrollIntoView({ behavior: "smooth", block: "center" });
            toast("Đã chọn mục tiêu: " + (label || "Pomodoro"), "info");
            if (autoStart && !running) toggle();
        }

        document.addEventListener("click", ev => {
            const pickBtn = ev.target.closest("[data-pomo-pick]");
            if (pickBtn) {
                ev.stopPropagation();
                selectPomodoroPreset(pickBtn.dataset.pomoPick, pickBtn.dataset.pomoMinutes, pickBtn.dataset.pomoTitle, false);
                return;
            }
            const modalPick = ev.target.closest("[data-pomo-start-from-modal]");
            if (modalPick && lastTrigger) {
                const m = modalPick.closest(".time-modal");
                if (m) closeModal(m);
                selectPomodoroPreset("pomogoal:" + (lastTrigger.dataset.id || ""), lastTrigger.dataset.targetminutes, lastTrigger.dataset.goaltitle, true);
            }
        });

        // Lọc & sắp xếp Danh sách Pomodoro
        const goalList = document.getElementById("pomoGoalList");
        const goalSearch = document.getElementById("pomoGoalSearch");
        const goalStatus = document.getElementById("pomoGoalStatus");
        const goalSort = document.getElementById("pomoGoalSort");
        const goalEmpty = document.getElementById("pomoGoalEmpty");
        function filterAndSortPomodoroGoals() {
            if (!goalList) return;
            const q = (goalSearch ? goalSearch.value : "").trim().toLowerCase();
            const st = goalStatus ? goalStatus.value : "all";
            const sort = goalSort ? goalSort.value : "top";
            const items = Array.from(goalList.querySelectorAll(".pomo-goal-item"));

            items.sort((a, b) => {
                if (sort === "name") return (a.dataset.name || "").localeCompare(b.dataset.name || "", "vi");
                if (sort === "progress") return Number(b.dataset.progress || 0) - Number(a.dataset.progress || 0);
                if (sort === "newest") return Number(b.dataset.created || 0) - Number(a.dataset.created || 0);
                const sDiff = Number(b.dataset.sessions || 0) - Number(a.dataset.sessions || 0);
                return sDiff !== 0 ? sDiff : Number(b.dataset.progress || 0) - Number(a.dataset.progress || 0);
            });

            let visible = 0;
            items.forEach(item => {
                const okQ = !q || (item.dataset.search || "").includes(q);
                const okSt = st === "all" || item.dataset.status === st;
                const show = okQ && okSt;
                item.hidden = !show;
                if (show) visible += 1;
                goalList.appendChild(item);
            });
            if (goalEmpty) goalEmpty.hidden = visible > 0;
        }
        if (goalSearch) goalSearch.addEventListener("input", filterAndSortPomodoroGoals);
        if (goalStatus) goalStatus.addEventListener("change", filterAndSortPomodoroGoals);
        if (goalSort) goalSort.addEventListener("change", filterAndSortPomodoroGoals);
    }
});
