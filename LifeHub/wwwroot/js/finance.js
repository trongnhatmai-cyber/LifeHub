/* =====================================================================
   LIFEHUB - FINANCE MANAGEMENT  |  wwwroot/js/finance.js   (MỘT FILE DUY NHẤT)

   Thay thế finance.js cũ, finance-modules.js và category-form.js. Sau khi chép file này vào:
   - Xóa wwwroot/js/finance-modules.js và wwwroot/js/category-form.js.
   - Mọi View trong Views/Finance đều nạp đúng một dòng (trong @section Scripts):
       <script src="~/js/finance.js" asp-append-version="true"></script>

   VAI TRÒ (đúng quy ước MVC của LIFEHUB)
   JavaScript CHỈ xử lý tương tác giao diện:
     1. Thông báo nhỏ (toast) và tự ẩn thông báo do Controller gửi qua TempData.
     2. Mở / đóng hộp thoại (modal), điền sẵn form khi sửa, trả focus về nút đã mở.
     3. Ẩn / hiện các ô theo loại giao dịch; lọc danh mục theo loại.
     4. Kiểm tra form phía trình duyệt (đủ số dư, hai ví khác nhau) và chống bấm gửi hai lần.
     5. Tự gửi form lọc (GET) khi đổi lựa chọn.
     6. Tab lọc danh mục (ẩn/hiện thẻ Razor đã render sẵn).
     7. Trang Tổng quan: vẽ biểu đồ dòng tiền và lọc nhanh bảng lịch sử giao dịch.
   JS KHÔNG chứa dữ liệu tài chính, không tự tính tổng thu/chi, số dư, tiến độ. Việc đó do C# làm.
   Form thêm / sửa / xóa gửi THẬT lên Controller (POST). JS chỉ chặn khi dữ liệu rõ ràng sai;
   Controller vẫn kiểm tra lại toàn bộ.

   QUY ƯỚC HTML MÀ FILE NÀY HIỂU (giống study.js)
   - Nút mở modal:   data-open="<id modal>"  data-mode="create|edit|delete"
                     data-title="Tiêu đề modal"  data-action="<url POST khi sửa hoặc xóa>"
                     Các data-* còn lại tự điền vào ô input có name trùng (không phân biệt hoa thường):
                       data-walletid="3"  -> <select name="WalletId">
                       data-amount="50000" -> <input name="Amount">
                     Ngoại lệ: data-goaltitle -> ô name="Title" (vì data-title đã dùng cho tiêu đề modal).
   - Tiêu đề modal:  phần tử có thuộc tính data-modal-title.
   - Chữ trong modal: <strong data-text="name"> được điền từ data-name của nút mở
                     (các data-text không có dữ liệu sẽ được xóa trống, không giữ chữ của lần mở trước).
   - Nút đóng:       data-close.
   - Ô Id ẩn:        <input type="hidden" name="Id" disabled> -> JS chỉ bật khi mode = edit hoặc delete.
   - Form giao dịch: <form data-tx-form> có ô name="TransactionType" hoặc name="Type".
                     Ô chỉ dùng cho một số loại: data-show-for="expense" | "transfer" | "income expense".
                     Ô bị ẩn sẽ bị vô hiệu hóa (disabled) nên KHÔNG được gửi lên server.
                     Option danh mục có data-type="Income|Expense" để lọc theo loại.
   - Kiểm tra thêm:  <form data-validate="transaction|transfer|contribute"> (xem hàm validate).
                     <option data-balance="1500000"> cho ô chọn ví nguồn (số thuần, dấu chấm thập phân).
   - Ngày mặc định:  <input type="date" data-default="today"> tự điền ngày hôm nay khi mở modal thêm.
   - Form lọc GET:   select/input có data-autosubmit sẽ tự gửi form khi đổi lựa chọn.
   - Tab lọc danh mục: nút [data-category-filter="all|expense|income"] + thẻ [data-category-kind].
   - Thông báo:      phần tử có data-toast (do _FinanceFlash.cshtml render) tự ẩn sau vài giây.

   LƯU Ý CSS: modal dùng position: fixed nên KHÔNG đặt bên trong .finance-card / .summary-card
   (các thẻ này có hiệu ứng hover transform, sẽ làm modal lệch vị trí). Hãy đặt modal
   là con trực tiếp của .finance-page.
===================================================================== */

document.addEventListener("DOMContentLoaded", () => {
    "use strict";

    // Chỉ chạy trong trang tài chính.
    const page = document.querySelector(".finance-page");
    if (!page) return;

    const $ = id => document.getElementById(id);

    // ================================================================
    // 1. THÔNG BÁO NHỎ (TOAST) - Dùng toast toàn cục chuẩn LifeHub
    // ================================================================
    function toast(message, isError = false) {
        if (!message) return;
        if (window.LifeHub && typeof window.LifeHub.toast === "function") {
            window.LifeHub.toast(message, isError ? "error" : "info");
            return;
        }
        let stack = page.querySelector(".finance-toast-stack");
        if (!stack) {
            stack = document.createElement("div");
            stack.className = "finance-toast-stack";
            page.appendChild(stack);
        }
        stack.hidden = false;
        const el = document.createElement("div");
        el.className = "finance-toast" + (isError ? " error" : "");
        el.setAttribute("role", isError ? "alert" : "status");
        el.textContent = message;
        stack.appendChild(el);
        setTimeout(() => { el.hidden = true; }, 4500);
    }

    // ================================================================
    // 2. MỞ / ĐÓNG MODAL THỐNG NHẤT (1 modal/menu con, chuyển section nội bộ)
    // ================================================================
    const MODAL_ALIAS = {
        transactionEditModal: { id: "transactionModal", section: "edit" },
        budgetModal: { id: "categoryModal", section: "budget" },
        transferModal: { id: "walletModal", section: "transfer" },
        contributeModal: { id: "goalModal", section: "contribute" }
    };

    let lastDetailTrigger = null;

    function resolveTarget(openId, mode) {
        const alias = MODAL_ALIAS[openId];
        if (alias) {
            return { modal: document.getElementById(alias.id), section: alias.section };
        }
        const modal = document.getElementById(openId);
        let section = mode;
        if (openId === "transactionModal") {
            section = mode === "detail" ? "detail" : mode === "edit" ? "edit" : mode === "delete" ? "delete" : "create";
        } else if (openId === "categoryModal" || openId === "walletModal" || openId === "goalModal") {
            section = (mode === "detail" || mode === "budget" || mode === "transfer" || mode === "contribute" || mode === "delete") ? mode : "form";
        }
        return { modal, section };
    }

    function switchFinSection(modal, sectionName) {
        const sections = modal.querySelectorAll("[data-fin-section]");
        if (!sections.length) return modal;
        let active = modal;
        sections.forEach(sec => {
            const match = sec.dataset.finSection === sectionName;
            sec.hidden = !match;
            if (match) active = sec;
        });
        return active;
    }

    function openModal(modal, opener) {
        modal._opener = opener || modal._opener || null;
        modal.hidden = false;
        document.body.classList.add("finance-modal-open");
        const activeSection = modal.querySelector("[data-fin-section]:not([hidden])") || modal;
        const first = activeSection.querySelector("input:not([type=hidden]):not(:disabled), select:not(:disabled), textarea:not(:disabled)");
        if (first) first.focus();
    }

    function closeModal(modal) {
        modal.hidden = true;
        if (!document.querySelector(".finance-modal:not([hidden])")) {
            document.body.classList.remove("finance-modal-open");
        }
        if (modal._opener && document.contains(modal._opener)) modal._opener.focus();
    }

    // Tự đánh dấu * đỏ cho nhãn bắt buộc nếu View chưa gắn sẵn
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
            form.insertBefore(box, form.querySelector(".finance-modal-foot") || null);
        }
        return box;
    }

    document.addEventListener("input", event => {
        const field = event.target.closest && event.target.closest(".field.invalid");
        if (field) field.classList.remove("invalid");
    });

    // ================================================================
    // 3. CHUẨN BỊ DETAIL / FORM TRƯỚC KHI MỞ
    // ================================================================
    const RESERVED = new Set(["open", "mode", "action", "title", "editaction", "deleteaction", "editable", "deletable", "readonly", "transfer", "default", "expense", "achieved"]);
    const ALIAS = { goaltitle: "title" };

    function today() {
        const d = new Date();
        const m = String(d.getMonth() + 1).padStart(2, "0");
        const day = String(d.getDate()).padStart(2, "0");
        return `${d.getFullYear()}-${m}-${day}`;
    }

    function fillDetail(modal, trigger) {
        lastDetailTrigger = trigger;
        const d = trigger.dataset;
        switchFinSection(modal, "detail");
        const titleEl = modal.querySelector("[data-modal-title]");
        if (titleEl) {
            titleEl.textContent = d.detailtitle || (
                modal.id === "transactionModal" ? "Chi tiết giao dịch" :
                modal.id === "categoryModal" ? "Chi tiết danh mục" :
                modal.id === "walletModal" ? "Chi tiết ví" : "Chi tiết mục tiêu tiết kiệm"
            );
        }
        modal.querySelectorAll("[data-text]").forEach(el => {
            const v = d[el.dataset.text];
            el.textContent = v && v.trim() ? v : "—";
        });
        modal.querySelectorAll("[data-banner]").forEach(el => {
            el.style.setProperty("--ev-color", d.color || "");
        });

        const editable = d.editable !== "false";
        const deletable = d.deletable !== "false";
        const readonly = d.readonly === "true";
        const isTransfer = d.transfer === "true";
        const isDefault = d.default === "true";
        const isExpense = d.expense === "true";
        const notAchieved = d.achieved !== "true";

        modal.querySelectorAll("[data-if-editable]").forEach(el => { el.hidden = !editable; });
        modal.querySelectorAll("[data-if-deletable]").forEach(el => { el.hidden = !deletable; });
        modal.querySelectorAll("[data-if-readonly]").forEach(el => { el.hidden = !readonly; });
        modal.querySelectorAll("[data-if-transfer]").forEach(el => { el.hidden = !isTransfer; });
        modal.querySelectorAll("[data-if-default]").forEach(el => { el.hidden = !isDefault; });
        modal.querySelectorAll("[data-if-expense]").forEach(el => { el.hidden = !isExpense; });
        modal.querySelectorAll("[data-if-income]").forEach(el => { el.hidden = isExpense; });
        modal.querySelectorAll("[data-if-not-achieved]").forEach(el => { el.hidden = !notAchieved; });
    }

    function prepareForm(modal, trigger, sectionName, explicitMode) {
        const mode = explicitMode || trigger.dataset.mode || "create";
        const activeSection = switchFinSection(modal, sectionName);
        const form = activeSection ? activeSection.querySelector("form") : modal.querySelector("form");

        const titleEl = modal.querySelector("[data-modal-title]");
        if (titleEl && trigger.dataset.title) titleEl.textContent = trigger.dataset.title;

        // Ẩn ô chỉ hiện khi tạo mới (VD: Số dư ban đầu của ví)
        modal.querySelectorAll("[data-create-only]").forEach(el => {
            const hide = mode === "edit";
            el.hidden = hide;
            el.querySelectorAll("input, select").forEach(i => { i.disabled = hide; });
        });

        if (form) {
            if (!form.dataset.defaultAction) form.dataset.defaultAction = form.getAttribute("action") || "";
            form.reset();

            let targetAction = form.dataset.defaultAction;
            if (mode === "edit") targetAction = trigger.dataset.editaction || trigger.dataset.action || targetAction;
            else if (mode === "delete") targetAction = trigger.dataset.deleteaction || trigger.dataset.action || targetAction;
            form.setAttribute("action", targetAction);

            const idInput = form.querySelector('input[type="hidden"][name="Id"]');
            if (idInput) idInput.disabled = !(mode === "edit" || mode === "delete");

            const fields = Array.from(form.elements);
            Object.entries(trigger.dataset).forEach(([rawKey, value]) => {
                if (RESERVED.has(rawKey)) return;
                const key = ALIAS[rawKey] || rawKey;
                const field = fields.find(f => f.name && f.name.toLowerCase() === key);
                if (field) field.value = value;
            });

            form.querySelectorAll('[data-default="today"]').forEach(input => {
                if (!input.value) input.value = today();
            });

            syncTransactionFields(form);
            clearInvalid(form);
            const error = form.querySelector(".form-error");
            if (error) error.hidden = true;
            const submit = form.querySelector('[type="submit"]');
            if (submit && !submit.hasAttribute("data-keep-disabled")) submit.disabled = submit.dataset.initialDisabled === "true";
        }

        modal.querySelectorAll("[data-text]").forEach(el => { el.textContent = trigger.dataset[el.dataset.text] || ""; });
    }

    // Nút gửi vốn bị vô hiệu hóa từ server (VD: không có ví) phải giữ nguyên trạng thái đó.
    document.querySelectorAll('.finance-modal form [type="submit"]').forEach(btn => {
        btn.dataset.initialDisabled = btn.disabled ? "true" : "false";
    });

    // ================================================================
    // 3b. FORM GIAO DỊCH: ĐỔI LOẠI -> ẨN/HIỆN Ô, LỌC DANH MỤC
    // Loại chuyển tiền: không có danh mục, cần ví nhận. Chỉ chi tiêu mới gắn được mục tiêu tiết kiệm.
    // Ô bị ẩn phải bị vô hiệu hóa để không gửi lên server (service từ chối nếu gửi thừa).
    // ================================================================
    function txType(form) {
        const el = form.querySelector('[name="TransactionType"], [name="Type"]');
        return el ? el.value.trim().toLowerCase() : "";
    }

    function syncTransactionFields(form) {
        if (!form.hasAttribute("data-tx-form")) return;
        const type = txType(form);

        form.querySelectorAll("[data-show-for]").forEach(group => {
            const show = group.dataset.showFor.toLowerCase().split(/\s+/).includes(type);
            group.hidden = !show;
            group.querySelectorAll("input, select").forEach(i => { i.disabled = !show; });
        });

        // Danh mục: chỉ giữ các danh mục cùng loại với giao dịch.
        const category = form.querySelector('[name="CategoryId"]');
        if (category) {
            Array.from(category.options).forEach(option => {
                if (!option.value) return;
                const match = (type === "income" || type === "expense") &&
                    (option.dataset.type || "").trim().toLowerCase() === type;
                option.hidden = !match;
                option.disabled = !match;
            });
            const selected = category.options[category.selectedIndex];
            if (!selected || selected.disabled) category.value = "";
        }
    }

    document.addEventListener("change", event => {
        const el = event.target;
        if (el.matches && el.matches('[data-tx-form] [name="TransactionType"], [data-tx-form] [name="Type"]')) {
            syncTransactionFields(el.form);
        }
    });

    document.querySelectorAll("form[data-tx-form]").forEach(syncTransactionFields);

    // ================================================================
    // 4. SỰ KIỆN CLICK / PHÍM CHUNG (event delegation)
    // ================================================================
    let downOnBackdrop = false;   // tránh đóng modal khi người dùng bôi đen chữ rồi thả chuột ra ngoài

    document.addEventListener("mousedown", event => {
        downOnBackdrop = event.target.classList && (event.target.classList.contains("finance-modal") || event.target.classList.contains("finance-modal-backdrop"));
    });

    document.addEventListener("click", event => {
        // Bỏ qua nếu bấm nút/link con khác bên trong thẻ bấm được
        const opener = event.target.closest("[data-open]");
        if (opener) {
            if (opener.classList.contains("is-clickable-card") && event.target.closest("a, button") && event.target.closest("a, button") !== opener) {
                return;
            }
            const mode = opener.dataset.mode || "create";
            const { modal, section } = resolveTarget(opener.dataset.open, mode);
            if (modal) {
                if (section === "detail") fillDetail(modal, opener);
                else prepareForm(modal, opener, section, mode);
                openModal(modal, opener);
            }
            return;
        }

        // Từ modal chi tiết -> Chỉnh sửa
        const editBtn = event.target.closest("[data-edit-detail]");
        if (editBtn && lastDetailTrigger) {
            const modal = editBtn.closest(".finance-modal");
            const section = modal.id === "transactionModal" ? "edit" : "form";
            const fake = document.createElement("i");
            Object.entries(lastDetailTrigger.dataset).forEach(([k, v]) => { fake.dataset[k] = v; });
            fake.dataset.title = modal.id === "transactionModal" ? "Chỉnh sửa giao dịch" :
                modal.id === "categoryModal" ? "Chỉnh sửa danh mục" :
                modal.id === "walletModal" ? "Chỉnh sửa ví" : "Chỉnh sửa mục tiêu tiết kiệm";
            prepareForm(modal, fake, section, "edit");
            openModal(modal);
            return;
        }

        // Từ modal chi tiết -> Xác nhận xóa
        const delBtn = event.target.closest("[data-delete-detail]");
        if (delBtn && lastDetailTrigger) {
            const modal = delBtn.closest(".finance-modal");
            const fake = document.createElement("i");
            Object.entries(lastDetailTrigger.dataset).forEach(([k, v]) => { fake.dataset[k] = v; });
            fake.dataset.title = "Xác nhận xóa";
            prepareForm(modal, fake, "delete", "delete");
            openModal(modal);
            return;
        }

        // Từ modal chi tiết -> Thao tác phụ của phân hệ (Đặt ngân sách / Chuyển tiền / Nạp tiền)
        const budgetBtn = event.target.closest("[data-budget-detail]");
        if (budgetBtn && lastDetailTrigger) {
            const modal = budgetBtn.closest(".finance-modal");
            const fake = document.createElement("i");
            Object.entries(lastDetailTrigger.dataset).forEach(([k, v]) => { fake.dataset[k] = v; });
            fake.dataset.title = "Thiết lập ngân sách";
            prepareForm(modal, fake, "budget", "budget");
            openModal(modal);
            return;
        }

        const transferBtn = event.target.closest("[data-transfer-detail]");
        if (transferBtn && lastDetailTrigger) {
            const modal = transferBtn.closest(".finance-modal");
            const fake = document.createElement("i");
            fake.dataset.fromwalletid = lastDetailTrigger.dataset.id || "";
            fake.dataset.title = "Chuyển tiền giữa các ví";
            prepareForm(modal, fake, "transfer", "create");
            openModal(modal);
            return;
        }

        const contribBtn = event.target.closest("[data-contribute-detail]");
        if (contribBtn && lastDetailTrigger) {
            const modal = contribBtn.closest(".finance-modal");
            const fake = document.createElement("i");
            Object.entries(lastDetailTrigger.dataset).forEach(([k, v]) => { fake.dataset[k] = v; });
            fake.dataset.goalid = lastDetailTrigger.dataset.id || "";
            fake.dataset.title = "Nạp tiền vào mục tiêu";
            prepareForm(modal, fake, "contribute", "create");
            openModal(modal);
            return;
        }

        // Quay lại modal chi tiết từ form Sửa hoặc Xác nhận xóa
        const backBtn = event.target.closest("[data-back-detail]");
        if (backBtn && lastDetailTrigger) {
            const modal = backBtn.closest(".finance-modal");
            fillDetail(modal, lastDetailTrigger);
            openModal(modal);
            return;
        }

        // Đóng modal bằng nút Hủy / dấu ×
        const closer = event.target.closest("[data-close]");
        if (closer) {
            const modal = closer.closest(".finance-modal");
            if (modal) closeModal(modal);
            return;
        }

        // Bấm vào nền mờ bên ngoài hộp thoại
        if (downOnBackdrop && (event.target.classList.contains("finance-modal") || event.target.classList.contains("finance-modal-backdrop"))) {
            const modal = event.target.closest(".finance-modal");
            if (modal) closeModal(modal);
        }
    });

    document.addEventListener("keydown", event => {
        if (event.key === "Escape") {
            document.querySelectorAll(".finance-modal:not([hidden])").forEach(closeModal);
            return;
        }
        if ((event.key === "Enter" || event.key === " ") && document.activeElement && document.activeElement.classList.contains("is-clickable-card")) {
            event.preventDefault();
            document.activeElement.click();
        }
    });

    // ================================================================
    // 5. KIỂM TRA FORM PHÍA TRÌNH DUYỆT
    // Chỉ kiểm tra những gì HTML5 không làm được. Back-end vẫn kiểm tra lại.
    // Số dư lấy từ data-balance do server render, chỉ dùng để cảnh báo sớm.
    // ================================================================
    function enough(walletSelect, amount) {
        const option = walletSelect && walletSelect.options[walletSelect.selectedIndex];
        if (!option || option.dataset.balance === undefined) return "";
        const balance = Number(option.dataset.balance);
        if (Number.isFinite(balance) && amount > balance) return "Số dư của ví nguồn không đủ.";
        return "";
    }

    function validate(form) {
        const amount = Number((form.querySelector('[name="Amount"]') || {}).value);
        switch (form.dataset.validate) {
            case "transaction": {
                const type = txType(form);
                const wallet = form.querySelector('[name="WalletId"]');
                const to = form.querySelector('[name="ToWalletId"]');
                if (type === "transfer") {
                    if (!to || !to.value) return "Hãy chọn ví nhận tiền.";
                    if (to.value === wallet.value) return "Ví nguồn và ví nhận phải khác nhau.";
                }
                if (type === "expense" || type === "transfer") return enough(wallet, amount);
                return "";
            }
            case "transfer": {
                const from = form.querySelector('[name="FromWalletId"]');
                const to = form.querySelector('[name="ToWalletId"]');
                if (from.value === to.value) return "Ví nguồn và ví đích phải khác nhau.";
                return enough(from, amount);
            }
            case "contribute":
                return enough(form.querySelector('[name="WalletId"]'), amount);
            default:
                return "";
        }
    }

    // ================================================================
    // 6. GỬI FORM TRONG MODAL (GỬI THẬT LÊN CONTROLLER)
    // - Ô thiếu/sai: chặn gửi, tô viền đỏ và liệt kê TÊN từng ô.
    // - Qua kiểm tra: khóa nút gửi để không bấm hai lần (tránh ghi trùng giao dịch / trừ tiền hai lần).
    // ================================================================
    document.querySelectorAll(".finance-modal form").forEach(form => {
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
                const bad = Array.from(form.elements).filter(el => el.willValidate && !el.checkValidity());
                const names = bad.map(el => {
                    const field = el.closest(".field");
                    if (field) field.classList.add("invalid");
                    const label = field && field.querySelector("label");
                    return label ? label.textContent.replace("*", "").trim() : el.name;
                });
                error.textContent = "Chưa nhập đúng: " + names.join(", ") + ".";
                error.hidden = false;
                if (bad[0]) bad[0].focus();
                return;
            }

            const message = validate(form);
            if (message) {
                event.preventDefault();
                error.textContent = message;
                error.hidden = false;
                toast(message, true);
                return;
            }

            error.hidden = true;
            const submit = form.querySelector('[type="submit"]');
            if (submit) submit.disabled = true;
        });
    });

    // Quay lại bằng nút Back của trình duyệt: mở khóa các nút gửi đã bị khóa.
    window.addEventListener("pageshow", event => {
        if (!event.persisted) return;
        document.querySelectorAll('.finance-modal form [type="submit"]').forEach(btn => {
            btn.disabled = btn.dataset.initialDisabled === "true";
        });
    });

    // ================================================================
    // 7. FORM LỌC (GET): tự gửi khi đổi lựa chọn
    // Việc lọc thật do Controller + ViewModel làm; JS chỉ gửi form.
    // ================================================================
    document.querySelectorAll("[data-autosubmit]").forEach(el => {
        el.addEventListener("change", () => { if (el.form) el.form.requestSubmit(); });
    });

    // ================================================================
    // 8. TAB LỌC DANH MỤC (trang Danh mục)
    // Chỉ ẩn/hiện các thẻ Razor đã render sẵn (không tạo dữ liệu mới).
    // ================================================================
    const tabs = document.querySelectorAll("[data-category-filter]");
    const cards = document.querySelectorAll("[data-category-kind]");
    const categoryEmpty = $("categoryFilterEmpty");

    tabs.forEach(tab => tab.addEventListener("click", () => {
        const filter = tab.dataset.categoryFilter;
        let visible = 0;
        tabs.forEach(t => {
            const active = t === tab;
            t.classList.toggle("active", active);
            t.setAttribute("aria-pressed", active ? "true" : "false");
        });
        cards.forEach(card => {
            const show = filter === "all" || card.dataset.categoryKind === filter;
            card.hidden = !show;
            if (show) visible++;
        });
        if (categoryEmpty) categoryEmpty.hidden = visible > 0;
    }));

    // ================================================================
    // 8b. CHUYỂN ĐỔI CHẾ ĐỘ XEM LƯỚI / DANH SÁCH (lưu vào localStorage)
    // ================================================================
    document.querySelectorAll(".view-toggle[data-target]").forEach(toggle => {
        const target = document.querySelector(toggle.dataset.target);
        if (!target) return;
        const key = "lifehub.finance.view." + toggle.dataset.target.replace("#", "");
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

    // ================================================================
    // 9. TRANG TỔNG QUAN: BIỂU ĐỒ DÒNG TIỀN VÀ LỌC LỊCH SỬ GIAO DỊCH
    // Chỉ chạy khi trang có #chartColumns / #transactionBody.
    // Dữ liệu biểu đồ do Razor render vào các phần tử .chart-point; JS chỉ đọc để vẽ.
    // ================================================================
    const money = value => `${Math.round(Number(value) || 0).toLocaleString("vi-VN")} ₫`;

    function readPoints(container) {
        if (!container) return [];
        return Array.from(container.querySelectorAll(".chart-point")).map(p => ({
            label: p.dataset.label || "",
            income: Number(p.dataset.income) || 0,
            expense: Number(p.dataset.expense) || 0
        }));
    }

    const chart = $("chartColumns");
    if (chart) {
        const monthly = readPoints($("monthlyChartData"));
        const weekly = $("weeklyChartData")
            ? Array.from($("weeklyChartData").querySelectorAll(".week-data")).map(w => ({
                index: Number(w.dataset.weekIndex), points: readPoints(w) }))
            : [];

        function drawChart(data) {
            chart.replaceChildren();
            if (!data.length) {
                const empty = document.createElement("p");
                empty.className = "finance-empty";
                empty.textContent = "Chưa có dữ liệu biểu đồ.";
                chart.appendChild(empty);
                return;
            }

            // Chọn mốc trục dọc linh hoạt (chia hết cho 3) để cả khoản chi nhỏ lẫn lớn đều dễ quan sát.
            const peak = Math.max(...data.flatMap(d => [d.income, d.expense]));
            const unit = peak <= 0 ? 30000000
                : peak <= 300000 ? 30000
                : peak <= 3000000 ? 300000
                : peak <= 30000000 ? 3000000
                : 30000000;
            const maxValue = peak <= 0 ? 30000000 : Math.max(1, Math.ceil(peak / unit)) * unit;
            const formatTick = t => {
                if (t === 0) return "0";
                if (t >= 1000000) {
                    const tr = t / 1000000;
                    return Number.isInteger(tr) ? `${tr}tr` : `${tr.toFixed(1)}tr`;
                }
                if (t >= 1000) return `${Math.round(t / 1000)}k`;
                return `${Math.round(t)}`;
            };
            const yLabels = $("chartYLabels");
            if (yLabels) {
                const ticks = [maxValue, maxValue * 2 / 3, maxValue / 3, 0];
                yLabels.replaceChildren(...ticks.map(t => {
                    const s = document.createElement("span");
                    s.textContent = formatTick(t);
                    return s;
                }));
            }

            data.forEach(item => {
                const group = document.createElement("div");
                group.className = "chart-group";
                const bars = document.createElement("div");
                bars.className = "chart-bars";

                ["income", "expense"].forEach(type => {
                    const bar = document.createElement("div");
                    bar.className = `chart-bar ${type}`;
                    const value = item[type];
                    bar.style.height = `${Math.max(value > 0 ? 1 : 0, Math.min(100, value / maxValue * 100))}%`;
                    bar.title = `${type === "income" ? "Thu nhập" : "Chi tiêu"}: ${money(value)}`;
                    bars.appendChild(bar);
                });

                const label = document.createElement("small");
                label.textContent = item.label;
                group.append(bars, label);
                chart.appendChild(group);
            });
        }

        function updateChart() {
            const period = ($("chartPeriod") || {}).value || "month";
            if (period === "week") {
                const index = Number(($("chartWeek") || {}).value || 0);
                const week = weekly.find(w => w.index === index);
                drawChart(week ? week.points : []);
            } else {
                drawChart(monthly);
            }
        }

        const periodSelect = $("chartPeriod");
        if (periodSelect) periodSelect.addEventListener("change", () => {
            if ($("chartWeek")) $("chartWeek").hidden = periodSelect.value !== "week";
            updateChart();
        });
        if ($("chartWeek")) $("chartWeek").addEventListener("change", updateChart);
        updateChart();
    }

    const body = $("transactionBody");
    if (body) {
        const rows = Array.from(body.querySelectorAll("tr"));
        const emptyBox = $("emptyTransactions");
        const emptyText = emptyBox ? emptyBox.textContent.trim() : "";

        // Danh sách tháng lấy từ chính các hàng đã render.
        const monthSelect = $("monthFilter");
        if (monthSelect) {
            const months = [...new Set(rows.map(r => r.dataset.month).filter(Boolean))].sort((a, b) => b.localeCompare(a));
            months.forEach(value => {
                const [year, month] = value.split("-");
                const option = document.createElement("option");
                option.value = value;
                option.textContent = `Tháng ${month}/${year}`;
                monthSelect.appendChild(option);
            });
        }

        function filterRows() {
            const type = ($("transactionFilter") || {}).value || "all";
            const month = (monthSelect || {}).value || "all";
            const start = ($("startDateFilter") || {}).value || "";
            const end = ($("endDateFilter") || {}).value || "";

            if (start && end && start > end) {
                rows.forEach(r => { r.hidden = true; });
                if (emptyBox) { emptyBox.textContent = "Ngày bắt đầu không được sau ngày kết thúc."; emptyBox.hidden = false; }
                return;
            }

            let visible = 0;
            rows.forEach(r => {
                const date = r.dataset.date || "";
                const ok = (type === "all" || (r.dataset.type || "") === type) &&
                    (month === "all" || r.dataset.month === month) &&
                    (!start || date >= start) && (!end || date <= end);
                r.hidden = !ok;
                if (ok) visible++;
            });

            if (emptyBox) {
                emptyBox.textContent = rows.length ? "Không tìm thấy giao dịch phù hợp." : emptyText;
                emptyBox.hidden = visible > 0;
            }
        }

        ["transactionFilter", "monthFilter", "startDateFilter", "endDateFilter"].forEach(id => {
            const el = $(id);
            if (el) el.addEventListener("change", filterRows);
        });

        const clear = $("clearDateFilter");
        if (clear) clear.addEventListener("click", () => {
            if ($("startDateFilter")) $("startDateFilter").value = "";
            if ($("endDateFilter")) $("endDateFilter").value = "";
            filterRows();
        });

        filterRows();
    }

    // ================================================================
    // 8. NÚT NHẬP NHANH SỐ TIỀN (0 / 00 / 000) CHO MỌI Ô TIỀN TRONG FINANCE
    // ================================================================
    document.querySelectorAll('.finance-page input[type="number"][inputmode="numeric"]').forEach(input => {
        const wrap = input.closest(".field") || input.parentElement;
        if (!wrap || wrap.querySelector(".money-quick-zeros")) return;
        const bar = document.createElement("div");
        bar.className = "money-quick-zeros";
        bar.setAttribute("role", "group");
        bar.setAttribute("aria-label", "Thêm nhanh số 0");
        ["0", "00", "000"].forEach(zeros => {
            const btn = document.createElement("button");
            btn.type = "button";
            btn.className = "money-zero-btn";
            btn.textContent = zeros;
            btn.title = "Thêm " + zeros + " vào số tiền";
            btn.addEventListener("click", () => {
                const raw = (input.value || "").replace(/\D/g, "");
                if (!raw || Number(raw) === 0) {
                    input.value = zeros === "0" ? "10" : zeros === "00" ? "100" : "1000";
                } else {
                    const next = raw + zeros;
                    if (next.length <= 13) input.value = next;
                }
                input.dispatchEvent(new Event("input", { bubbles: true }));
                input.focus();
            });
            bar.appendChild(btn);
        });
        input.insertAdjacentElement("afterend", bar);
    });
});
