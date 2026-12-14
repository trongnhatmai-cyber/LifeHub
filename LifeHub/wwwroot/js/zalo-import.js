/* =====================================================================
   LIFEHUB - NHẬP VIỆC HÀNG LOẠT TỪ ZALO / TIN NHẮN (zalo-import.js)
   Dùng chung cho /Task, /Task/Task và /AI
   ===================================================================== */
(function () {
    "use strict";

    var modal = document.getElementById("zaloImportModal");
    if (!modal) return;

    var stepPaste = document.getElementById("ziStepPaste");
    var stepPreview = document.getElementById("ziStepPreview");
    var parseForm = document.getElementById("ziParseForm");
    var rawTextEl = document.getElementById("ziRawText");
    var defProjectEl = document.getElementById("ziDefaultProject");
    var defCategoryEl = document.getElementById("ziDefaultCategory");
    var parseBtn = document.getElementById("ziParseBtn");
    var parseError = document.getElementById("ziParseError");

    var previewSummary = document.getElementById("ziPreviewSummary");
    var previewList = document.getElementById("ziPreviewList");
    var saveError = document.getElementById("ziSaveError");
    var saveBtn = document.getElementById("ziSaveBtn");
    var backBtn = document.getElementById("ziBackBtn");
    var selectAllBtn = document.getElementById("ziSelectAllBtn");
    var unselectAllBtn = document.getElementById("ziUnselectAllBtn");

    function getToken() {
        var inp = parseForm.querySelector('input[name="__RequestVerificationToken"]');
        return inp ? inp.value : "";
    }

    function showErr(el, msg) {
        if (!el) return;
        el.textContent = msg || "";
        el.hidden = !msg;
    }

    function openModal() {
        showErr(parseError, "");
        showErr(saveError, "");
        stepPaste.hidden = false;
        stepPreview.hidden = true;
        modal.hidden = false;
        if (rawTextEl) rawTextEl.focus();
    }

    function closeModal() {
        modal.hidden = true;
    }

    document.addEventListener("click", function (e) {
        if (e.target.closest("[data-open-zalo-import]")) {
            openModal();
            return;
        }
        if (e.target.closest("[data-zi-close]") && !modal.hidden) {
            closeModal();
        }
    });

    document.addEventListener("keydown", function (e) {
        if (e.key === "Escape" && !modal.hidden) {
            closeModal();
        }
    });

    function cloneSelectOptions(sourceSelect, selectedValue) {
        var sel = document.createElement("select");
        if (sourceSelect) {
            Array.prototype.forEach.call(sourceSelect.options, function (opt) {
                var o = document.createElement("option");
                o.value = opt.value;
                o.textContent = opt.textContent;
                if (String(opt.value) === String(selectedValue || "")) {
                    o.selected = true;
                }
                sel.appendChild(o);
            });
        }
        return sel;
    }

    function renderPreview(items) {
        previewList.innerHTML = "";
        var defProj = defProjectEl ? defProjectEl.value : "";
        var defCat = defCategoryEl ? defCategoryEl.value : "";

        previewSummary.textContent = "Đã tách được " + items.length + " mục từ tin nhắn. Bạn có thể sửa lại trước khi lưu:";

        items.forEach(function (item) {
            var row = document.createElement("div");
            row.className = "zi-item";

            var cb = document.createElement("input");
            cb.type = "checkbox";
            cb.checked = true;
            cb.setAttribute("aria-label", "Chọn mục này");
            cb.addEventListener("change", function () {
                row.classList.toggle("is-unchecked", !cb.checked);
            });

            var content = document.createElement("div");

            var grid1 = document.createElement("div");
            grid1.className = "zi-item-grid";

            // 1. Tiêu đề
            var fTitle = document.createElement("div");
            var lTitle = document.createElement("span");
            lTitle.className = "zi-mini-lbl";
            lTitle.textContent = "Tiêu đề";
            var inTitle = document.createElement("input");
            inTitle.type = "text";
            inTitle.maxLength = 200;
            inTitle.value = item.title || "";
            inTitle.dataset.ziField = "title";
            fTitle.appendChild(lTitle);
            fTitle.appendChild(inTitle);

            // 2. Loại (Task / Event)
            var fKind = document.createElement("div");
            var lKind = document.createElement("span");
            lKind.className = "zi-mini-lbl";
            lKind.textContent = "Loại";
            var selKind = document.createElement("select");
            selKind.dataset.ziField = "kind";
            [["task", "Công việc (Task)"], ["event", "Lịch hẹn (Event)"]].forEach(function (pair) {
                var o = document.createElement("option");
                o.value = pair[0];
                o.textContent = pair[1];
                if ((item.kind || "task") === pair[0]) o.selected = true;
                selKind.appendChild(o);
            });
            fKind.appendChild(lKind);
            fKind.appendChild(selKind);

            // 3. Deadline
            var fDead = document.createElement("div");
            var lDead = document.createElement("span");
            lDead.className = "zi-mini-lbl";
            lDead.textContent = "Thời hạn / Giờ hẹn";
            var inDead = document.createElement("input");
            inDead.type = "datetime-local";
            inDead.value = item.deadline || "";
            inDead.dataset.ziField = "deadline";
            fDead.appendChild(lDead);
            fDead.appendChild(inDead);

            // 4. Ưu tiên
            var fPrio = document.createElement("div");
            var lPrio = document.createElement("span");
            lPrio.className = "zi-mini-lbl";
            lPrio.textContent = "Ưu tiên";
            var selPrio = document.createElement("select");
            selPrio.dataset.ziField = "priority";
            [["urgent", "Khẩn cấp"], ["high", "Cao"], ["medium", "Trung bình"], ["low", "Thấp"]].forEach(function (pair) {
                var o = document.createElement("option");
                o.value = pair[0];
                o.textContent = pair[1];
                if ((item.priority || "medium") === pair[0]) o.selected = true;
                selPrio.appendChild(o);
            });
            fPrio.appendChild(lPrio);
            fPrio.appendChild(selPrio);

            grid1.appendChild(fTitle);
            grid1.appendChild(fKind);
            grid1.appendChild(fDead);
            grid1.appendChild(fPrio);

            var grid2 = document.createElement("div");
            grid2.className = "zi-item-sub";

            // 5. Ghi chú
            var fDesc = document.createElement("div");
            var lDesc = document.createElement("span");
            lDesc.className = "zi-mini-lbl";
            lDesc.textContent = "Ghi chú trích xuất";
            var inDesc = document.createElement("input");
            inDesc.type = "text";
            inDesc.maxLength = 2000;
            inDesc.value = item.description || "";
            inDesc.placeholder = "Ghi chú thêm (nếu có)";
            inDesc.dataset.ziField = "description";
            fDesc.appendChild(lDesc);
            fDesc.appendChild(inDesc);

            // 6. Dự án
            var fProj = document.createElement("div");
            var lProj = document.createElement("span");
            lProj.className = "zi-mini-lbl";
            lProj.textContent = "Dự án";
            var selProj = cloneSelectOptions(defProjectEl, defProj);
            selProj.dataset.ziField = "projectId";
            fProj.appendChild(lProj);
            fProj.appendChild(selProj);

            // 7. Danh mục
            var fCat = document.createElement("div");
            var lCat = document.createElement("span");
            lCat.className = "zi-mini-lbl";
            lCat.textContent = "Danh mục cá nhân";
            var selCat = cloneSelectOptions(defCategoryEl, defCat);
            selCat.dataset.ziField = "categoryId";
            fCat.appendChild(lCat);
            fCat.appendChild(selCat);

            grid2.appendChild(fDesc);
            grid2.appendChild(fProj);
            grid2.appendChild(fCat);

            row.dataset.estMinutes = item.estimatedMinutes ? String(item.estimatedMinutes) : "";
            content.appendChild(grid1);
            content.appendChild(grid2);
            row.appendChild(cb);
            row.appendChild(content);
            previewList.appendChild(row);
        });
    }

    parseForm.addEventListener("submit", async function (e) {
        e.preventDefault();
        showErr(parseError, "");

        var text = rawTextEl ? rawTextEl.value.trim() : "";
        if (!text) {
            showErr(parseError, "Vui lòng dán nội dung tin nhắn cần phân tích.");
            if (rawTextEl) rawTextEl.focus();
            return;
        }
        if (text.length > 4000) {
            showErr(parseError, "Nội dung tin nhắn không được vượt quá 4000 ký tự.");
            return;
        }

        var origText = parseBtn.textContent;
        parseBtn.disabled = true;
        parseBtn.textContent = "AI đang đọc & tách việc...";

        try {
            var res = await fetch("/Task/ParseZaloText", {
                method: "POST",
                headers: {
                    "Content-Type": "application/json",
                    "RequestVerificationToken": getToken()
                },
                body: JSON.stringify({
                    rawText: text,
                    defaultProjectId: defProjectEl && defProjectEl.value ? parseInt(defProjectEl.value, 10) : null
                })
            });

            var data = await res.json().catch(function () { return null; });
            if (!res.ok || !data || !data.success) {
                showErr(parseError, (data && data.message) || "Không thể phân tích tin nhắn lúc này.");
                return;
            }

            renderPreview(data.items || []);
            stepPaste.hidden = true;
            stepPreview.hidden = false;
        } catch (err) {
            showErr(parseError, "Mất kết nối máy chủ khi phân tích tin nhắn.");
        } finally {
            parseBtn.disabled = false;
            parseBtn.textContent = origText;
        }
    });

    if (backBtn) {
        backBtn.addEventListener("click", function () {
            showErr(saveError, "");
            stepPreview.hidden = true;
            stepPaste.hidden = false;
        });
    }

    if (selectAllBtn) {
        selectAllBtn.addEventListener("click", function () {
            previewList.querySelectorAll('.zi-item input[type="checkbox"]').forEach(function (cb) {
                cb.checked = true;
                cb.closest(".zi-item").classList.remove("is-unchecked");
            });
        });
    }

    if (unselectAllBtn) {
        unselectAllBtn.addEventListener("click", function () {
            previewList.querySelectorAll('.zi-item input[type="checkbox"]').forEach(function (cb) {
                cb.checked = false;
                cb.closest(".zi-item").classList.add("is-unchecked");
            });
        });
    }

    if (saveBtn) {
        saveBtn.addEventListener("click", async function () {
            showErr(saveError, "");

            var items = [];
            previewList.querySelectorAll(".zi-item").forEach(function (row) {
                var cb = row.querySelector('input[type="checkbox"]');
                var projVal = row.querySelector('[data-zi-field="projectId"]').value;
                var catVal = row.querySelector('[data-zi-field="categoryId"]').value;
                var deadVal = row.querySelector('[data-zi-field="deadline"]').value;
                var estRaw = row.dataset.estMinutes;

                items.push({
                    selected: Boolean(cb && cb.checked),
                    title: row.querySelector('[data-zi-field="title"]').value.trim(),
                    kind: row.querySelector('[data-zi-field="kind"]').value,
                    deadline: deadVal ? deadVal : null,
                    priority: row.querySelector('[data-zi-field="priority"]').value,
                    description: row.querySelector('[data-zi-field="description"]').value.trim() || null,
                    estimatedMinutes: estRaw ? parseInt(estRaw, 10) : null,
                    projectId: projVal ? parseInt(projVal, 10) : null,
                    categoryId: catVal ? parseInt(catVal, 10) : null
                });
            });

            if (!items.some(function (x) { return x.selected; })) {
                showErr(saveError, "Vui lòng chọn ít nhất một mục để lưu.");
                return;
            }

            var origText = saveBtn.textContent;
            saveBtn.disabled = true;
            saveBtn.textContent = "Đang lưu hàng loạt...";

            try {
                var res = await fetch("/Task/BulkCreateFromPreview", {
                    method: "POST",
                    headers: {
                        "Content-Type": "application/json",
                        "RequestVerificationToken": getToken()
                    },
                    body: JSON.stringify({ items: items })
                });

                var data = await res.json().catch(function () { return null; });
                if (!res.ok || !data || !data.success) {
                    showErr(saveError, (data && data.message) || "Không thể lưu danh sách đã chọn.");
                    return;
                }

                window.location.reload();
            } catch (err) {
                showErr(saveError, "Mất kết nối máy chủ khi lưu danh sách.");
            } finally {
                saveBtn.disabled = false;
                saveBtn.textContent = origText;
            }
        });
    }
})();
