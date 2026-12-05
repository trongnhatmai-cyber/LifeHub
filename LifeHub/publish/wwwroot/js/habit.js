/* =====================================================================
   LIFEHUB - HABIT MANAGEMENT  |  wwwroot/js/habit.js
   Vai trò: điều khiển các modal thống nhất (#habitModal, #checkinModal, #habitAnalyticsModal),
   kiểm tra trường bắt buộc (* đỏ) qua window.LifeHub.validateForm, thông báo lỗi/thành công
   qua window.LifeHub.toast, và tự gửi form lọc GET.
   ===================================================================== */
document.addEventListener("DOMContentLoaded", () => {
    "use strict";
    const page = document.querySelector(".habit-page");
    if (!page) return;

    function toast(message, type = "info") {
        if (!message) return;
        if (window.LifeHub && typeof window.LifeHub.toast === "function") {
            window.LifeHub.toast(message, type);
            return;
        }
        let stack = page.querySelector(".habit-toast-stack");
        if (!stack) { stack = document.createElement("div"); stack.className = "habit-toast-stack"; page.appendChild(stack); }
        const el = document.createElement("div");
        el.className = "habit-toast" + (type === "error" ? " error" : "");
        el.setAttribute("role", "status");
        el.textContent = message;
        stack.appendChild(el);
        setTimeout(() => el.remove(), 4200);
    }

    // 1. TOAST do server render (nếu có)
    page.querySelectorAll("[data-toast]").forEach(el => {
        if (el.textContent.trim()) toast(el.textContent.trim(), el.classList.contains("error") ? "error" : "info");
        el.hidden = true;
    });

    const SERVER_UNAVAILABLE = "Không thể lưu thay đổi: phân hệ Thói quen chưa kết nối API lưu/check-in trên máy chủ.";

    // 2. MODAL THỐNG NHẤT
    let lastTrigger = null;

    function switchHabitSection(modal, target) {
        const sections = modal.querySelectorAll("[data-habit-section]");
        if (!sections.length) return modal;
        let active = modal;
        sections.forEach(sec => {
            const match = sec.dataset.habitSection === target;
            sec.hidden = !match;
            if (match) active = sec;
        });
        return active;
    }

    function openModal(modal) {
        modal.hidden = false;
        document.body.classList.add("habit-modal-open");
        const activeSection = modal.querySelector("[data-habit-section]:not([hidden])") || modal;
        const first = activeSection.querySelector("input:not([type=hidden]):not(:disabled), select:not(:disabled), textarea");
        if (first) first.focus();
    }

    function closeModal(modal) {
        modal.hidden = true;
        if (!document.querySelector(".habit-modal:not([hidden])")) document.body.classList.remove("habit-modal-open");
    }

    // Tự gắn * đỏ cho trường bắt buộc nếu chưa có
    if (window.LifeHub && typeof window.LifeHub.markRequiredLabels === "function") {
        window.LifeHub.markRequiredLabels(page);
    }

    const clearInvalid = form => {
        if (window.LifeHub && typeof window.LifeHub.clearFormErrors === "function") {
            window.LifeHub.clearFormErrors(form);
        }
        form.querySelectorAll(".field.invalid").forEach(f => f.classList.remove("invalid"));
    };

    document.addEventListener("input", e => {
        const f = e.target.closest && e.target.closest(".field.invalid");
        if (f) f.classList.remove("invalid");
    });

    const RESERVED = new Set(["open", "mode", "action", "title", "editable"]);
    const ALIAS = { habittitle: "title" };

    function fillDetail(modal, trigger) {
        lastTrigger = trigger;
        switchHabitSection(modal, "detail");
        const d = trigger.dataset;
        const titleEl = modal.querySelector("[data-modal-title]");
        if (titleEl) {
            titleEl.textContent = modal.id === "checkinModal" ? "Chi tiết check-in" :
                modal.id === "habitAnalyticsModal" ? "Chi tiết chỉ số thói quen" : "Chi tiết thói quen";
        }
        modal.querySelectorAll("[data-text]").forEach(el => {
            const v = d[el.dataset.text];
            el.textContent = v && v.trim() ? v : "—";
        });
        modal.querySelectorAll("[data-banner]").forEach(el => {
            el.style.setProperty("--ev-color", d.color || d.colorcode || "");
        });
        const editable = d.editable !== "false";
        modal.querySelectorAll("[data-if-editable]").forEach(el => { el.hidden = !editable; });
        modal.querySelectorAll("[data-habit-id-input]").forEach(el => { el.value = d.id || ""; });
        const toggleBtn = modal.querySelector("[data-toggle-label]");
        if (toggleBtn) toggleBtn.textContent = d.active === "true" ? "Tạm dừng" : "Bật lại";
    }

    function prepareForm(modal, trigger, explicitMode) {
        const mode = explicitMode || trigger.dataset.mode || "create";
        const sectionKey = mode === "delete" ? "delete" : "form";
        const section = switchHabitSection(modal, sectionKey);
        const form = section ? section.querySelector("form") : modal.querySelector("form");
        const titleEl = modal.querySelector("[data-modal-title]");
        if (titleEl) {
            titleEl.textContent = trigger.dataset.title || (
                mode === "delete" ? "Xác nhận xóa" :
                mode === "edit" ? (modal.id === "checkinModal" ? "Cập nhật ghi chú check-in" : "Chỉnh sửa thói quen") :
                (modal.id === "checkinModal" ? "Ghi chú check-in" : "Tạo thói quen")
            );
        }

        if (form) {
            if (!form.dataset.defaultAction) form.dataset.defaultAction = form.getAttribute("action") || "";
            form.reset();
            form.setAttribute("action", trigger.dataset.action || form.dataset.defaultAction);

            const idInput = form.querySelector('[name="Id"]');
            if (idInput) idInput.disabled = !(mode === "edit" || mode === "delete");

            const fields = Array.from(form.elements);
            Object.entries(trigger.dataset).forEach(([rawKey, value]) => {
                if (RESERVED.has(rawKey)) return;
                const key = ALIAS[rawKey] || rawKey;
                const field = fields.find(f => f.name && f.name.toLowerCase() === key);
                if (field) field.value = value;
            });

            clearInvalid(form);
            const err = form.querySelector(".form-error");
            if (err) err.hidden = true;
        }
        modal.querySelectorAll("[data-text]").forEach(el => {
            el.textContent = trigger.dataset[el.dataset.text] || "—";
        });
    }

    document.addEventListener("click", e => {
        const opener = e.target.closest("[data-open]");
        if (opener) {
            if (opener.classList.contains("is-clickable-card")) {
                const inner = e.target.closest("a, button");
                if (inner && inner !== opener) return;
            }
            const modal = document.getElementById(opener.dataset.open);
            if (modal) {
                const mode = opener.dataset.mode || "create";
                if (mode === "detail") fillDetail(modal, opener);
                else prepareForm(modal, opener, mode);
                openModal(modal);
            }
            return;
        }

        const editBtn = e.target.closest("[data-edit-detail]");
        if (editBtn && lastTrigger) {
            const modal = editBtn.closest(".habit-modal");
            prepareForm(modal, lastTrigger, "edit");
            openModal(modal);
            return;
        }

        const delBtn = e.target.closest("[data-delete-detail]");
        if (delBtn && lastTrigger) {
            const modal = delBtn.closest(".habit-modal");
            prepareForm(modal, lastTrigger, "delete");
            openModal(modal);
            return;
        }

        const backBtn = e.target.closest("[data-back-detail]");
        if (backBtn && lastTrigger) {
            const modal = backBtn.closest(".habit-modal");
            fillDetail(modal, lastTrigger);
            openModal(modal);
            return;
        }

        const closer = e.target.closest("[data-close]");
        if (closer) {
            const modal = closer.closest(".habit-modal");
            if (modal) closeModal(modal);
            return;
        }
        if (e.target.classList.contains("habit-modal") || e.target.classList.contains("habit-modal-backdrop")) {
            const modal = e.target.closest(".habit-modal");
            if (modal) closeModal(modal);
        }
    });

    document.addEventListener("keydown", e => {
        if (e.key === "Escape") { document.querySelectorAll(".habit-modal:not([hidden])").forEach(closeModal); return; }
        if ((e.key === "Enter" || e.key === " ") && document.activeElement && document.activeElement.classList.contains("is-clickable-card")) {
            e.preventDefault();
            document.activeElement.click();
        }
    });

    // 3. KIỂM TRA DỮ LIỆU & GỬI FORM (chặn trường bắt buộc thiếu trước khi POST về Controller)
    document.addEventListener("submit", e => {
        const form = e.target;
        if (!form || form.tagName !== "FORM") return;
        const isHabitForm = form.closest(".habit-modal") || form.hasAttribute("data-validate") || form.hasAttribute("data-simulate");
        if (!isHabitForm) return;

        clearInvalid(form);

        let box = form.querySelector(".form-error");
        if (form.matches("[data-validate]")) {
            if (!box) {
                box = document.createElement("p");
                box.className = "form-error";
                box.setAttribute("role", "alert");
                box.hidden = true;
                form.insertBefore(box, form.querySelector(".habit-modal-foot"));
            }
            if (window.LifeHub && typeof window.LifeHub.validateForm === "function") {
                if (!window.LifeHub.validateForm(form)) {
                    e.preventDefault();
                    box.textContent = "Vui lòng điền đầy đủ và chính xác các trường bắt buộc được đánh dấu (*).";
                    box.hidden = false;
                    return;
                }
            } else if (!form.checkValidity()) {
                e.preventDefault();
                box.textContent = "Vui lòng kiểm tra lại thông tin bắt buộc.";
                box.hidden = false;
                return;
            }
            box.hidden = true;
        }
        if (form.hasAttribute("data-simulate")) {
            e.preventDefault();
            toast(SERVER_UNAVAILABLE, "error");
        }
    });

    // 4. FORM LỌC GET tự gửi khi đổi lựa chọn
    document.querySelectorAll("[data-autosubmit]").forEach(el => {
        el.addEventListener("change", () => { if (el.form) el.form.requestSubmit(); });
    });

    // 5. CHUYỂN ĐỔI LƯỚI / DANH SÁCH (lưu localStorage)
    document.querySelectorAll(".view-toggle[data-target]").forEach(toggle => {
        const target = document.querySelector(toggle.dataset.target);
        if (!target) return;
        const key = "lifehub.habit.view." + toggle.dataset.target.replace("#", "");
        const apply = view => {
            target.classList.toggle("is-list", view === "list");
            toggle.querySelectorAll("button[data-view]").forEach(b => {
                const on = b.dataset.view === view;
                b.classList.toggle("active", on);
                b.setAttribute("aria-pressed", on ? "true" : "false");
            });
        };
        let saved = null;
        try { saved = localStorage.getItem(key); } catch { /* bỏ qua */ }
        apply(saved === "list" ? "list" : "grid");
        toggle.addEventListener("click", event => {
            const btn = event.target.closest("button[data-view]");
            if (!btn) return;
            apply(btn.dataset.view);
            try { localStorage.setItem(key, btn.dataset.view); } catch { /* bỏ qua */ }
        });
    });

    // 6. HEATMAP THEO THÁNG (chuyển tháng trước / tháng này & nhấp ô ngày xem chi tiết)
    document.querySelectorAll("[data-heat-month]").forEach(btn => {
        btn.addEventListener("click", () => {
            const targetKey = btn.dataset.heatMonth;
            document.querySelectorAll("[data-heat-month]").forEach(b => {
                const on = b.dataset.heatMonth === targetKey;
                b.classList.toggle("active", on);
                b.setAttribute("aria-pressed", on ? "true" : "false");
            });
            document.querySelectorAll("[data-month-panel]").forEach(p => {
                p.hidden = p.dataset.monthPanel !== targetKey;
            });
        });
    });

    const dayModal = document.getElementById("habitDayModal");
    if (dayModal) {
        const dateEl = document.getElementById("hdDateLabel");
        const sumEl = document.getElementById("hdSummary");
        const listEl = document.getElementById("hdEntriesList");
        const trackLink = document.getElementById("hdTrackingLink");
        const baseTrackHref = trackLink ? (trackLink.getAttribute("href") || "/Habit/HabitTracking") : "/Habit/HabitTracking";

        document.addEventListener("click", e => {
            const cell = e.target.closest("[data-heat-detail]");
            if (!cell || cell.disabled) return;
            if (dateEl) dateEl.textContent = cell.dataset.dateLabel || "—";
            if (sumEl) sumEl.textContent = cell.dataset.summary || "—";
            if (trackLink && cell.dataset.dateIso) {
                trackLink.href = baseTrackHref.split("?")[0] + "?date=" + encodeURIComponent(cell.dataset.dateIso);
            }
            if (listEl) {
                listEl.innerHTML = "";
                let entries = [];
                try { entries = JSON.parse(cell.dataset.entries || "[]"); } catch { entries = []; }
                if (!entries.length) {
                    const empty = document.createElement("div");
                    empty.className = "habit-empty";
                    empty.textContent = "Không có thói quen nào được check-in trong ngày này.";
                    listEl.appendChild(empty);
                } else {
                    entries.forEach(item => {
                        const row = document.createElement("div");
                        row.className = "habit-row";
                        row.style.setProperty("--habit-color", item.Color || "#4f46e5");
                        const info = document.createElement("div");
                        info.className = "habit-row-info";
                        const title = document.createElement("span");
                        title.className = "habit-row-title";
                        const dot = document.createElement("i");
                        dot.className = "habit-dot";
                        title.appendChild(dot);
                        title.appendChild(document.createTextNode(item.Title || ""));
                        const meta = document.createElement("div");
                        meta.className = "habit-meta";
                        meta.textContent = item.TimeText ? ("Check-in lúc " + item.TimeText) : "Đã check-in";
                        info.appendChild(title);
                        info.appendChild(meta);
                        const badge = document.createElement("span");
                        badge.className = "status st-graded";
                        badge.textContent = (item.Count || 1) + " lần";
                        row.appendChild(info);
                        row.appendChild(badge);
                        listEl.appendChild(row);
                    });
                }
            }
            openModal(dayModal);
        });
    }

    // 7. XEM THÊM / THU GỌN NGÀY CHƯA CHECK-IN (6 mục gần nhất -> mở rộng 30 ngày)
    const toggleMissedBtn = document.getElementById("toggleMissedBtn");
    if (toggleMissedBtn) {
        let expanded = false;
        const extraCount = toggleMissedBtn.dataset.extraCount || "";
        toggleMissedBtn.addEventListener("click", () => {
            expanded = !expanded;
            document.querySelectorAll(".habit-missed-extra").forEach(el => { el.hidden = !expanded; });
            toggleMissedBtn.textContent = expanded ? "Thu gọn" : `Xem thêm (${extraCount})`;
        });
    }
});
