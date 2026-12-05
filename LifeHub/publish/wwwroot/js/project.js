/* =====================================================================
   LIFEHUB - PROJECT MANAGEMENT (DỰ ÁN) - dùng cho Index, All và Details
   Tương tác giao diện: tìm kiếm, lọc, sắp xếp, phân trang, modal, xác nhận.
   ===================================================================== */
(function () {
    'use strict';

    var page = document.querySelector('.project-page');
    if (!page) return;

    /* ---------- Tiện ích ---------- */
    // Bỏ dấu tiếng Việt để tìm "du an" vẫn ra "Dự án"
    function normalize(text) {
        return (text || '')
            .toString()
            .toLowerCase()
            .normalize('NFD')
            .replace(/[\u0300-\u036f]/g, '')
            .replace(/đ/g, 'd')
            .trim();
    }

    /* ---------- Tìm kiếm / Lọc / Sắp xếp / Phân trang (trang Tất cả dự án) ---------- */
    var grid = document.getElementById('projectGrid');
    var searchInput = document.getElementById('projectSearch');
    var sortSelect = document.getElementById('projectSort');
    var roleSelect = document.getElementById('projectRole');
    var emptyBox = document.getElementById('projectEmpty');
    var counter = document.getElementById('projectResultCount');
    var pager = document.getElementById('projectPager');
    var tabs = Array.prototype.slice.call(page.querySelectorAll('.project-chip[data-filter]'));
    var cards = grid ? Array.prototype.slice.call(grid.querySelectorAll('[data-project-card]')) : [];
    var pageSize = grid ? parseInt(grid.getAttribute('data-page-size') || '0', 10) : 0;

    var state = { filter: 'all', role: 'all', query: '', sort: 'default', page: 1 };

    cards.forEach(function (card) {
        card.dataset.searchKey = normalize(card.dataset.search);
    });

    var comparators = {
        'default': function (a, b) {
            return Number(a.dataset.index) - Number(b.dataset.index);
        },
        // Dự án chưa xong xếp trước, rồi theo hạn chót gần nhất
        deadline: function (a, b) {
            var ra = a.dataset.status === 'completed' ? 1 : 0;
            var rb = b.dataset.status === 'completed' ? 1 : 0;
            if (ra !== rb) return ra - rb;
            if (a.dataset.due === b.dataset.due) return 0;
            return a.dataset.due < b.dataset.due ? -1 : 1;
        },
        progress: function (a, b) {
            return Number(b.dataset.progress) - Number(a.dataset.progress);
        },
        name: function (a, b) {
            return a.dataset.name.localeCompare(b.dataset.name, 'vi');
        }
    };

    function applySort() {
        if (!grid) return;
        var compare = comparators[state.sort] || comparators['default'];
        cards.slice().sort(compare).forEach(function (card) {
            grid.appendChild(card);
        });
    }

    // Danh sách số trang có dấu "…" khi có nhiều trang
    function pageList(current, total) {
        var out = [];
        var i;
        if (total <= 7) {
            for (i = 1; i <= total; i++) out.push(i);
            return out;
        }
        out.push(1);
        var start = Math.max(2, current - 1);
        var end = Math.min(total - 1, current + 1);
        if (start > 2) out.push('…');
        for (i = start; i <= end; i++) out.push(i);
        if (end < total - 1) out.push('…');
        out.push(total);
        return out;
    }

    function addPagerButton(label, target, disabled, active) {
        var b = document.createElement('button');
        b.type = 'button';
        b.textContent = label;
        b.disabled = disabled;
        if (active) {
            b.classList.add('active');
            b.setAttribute('aria-current', 'page');
        }
        b.addEventListener('click', function () {
            state.page = target;
            applyFilter();
            if (grid && grid.scrollIntoView) grid.scrollIntoView({ block: 'start' });
        });
        pager.appendChild(b);
    }

    function renderPager(totalPages) {
        if (!pager) return;
        pager.innerHTML = '';
        if (totalPages <= 1) {
            pager.hidden = true;
            return;
        }
        pager.hidden = false;

        addPagerButton('‹ Trước', state.page - 1, state.page === 1, false);
        pageList(state.page, totalPages).forEach(function (n) {
            if (n === '…') {
                var gap = document.createElement('span');
                gap.className = 'project-pager-gap';
                gap.textContent = '…';
                pager.appendChild(gap);
            } else {
                addPagerButton(String(n), n, false, n === state.page);
            }
        });
        addPagerButton('Sau ›', state.page + 1, state.page === totalPages, false);
    }

    function applyFilter() {
        if (!grid) return;
        var query = normalize(state.query);

        var matches = cards.filter(function (card) {
            var okStatus = state.filter === 'all' || card.dataset.status === state.filter;
            var okRole = state.role === 'all' || card.dataset.role === state.role;
            var okQuery = !query || card.dataset.searchKey.indexOf(query) !== -1;
            return okStatus && okRole && okQuery;
        });

        var totalPages = pageSize > 0 ? Math.max(1, Math.ceil(matches.length / pageSize)) : 1;
        if (state.page > totalPages) state.page = totalPages;

        var from = pageSize > 0 ? (state.page - 1) * pageSize : 0;
        var to = pageSize > 0 ? from + pageSize : matches.length;
        var visible = matches.slice(from, to);

        cards.forEach(function (card) {
            card.hidden = visible.indexOf(card) === -1;
        });

        if (emptyBox) emptyBox.hidden = matches.length !== 0 || cards.length === 0;

        if (counter) {
            counter.textContent = matches.length === 0
                ? 'Không có dự án phù hợp'
                : 'Hiển thị ' + (from + 1) + '–' + Math.min(to, matches.length) + ' / ' + matches.length + ' dự án' +
                  (matches.length !== cards.length ? ' (đã lọc từ ' + cards.length + ')' : '');
        }

        renderPager(totalPages);
    }

    tabs.forEach(function (tab) {
        tab.addEventListener('click', function () {
            state.filter = tab.getAttribute('data-filter');
            state.page = 1;
            tabs.forEach(function (t) {
                var active = t === tab;
                t.classList.toggle('active', active);
                t.setAttribute('aria-pressed', active ? 'true' : 'false');
            });
            applyFilter();
        });
    });

    if (searchInput) {
        searchInput.addEventListener('input', function () {
            state.query = searchInput.value;
            state.page = 1;
            applyFilter();
        });
    }

    if (roleSelect) {
        roleSelect.addEventListener('change', function () {
            state.role = roleSelect.value;
            state.page = 1;
            applyFilter();
        });
    }

    if (sortSelect) {
        sortSelect.addEventListener('change', function () {
            state.sort = sortSelect.value;
            state.page = 1;
            applySort();
            applyFilter();
        });
    }

    // Chuyển chế độ xem Lưới / Danh sách (nhớ lựa chọn của người dùng)
    var viewButtons = Array.prototype.slice.call(page.querySelectorAll('[data-view]'));
    function setView(mode) {
        if (!grid) return;
        grid.classList.toggle('is-list', mode === 'list');
        viewButtons.forEach(function (b) {
            var on = b.getAttribute('data-view') === mode;
            b.classList.toggle('active', on);
            b.setAttribute('aria-pressed', on ? 'true' : 'false');
        });
        try { localStorage.setItem('lifehub.project.view', mode); } catch (e) { /* bỏ qua */ }
    }
    viewButtons.forEach(function (b) {
        b.addEventListener('click', function () { setView(b.getAttribute('data-view')); });
    });
    try { setView(localStorage.getItem('lifehub.project.view') === 'list' ? 'list' : 'grid'); } catch (e) { setView('grid'); }

    // Nút "Xóa bộ lọc" ở trạng thái không có kết quả
    var clearBtn = document.getElementById('projectClear');
    if (clearBtn) {
        clearBtn.addEventListener('click', function () {
            state.filter = 'all'; state.role = 'all'; state.query = ''; state.sort = 'default'; state.page = 1;
            if (searchInput) searchInput.value = '';
            if (roleSelect) roleSelect.value = 'all';
            if (sortSelect) sortSelect.value = 'default';
            tabs.forEach(function (t) {
                var on = t.getAttribute('data-filter') === 'all';
                t.classList.toggle('active', on);
                t.setAttribute('aria-pressed', on ? 'true' : 'false');
            });
            applySort();
            applyFilter();
            if (searchInput) searchInput.focus();
        });
    }

    applySort();
    applyFilter();

    /* ---------- Modal chuẩn Work (Xem chi tiết / Tạo / Sửa / Xóa) ---------- */
    var lastFocus = null;
    var projectModal = document.getElementById('projectModal');
    var currentProjectData = null;

    function hideNote(form) {
        var note = form.querySelector('[data-form-note]');
        if (note) {
            note.hidden = true;
            note.textContent = '';
            note.removeAttribute('data-state');
        }
        if (window.LifeHub && window.LifeHub.clearFormErrors) {
            window.LifeHub.clearFormErrors(form);
        }
    }

    function showNote(form, noteState, message) {
        var note = form.querySelector('[data-form-note]');
        if (!note) return;
        note.textContent = message;
        note.setAttribute('data-state', noteState);
        note.hidden = false;
    }

    // Chuyển đổi qua lại giữa 3 chế độ trong #projectModal: detail / form / delete
    function setProjectModalMode(mode, data) {
        if (!projectModal) return;
        if (data) currentProjectData = data;
        var d = currentProjectData || {};

        Array.prototype.forEach.call(projectModal.querySelectorAll('[data-project-section]'), function (sec) {
            sec.hidden = sec.getAttribute('data-project-section') !== (mode === 'create' || mode === 'edit' ? 'form' : mode);
        });

        var titleEl = projectModal.querySelector('[data-project-modal-title]');
        if (mode === 'detail') {
            if (titleEl) titleEl.textContent = 'Chi tiết dự án';
            var map = {
                key: d.key || '—',
                status: d.status || '—',
                role: 'Vai trò: ' + (d.role || '—'),
                name: d.name || '—',
                description: d.description || 'Dự án chưa có mô tả.',
                progress: d.progress || '0%',
                members: d.members || '0 thành viên',
                due: d.dueLabel || '—',
                duetext: d.duetext || '—'
            };
            Object.keys(map).forEach(function (k) {
                var el = projectModal.querySelector('[data-pdetail="' + k + '"]');
                if (el) el.textContent = map[k];
            });
            var stEl = projectModal.querySelector('[data-pdetail="status"]');
            if (stEl) stEl.className = 'status st-' + (d.statusKey || 'planning');
            var linkEl = projectModal.querySelector('[data-pdetail-link]');
            if (linkEl) linkEl.href = d.detailUrl || '#';

            var canManage = d.canManage === 'true';
            Array.prototype.forEach.call(projectModal.querySelectorAll('[data-project-manage-only]'), function (btn) {
                btn.hidden = !canManage;
            });
        } else if (mode === 'create' || mode === 'edit') {
            var form = document.getElementById('projectForm');
            if (form) {
                form.reset();
                hideNote(form);
                if (mode === 'edit') {
                    if (titleEl) titleEl.textContent = 'Chỉnh sửa dự án';
                    form.removeAttribute('data-simulate');
                    form.setAttribute('action', '/Project/Edit');
                    form.querySelector('[data-project-field="id"]').value = d.id || '';
                    form.querySelector('[data-project-field="name"]').value = d.name || '';
                    form.querySelector('[data-project-field="key"]').value = d.key || '';
                    form.querySelector('[data-project-field="status"]').value = d.status || 'Lên kế hoạch';
                    if (d.start) form.querySelector('[data-project-field="start"]').value = d.start;
                    form.querySelector('[data-project-field="due"]').value = d.due || '';
                    form.querySelector('[data-project-field="description"]').value = d.description || '';
                    var sub = form.querySelector('[data-project-submit]');
                    if (sub) sub.textContent = 'Lưu thay đổi';
                } else {
                    if (titleEl) titleEl.textContent = 'Tạo dự án mới';
                    form.removeAttribute('data-simulate');
                    form.setAttribute('action', '/Project/Create');
                    form.querySelector('[data-project-field="id"]').value = '';
                    var subCreate = form.querySelector('[data-project-submit]');
                    if (subCreate) subCreate.textContent = 'Tạo dự án';
                }
            }
        } else if (mode === 'delete') {
            if (titleEl) titleEl.textContent = 'Xóa dự án';
            var delName = projectModal.querySelector('[data-pdelete="name"]');
            if (delName) delName.textContent = d.name || '';
            var delId = projectModal.querySelector('[data-pdelete-id]');
            if (delId) delId.value = d.id || '';
        }
    }

    function openModal(modal, opener) {
        lastFocus = document.activeElement;

        var form = modal.querySelector('form[data-reset-on-open]');
        if (form && modal !== projectModal) {
            form.reset();
            hideNote(form);

            // Điền sẵn cột khi bấm "+" ở đầu cột Kanban
            var prefill = opener ? opener.getAttribute('data-prefill-status') : null;
            var statusField = form.querySelector('[name="status"]');
            if (prefill && statusField) statusField.value = prefill;
        }

        modal.hidden = false;
        document.body.classList.add('project-modal-open');

        var focusTarget = form && !form.closest('[hidden]')
            ? form.querySelector('input:not([type="hidden"]), select, textarea')
            : modal.querySelector('.project-modal-close');
        if (focusTarget) focusTarget.focus();
    }

    function closeModal(modal) {
        if (!modal) return;
        modal.hidden = true;
        document.body.classList.remove('project-modal-open');
        if (lastFocus && typeof lastFocus.focus === 'function') lastFocus.focus();
    }

    page.addEventListener('click', function (e) {
        var projOpener = e.target.closest('[data-open-project-modal]');
        if (projOpener && projectModal) {
            var mode = projOpener.getAttribute('data-open-project-modal') || 'detail';
            setProjectModalMode(mode, {
                id: projOpener.dataset.id,
                name: projOpener.dataset.name,
                key: projOpener.dataset.key,
                description: projOpener.dataset.description,
                status: projOpener.dataset.status,
                statusKey: projOpener.dataset.statusKey,
                role: projOpener.dataset.role,
                progress: projOpener.dataset.progress,
                members: projOpener.dataset.members,
                due: projOpener.dataset.due,
                start: projOpener.dataset.start,
                dueLabel: projOpener.dataset.dueLabel,
                duetext: projOpener.dataset.duetext,
                detailUrl: projOpener.dataset.detailUrl,
                canManage: projOpener.dataset.canManage
            });
            openModal(projectModal, projOpener);
            return;
        }

        var modeSwitch = e.target.closest('[data-project-mode]');
        if (modeSwitch && projectModal) {
            setProjectModalMode(modeSwitch.getAttribute('data-project-mode'));
            return;
        }

        var opener = e.target.closest('[data-modal-open]');
        if (opener) {
            var target = document.getElementById(opener.getAttribute('data-modal-open'));
            if (target) openModal(target, opener);
            return;
        }

        // Lọc cột mốc trên trang Tổng quan dự án
        var msFilterBtn = e.target.closest('[data-ms-filter]');
        if (msFilterBtn) {
            var msKey = msFilterBtn.getAttribute('data-ms-filter') || 'all';
            Array.prototype.forEach.call(page.querySelectorAll('[data-ms-filter]'), function (btn) {
                var active = btn === msFilterBtn;
                btn.classList.toggle('active', active);
                btn.setAttribute('aria-pressed', active ? 'true' : 'false');
            });
            var msTable = document.getElementById('overviewMilestoneTable');
            var msEmpty = document.getElementById('overviewMilestoneEmpty');
            if (msTable) {
                var rows = Array.prototype.slice.call(msTable.querySelectorAll('tbody tr[data-ms-item]'));
                var shown = 0;
                rows.forEach(function (r) {
                    var state = r.getAttribute('data-ms-state');
                    var week7 = r.getAttribute('data-ms-week7') === 'true';
                    var ok = msKey === 'all'
                        || (msKey === 'open' && state === 'open')
                        || (msKey === 'done' && state === 'done')
                        || (msKey === 'week7' && week7);
                    r.hidden = !ok;
                    if (ok) shown++;
                });
                if (msEmpty) msEmpty.hidden = shown > 0;
            }
            return;
        }

        // Mở chi tiết / sửa / xóa cột mốc (bỏ qua khi bấm vào nút/form bên trong)
        var msRow = e.target.closest('[data-ms-detail-open]');
        if (msRow && !e.target.closest('button, a, form, input')) {
            openMilestoneDetail(msRow);
            return;
        }

        var msModal = document.getElementById('milestoneDetailModal');
        if (msModal && e.target.closest('[data-ms-switch-edit]')) {
            setMilestoneSection(msModal, 'edit');
            return;
        }
        if (msModal && e.target.closest('[data-ms-switch-detail]')) {
            setMilestoneSection(msModal, 'detail');
            return;
        }

        var closer = e.target.closest('[data-modal-close]');
        if (closer) {
            closeModal(closer.closest('.project-modal'));
            return;
        }

        // Bấm vào nền mờ bên ngoài hộp thoại
        if (e.target.classList && e.target.classList.contains('project-modal')) {
            closeModal(e.target);
        }
    });

    document.addEventListener('keydown', function (e) {
        if (e.key === 'Escape') {
            closeModal(page.querySelector('.project-modal:not([hidden])'));
            return;
        }

        // Enter trên thẻ nhiệm vụ hoặc dòng cột mốc cũng mở chi tiết
        if (e.key === 'Enter' && e.target.matches) {
            if (e.target.matches('[data-task-card][data-modal-open]')) {
                var modal = document.getElementById(e.target.getAttribute('data-modal-open'));
                if (modal) openModal(modal, e.target);
            } else if (e.target.matches('[data-ms-detail-open]')) {
                openMilestoneDetail(e.target);
            }
        }
    });

    function setMilestoneSection(msModal, secName) {
        Array.prototype.forEach.call(msModal.querySelectorAll('[data-ms-section]'), function (sec) {
            sec.hidden = sec.getAttribute('data-ms-section') !== secName;
        });
        var h2 = document.getElementById('msDetailModalTitle');
        if (h2) h2.textContent = secName === 'edit' ? 'Chỉnh sửa cột mốc' : 'Chi tiết cột mốc';
    }

    function openMilestoneDetail(trigger) {
        var msModal = document.getElementById('milestoneDetailModal');
        if (!msModal) return;

        var id = trigger.dataset.id || '';
        var pid = trigger.dataset.projectid || '';
        var title = trigger.dataset.title || '';
        var due = trigger.dataset.duedate || '';
        var completed = trigger.dataset.completed === 'true';
        var canToggle = trigger.dataset.cantoggle === 'true';

        var map = {
            title: title,
            projectname: trigger.dataset.projectname || '—',
            duelabel: trigger.dataset.duelabel || '—',
            duetext: trigger.dataset.duetext || '—'
        };
        Object.keys(map).forEach(function (k) {
            var el = msModal.querySelector('[data-ms-text="' + k + '"]');
            if (el) el.textContent = map[k];
        });

        Array.prototype.forEach.call(msModal.querySelectorAll('[data-ms-id]'), function (i) { i.value = id; });
        Array.prototype.forEach.call(msModal.querySelectorAll('[data-ms-projectid]'), function (i) { i.value = pid; });
        Array.prototype.forEach.call(msModal.querySelectorAll('[data-ms-manage-only]'), function (el) {
            el.hidden = !canToggle;
        });

        var toggleBtn = msModal.querySelector('[data-ms-toggle-btn]');
        if (toggleBtn) toggleBtn.textContent = completed ? 'Chưa hoàn thành' : 'Đánh dấu hoàn thành';

        var link = msModal.querySelector('[data-ms-project-link]');
        if (link) link.href = trigger.dataset.projecturl || '#';

        var editTitle = msModal.querySelector('[data-ms-edit-title]');
        if (editTitle) editTitle.value = title;
        var editDue = msModal.querySelector('[data-ms-edit-due]');
        if (editDue) editDue.value = due;
        var editDone = msModal.querySelector('[data-ms-edit-done]');
        if (editDone) editDone.checked = completed;

        setMilestoneSection(msModal, 'detail');
        openModal(msModal, trigger);
    }

    // Sau khi POST, Controller redirect về #task-ID để mở lại đúng nhiệm vụ
    var hashMatch = /^#task-(\d+)$/.exec(window.location.hash);
    if (hashMatch) {
        var taskModal = document.getElementById('taskModal-' + hashMatch[1]);
        if (taskModal) openModal(taskModal, null);
    }

    /* ---------- Form: xác nhận + kiểm tra bắt buộc trước khi gửi ---------- */
    page.addEventListener('submit', function (e) {
        var form = e.target;
        if (!form || form.tagName !== 'FORM') return;

        var confirmText = form.getAttribute('data-confirm');
        if (confirmText && !window.confirm(confirmText)) {
            e.preventDefault();
            return;
        }

        if (window.LifeHub && window.LifeHub.validateForm && !window.LifeHub.validateForm(form)) {
            e.preventDefault();
            return;
        }

        var start = form.querySelector('[data-date-start]');
        var end = form.querySelector('[data-date-end]');
        if (start && end && start.value && end.value && end.value < start.value) {
            e.preventDefault();
            showNote(form, 'error', 'Hạn chót phải sau hoặc bằng ngày bắt đầu.');
            if (window.LifeHub && window.LifeHub.toast) window.LifeHub.toast('Hạn chót phải sau hoặc bằng ngày bắt đầu.', 'error');
            end.focus();
            return;
        }

        if (form.hasAttribute('data-simulate')) {
            e.preventDefault();
            if (window.LifeHub && window.LifeHub.toast) {
                window.LifeHub.toast('Không thể lưu thay đổi dự án: chức năng cập nhật/xóa dự án phía máy chủ chưa được kích hoạt.', 'error');
            }
        }
    });

    // Select tự gửi form khi đổi giá trị (VD: đổi trạng thái dự án)
    page.addEventListener('change', function (e) {
        var el = e.target.closest ? e.target.closest('[data-autosubmit]') : null;
        if (el && el.form) el.form.submit();
    });
})();