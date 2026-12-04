/* =====================================================================
   LIFEHUB - HABIT MANAGEMENT  |  wwwroot/js/habit.js
   Chép từ study.js: JS chỉ xử lý tương tác giao diện, KHÔNG tính tiến độ hay đếm dữ liệu (việc của C#).
   Các biểu mẫu gửi dữ liệu đến HabitController; JavaScript chỉ hỗ trợ tương tác và kiểm tra nhanh.

   QUY ƯỚC HTML
   - Nút mở modal:  data-open="<id modal>" data-mode="create|edit|delete" data-title="Tiêu đề modal"
                    data-action="<url POST>"  (ghi đè action của form, dùng cho sửa/xóa)
                    Các data-* còn lại tự điền vào ô có name trùng (không phân biệt hoa thường).
                    Ngoại lệ: data-habittitle -> ô name="Title" (data-title đã dùng cho tiêu đề modal).
   - Ô Id ẩn:       <input type="hidden" name="Id" disabled> chỉ bật khi mode = edit | delete.
   - Chữ trong modal: <strong data-text="name"> lấy từ data-name của nút mở.
      - Form lọc GET:  data-autosubmit trên select/input -> tự gửi khi đổi.
   - Toast:         [data-toast] tự ẩn sau vài giây.
   ===================================================================== */
document.addEventListener("DOMContentLoaded", () => {
    "use strict";
    const page = document.querySelector(".habit-page");
    if (!page) return;

    // 1. TOAST do server render (TempData)
    page.querySelectorAll("[data-toast]").forEach(el => setTimeout(() => { el.hidden = true; }, 4200));

    // 2. MODAL
    function openModal(modal) {
        modal.hidden = false;
        document.body.classList.add("habit-modal-open");
        const first = modal.querySelector("input:not([type=hidden]):not(:disabled), select:not(:disabled), textarea");
        if (first) first.focus();
    }
    function closeModal(modal) {
        modal.hidden = true;
        if (!document.querySelector(".habit-modal:not([hidden])")) document.body.classList.remove("habit-modal-open");
    }

    // Dấu * cho ô bắt buộc
    document.querySelectorAll(".habit-modal [required]").forEach(el => {
        const field = el.closest(".field");
        if (field) field.classList.add("required");
    });
    const clearInvalid = form => form.querySelectorAll(".field.invalid").forEach(f => f.classList.remove("invalid"));
    document.addEventListener("input", e => {
        const f = e.target.closest && e.target.closest(".field.invalid");
        if (f) f.classList.remove("invalid");
    });

    const RESERVED = new Set(["open", "mode", "action", "title"]);
    const ALIAS = { habittitle: "title" };

    function prepareForm(modal, trigger) {
        const mode = trigger.dataset.mode || "create";
        const form = modal.querySelector("form");
        const titleEl = modal.querySelector("[data-modal-title]");
        if (titleEl && trigger.dataset.title) titleEl.textContent = trigger.dataset.title;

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
        Object.entries(trigger.dataset).forEach(([key, value]) => {
            modal.querySelectorAll(`[data-text="${key}"]`).forEach(el => { el.textContent = value; });
        });
    }

    document.addEventListener("click", e => {
        const opener = e.target.closest("[data-open]");
        if (opener) {
            const modal = document.getElementById(opener.dataset.open);
            if (modal) { prepareForm(modal, opener); openModal(modal); }
            return;
        }
        const closer = e.target.closest("[data-close]");
        if (closer) {
            const modal = closer.closest(".habit-modal");
            if (modal) closeModal(modal);
            return;
        }
        if (e.target.classList.contains("habit-modal")) closeModal(e.target);
    });
    document.addEventListener("keydown", e => {
        if (e.key === "Escape") document.querySelectorAll(".habit-modal:not([hidden])").forEach(closeModal);
    });

    // 3. Kiểm tra nhanh phía trình duyệt; controller vẫn kiểm tra lại trước khi lưu.
    document.addEventListener("submit", e => {
        const form = e.target;
        if (!form.matches || !form.matches("[data-validate]")) return;
        let box = form.querySelector(".form-error");
        clearInvalid(form);
        if (!box) {
            box = document.createElement("p");
            box.className = "form-error"; box.setAttribute("role", "alert"); box.hidden = true;
            form.insertBefore(box, form.querySelector(".habit-modal-foot"));
        }
        if (!form.checkValidity()) {
            e.preventDefault();
            const invalid = Array.from(form.elements).filter(el => el.willValidate && !el.checkValidity());
            const names = invalid.map(el => {
                const field = el.closest(".field");
                if (field) field.classList.add("invalid");
                const label = field && field.querySelector("label");
                return label ? label.textContent.replace("*", "").trim() : el.name;
            });
            box.textContent = "Chưa nhập đúng: " + names.join(", ") + ".";
            box.hidden = false;
            if (invalid[0]) invalid[0].focus();
            return;
        }
        box.hidden = true;
    });

    // 4. FORM LỌC GET tự gửi khi đổi lựa chọn
    document.querySelectorAll("[data-autosubmit]").forEach(el => {
        el.addEventListener("change", () => { if (el.form) el.form.requestSubmit(); });
    });
});
