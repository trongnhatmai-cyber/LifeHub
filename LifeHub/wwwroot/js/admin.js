/* LIFEHUB – Admin: menu bên (mobile) và nút chuyển khoảng thời gian / kiểu biểu đồ.
   Dữ liệu luôn do server render sẵn; JS chỉ ẩn/hiện, nên không phát sinh số liệu nào ở phía trình duyệt. */
(function () {
    var d = document;
    var $ = function (s, r) { return (r || d).querySelector(s); };
    var $$ = function (s, r) { return [].slice.call((r || d).querySelectorAll(s)); };

    /* Nhóm nút chuyển: [data-seg="nhom"] > button[data-val]  ↔  [data-pane="nhom:giatri"] */
    $$('[data-seg]').forEach(function (seg) {
        var group = seg.getAttribute('data-seg');
        var btns = $$('button[data-val]', seg);
        btns.forEach(function (btn) {
            btn.addEventListener('click', function () {
                var val = btn.getAttribute('data-val');
                btns.forEach(function (b) { b.setAttribute('aria-pressed', String(b === btn)); });
                $$('[data-pane^="' + group + ':"]').forEach(function (p) {
                    p.hidden = p.getAttribute('data-pane') !== group + ':' + val;
                });
                var stat = seg.closest ? seg.closest('.ad-stat') : null;
                var link = stat ? $('[data-seg-link]', stat) : null;
                if (link) {
                    var nextHref = link.getAttribute('data-href-' + val);
                    if (nextHref) link.setAttribute('href', nextHref);
                }
            });
        });
    });

    /* Menu bên dạng ngăn kéo trên màn hình nhỏ */
    var burger = d.getElementById('adBurger'), side = d.getElementById('adSide'), scrim = d.getElementById('adScrim');
    function setOpen(open) {
        if (!burger || !side) return;
        side.classList.toggle('is-open', open);
        burger.setAttribute('aria-expanded', String(open));
        burger.setAttribute('aria-label', open ? 'Đóng menu' : 'Mở menu');
        if (scrim) scrim.hidden = !open;
        d.body.classList.toggle('ad-lock', open);
    }
    if (burger) {
        burger.addEventListener('click', function () { setOpen(!side.classList.contains('is-open')); });
        if (scrim) scrim.addEventListener('click', function () { setOpen(false); });
        d.addEventListener('keydown', function (e) { if (e.key === 'Escape') setOpen(false); });
    }

    /* Form xử lý phản hồi: khóa nút sau khi gửi để tránh bấm trùng (setTimeout để giá trị nút bấm vẫn được gửi đi) */
    $$('form[data-once]').forEach(function (form) {
        form.addEventListener('submit', function () {
            setTimeout(function () {
                $$('button[type="submit"]', form).forEach(function (b) { b.disabled = true; });
            }, 0);
        });
    });

    /* Thao tác nhạy cảm: hộp thoại xác nhận dùng chung (.ad-dialog), hỗ trợ chọn/nhập lý do khóa tài khoản */
    var LOCK_REASONS = [
        'Phát hiện dấu hiệu truy cập trái phép hoặc nghi ngờ bị hack',
        'Vi phạm quy định hoặc điều khoản sử dụng hệ thống',
        'Phát hiện hành vi spam hoặc lạm dụng tính năng',
        'Hoạt động bất thường cần xác minh lại danh tính chủ tài khoản',
        'Tạm khóa theo yêu cầu của chủ tài khoản'
    ];

    var dlg = null;
    var pendingForm = null;
    var pendingNeedsReason = false;

    function ensureDialog() {
        if (dlg) return dlg;
        dlg = document.createElement('dialog');
        dlg.className = 'ad-dialog';
        dlg.id = 'adConfirmDialog';
        dlg.innerHTML =
            '<form method="dialog" novalidate>' +
            '  <h2 data-dlg-title>Xác nhận</h2>' +
            '  <p data-dlg-text></p>' +
            '  <div class="ad-reason-box" data-dlg-reason-box hidden>' +
            '    <p class="ad-reason-label">Chọn lý do khóa (hệ thống sẽ lưu và gửi thông báo cho tài khoản) <span class="ad-req">*</span></p>' +
            '    <div class="ad-preset-grid" data-dlg-presets></div>' +
            '    <textarea class="ad-textarea" data-dlg-reason rows="3" maxlength="300" placeholder="Hoặc nhập lý do cụ thể nếu không nằm trong các lựa chọn trên..."></textarea>' +
            '    <p class="ad-dlg-err" data-dlg-err hidden>Vui lòng chọn hoặc nhập lý do khóa tài khoản.</p>' +
            '  </div>' +
            '  <div class="ad-dlg-actions">' +
            '    <button type="button" class="ad-btn" data-dlg-cancel>Hủy</button>' +
            '    <button type="submit" class="ad-btn ad-btn-primary" data-dlg-ok>Xác nhận</button>' +
            '  </div>' +
            '</form>';
        document.body.appendChild(dlg);

        var presetsWrap = $('[data-dlg-presets]', dlg);
        var reasonInput = $('[data-dlg-reason]', dlg);
        var errEl = $('[data-dlg-err]', dlg);

        LOCK_REASONS.forEach(function (txt) {
            var b = document.createElement('button');
            b.type = 'button';
            b.className = 'ad-preset-chip';
            b.textContent = txt;
            b.addEventListener('click', function () {
                $$('.ad-preset-chip', presetsWrap).forEach(function (x) { x.classList.remove('is-selected'); });
                b.classList.add('is-selected');
                reasonInput.value = txt;
                errEl.hidden = true;
            });
            presetsWrap.appendChild(b);
        });

        var otherBtn = document.createElement('button');
        otherBtn.type = 'button';
        otherBtn.className = 'ad-preset-chip';
        otherBtn.textContent = 'Lý do khác (tự nhập)';
        otherBtn.addEventListener('click', function () {
            $$('.ad-preset-chip', presetsWrap).forEach(function (x) { x.classList.remove('is-selected'); });
            otherBtn.classList.add('is-selected');
            reasonInput.value = '';
            reasonInput.focus();
        });
        presetsWrap.appendChild(otherBtn);

        reasonInput.addEventListener('input', function () {
            errEl.hidden = true;
            var cur = reasonInput.value.trim();
            $$('.ad-preset-chip', presetsWrap).forEach(function (x) {
                x.classList.toggle('is-selected', x !== otherBtn && x.textContent === cur);
            });
        });

        $('[data-dlg-cancel]', dlg).addEventListener('click', function () {
            pendingForm = null;
            dlg.close();
        });

        $('form', dlg).addEventListener('submit', function (e) {
            e.preventDefault();
            if (!pendingForm) { dlg.close(); return; }
            if (pendingNeedsReason) {
                var val = reasonInput.value.trim();
                if (!val) {
                    errEl.hidden = false;
                    errEl.style.display = '';
                    reasonInput.focus();
                    return;
                }
                var hidden = $('input[name="reason"]', pendingForm);
                if (hidden) hidden.value = val;
            }
            var targetForm = pendingForm;
            pendingForm = null;
            dlg.close();
            targetForm.dataset.confirmed = '1';
            targetForm.submit();
        });

        return dlg;
    }

    function openConfirm(opts, form) {
        var dEl = ensureDialog();
        pendingForm = form;
        pendingNeedsReason = opts.reasonRequired === true;

        $('[data-dlg-title]', dEl).textContent = opts.title || 'Xác nhận thao tác';
        $('[data-dlg-text]', dEl).textContent = opts.text || '';

        var okBtn = $('[data-dlg-ok]', dEl);
        okBtn.textContent = opts.label || 'Xác nhận';
        okBtn.className = 'ad-btn ' + (opts.tone === 'danger' ? 'ad-btn-danger' : 'ad-btn-primary');

        var reasonBox = $('[data-dlg-reason-box]', dEl);
        var reasonInput = $('[data-dlg-reason]', dEl);
        var errEl = $('[data-dlg-err]', dEl);
        reasonBox.hidden = !pendingNeedsReason;
        reasonBox.style.display = pendingNeedsReason ? '' : 'none';
        errEl.hidden = true;
        errEl.style.display = 'none';
        if (pendingNeedsReason) {
            reasonInput.value = '';
            $$('.ad-preset-chip', dEl).forEach(function (x) { x.classList.remove('is-selected'); });
        }

        if (typeof dEl.showModal === 'function') dEl.showModal();
        else if (window.confirm((opts.title ? opts.title + '\n' : '') + (opts.text || ''))) {
            if (pendingNeedsReason) {
                var typed = window.prompt('Nhập lý do khóa tài khoản:', LOCK_REASONS[0]);
                if (!typed || !typed.trim()) return;
                var hidden = $('input[name="reason"]', form);
                if (hidden) hidden.value = typed.trim();
            }
            form.dataset.confirmed = '1';
            form.submit();
        }
    }

    document.addEventListener('click', function (e) {
        var btn = e.target && e.target.closest ? e.target.closest('button[data-confirm]') : null;
        if (!btn) return;
        var form = btn.closest('form');
        if (!form || form.dataset.confirmed === '1') return;
        e.preventDefault();
        openConfirm({
            title: btn.getAttribute('data-title'),
            text: btn.getAttribute('data-text'),
            label: btn.getAttribute('data-label'),
            tone: btn.getAttribute('data-tone'),
            reasonRequired: btn.getAttribute('data-reason') === 'required'
        }, form);
    });

    $$('form[data-confirm]').forEach(function (form) {
        form.addEventListener('submit', function (e) {
            if (form.dataset.confirmed === '1') return;
            e.preventDefault();
            openConfirm({
                title: 'Xác nhận thay đổi',
                text: form.getAttribute('data-confirm'),
                label: 'Xác nhận',
                tone: 'danger',
                reasonRequired: false
            }, form);
        });
    });

    /* Mẫu thông báo hệ thống nhanh ở trang Chi tiết người dùng */
    document.addEventListener('click', function (e) {
        var chip = e.target && e.target.closest ? e.target.closest('[data-notify-preset]') : null;
        if (!chip) return;
        var titleEl = $('#nTitle');
        var msgEl = $('#nMsg');
        if (!titleEl || !msgEl) return;
        titleEl.value = chip.getAttribute('data-ntitle') || '';
        msgEl.value = chip.getAttribute('data-nmsg') || '';
        var wrap = chip.closest('.ad-preset-grid');
        if (wrap) $$('[data-notify-preset]', wrap).forEach(function (c) { c.classList.remove('is-selected'); });
        chip.classList.add('is-selected');
        msgEl.focus();
    });

    /* Chọn nhanh thời gian bảo trì ở Admin/Settings */
    function toLocalInput(d) {
        var pad = function (n) { return n < 10 ? '0' + n : '' + n; };
        return d.getFullYear() + '-' + pad(d.getMonth() + 1) + '-' + pad(d.getDate()) +
            'T' + pad(d.getHours()) + ':' + pad(d.getMinutes());
    }

    document.addEventListener('click', function (e) {
        var chip = e.target && e.target.closest ? e.target.closest('[data-maint-preset]') : null;
        if (!chip) return;
        var fromEl = $('#stFrom');
        var toEl = $('#stTo');
        if (!fromEl || !toEl) return;
        var mins = parseInt(chip.getAttribute('data-maint-preset') || '0', 10);
        if (mins <= 0) {
            fromEl.value = '';
            toEl.value = '';
        } else {
            var now = new Date();
            var end = new Date(now.getTime() + mins * 60000);
            fromEl.value = toLocalInput(now);
            toEl.value = toLocalInput(end);
        }
        var wrap = chip.closest('.ad-preset-grid');
        if (wrap) $$('[data-maint-preset]', wrap).forEach(function (c) { c.classList.remove('is-selected'); });
        chip.classList.add('is-selected');
    });

    /* Mẫu phản hồi nhanh ở trang Chi tiết góp ý / báo lỗi */
    document.addEventListener('click', function (e) {
        var chip = e.target && e.target.closest ? e.target.closest('[data-reply-preset]') : null;
        if (!chip) return;
        var replyEl = $('#replyText');
        if (!replyEl) return;
        replyEl.value = chip.getAttribute('data-reply-preset') || '';
        var box = chip.closest('.ad-preset-box') || chip.closest('.ad-preset-grid');
        if (box) $$('[data-reply-preset]', box).forEach(function (c) { c.classList.remove('is-selected'); });
        chip.classList.add('is-selected');
        replyEl.focus();
    });

    /* Bảng danh sách admin: nhấp vào dòng để mở trang chi tiết */
    document.addEventListener('click', function (e) {
        var row = e.target && e.target.closest ? e.target.closest('tr[data-href]') : null;
        if (!row) return;
        if (e.target.closest('a, button, form, input, select, textarea, label')) return;
        var href = row.getAttribute('data-href');
        if (href) window.location.href = href;
    });
})();
