/* =====================================================================
   LIFEHUB - STUDY MANAGEMENT  |  wwwroot/js/study.js   (MỘT FILE DUY NHẤT)

   Thay thế cả study.js cũ và study-pages.js. Sau khi chép file này vào:
   - Xóa wwwroot/js/study-pages.js.
   - Mọi View trong Views/Study đều nạp đúng một dòng:
       <script src="~/js/study.js" asp-append-version="true"></script>

   VAI TRÒ (đúng quy ước MVC + Mock Data của LIFEHUB)
   JavaScript CHỈ xử lý tương tác giao diện:
     1. Mở / đóng hộp thoại (modal), điền sẵn form khi sửa.
     2. Ẩn / hiện ô chỉ dùng cho bài thi.
     3. Kiểm tra form phía trình duyệt (giờ, ngày kết thúc phải sau ngày bắt đầu).
     4. Lọc nhanh bảng bài tập ở trang Tổng quan (lọc hàng đã được Razor render sẵn).
     5. Tự gửi form lọc (GET) khi đổi lựa chọn.
     6. Thông báo nhỏ (toast).
     7. Xem chi tiết (modal dùng chung) khi bấm vào dòng bảng, thẻ môn học / học kỳ / tài liệu,
        ô lịch học (xem mục 9).
   JS KHÔNG chứa dữ liệu học tập, không tính GPA / tiến độ / đếm bài. Việc đó do C# làm.
   Các form có action thật gửi về StudyController; form chưa bật API hiển thị lý do lỗi rõ ràng qua toast.

   QUY ƯỚC HTML MÀ FILE NÀY HIỂU (dùng cho mọi phân hệ sau)
   - Nút mở modal:   data-open="<id modal>"  data-mode="create|edit|delete"
                     data-title="Tiêu đề modal"  data-action="<url POST khi sửa>"
                     Các data-* còn lại tự điền vào ô input có name trùng (không phân biệt hoa thường):
                       data-code="IT301"  -> <input name="Code">
                       data-targetscore   -> <input name="TargetScore">
                     Ngoại lệ: data-assignmenttitle -> ô name="Title" (vì data-title đã dùng cho tiêu đề modal).
   - Tiêu đề modal:  phần tử có thuộc tính data-modal-title.
   - Hiển thị chữ trong modal: <strong data-text="name"> được điền từ data-name của nút mở.
   - Nút đóng:       data-close  (vẫn chấp nhận data-close-modal cũ).
   - Ô Id ẩn:        <input type="hidden" name="Id" disabled> -> JS chỉ bật khi mode = edit hoặc delete.
   - Ô chỉ cho bài thi: thêm thuộc tính data-exam-only vào .field, form phải có select name="Kind".
   - Form mô phỏng:  <form data-simulate> -> chặn gửi và hiện toast. Khi có back-end, BỎ data-simulate.
   - Kiểm tra thêm:  <form data-validate="slot|semester"> (xem hàm validate).
   - Form lọc GET:   select/input có data-autosubmit sẽ tự gửi form khi đổi.
   - Lọc nhanh Tổng quan: nút .study-chip[data-filter] + <tbody id="assignmentBody"> với
                     <tr data-status data-kind> + <tr id="assignmentEmpty">.

   LƯU Ý CSS: modal dùng position: fixed nên KHÔNG đặt bên trong .study-card / .summary-card
   (các thẻ này có hiệu ứng hover transform, sẽ làm modal lệch vị trí). Hãy đặt modal
   là con trực tiếp của .study-page.
===================================================================== */

document.addEventListener("DOMContentLoaded", () => {
    "use strict";

    // Chỉ chạy trong trang học tập.
    const page = document.querySelector(".study-page");
    if (!page) return;

    // ================================================================
    // 1. THÔNG BÁO NHỎ (TOAST) - chuyển tiếp về khay toast dùng chung #lhToastStack
    // ================================================================
    let toastEl = document.getElementById("studyToast");
    let toastTimer = null;

    function toast(message, type = "info") {
        if (window.LifeHub && window.LifeHub.toast) {
            window.LifeHub.toast(message, type);
            return;
        }
        if (!toastEl) {
            toastEl = document.createElement("div");
            toastEl.className = "study-toast";
            toastEl.setAttribute("role", "status");
            page.appendChild(toastEl);
        }
        toastEl.textContent = message;
        toastEl.hidden = false;
        clearTimeout(toastTimer);
        toastTimer = setTimeout(() => { toastEl.hidden = true; }, 3800);
    }

    // ================================================================
    // 2. MỞ / ĐÓNG MODAL
    // ================================================================
    function openModal(modal) {
        modal.hidden = false;
        document.body.classList.add("study-modal-open");   // khóa cuộn trang phía sau
        const first = modal.querySelector("input:not([type=hidden]):not(:disabled), select:not(:disabled)");
        if (first) first.focus();
    }

    function closeModal(modal) {
        modal.hidden = true;
        // Chỉ mở khóa cuộn khi không còn modal nào đang mở.
        if (!document.querySelector(".study-modal:not([hidden])")) {
            document.body.classList.remove("study-modal-open");
        }
    }

    // ================================================================
    // 2b. NHẮC NHỞ Ô BẮT BUỘC
    // Ô nào có thuộc tính required thì tự thêm class "required" cho .field,
    // CSS sẽ hiện dấu * đỏ sau nhãn. Không cần sửa View.
    // ================================================================
    document.querySelectorAll(".study-modal [required]").forEach(el => {
        const field = el.closest(".field");
        if (field) field.classList.add("required");
    });

    function clearInvalid(form) {
        form.querySelectorAll(".field.invalid").forEach(f => f.classList.remove("invalid"));
    }

    // Lấy (hoặc tạo) dòng báo lỗi của form.
    function errorBox(form) {
        let box = form.querySelector(".form-error");
        if (!box) {
            box = document.createElement("p");
            box.className = "form-error";
            box.setAttribute("role", "alert");
            box.hidden = true;
            const foot = form.querySelector(".study-modal-foot");
            form.insertBefore(box, foot || null);
        }
        return box;
    }

    // Khi gõ vào ô đang báo lỗi thì gỡ viền đỏ của ô đó.
    document.addEventListener("input", event => {
        const field = event.target.closest && event.target.closest(".field.invalid");
        if (field) field.classList.remove("invalid");
    });

    // ================================================================
    // 3. CHUẨN BỊ FORM TRƯỚC KHI MỞ (thêm / sửa / xóa)
    // ================================================================
    // data-* dành riêng, không điền vào ô nhập.
    const RESERVED = new Set(["open", "mode", "action", "title"]);
    // Tên data-* khác tên ô nhập.
    const ALIAS = { assignmenttitle: "title", doctitle: "title" };

    // Ẩn/hiện các ô chỉ dùng cho bài thi (giữa kỳ, cuối kỳ).
    function syncExamFields(form) {
        const kind = form.querySelector('[name="Kind"]');
        const isExam = !!kind && (kind.value === "midterm" || kind.value === "final");
        form.querySelectorAll("[data-exam-only]").forEach(el => { el.hidden = !isExam; });
    }

    // ================================================================
    // 3b. TRÌNH SOẠN THẢO VÀ TỆP ĐÍNH KÈM
    // - .study-editor (View _StudyEditor): thanh định dạng + vùng soạn; nội dung gửi qua ô ẩn name="Content".
    // - input[type=file][data-max-mb]: báo ngay nếu tệp quá lớn (server vẫn kiểm tra lại).
    // - [data-current-attachment]: dòng "Đang đính kèm" khi sửa bài tập có tệp.
    // ================================================================
    function editorArea(editor) { return editor.querySelector(".study-editor-area"); }

    // Điền lại trình soạn thảo mỗi lần mở form: trống khi thêm, tải nội dung đã lưu khi sửa.
    function prepareExtras(form, trigger) {
        form.querySelectorAll(".study-editor").forEach(editor => {
            const area = editorArea(editor);
            area.innerHTML = "";
            editor.querySelector('input[name="Content"]').value = "";

            const id = trigger.dataset.contentid;
            if (trigger.dataset.mode === "edit" && id && editor.dataset.loadUrl) {
                fetch(editor.dataset.loadUrl + "?id=" + encodeURIComponent(id), { credentials: "same-origin" })
                    .then(r => (r.ok ? r.json() : null))
                    .then(data => { if (data && typeof data.html === "string") area.innerHTML = data.html; })   // server đã làm sạch
                    .catch(() => { /* để trống nếu không tải được */ });
            }
        });

        form.querySelectorAll("[data-current-attachment]").forEach(box => {
            const name = trigger.dataset.mode === "edit" ? (trigger.dataset.attachmentname || "") : "";
            box.hidden = !name;
            const label = box.querySelector("[data-current-name]");
            if (label) label.textContent = name;
        });
    }

    // Nút trên thanh định dạng. mousedown + preventDefault để vùng soạn không mất vùng chọn.
    document.addEventListener("mousedown", event => {
        if (event.target.closest(".study-editor-bar button")) event.preventDefault();
    });
    document.addEventListener("click", event => {
        const btn = event.target.closest(".study-editor-bar button[data-cmd]");
        if (!btn) return;
        const area = editorArea(btn.closest(".study-editor"));
        area.focus();
        const value = btn.dataset.value;
        document.execCommand(btn.dataset.cmd, false, value ? "<" + value + ">" : null);
    });

    // Dán luôn ở dạng chữ thường để không kéo theo định dạng lạ từ Word/web.
    document.addEventListener("paste", event => {
        const area = event.target.closest && event.target.closest(".study-editor-area");
        if (!area) return;
        event.preventDefault();
        const text = (event.clipboardData || window.clipboardData).getData("text/plain");
        document.execCommand("insertText", false, text);
    });

    // Trước khi gửi: chép nội dung vùng soạn vào ô ẩn (rỗng nếu chỉ có khoảng trắng).
    document.addEventListener("submit", event => {
        event.target.querySelectorAll(".study-editor").forEach(editor => {
            const area = editorArea(editor);
            const hasText = area.textContent.replace(/\u00a0/g, " ").trim().length > 0;
            editor.querySelector('input[name="Content"]').value = hasText ? area.innerHTML : "";
        });
    }, true);

    // Kiểm tra dung lượng tệp ngay khi chọn.
    document.addEventListener("change", event => {
        const input = event.target;
        if (!input.matches || !input.matches('input[type="file"][data-max-mb]')) return;
        const max = parseFloat(input.dataset.maxMb) * 1024 * 1024;
        const file = input.files && input.files[0];
        if (file && file.size > max) {
            input.value = "";
            toast("Tệp quá lớn, tối đa " + input.dataset.maxMb + " MB.");
        }
    });

    function prepareForm(modal, trigger) {
        const mode = trigger.dataset.mode || "create";

        // Chuyển đổi section bên trong modal theo chuẩn Work (form <-> delete)
        const sections = modal.querySelectorAll("[data-study-section]");
        if (sections.length) {
            const targetSec = mode === "delete" ? "delete" : "form";
            sections.forEach(sec => { sec.hidden = sec.dataset.studySection !== targetSec; });
        }

        const activeSection = modal.querySelector(`[data-study-section="${mode === "delete" ? "delete" : "form"}"]`) || modal;
        const form = activeSection.querySelector("form") || modal.querySelector("form");

        // Đổi tiêu đề modal (VD: "Thêm môn học" -> "Chỉnh sửa môn học" -> "Xóa môn học").
        const titleEl = modal.querySelector("[data-modal-title]");
        if (titleEl && trigger.dataset.title) titleEl.textContent = trigger.dataset.title;

        if (form) {
            // Nhớ action gốc (asp-action của chế độ thêm) để khôi phục sau khi sửa.
            if (!form.dataset.defaultAction) form.dataset.defaultAction = form.getAttribute("action") || "";
            form.reset();
            if (mode !== "delete") {
                form.setAttribute("action",
                    mode === "edit" && trigger.dataset.action ? trigger.dataset.action : form.dataset.defaultAction);
            }

            // Ô Id chỉ được gửi đi khi sửa hoặc xóa.
            const idInput = form.querySelector('[name="Id"]');
            if (idInput) {
                idInput.disabled = !(mode === "edit" || mode === "delete");
                if (trigger.dataset.id) idInput.value = trigger.dataset.id;
            }

            // Điền data-* của nút vào ô nhập có name trùng.
            const fields = Array.from(form.elements);
            Object.entries(trigger.dataset).forEach(([rawKey, value]) => {
                if (RESERVED.has(rawKey)) return;
                const key = ALIAS[rawKey] || rawKey;
                const field = fields.find(f => f.name && f.name.toLowerCase() === key);
                if (field) field.value = value;
            });

            const submitBtn = form.querySelector('button[type="submit"][data-edit-label]');
            if (submitBtn) {
                submitBtn.textContent = mode === "edit"
                    ? (submitBtn.dataset.editLabel || "Lưu thay đổi")
                    : (submitBtn.dataset.createLabel || "Thêm");
            }

            syncExamFields(form);
            prepareExtras(form, trigger);
            clearInvalid(form);
            if (window.LifeHub && window.LifeHub.clearFormErrors) window.LifeHub.clearFormErrors(form);
            const error = form.querySelector(".form-error");
            if (error) error.hidden = true;
        }

        // Điền chữ vào <... data-text="name"> (VD: tên môn trong modal xác nhận xóa).
        Object.entries(trigger.dataset).forEach(([key, value]) => {
            modal.querySelectorAll(`[data-text="${key}"]`).forEach(el => { el.textContent = value; });
        });
    }

    // ================================================================
    // 4. SỰ KIỆN CLICK / PHÍM CHUNG (event delegation)
    // ================================================================
    document.addEventListener("click", event => {
        // Mở modal
        const opener = event.target.closest("[data-open]");
        if (opener) {
            const modal = document.getElementById(opener.dataset.open);
            if (modal) {
                prepareForm(modal, opener);
                openModal(modal);
            }
            return;
        }

        // Đóng modal bằng nút Hủy / dấu ×  (chấp nhận cả data-close-modal cũ)
        const closer = event.target.closest("[data-close], [data-close-modal]");
        if (closer) {
            const modal = closer.closest(".study-modal");
            if (modal) closeModal(modal);
            return;
        }

        // Bấm vào nền mờ bên ngoài hộp thoại
        if (event.target.classList.contains("study-modal")) closeModal(event.target);
    });

    document.addEventListener("keydown", event => {
        if (event.key === "Escape") {
            document.querySelectorAll(".study-modal:not([hidden])").forEach(closeModal);
        }
    });

    // Đổi "Loại" trong form bài tập -> ẩn/hiện ô thời lượng, phòng thi.
    document.addEventListener("change", event => {
        const select = event.target;
        if (select.matches && select.matches('.study-modal [name="Kind"]')) syncExamFields(select.form);
    });

    // ================================================================
    // 5. KIỂM TRA FORM PHÍA TRÌNH DUYỆT
    // Chỉ kiểm tra những gì HTML5 không làm được. Back-end vẫn phải kiểm tra lại.
    // ================================================================
    function validate(form) {
        if (form.dataset.validate === "slot") {
            const start = form.querySelector('[name="Start"]').value;
            const end = form.querySelector('[name="End"]').value;
            if (start && end && end <= start) return "Giờ kết thúc phải sau giờ bắt đầu.";
        }
        if (form.dataset.validate === "semester") {
            const start = form.querySelector('[name="StartDate"]').value;
            const end = form.querySelector('[name="EndDate"]').value;
            if (start && end && end <= start) return "Ngày kết thúc phải sau ngày bắt đầu.";
        }
        return "";
    }

    // ================================================================
    // 6. KIỂM TRA & GỬI FORM (dùng validateForm dùng chung để chặn thiếu/sai)
    // ================================================================
    page.addEventListener("submit", event => {
        const form = event.target;
        if (!form || form.tagName !== "FORM") return;
        if (form.method && form.method.toLowerCase() === "get") return;

        // Bỏ qua các form ngắn trong bảng/card chỉ có input hidden (Đã nộp, Đặt làm hiện tại...)
        const hasVisibleInputs = Array.from(form.elements).some(el => el.type !== "hidden" && el.type !== "submit" && el.type !== "button");
        if (hasVisibleInputs) {
            const ok = window.LifeHub && window.LifeHub.validateForm ? window.LifeHub.validateForm(form) : form.checkValidity();
            if (!ok) {
                event.preventDefault();
                return;
            }
            const customMsg = validate(form);
            if (customMsg) {
                event.preventDefault();
                const error = errorBox(form);
                error.textContent = customMsg;
                error.hidden = false;
                toast(customMsg, "error");
                return;
            }
        }

        if (form.hasAttribute("data-simulate")) {
            event.preventDefault();
            toast("Thao tác chưa thể hoàn tất: chức năng lưu dữ liệu cho mục này ở máy chủ chưa được kích hoạt.", "error");
        }
    });

    // ================================================================
    // 7. FORM LỌC (GET): tự gửi khi đổi lựa chọn
    // Việc lọc thật do Controller + ViewModel làm; JS chỉ gửi form.
    // ================================================================
    document.querySelectorAll("[data-autosubmit]").forEach(el => {
        el.addEventListener("change", () => { if (el.form) el.form.requestSubmit(); });
    });

    // ================================================================
    // 8. LỌC NHANH BẢNG BÀI TẬP Ở TRANG TỔNG QUAN
    // Chỉ ẩn/hiện các hàng Razor đã render sẵn (không tạo dữ liệu mới).
    // Chỉ chạy khi trang có bảng #assignmentBody; chỉ tác động nút có data-filter,
    // nên không ảnh hưởng các chip dạng liên kết ở trang Môn học.
    // ================================================================
    const filterChips = document.querySelectorAll(".study-chip[data-filter]");
    const filterRows = document.querySelectorAll("#assignmentBody tr[data-status]");
    const emptyRow = document.getElementById("assignmentEmpty");

    if (filterChips.length && filterRows.length) {
        const selectedKinds = new Set();
        const selectedStatuses = new Set();

        const syncFilter = () => {
            let visible = 0;
            filterRows.forEach(row => {
                const status = row.dataset.status;
                const isExam = row.dataset.kind === "exam";
                const kindKey = isExam ? "exam" : "assignment";

                const matchKind = selectedKinds.size === 0 || selectedKinds.has(kindKey);
                let matchStatus = selectedStatuses.size === 0;
                if (!matchStatus) {
                    if (selectedStatuses.has("upcoming") && status === "upcoming") matchStatus = true;
                    if (selectedStatuses.has("overdue") && status === "overdue") matchStatus = true;
                    if (selectedStatuses.has("done") && (status === "graded" || status === "submitted")) matchStatus = true;
                }

                const ok = matchKind && matchStatus;
                row.hidden = !ok;
                if (ok) visible++;
            });
            if (emptyRow) emptyRow.hidden = visible > 0;

            const isAll = selectedKinds.size === 0 && selectedStatuses.size === 0;
            filterChips.forEach(chip => {
                const f = chip.dataset.filter;
                const grp = chip.dataset.filterGroup;
                const active = f === "all"
                    ? isAll
                    : grp === "kind" ? selectedKinds.has(f) : selectedStatuses.has(f);
                chip.classList.toggle("active", active);
                chip.setAttribute("aria-pressed", active ? "true" : "false");
            });
        };

        filterChips.forEach(chip => chip.addEventListener("click", () => {
            const f = chip.dataset.filter;
            const grp = chip.dataset.filterGroup;
            if (f === "all") {
                selectedKinds.clear();
                selectedStatuses.clear();
            } else if (grp === "kind") {
                if (selectedKinds.has(f)) selectedKinds.delete(f);
                else selectedKinds.add(f);
            } else if (grp === "status") {
                if (selectedStatuses.has(f)) selectedStatuses.delete(f);
                else selectedStatuses.add(f);
            }
            syncFilter();
        }));
    }

    // ================================================================
    // 9. XEM CHI TIẾT (môn học, lịch học, bài tập, kỳ thi, tài liệu, học kỳ)
    // Một modal dùng chung do JS tự tạo (con trực tiếp của .study-page).
    // Bấm vào dòng bảng, thẻ, ô lịch... sẽ mở modal. Nội dung lấy theo thứ tự:
    //   1) data-detail='{"title":"..","rows":[["Nhãn","Giá trị"]],"links":[["Chữ","/url"]]}'
    //      (View dựng bằng helper D(...), xem Index/Courses/Assignments/Schedule/Semesters)
    //   2) Không có data-detail: tự đọc chữ đang hiển thị (dòng bảng dùng tiêu đề cột làm nhãn).
    // Chân modal tự có nút Sửa / Xóa / liên kết lấy từ các nút [data-open] và link trong
    // .card-actions / .row-actions của chính phần tử đó, nên không phải khai báo lại.
    // Phần tử có cả data-open lẫn data-detail (ô lịch) mở chi tiết trước, bấm "Sửa" để mở form.
    // ================================================================
    const DETAIL_SELECTOR = ".study-table tbody tr, .course-item, .course-card, .doc-card, .timetable-event, .timetable-day, .tt-block, [data-detail]";
    const DETAIL_IGNORE = ".study-modal, .grade-card";
    const SAFE_URL = /^(\/(?!\/)|https?:\/\/)/;
    let detailModal = null;

    const cleanText = text => String(text || "").replace(/\s+/g, " ").trim();

    function isDetailTarget(el) {
        if (el.closest(DETAIL_IGNORE)) return false;
        if (el.matches("[data-open]") && !el.hasAttribute("data-detail")) return false;
        if (el.tagName === "TR") {
            if (!el.querySelector("td") || el.querySelector("td[colspan], .study-empty")) return false;
            if (/empty/i.test(el.id)) return false;
        }
        return true;
    }

    // Các dòng chữ đang hiển thị của phần tử, bỏ chữ của nút thao tác (Sửa, Xóa, Nhập điểm...).
    function visibleLines(el) {
        const skip = new Set(Array.from(el.querySelectorAll("button, .row-btn, .study-btn, form"))
            .map(b => cleanText(b.textContent)));
        return el.innerText.split("\n").map(cleanText).filter(line => line && !skip.has(line));
    }

    function readStructured(el) {
        const raw = el.getAttribute("data-detail");
        if (!raw) return null;
        try {
            const data = JSON.parse(raw);
            return data && Array.isArray(data.rows) ? data : null;
        } catch (error) {
            return null;
        }
    }

    function buildDetail(el) {
        const info = { title: "", rows: [], links: [] };
        const data = readStructured(el);

        if (data) {
            info.title = cleanText(data.title) || "Chi tiết";
            info.rows = data.rows
                .filter(r => Array.isArray(r) && r[1] != null && String(r[1]).trim() !== "")
                .map(r => [String(r[0] || ""), cleanText(r[1])]);
            info.links = (data.links || [])
                .filter(l => Array.isArray(l) && l[1] && SAFE_URL.test(l[1]))
                .map(l => [String(l[0]), String(l[1])]);
            return info;
        }

        if (el.tagName === "TR") {
            const heads = Array.from(el.closest("table").querySelectorAll("thead th"))
                .map(th => cleanText(th.textContent));
            Array.from(el.children).forEach((cell, i) => {
                const lines = visibleLines(cell);
                if (!lines.length) return;                // cột thao tác (chỉ có nút) bị bỏ
                if (!info.title) info.title = lines[0];
                info.rows.push([heads[i] || "", lines.join(" · ")]);
            });
        } else {
            const lines = visibleLines(el);
            const heading = el.querySelector("h3, .course-code, strong");
            info.title = cleanText(heading ? heading.textContent : lines[0]) || "Chi tiết";
            lines.filter(line => line !== info.title).forEach(line => {
                const m = line.match(/^([^:]{2,24}):\s*(.+)$/);   // "Giảng viên: A" -> nhãn + giá trị
                info.rows.push(m ? [m[1], m[2]] : ["", line]);
            });
        }
        return info;
    }

    // Nút ở chân modal: gom toàn bộ link, form hành động (Đã nộp / Đặt hiện tại...) và nút [data-open] vào modal Chi tiết.
    function collectActions(el) {
        const actions = [];
        const triggers = (el.matches("[data-open]") ? [el] : []).concat(Array.from(el.querySelectorAll("[data-open]")));

        el.querySelectorAll(".card-actions a[href], .row-actions a[href]").forEach(a => {
            const href = a.getAttribute("href");
            if (href && SAFE_URL.test(href)) {
                actions.push({ label: cleanText(a.textContent), href, external: a.target === "_blank" });
            }
        });
        el.querySelectorAll(".card-actions form, .row-actions form").forEach(f => {
            const btn = f.querySelector("button[type=submit]");
            if (btn) actions.push({ label: cleanText(btn.textContent), form: f });
        });
        const rank = t => ((t.dataset.mode || "") === "delete" ? 1 : 0);
        triggers.filter(t => (t.dataset.mode || "") !== "create")
            .sort((x, y) => rank(x) - rank(y))
            .forEach(t => {
                const mode = t.dataset.mode || "";
                const label = t === el ? (mode === "delete" ? "Xóa" : "Sửa") : cleanText(t.textContent);
                actions.push({ label, mode, trigger: t });
            });
        return actions;
    }

    function openFromTrigger(trigger) {
        const modal = document.getElementById(trigger.dataset.open);
        if (modal) {
            prepareForm(modal, trigger);
            openModal(modal);
        }
    }

    function ensureDetailModal() {
        if (detailModal) return detailModal;
        detailModal = document.createElement("div");
        detailModal.className = "study-modal";
        detailModal.id = "studyDetailModal";
        detailModal.hidden = true;
        detailModal.innerHTML =
            '<div class="study-modal-backdrop" data-close></div>' +
            '<div class="study-modal-box" role="dialog" aria-modal="true" aria-labelledby="studyDetailTitle">' +
            '<header class="study-modal-head"><div><span class="study-label">STUDY DETAIL</span>' +
            '<h2 id="studyDetailTitle" data-modal-title>Chi tiết</h2></div>' +
            '<button type="button" class="study-modal-close" data-close aria-label="Đóng">&times;</button></header>' +
            '<dl class="study-detail-list"></dl>' +
            '<footer class="study-modal-foot"></footer></div>';
        page.appendChild(detailModal);
        return detailModal;
    }

    function addDetailRow(list, label, value) {
        const row = document.createElement("div");
        row.className = "study-detail-row" + (label ? "" : " single");
        if (label) {
            const dt = document.createElement("dt");
            dt.textContent = label;
            row.appendChild(dt);
        }
        const dd = document.createElement("dd");
        if (/^https?:\/\//i.test(value)) {
            const a = document.createElement("a");
            a.href = value; a.target = "_blank"; a.rel = "noopener noreferrer"; a.textContent = value;
            dd.appendChild(a);
        } else {
            dd.textContent = value;
        }
        row.appendChild(dd);
        list.appendChild(row);
    }

    function showDetail(el) {
        const info = buildDetail(el);
        const modal = ensureDetailModal();
        modal.querySelector("[data-modal-title]").textContent = info.title;

        const list = modal.querySelector(".study-detail-list");
        list.textContent = "";
        info.rows.forEach(([label, value]) => addDetailRow(list, label, value));

        const foot = modal.querySelector(".study-modal-foot");
        foot.textContent = "";

        const seenHrefs = new Set();
        const makeLink = (label, href, external) => {
            if (!href) return;
            const norm = href.replace(/\/+$/, "").toLowerCase();
            if (seenHrefs.has(norm)) return;
            seenHrefs.add(norm);
            const a = document.createElement("a");
            a.className = "study-btn";
            a.textContent = label;
            a.href = href;
            if (external) { a.target = "_blank"; a.rel = "noopener noreferrer"; }
            foot.appendChild(a);
        };
        info.links.forEach(([label, href]) => {
            const openNewTab = /^https?:\/\//i.test(href) || /OpenDocument|ViewDocument/i.test(href);
            makeLink(label, href, openNewTab);
        });
        collectActions(el).forEach(action => {
            if (action.href) { makeLink(action.label, action.href, action.external); return; }
            if (action.form) {
                const btn = document.createElement("button");
                btn.type = "button";
                btn.className = "study-btn";
                btn.textContent = action.label;
                btn.addEventListener("click", () => { action.form.requestSubmit(); });
                foot.appendChild(btn);
                return;
            }
            const btn = document.createElement("button");
            btn.type = "button";
            btn.className = "study-btn" + (action.mode === "delete" ? " danger" : "");
            btn.textContent = action.label;
            btn.addEventListener("click", () => { closeModal(modal); openFromTrigger(action.trigger); });
            foot.appendChild(btn);
        });

        const close = document.createElement("button");
        close.type = "button";
        close.className = "study-btn primary";
        close.setAttribute("data-close", "");
        close.textContent = "Đóng";
        foot.appendChild(close);

        openModal(modal);
    }

    // Đánh dấu phần tử bấm được (con trỏ tay, focus bằng bàn phím).
    page.querySelectorAll(DETAIL_SELECTOR).forEach(el => {
        if (!isDetailTarget(el)) return;
        el.classList.add("is-clickable");
        if (!/^(A|BUTTON)$/.test(el.tagName)) el.tabIndex = 0;
    });

    page.addEventListener("click", event => {
        const el = event.target.closest(DETAIL_SELECTOR);
        if (!el || !isDetailTarget(el)) return;
        // Bấm vào nút / liên kết / form nằm bên trong thì để chúng tự xử lý.
        const inner = event.target.closest("a, button, form, input, select, textarea, label, summary, [data-open], [data-close]");
        if (inner && inner !== el && el.contains(inner)) return;
        event.stopPropagation();       // ô lịch có data-open: không mở thẳng form sửa nữa
        showDetail(el);
    });

    page.addEventListener("keydown", event => {
        if (event.key !== "Enter" && event.key !== " ") return;
        const el = event.target;
        if (!el.classList || !el.classList.contains("is-clickable") || /^(A|BUTTON)$/.test(el.tagName)) return;
        event.preventDefault();
        showDetail(el);
    });

    // ================================================================
    // 10. CHUYỂN ĐỔI CHẾ ĐỘ XEM LƯỚI / DANH SÁCH (lưu vào localStorage)
    // ================================================================
    document.querySelectorAll(".view-toggle[data-target]").forEach(toggle => {
        const target = document.querySelector(toggle.dataset.target);
        if (!target) return;
        const key = "lifehub.study.view." + toggle.dataset.target.replace("#", "");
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