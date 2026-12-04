/* =====================================================================
   LIFEHUB - LIFESTYLE (SINH HOẠT CÁ NHÂN)  |  wwwroot/js/lifestyle.js
   Vai trò: điều khiển hộp thoại thống nhất (#sleepModal, #activityModal, #planModal
   với các chế độ detail / form / apply / delete), kiểm tra trường bắt buộc (* đỏ)
   qua window.LifeHub.validateForm, hiển thị thông báo qua window.LifeHub.toast,
   và tự gửi form lọc GET.
   ===================================================================== */
document.addEventListener("DOMContentLoaded", () => {
    "use strict";
    const page = document.querySelector(".life-page");
    if (!page) return;

    function toast(message, type = "info") {
        if (!message) return;
        if (window.LifeHub && typeof window.LifeHub.toast === "function") {
            window.LifeHub.toast(message, type);
            return;
        }
        let stack = page.querySelector(".life-toast-stack");
        if (!stack) { stack = document.createElement("div"); stack.className = "life-toast-stack"; page.appendChild(stack); }
        const el = document.createElement("div");
        el.className = "life-toast" + (type === "error" ? " error" : "");
        el.setAttribute("role", "status");
        el.textContent = message;
        stack.appendChild(el);
        setTimeout(() => el.remove(), 3800);
    }

    // 1. TOAST do server render (nếu có)
    page.querySelectorAll("[data-toast]").forEach(el => {
        if (el.textContent.trim()) toast(el.textContent.trim(), el.classList.contains("error") ? "error" : "info");
        el.hidden = true;
    });

    const SERVER_UNAVAILABLE = "Không thể lưu thay đổi: phân hệ Sinh hoạt cá nhân chưa kết nối API lưu/xóa trên máy chủ.";

    // 2. MODAL THỐNG NHẤT
    const MODAL_ALIAS = {
        sleepViewModal: { id: "sleepModal", section: "detail" },
        applyModal: { id: "planModal", section: "apply" }
    };
    let lastTrigger = null;

    function resolveTarget(openId, mode) {
        if (MODAL_ALIAS[openId]) {
            return { modal: document.getElementById(MODAL_ALIAS[openId].id), section: MODAL_ALIAS[openId].section };
        }
        const modal = document.getElementById(openId);
        let section = mode === "detail" ? "detail" : mode === "delete" ? "delete" : mode === "apply" ? "apply" : "form";
        return { modal, section };
    }

    function switchLifeSection(modal, target) {
        const sections = modal.querySelectorAll("[data-life-section]");
        if (!sections.length) return modal;
        let active = modal;
        sections.forEach(sec => {
            const match = sec.dataset.lifeSection === target;
            sec.hidden = !match;
            if (match) active = sec;
        });
        return active;
    }

    function openModal(modal) {
        modal.hidden = false;
        document.body.classList.add("life-modal-open");
        const activeSection = modal.querySelector("[data-life-section]:not([hidden])") || modal;
        const first = activeSection.querySelector("input:not([type=hidden]):not(:disabled), select:not(:disabled), textarea");
        if (first) first.focus();
    }

    function closeModal(modal) {
        modal.hidden = true;
        if (!document.querySelector(".life-modal:not([hidden])")) document.body.classList.remove("life-modal-open");
    }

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

    const RESERVED = new Set(["open", "mode", "action", "title", "editable", "activities"]);

    function fillDetail(modal, trigger) {
        lastTrigger = trigger;
        switchLifeSection(modal, "detail");
        const d = trigger.dataset;
        const titleEl = modal.querySelector("[data-modal-title]");
        if (titleEl) {
            titleEl.textContent = modal.id === "sleepModal" ? "Chi tiết giấc ngủ" : "Chi tiết hoạt động";
        }
        modal.querySelectorAll("[data-text]").forEach(el => {
            const v = d[el.dataset.text];
            el.textContent = v && v.trim() ? v : "—";
        });
        const editable = d.editable !== "false";
        modal.querySelectorAll("[data-if-editable]").forEach(el => { el.hidden = !editable; });
        modal.querySelectorAll("[data-if-readonly]").forEach(el => { el.hidden = editable; });
    }

    function prepareForm(modal, trigger, sectionName, explicitMode) {
        const mode = explicitMode || trigger.dataset.mode || "create";
        const activeSection = switchLifeSection(modal, sectionName);
        const form = activeSection ? activeSection.querySelector("form") : modal.querySelector("form");
        const titleEl = modal.querySelector("[data-modal-title]");
        if (titleEl) {
            titleEl.textContent = trigger.dataset.title || (
                mode === "delete" ? "Xác nhận xóa" :
                sectionName === "apply" ? "Áp dụng kế hoạch vào lịch" :
                modal.id === "metricsModal" ? "Cập nhật chỉ số sức khỏe" :
                mode === "edit" ? (modal.id === "sleepModal" ? "Chỉnh sửa giấc ngủ" : modal.id === "activityModal" ? "Chỉnh sửa hoạt động" : "Sửa kế hoạch") :
                (modal.id === "sleepModal" ? "Ghi nhận giấc ngủ" : modal.id === "activityModal" ? "Ghi nhận hoạt động" : "Tạo kế hoạch sinh hoạt")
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
                const field = fields.find(f => f.name && f.name.toLowerCase() === rawKey);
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
            const mode = opener.dataset.mode || (opener.dataset.open === "applyModal" ? "apply" : "create");
            const { modal, section } = resolveTarget(opener.dataset.open, mode);
            if (modal) {
                if (section === "detail") fillDetail(modal, opener);
                else prepareForm(modal, opener, section, mode);
                openModal(modal);
            }
            return;
        }

        const editBtn = e.target.closest("[data-edit-detail]");
        if (editBtn && lastTrigger) {
            const modal = editBtn.closest(".life-modal");
            prepareForm(modal, lastTrigger, "form", "edit");
            openModal(modal);
            return;
        }

        const delBtn = e.target.closest("[data-delete-detail]");
        if (delBtn && lastTrigger) {
            const modal = delBtn.closest(".life-modal");
            prepareForm(modal, lastTrigger, "delete", "delete");
            openModal(modal);
            return;
        }

        const backBtn = e.target.closest("[data-back-detail]");
        if (backBtn && lastTrigger) {
            const modal = backBtn.closest(".life-modal");
            fillDetail(modal, lastTrigger);
            openModal(modal);
            return;
        }

        const closer = e.target.closest("[data-close]");
        if (closer) {
            const modal = closer.closest(".life-modal");
            if (modal) closeModal(modal);
            return;
        }
        if (e.target.classList.contains("life-modal") || e.target.classList.contains("life-modal-backdrop")) {
            const modal = e.target.closest(".life-modal");
            if (modal) closeModal(modal);
        }
    });

    document.addEventListener("keydown", e => {
        if (e.key === "Escape") { document.querySelectorAll(".life-modal:not([hidden])").forEach(closeModal); return; }
        if ((e.key === "Enter" || e.key === " ") && document.activeElement && document.activeElement.classList.contains("is-clickable-card")) {
            e.preventDefault();
            document.activeElement.click();
        }
    });

    // 3. KIỂM TRA DỮ LIỆU & GỬI FORM (kiểm tra trường bắt buộc trước khi gửi về Controller)
    document.addEventListener("submit", e => {
        const form = e.target;
        if (!form || form.tagName !== "FORM") return;
        const isLifeForm = form.closest(".life-modal") || form.hasAttribute("data-validate") || form.hasAttribute("data-simulate");
        if (!isLifeForm) return;

        clearInvalid(form);

        let box = form.querySelector(".form-error");
        if (form.matches("[data-validate]")) {
            if (!box) {
                box = document.createElement("p");
                box.className = "form-error";
                box.setAttribute("role", "alert");
                if (form.dataset.validate === "plan") {
                const s = (form.querySelector('[name="StartDate"]') || {}).value;
                const en = (form.querySelector('[name="EndDate"]') || {}).value;
                if (s && en && en < s) {
                    e.preventDefault();
                    box.textContent = "Ngày kết thúc không được trước ngày bắt đầu.";
                    box.hidden = false;
                    return;
                }
            }
            if (form.dataset.validate === "apply") {
                const f = (form.querySelector('[name="FromDate"]') || {}).value;
                const t = (form.querySelector('[name="ToDate"]') || {}).value;
                if (f && t && t < f) {
                    e.preventDefault();
                    box.textContent = "Đến ngày không được trước Từ ngày.";
                    box.hidden = false;
                    return;
                }
            }
            box.hidden = true;
                form.insertBefore(box, form.querySelector(".life-modal-foot"));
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
            if (form.dataset.validate === "plan") {
                const s = (form.querySelector('[name="StartDate"]') || {}).value;
                const en = (form.querySelector('[name="EndDate"]') || {}).value;
                if (s && en && en < s) {
                    e.preventDefault();
                    box.textContent = "Ngày kết thúc không được trước ngày bắt đầu.";
                    box.hidden = false;
                    return;
                }
            }
            if (form.dataset.validate === "apply") {
                const f = (form.querySelector('[name="FromDate"]') || {}).value;
                const t = (form.querySelector('[name="ToDate"]') || {}).value;
                if (f && t && t < f) {
                    e.preventDefault();
                    box.textContent = "Đến ngày không được trước Từ ngày.";
                    box.hidden = false;
                    return;
                }
            }
            box.hidden = true;
        }
        if (form.hasAttribute("data-simulate")) {
            e.preventDefault();
            toast(SERVER_UNAVAILABLE, "error");
        }
    });

    // 3b. TRÌNH SỬA DANH SÁCH HOẠT ĐỘNG TRONG KẾ HOẠCH (modal #planModal)
    const planModal = document.getElementById("planModal");
    if (planModal) {
        const tpl = planModal.parentElement.querySelector("template[data-row-template]");
        const list = planModal.querySelector("[data-rows]");

        function renumber() {
            if (!list) return;
            list.querySelectorAll("[data-row]").forEach((row, i) => {
                row.querySelectorAll("[name]").forEach(el => { el.name = el.name.replace(/Activities\[\d+\]/, `Activities[${i}]`); });
                row.querySelectorAll("[id]").forEach(el => { el.id = el.id.replace(/-\d+$/, `-${i}`); });
                row.querySelectorAll("label[for]").forEach(l => { l.htmlFor = l.htmlFor.replace(/-\d+$/, `-${i}`); });
                const rm = row.querySelector("[data-remove-row]");
                if (rm) rm.hidden = list.children.length === 1;
            });
        }
        function addRow(item) {
            if (!tpl || !list) return;
            const html = tpl.innerHTML.replace(/__i__/g, String(list.children.length));
            list.insertAdjacentHTML("beforeend", html);
            const row = list.lastElementChild;
            if (row && item) {
                const idInput = row.querySelector('input[name$=".Id"]');
                const nameInput = row.querySelector('input[name$=".Name"]');
                const timeInput = row.querySelector('input[name$=".Time"]');
                const durInput = row.querySelector('input[name$=".DurationMin"]');
                const remSelect = row.querySelector('select[name$=".ReminderMin"]');
                if (idInput) idInput.value = String(item.id || 0);
                if (nameInput) nameInput.value = item.name || "";
                if (timeInput) timeInput.value = item.time || "";
                if (durInput) durInput.value = String(item.durationMin ?? 15);
                if (remSelect) remSelect.value = String(item.reminderMin ?? 0);
                if (Array.isArray(item.days)) {
                    const daySet = new Set(item.days.map(Number));
                    row.querySelectorAll('input[type="checkbox"][name$=".Days"]').forEach(cb => {
                        cb.checked = daySet.has(Number(cb.value));
                    });
                }
            }
            renumber();
            if (!item && row && list.children.length > 1) {
                const first = row.querySelector('input:not([type="hidden"])');
                if (first) first.focus();
            }
        }
        function resetRows(items) {
            if (!list) return;
            list.innerHTML = "";
            if (Array.isArray(items) && items.length > 0) {
                items.forEach(item => addRow(item));
            } else {
                addRow();
            }
        }

        planModal.addEventListener("click", e => {
            if (e.target.closest("[data-add-row]")) { addRow(); return; }
            const rm = e.target.closest("[data-remove-row]");
            if (rm && list && list.children.length > 1) { rm.closest("[data-row]").remove(); renumber(); }
        });
        document.addEventListener("click", e => {
            const opener = e.target.closest("[data-open]");
            if (!opener || opener.dataset.open !== "planModal") return;
            if (opener.dataset.mode === "apply" || opener.dataset.mode === "delete") return;
            if (opener.dataset.mode === "edit" && opener.dataset.activities) {
                try {
                    const parsed = JSON.parse(opener.dataset.activities);
                    resetRows(parsed);
                    return;
                } catch { /* fallback to default row */ }
            }
            resetRows();
        });
    }

    // 4. FORM LỌC GET tự gửi khi đổi lựa chọn
    document.querySelectorAll("[data-autosubmit]").forEach(el => {
        el.addEventListener("change", () => { if (el.form) el.form.requestSubmit(); });
    });
});
