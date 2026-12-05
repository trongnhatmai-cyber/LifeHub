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

    /* Form xử lý phản hồi: khóa nút sau khi gửi để tránh bấm trùng (setTimeout để giá trị nút bấm vẫn được gửi đi) */
    $$('form[data-once]').forEach(function (form) {
        form.addEventListener('submit', function () {
            setTimeout(function () {
                $$('button[type="submit"]', form).forEach(function (b) { b.disabled = true; });
            }, 0);
        });
    });

    /* Thao tác nhạy cảm (cấp / gỡ quyền): hỏi xác nhận trước khi gửi */
    $$('form[data-confirm]').forEach(function (form) {
        form.addEventListener('submit', function (e) {
            if (!window.confirm(form.getAttribute('data-confirm'))) e.preventDefault();
        });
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
