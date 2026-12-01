/* LIFEHUB – Admin: menu bên (mobile) và nút chuyển khoảng thời gian / kiểu biểu đồ.
   Dữ liệu luôn do server render sẵn; JS chỉ ẩn/hiện, nên không phát sinh số liệu nào ở phía trình duyệt. */
(function () {
    var d = document;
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

    /* Hộp thoại xác nhận: nút [data-confirm] mở hộp thoại trước khi gửi form.
       Nút vẫn là nút submit thật nên khi tắt JS, form gửi thẳng và server tự kiểm tra (ví dụ yêu cầu lý do). */
    var dlg = d.getElementById('adDialog');
    if (dlg && typeof dlg.showModal === 'function') {
        var tEl = d.getElementById('adDlgTitle'), xEl = d.getElementById('adDlgText');
        var rWrap = d.getElementById('adDlgReasonWrap'), rIn = d.getElementById('adDlgReason'), rErr = d.getElementById('adDlgErr');
        var okBtn = d.getElementById('adDlgOk');
        var pending = null, needReason = false;

        d.addEventListener('click', function (e) {
            var btn = e.target.closest('[data-confirm]');
            if (!btn || !btn.form) return;
            e.preventDefault();
            pending = btn;
            needReason = btn.getAttribute('data-reason') === 'required';
            tEl.textContent = btn.getAttribute('data-title') || 'Xác nhận thao tác?';
            xEl.textContent = btn.getAttribute('data-text') || '';
            okBtn.textContent = btn.getAttribute('data-label') || 'Xác nhận';
            okBtn.classList.toggle('ad-btn-danger', btn.getAttribute('data-tone') === 'danger');
            okBtn.classList.toggle('ad-btn-primary', btn.getAttribute('data-tone') !== 'danger');
            rWrap.hidden = !needReason;
            rErr.hidden = true;
            rIn.value = '';
            dlg.showModal();
            if (needReason) rIn.focus(); else okBtn.focus();
        });

        okBtn.addEventListener('click', function (e) {
            if (needReason && !rIn.value.trim()) {
                e.preventDefault();
                rErr.hidden = false;
                rIn.focus();
            }
        });

        dlg.addEventListener('close', function () {
            if (dlg.returnValue === 'ok' && pending && pending.form) {
                var form = pending.form;
                var hidden = form.querySelector('input[name="reason"]');
                if (hidden) hidden.value = rIn.value.trim();
                pending = null;
                form.submit();
            } else {
                pending = null;
            }
            dlg.returnValue = '';
        });

        /* bấm ra ngoài hộp thoại để hủy */
        dlg.addEventListener('click', function (e) { if (e.target === dlg) dlg.close('cancel'); });
    }
})();
