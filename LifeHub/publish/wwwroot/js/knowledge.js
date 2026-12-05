/* =====================================================================
   LIFEHUB - KNOWLEDGE MANAGEMENT  |  wwwroot/js/knowledge.js

   Nhân bản từ study.js. JavaScript CHỈ xử lý tương tác giao diện:
     1. Thông báo nhỏ (toast)
     2. Mở / đóng modal, điền sẵn form khi sửa, xác nhận xóa
     3. Trình soạn ghi chú (thanh định dạng, đếm từ, cảnh báo chưa lưu)
     4. Nhập tag dạng chip
     5. Nút ghim / bỏ ghim trong Editor
     6. Chuyển đổi Lưới / Danh sách (nhớ lựa chọn trên trình duyệt)
     7. Thu gọn / mở rộng cây danh mục
     8. Kéo thả tệp vào vùng tải lên, kiểm tra dung lượng
     9. Form lọc GET tự gửi, phím tắt "/" để tìm kiếm
   JS KHÔNG chứa dữ liệu kiến thức và không tính số lượng. Việc đó do C# làm.

   QUY ƯỚC HTML (giống study.js, đổi tiền tố study -> know)
   - Nút mở modal:  data-open="<id modal>" data-mode="create|edit|delete" data-title="..."
                    Các data-* còn lại tự điền vào ô input có name trùng (không phân biệt hoa thường).
   - Tiêu đề modal: data-modal-title.   Chữ trong modal: <strong data-text="name">.
   - Nút đóng:      data-close.         Ô Id ẩn: <input type="hidden" name="Id" disabled>.
   - Xóa danh mục:  nút có data-count="n" -> hiện cảnh báo trong phần tử [data-warn] của modal.
   - Chuyển Lưới/Danh sách: .view-toggle[data-target="#id"] > button[data-view="grid|list"].
   ===================================================================== */

document.addEventListener("DOMContentLoaded", () => {
    "use strict";

    const page = document.querySelector(".knowledge-page");
    if (!page) return;

    // ================================================================
    // 1. THÔNG BÁO NHỎ (TOAST - dùng toast toàn cục chuẩn LifeHub)
    // ================================================================
    let toastEl = document.getElementById("knowToast");
    let toastTimer = null;

    function toast(message, type = "info") {
        if (!message) return;
        if (window.LifeHub && typeof window.LifeHub.toast === "function") {
            window.LifeHub.toast(message, type);
            return;
        }
        if (!toastEl) {
            toastEl = document.createElement("div");
            toastEl.className = "know-toast";
            toastEl.setAttribute("role", "status");
            page.appendChild(toastEl);
        }
        toastEl.textContent = message;
        toastEl.hidden = false;
        clearTimeout(toastTimer);
        toastTimer = setTimeout(() => { toastEl.hidden = true; }, 3800);
    }

    const SERVER_UNAVAILABLE = "Không thể lưu thay đổi: phân hệ Kiến thức chưa kích hoạt API cập nhật/xóa tương ứng trên máy chủ.";

    // ================================================================
    // 2. MODAL THỐNG NHẤT (#noteModal, #categoryModal, #documentModal)
    // ================================================================
    const MODAL_ALIAS = {
        uploadModal: { id: "documentModal", section: "upload" }
    };
    let lastTrigger = null;

    function resolveModalTarget(openId, mode) {
        if (MODAL_ALIAS[openId]) {
            return { modal: document.getElementById(MODAL_ALIAS[openId].id), section: MODAL_ALIAS[openId].section };
        }
        const modal = document.getElementById(openId);
        let section = mode || "form";
        if (openId === "noteModal") section = mode === "delete" ? "delete" : "detail";
        else if (openId === "documentModal") section = (mode === "detail" || mode === "upload" || mode === "delete") ? mode : "upload";
        else if (openId === "categoryModal") section = (mode === "detail" || mode === "delete") ? mode : "form";
        return { modal, section };
    }

    function switchKnowSection(modal, target) {
        const sections = modal.querySelectorAll("[data-know-section]");
        if (!sections.length) return modal;
        let active = modal;
        sections.forEach(sec => {
            const match = sec.dataset.knowSection === target;
            sec.hidden = !match;
            if (match) active = sec;
        });
        return active;
    }

    function openModal(modal) {
        modal.hidden = false;
        document.body.classList.add("know-modal-open");
        const activeSection = modal.querySelector("[data-know-section]:not([hidden])") || modal;
        const first = activeSection.querySelector("input:not([type=hidden]):not(:disabled), select:not(:disabled), textarea:not(:disabled)");
        if (first) first.focus();
    }

    function closeModal(modal) {
        modal.hidden = true;
        if (!document.querySelector(".know-modal:not([hidden])")) {
            document.body.classList.remove("know-modal-open");
        }
    }

    if (window.LifeHub && typeof window.LifeHub.markRequiredLabels === "function") {
        window.LifeHub.markRequiredLabels(page);
    }

    function clearInvalid(form) {
        if (window.LifeHub && typeof window.LifeHub.clearFormErrors === "function") {
            window.LifeHub.clearFormErrors(form);
        }
        form.querySelectorAll(".field.invalid").forEach(f => f.classList.remove("invalid"));
    }

    function errorBox(form) {
        let box = form.querySelector(".form-error");
        if (!box) {
            box = document.createElement("p");
            box.className = "form-error";
            box.setAttribute("role", "alert");
            box.hidden = true;
            const foot = form.querySelector(".know-modal-foot");
            form.insertBefore(box, foot || null);
        }
        return box;
    }

    document.addEventListener("input", event => {
        const field = event.target.closest && event.target.closest(".field.invalid");
        if (field) field.classList.remove("invalid");
    });

    const RESERVED = new Set(["open", "mode", "action", "title", "count", "deletable", "editable", "editorurl", "downloadurl", "driveurl", "notesurl"]);

    function fillDetail(modal, trigger) {
        lastTrigger = trigger;
        switchKnowSection(modal, "detail");
        const d = trigger.dataset;
        const titleEl = modal.querySelector("[data-modal-title]");
        if (titleEl) {
            titleEl.textContent = modal.id === "noteModal" ? "Chi tiết ghi chú" :
                modal.id === "documentModal" ? "Chi tiết tài liệu" : "Chi tiết danh mục";
        }
        modal.querySelectorAll("[data-text]").forEach(el => {
            const v = d[el.dataset.text];
            el.textContent = v && v.trim() ? v : "—";
        });
        const editorLink = modal.querySelector("[data-editor-link]");
        if (editorLink) {
            editorLink.href = d.editorurl || "#";
            editorLink.textContent = d.editable === "false" ? "Xem nội dung" : "Mở trình soạn thảo";
        }
        const downloadLink = modal.querySelector("[data-download-link]");
        if (downloadLink) downloadLink.href = d.downloadurl || "#";
        const driveLink = modal.querySelector("[data-drive-link]");
        if (driveLink) {
            const hasDrive = !!(d.driveurl && d.driveurl.trim());
            driveLink.hidden = !hasDrive;
            driveLink.href = hasDrive ? d.driveurl : "#";
        }
        const notesLink = modal.querySelector("[data-notes-link]");
        if (notesLink) notesLink.href = d.notesurl || "#";
        modal.querySelectorAll("[data-if-deletable]").forEach(el => { el.hidden = d.deletable === "false"; });
    }

    function prepareForm(modal, trigger, sectionName, explicitMode) {
        const mode = explicitMode || trigger.dataset.mode || "create";
        const activeSection = switchKnowSection(modal, sectionName);
        const form = activeSection ? activeSection.querySelector("form") : modal.querySelector("form");

        const titleEl = modal.querySelector("[data-modal-title]");
        if (titleEl) {
            titleEl.textContent = trigger.dataset.title || (
                mode === "delete" ? "Xác nhận xóa" :
                mode === "edit" ? "Chỉnh sửa danh mục" :
                sectionName === "upload" ? "Tải tài liệu lên" : "Tạo danh mục"
            );
        }

        if (form) {
            if (!form.dataset.defaultAction) form.dataset.defaultAction = form.getAttribute("action") || "";
            form.reset();
            form.setAttribute("action",
                mode === "edit" && trigger.dataset.action ? trigger.dataset.action : form.dataset.defaultAction);

            const idInput = form.querySelector('[name="Id"]');
            if (idInput) idInput.disabled = !(mode === "edit" || mode === "delete");

            const fields = Array.from(form.elements);
            Object.entries(trigger.dataset).forEach(([key, value]) => {
                if (RESERVED.has(key)) return;
                const field = fields.find(f => f.name && f.name.toLowerCase() === key);
                if (field) field.value = value;
            });

            const parent = form.querySelector('select[name="ParentId"]');
            if (parent) {
                Array.from(parent.options).forEach(o => { o.disabled = mode === "edit" && o.value && o.value === trigger.dataset.id; });
            }

            clearInvalid(form);
            const error = form.querySelector(".form-error");
            if (error) error.hidden = true;
        }

        modal.querySelectorAll("[data-text]").forEach(el => {
            el.textContent = trigger.dataset[el.dataset.text] || "—";
        });

        const warn = modal.querySelector("[data-warn]");
        if (warn) {
            const count = parseInt(trigger.dataset.count || "0", 10);
            warn.hidden = !(count > 0);
            const num = warn.querySelector("[data-text='count']");
            if (num) num.textContent = String(count);
        }
    }

    document.addEventListener("click", event => {
        const opener = event.target.closest("[data-open]");
        if (opener) {
            if (opener.classList.contains("is-clickable-card")) {
                const innerInteractive = event.target.closest("a, button");
                if (innerInteractive && innerInteractive !== opener) return;
            }
            const mode = opener.dataset.mode || (opener.dataset.open === "uploadModal" ? "upload" : "create");
            const { modal, section } = resolveModalTarget(opener.dataset.open, mode);
            if (modal) {
                if (section === "detail") fillDetail(modal, opener);
                else prepareForm(modal, opener, section, mode);
                openModal(modal);
            }
            return;
        }

        const editBtn = event.target.closest("[data-edit-detail]");
        if (editBtn && lastTrigger) {
            const modal = editBtn.closest(".know-modal");
            const fake = document.createElement("i");
            Object.entries(lastTrigger.dataset).forEach(([k, v]) => { fake.dataset[k] = v; });
            fake.dataset.title = "Chỉnh sửa danh mục";
            prepareForm(modal, fake, "form", "edit");
            openModal(modal);
            return;
        }

        const addSubBtn = event.target.closest("[data-add-subcat]");
        if (addSubBtn && lastTrigger) {
            const modal = addSubBtn.closest(".know-modal");
            const fake = document.createElement("i");
            fake.dataset.parentid = lastTrigger.dataset.id || "";
            fake.dataset.title = "Tạo danh mục con";
            prepareForm(modal, fake, "form", "create");
            openModal(modal);
            return;
        }

        const delBtn = event.target.closest("[data-delete-detail]");
        if (delBtn && lastTrigger) {
            const modal = delBtn.closest(".know-modal");
            prepareForm(modal, lastTrigger, "delete", "delete");
            openModal(modal);
            return;
        }

        const backBtn = event.target.closest("[data-back-detail]");
        if (backBtn && lastTrigger) {
            const modal = backBtn.closest(".know-modal");
            fillDetail(modal, lastTrigger);
            openModal(modal);
            return;
        }

        const closer = event.target.closest("[data-close]");
        if (closer) {
            const modal = closer.closest(".know-modal");
            if (modal) closeModal(modal);
            return;
        }
        if (event.target.classList.contains("know-modal") || event.target.classList.contains("know-modal-backdrop")) {
            const modal = event.target.closest(".know-modal");
            if (modal) closeModal(modal);
        }
    });

    document.addEventListener("keydown", event => {
        if (event.key === "Escape") {
            document.querySelectorAll(".know-modal:not([hidden])").forEach(closeModal);
            return;
        }
        if ((event.key === "Enter" || event.key === " ") && document.activeElement && document.activeElement.classList.contains("is-clickable-card")) {
            event.preventDefault();
            document.activeElement.click();
            return;
        }
        // "/" đưa con trỏ vào ô tìm kiếm (khi không đang gõ ở ô khác)
        if (event.key === "/" && !/^(INPUT|TEXTAREA|SELECT)$/.test(document.activeElement.tagName) && !document.activeElement.isContentEditable) {
            const search = document.querySelector(".know-search input, .know-toolbar input[type=search]");
            if (search) { event.preventDefault(); search.focus(); search.select(); }
        }
    });

    // ================================================================
    // 3. TRÌNH SOẠN GHI CHÚ
    // ================================================================
    const editor = document.querySelector("[data-editor]");
    if (editor) {
        const area = editor.querySelector(".editor-area");
        const hidden = editor.querySelector('input[name="NoteInput.Content"], input[name="Content"]');
        const wordCount = document.getElementById("editorWords");
        const dirtyLabel = document.getElementById("editorDirty");
        let dirty = false;

        const countWords = () => {
            const text = area.textContent.replace(/\u00a0/g, " ").trim();
            if (wordCount) wordCount.textContent = (text ? text.split(/\s+/).length : 0) + " từ";
        };
        const markDirty = () => {
            dirty = true;
            if (dirtyLabel) dirtyLabel.hidden = false;
        };
        countWords();

        // Nút định dạng: mousedown + preventDefault để không mất vùng chọn
        editor.addEventListener("mousedown", event => {
            if (event.target.closest(".editor-bar button")) event.preventDefault();
        });
        editor.addEventListener("click", event => {
            const btn = event.target.closest(".editor-bar button[data-cmd]");
            if (!btn) return;
            area.focus();
            const value = btn.dataset.value;
            document.execCommand(btn.dataset.cmd, false, value ? "<" + value + ">" : null);
            markDirty();
        });

        // Dán dưới dạng chữ thường để không kéo theo định dạng lạ
        area.addEventListener("paste", event => {
            event.preventDefault();
            const text = (event.clipboardData || window.clipboardData).getData("text/plain");
            document.execCommand("insertText", false, text);
        });
        area.addEventListener("input", () => { countWords(); markDirty(); });
        document.querySelectorAll(".editor-title, .editor-side select, .editor-side input").forEach(el => {
            el.addEventListener("input", markDirty);
            el.addEventListener("change", markDirty);
        });

        // Trước khi gửi: chép nội dung vào ô ẩn. Server PHẢI làm sạch HTML trước khi lưu.
        const form = editor.closest("form");
        if (form) {
            form.addEventListener("submit", event => {
                if (window.LifeHub && typeof window.LifeHub.validateForm === "function" && !window.LifeHub.validateForm(form)) {
                    event.preventDefault();
                    return;
                }
                const hasText = area.textContent.replace(/\u00a0/g, " ").trim().length > 0;
                if (hidden) hidden.value = hasText ? area.innerHTML : "";
                dirty = false;
            }, true);
        }

        window.addEventListener("beforeunload", event => {
            if (dirty) { event.preventDefault(); event.returnValue = ""; }
        });

        // Ctrl/Cmd + S = Lưu
        document.addEventListener("keydown", event => {
            if ((event.ctrlKey || event.metaKey) && event.key.toLowerCase() === "s" && form) {
                event.preventDefault();
                form.requestSubmit();
            }
        });
    }

    // ================================================================
    // 4. NHẬP TAG DẠNG CHIP
    // Cấu trúc: .tag-input > (.know-tag)* + input[data-tag-entry]; ô ẩn [data-tag-value] chứa "a,b,c".
    // ================================================================
    document.querySelectorAll(".tag-input").forEach(box => {
        const entry = box.querySelector("[data-tag-entry]");
        const value = box.querySelector("[data-tag-value]");
        if (!entry || !value) return;

        const sync = () => {
            value.value = Array.from(box.querySelectorAll(".know-tag[data-tag]")).map(t => t.dataset.tag).join(",");
        };
        const add = raw => {
            const name = raw.trim().replace(/^#/, "").replace(/,/g, "");
            if (!name) return;
            const exists = Array.from(box.querySelectorAll(".know-tag[data-tag]"))
                .some(t => t.dataset.tag.toLowerCase() === name.toLowerCase());
            if (!exists) {
                const chip = document.createElement("span");
                chip.className = "know-tag";
                chip.dataset.tag = name;
                chip.append("#" + name + " ");
                const remove = document.createElement("button");
                remove.type = "button";
                remove.setAttribute("aria-label", "Bỏ tag " + name);
                remove.textContent = "×";
                chip.appendChild(remove);
                box.insertBefore(chip, entry);
            }
            entry.value = "";
            sync();
            entry.dispatchEvent(new Event("input", { bubbles: true }));
        };

        entry.addEventListener("keydown", event => {
            if (event.key === "Enter" || event.key === ",") { event.preventDefault(); add(entry.value); }
            if (event.key === "Backspace" && !entry.value) {
                const last = Array.from(box.querySelectorAll(".know-tag[data-tag]")).pop();
                if (last) { last.remove(); sync(); }
            }
        });
        entry.addEventListener("blur", () => add(entry.value));
        box.addEventListener("click", event => {
            const remove = event.target.closest(".know-tag button");
            if (remove) { remove.closest(".know-tag").remove(); sync(); entry.dispatchEvent(new Event("input", { bubbles: true })); }
            else entry.focus();
        });
        sync();
    });

    // ================================================================
    // 5. GHIM / BỎ GHIM TRONG EDITOR
    // ================================================================
    document.querySelectorAll(".pin-toggle").forEach(btn => {
        const input = document.getElementById(btn.dataset.input);
        const label = btn.querySelector("[data-pin-label]");
        const apply = on => {
            btn.setAttribute("aria-pressed", on ? "true" : "false");
            if (input) input.value = on ? "true" : "false";
            if (label) label.textContent = on ? "Đã ghim" : "Chưa ghim";
        };
        apply(btn.getAttribute("aria-pressed") === "true");
        btn.addEventListener("click", () => {
            apply(btn.getAttribute("aria-pressed") !== "true");
            btn.dispatchEvent(new Event("input", { bubbles: true }));
        });
    });

    // ================================================================
    // 6. CHUYỂN ĐỔI LƯỚI / DANH SÁCH
    // ================================================================
    document.querySelectorAll(".view-toggle[data-target]").forEach(toggle => {
        const target = document.querySelector(toggle.dataset.target);
        if (!target) return;
        const key = "lifehub.knowledge.view." + toggle.dataset.target.replace("#", "");

        const apply = view => {
            target.classList.toggle("is-list", view === "list");
            toggle.querySelectorAll("button").forEach(b => {
                const on = b.dataset.view === view;
                b.classList.toggle("active", on);
                b.setAttribute("aria-pressed", on ? "true" : "false");
            });
        };
        let saved = null;
        try { saved = localStorage.getItem(key); } catch { /* bỏ qua nếu bị chặn */ }
        apply(saved === "list" ? "list" : "grid");

        toggle.addEventListener("click", event => {
            const btn = event.target.closest("button[data-view]");
            if (!btn) return;
            apply(btn.dataset.view);
            try { localStorage.setItem(key, btn.dataset.view); } catch { /* bỏ qua */ }
        });
    });

    // ================================================================
    // 7. CÂY DANH MỤC: THU GỌN / MỞ RỘNG
    // ================================================================
    document.addEventListener("click", event => {
        const toggle = event.target.closest(".cat-toggle");
        if (!toggle || toggle.classList.contains("is-leaf")) return;
        const children = toggle.closest(".cat-node").querySelector(":scope > .cat-children");
        if (!children) return;
        const open = toggle.getAttribute("aria-expanded") !== "true";
        toggle.setAttribute("aria-expanded", open ? "true" : "false");
        children.hidden = !open;
    });

    // ================================================================
    // 8. TẢI TỆP: KÉO THẢ VÀ KIỂM TRA DUNG LƯỢNG
    // ================================================================
    const zone = document.querySelector(".upload-zone");
    if (zone) {
        ["dragenter", "dragover"].forEach(name => zone.addEventListener(name, e => { e.preventDefault(); zone.classList.add("is-over"); }));
        ["dragleave", "drop"].forEach(name => zone.addEventListener(name, e => { e.preventDefault(); zone.classList.remove("is-over"); }));
        zone.addEventListener("drop", event => {
            const file = event.dataTransfer && event.dataTransfer.files[0];
            const modal = document.getElementById("documentModal") || document.getElementById("uploadModal");
            const input = modal && modal.querySelector('input[type="file"]');
            if (!modal) return;
            prepareForm(modal, zone, "upload", "upload");
            if (!file || !input) { openModal(modal); return; }   // chưa kết nối Drive: chỉ mở hộp thoại kết nối
            const transfer = new DataTransfer();
            transfer.items.add(file);
            input.files = transfer.files;
            input.dispatchEvent(new Event("change", { bubbles: true }));
            openModal(modal);
        });
    }

    document.addEventListener("change", event => {
        const input = event.target;
        if (!input.matches || !input.matches('input[type="file"][data-max-mb]')) return;
        const max = parseFloat(input.dataset.maxMb) * 1024 * 1024;
        const file = input.files && input.files[0];
        if (file && file.size > max) {
            input.value = "";
            toast("Tệp quá lớn, tối đa " + input.dataset.maxMb + " MB.", "error");
        }
    });

    // ================================================================
    // 9. KIỂM TRA DỮ LIỆU & GỬI FORM KIẾN THỨC
    // ================================================================
    document.querySelectorAll(".know-modal form, .knowledge-page form[data-simulate]").forEach(form => {
        form.addEventListener("submit", event => {
            const error = errorBox(form);
            clearInvalid(form);

            if (window.LifeHub && typeof window.LifeHub.validateForm === "function") {
                if (!window.LifeHub.validateForm(form)) {
                    event.preventDefault();
                    error.textContent = "Vui lòng điền đầy đủ và chính xác các trường bắt buộc được đánh dấu (*).";
                    error.hidden = false;
                    return;
                }
            } else if (!form.checkValidity()) {
                event.preventDefault();
                error.textContent = "Vui lòng kiểm tra lại thông tin bắt buộc.";
                error.hidden = false;
                return;
            }
            error.hidden = true;

            if (form.hasAttribute("data-simulate")) {
                event.preventDefault();
                toast(SERVER_UNAVAILABLE, "error");
            }
        });
    });

    // Nút chỉ báo thông tin (VD: "Xem" tài liệu khi chưa có trình xem trước)
    document.addEventListener("click", event => {
        const btn = event.target.closest("[data-toast]");
        if (btn) toast(btn.dataset.toast);
    });

    document.querySelectorAll("[data-autosubmit]").forEach(el => {
        el.addEventListener("change", () => { if (el.form) el.form.requestSubmit(); });
    });
});
