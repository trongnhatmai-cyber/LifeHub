/* =====================================================================
   LIFEHUB - GOAL MANAGEMENT  |  wwwroot/js/goal.js
   Vai trò: điều khiển hộp thoại thống nhất (#goalModal, #krModal với 3 chế độ
   detail / form / delete), kiểm tra dữ liệu bắt buộc (* đỏ) qua window.LifeHub.validateForm,
   và tự gửi form lọc GET. Toàn bộ tính toán tiến độ do C# đảm nhiệm.
   ===================================================================== */
document.addEventListener("DOMContentLoaded", () => {
    "use strict";
    const page = document.querySelector(".goal-page");
    if (!page) return;

    // 1. TOAST: Chuyển flash cũ sang toast toàn cục nếu có
    page.querySelectorAll("[data-toast]").forEach(el => {
        if (window.LifeHub && typeof window.LifeHub.toast === "function" && el.textContent.trim()) {
            window.LifeHub.toast(el.textContent.trim(), el.classList.contains("error") ? "error" : "info");
        }
        el.hidden = true;
    });

    // 2. MODAL THỐNG NHẤT (#goalModal & #krModal)
    let lastTrigger = null;

    function switchGoalSection(modal, target) {
        const sections = modal.querySelectorAll("[data-goal-section]");
        if (!sections.length) return modal;
        let active = modal;
        sections.forEach(sec => {
            const match = sec.dataset.goalSection === target;
            sec.hidden = !match;
            if (match) active = sec;
        });
        return active;
    }

    function openModal(modal) {
        modal.hidden = false;
        document.body.classList.add("goal-modal-open");
        const activeSection = modal.querySelector("[data-goal-section]:not([hidden])") || modal;
        const first = activeSection.querySelector("input:not([type=hidden]):not(:disabled), select:not(:disabled), textarea");
        if (first) first.focus();
    }

    function closeModal(modal) {
        modal.hidden = true;
        if (!document.querySelector(".goal-modal:not([hidden])")) document.body.classList.remove("goal-modal-open");
    }

    // Tự động gắn dấu * đỏ cho nhãn trường bắt buộc nếu chưa có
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

    const RESERVED = new Set(["open", "mode", "action", "editaction", "deleteaction", "title", "haskr", "editable", "reviewurl", "krurl"]);
    const ALIAS = { goaltitle: "title", krtitle: "title" };

    function fillDetail(modal, trigger) {
        lastTrigger = trigger;
        switchGoalSection(modal, "detail");
        const d = trigger.dataset;
        const titleEl = modal.querySelector("[data-modal-title]");
        if (titleEl) titleEl.textContent = modal.id === "krModal" ? "Chi tiết Key Result" : "Chi tiết mục tiêu";

        modal.querySelectorAll("[data-text]").forEach(el => {
            const v = d[el.dataset.text];
            el.textContent = v && v.trim() ? v : "—";
        });

        const editable = d.editable !== "false";
        const status = (d.status || "").toLowerCase();

        modal.querySelectorAll("[data-if-editable]").forEach(el => { el.hidden = !editable; });
        modal.querySelectorAll("[data-if-readonly]").forEach(el => { el.hidden = editable; });
        modal.querySelectorAll("[data-if-active]").forEach(el => { el.hidden = !editable || status !== "active"; });
        modal.querySelectorAll("[data-if-paused]").forEach(el => { el.hidden = !editable || status !== "paused"; });
        modal.querySelectorAll("[data-if-completed]").forEach(el => { el.hidden = !editable || status !== "completed"; });

        // Gán Id cho các form hành động nhanh trong modal chi tiết
        modal.querySelectorAll("[data-goal-id-input], [data-kr-id-input]").forEach(inp => { inp.value = d.id || ""; });
        modal.querySelectorAll("[data-kr-val-input]").forEach(inp => { inp.value = d.currentvalue || "0"; });

        const krLink = modal.querySelector("[data-kr-link]");
        if (krLink) {
            krLink.hidden = !d.krurl;
            if (d.krurl) krLink.href = d.krurl;
        }
        const rvLink = modal.querySelector("[data-review-link]");
        if (rvLink) {
            rvLink.hidden = !d.reviewurl;
            if (d.reviewurl) rvLink.href = d.reviewurl;
        }
    }

    function prepareForm(modal, trigger, explicitMode) {
        const mode = explicitMode || trigger.dataset.mode || "create";
        const sectionKey = mode === "delete" ? "delete" : "form";
        const section = switchGoalSection(modal, sectionKey);
        const form = section ? section.querySelector("form") : modal.querySelector("form");
        const titleEl = modal.querySelector("[data-modal-title]");
        if (titleEl) {
            titleEl.textContent = trigger.dataset.title || (
                mode === "delete" ? "Xác nhận xóa" :
                mode === "edit" ? (modal.id === "krModal" ? "Chỉnh sửa Key Result" : "Chỉnh sửa mục tiêu") :
                (modal.id === "krModal" ? "Thêm Key Result" : "Tạo mục tiêu")
            );
        }

        if (form) {
            if (!form.dataset.defaultAction) form.dataset.defaultAction = form.getAttribute("action") || "";
            form.reset();
            let targetAction = form.dataset.defaultAction;
            if (mode === "edit") targetAction = trigger.dataset.editaction || trigger.dataset.action || targetAction;
            else if (mode === "delete") targetAction = trigger.dataset.deleteaction || trigger.dataset.action || targetAction;
            form.setAttribute("action", targetAction);

            const idInput = form.querySelector('[name="Id"]');
            if (idInput) idInput.disabled = !(mode === "edit" || mode === "delete");

            const fields = Array.from(form.elements);
            Object.entries(trigger.dataset).forEach(([rawKey, value]) => {
                if (RESERVED.has(rawKey)) return;
                const key = ALIAS[rawKey] || rawKey;
                const field = fields.find(f => f.name && f.name.toLowerCase() === key);
                if (field) field.value = value;
            });

            // Mục tiêu đã có Key Result: tiến độ do hệ thống tính, ẩn ô nhập tay.
            form.querySelectorAll("[data-manual-progress]").forEach(el => {
                const lock = trigger.dataset.haskr === "true";
                el.hidden = lock;
                const input = el.querySelector("input");
                if (input) input.disabled = lock;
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

        // Bấm Chỉnh sửa trong modal chi tiết
        const editBtn = e.target.closest("[data-edit-detail]");
        if (editBtn && lastTrigger) {
            const modal = editBtn.closest(".goal-modal");
            prepareForm(modal, lastTrigger, "edit");
            openModal(modal);
            return;
        }

        // Bấm Xóa trong modal chi tiết
        const delBtn = e.target.closest("[data-delete-detail]");
        if (delBtn && lastTrigger) {
            const modal = delBtn.closest(".goal-modal");
            prepareForm(modal, lastTrigger, "delete");
            openModal(modal);
            return;
        }

        // Quay lại chi tiết từ màn xác nhận xóa
        const backBtn = e.target.closest("[data-back-detail]");
        if (backBtn && lastTrigger) {
            const modal = backBtn.closest(".goal-modal");
            fillDetail(modal, lastTrigger);
            openModal(modal);
            return;
        }

        const closer = e.target.closest("[data-close]");
        if (closer) {
            const modal = closer.closest(".goal-modal");
            if (modal) closeModal(modal);
            return;
        }
        if (e.target.classList.contains("goal-modal") || e.target.classList.contains("goal-modal-backdrop")) {
            const modal = e.target.closest(".goal-modal");
            if (modal) closeModal(modal);
        }
    });

    document.addEventListener("keydown", e => {
        if (e.key === "Escape") { document.querySelectorAll(".goal-modal:not([hidden])").forEach(closeModal); return; }
        if ((e.key === "Enter" || e.key === " ") && document.activeElement && document.activeElement.classList.contains("is-clickable-card")) {
            e.preventDefault();
            document.activeElement.click();
        }
    });

    // Kiểm tra hợp lệ các form POST trong modal Goal trước khi gửi về Controller
    document.querySelectorAll(".goal-modal form").forEach(form => {
        form.addEventListener("submit", event => {
            clearInvalid(form);
            let box = form.querySelector(".form-error");
            if (!box && form.closest('[data-goal-section="form"]')) {
                box = document.createElement("p");
                box.className = "form-error";
                box.setAttribute("role", "alert");
                box.hidden = true;
                form.insertBefore(box, form.querySelector(".goal-modal-foot"));
            }

            if (window.LifeHub && typeof window.LifeHub.validateForm === "function") {
                if (!window.LifeHub.validateForm(form)) {
                    event.preventDefault();
                    if (box) {
                        box.textContent = "Vui lòng điền đầy đủ và chính xác các trường bắt buộc được đánh dấu (*).";
                        box.hidden = false;
                    }
                    return;
                }
            } else if (!form.checkValidity()) {
                event.preventDefault();
                if (box) {
                    box.textContent = "Vui lòng kiểm tra lại thông tin bắt buộc.";
                    box.hidden = false;
                }
                return;
            }

            // Kiểm tra ngày bắt đầu <= ngày mục tiêu nếu có nhập cả hai
            const sd = form.querySelector('[name="StartDate"]');
            const td = form.querySelector('[name="TargetDate"]');
            if (sd && td && sd.value && td.value && td.value < sd.value) {
                event.preventDefault();
                if (box) {
                    box.textContent = "Ngày mục tiêu không được nhỏ hơn ngày bắt đầu.";
                    box.hidden = false;
                }
                const f = td.closest(".field");
                if (f) f.classList.add("invalid");
                if (window.LifeHub && window.LifeHub.toast) window.LifeHub.toast("Ngày mục tiêu không được nhỏ hơn ngày bắt đầu.", "error");
            }
        });
    });

    // 3. FORM LỌC GET tự gửi khi đổi lựa chọn
    document.querySelectorAll("[data-autosubmit]").forEach(el => {
        el.addEventListener("change", () => { if (el.form) el.form.requestSubmit(); });
    });

    // 4. CHUYỂN ĐỔI LƯỚI / DANH SÁCH (lưu localStorage)
    document.querySelectorAll(".view-toggle[data-target]").forEach(toggle => {
        const target = document.querySelector(toggle.dataset.target);
        if (!target) return;
        const key = "lifehub.goal.view." + toggle.dataset.target.replace("#", "");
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
});
