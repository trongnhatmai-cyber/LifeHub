/* ============================================================================
   LIFEHUB — ENGINE HƯỚNG DẪN TƯƠNG TÁC ĐA TRANG (SPOTLIGHT ONBOARDING TOUR)
   Chức năng chính:
   1. Đọc cấu hình từ #lhTourConfig (User 13 phần hoặc Admin 7 phần) + tiến độ DB.
   2. Hỗ trợ Tour NHẢY QUA NHIỀU TRANG / NHIỀU VIEW CON liên tục:
      - Mỗi bước (step) có thể khai báo thuộc 1 URL riêng.
      - Khi bấm "Tiếp theo" / "Quay lại", nếu bước đích thuộc trang khác, engine lưu
        { partId, stepIndex, dynamicUrls } vào sessionStorage và tự điều hướng tới URL đó,
        sau đó trang mới vừa tải xong sẽ tự bật tiếp Spotlight đúng bước & % tiến độ.
      - Hỗ trợ bắt URL chi tiết động đầu tiên trên trang danh sách (VD: chi tiết dự án,
        chi tiết user, chi tiết phản hồi) và tự bỏ qua nếu danh sách đang trống.
   3. Lần đầu đăng nhập: hiện hộp thoại chào ngắn (Bắt đầu / Bỏ qua).
   4. Khi hoàn thành Phần 1 (Tổng quan): hỏi có muốn mở Trung tâm hướng dẫn để xem
      chi tiết 12 phần còn lại (User) hoặc 6 phần còn lại (Admin) không.
   ============================================================================ */
(function () {
    var d = document;
    var w = window;

    // Đọc cấu hình gắn trên layout (_Layout.cshtml hoặc _AdminLayout.cshtml)
    var cfgEl = d.getElementById('lhTourConfig');
    if (!cfgEl) return;

    var scope = (cfgEl.getAttribute('data-tour-scope') || 'user').toLowerCase(); // 'user' | 'admin'
    var startPath = cfgEl.getAttribute('data-tour-home') || (scope === 'admin' ? '/Admin' : '/Dashboard');
    var saveUrl = cfgEl.getAttribute('data-tour-save-url') || '/Onboarding/Save';
    var resetUrl = cfgEl.getAttribute('data-tour-reset-url') || '/Onboarding/Reset';
    var allowAutoPrompt = cfgEl.getAttribute('data-tour-autoprompt') === 'true';

    // Danh sách phần được phép xem (Admin cấp dưới chỉ xem phần có quyền)
    var allowedRaw = (cfgEl.getAttribute('data-tour-allowed') || '').trim();
    var allowedSet = allowedRaw ? allowedRaw.split(',').filter(Boolean) : null;

    // Trạng thái đã xem từ Server DB
    var dbPrompted = cfgEl.getAttribute('data-tour-prompted') === 'true';
    var dbCompleted = (cfgEl.getAttribute('data-tour-completed') || '')
        .split(',')
        .map(function (s) { return s.trim().toLowerCase(); })
        .filter(Boolean);

    // Khóa lưu trạng thái & phiên Tour đa trang đang chạy
    var lsKey = 'lifehub_tour_' + scope;
    var sessionActiveKey = 'lh_active_tour_' + scope;
    var sessionPendingKey = 'lh_pending_tour_' + scope;

    function loadState() {
        var set = {};
        dbCompleted.forEach(function (id) { set[id] = true; });
        var prompted = dbPrompted;
        try {
            var raw = w.localStorage.getItem(lsKey);
            if (raw) {
                var parsed = JSON.parse(raw);
                if (parsed && parsed.prompted) prompted = true;
                if (parsed && Array.isArray(parsed.completed)) {
                    parsed.completed.forEach(function (id) { set[String(id).toLowerCase()] = true; });
                }
            }
        } catch (e) { /* Bỏ qua nếu trình duyệt chặn localStorage */ }
        return { prompted: prompted, completedSet: set };
    }

    function persistLocal(prompted, completedSet) {
        try {
            w.localStorage.setItem(lsKey, JSON.stringify({
                prompted: !!prompted,
                completed: Object.keys(completedSet || {})
            }));
        } catch (e) { }
    }

    var state = loadState();
    persistLocal(state.prompted, state.completedSet);

    function saveActiveSession(partId, stepIndex, dynamicUrls) {
        try {
            w.sessionStorage.setItem(sessionActiveKey, JSON.stringify({
                partId: partId,
                stepIndex: stepIndex,
                dynamicUrls: dynamicUrls || {}
            }));
        } catch (e) { }
    }

    function readActiveSession() {
        try {
            var raw = w.sessionStorage.getItem(sessionActiveKey);
            return raw ? JSON.parse(raw) : null;
        } catch (e) { return null; }
    }

    function clearActiveSession() {
        try { w.sessionStorage.removeItem(sessionActiveKey); } catch (e) { }
    }

    // Lấy AntiForgeryToken có sẵn trong trang
    function getCsrfToken() {
        var inp = d.querySelector('#lhTokenForm input[name="__RequestVerificationToken"], #adTourTokenForm input[name="__RequestVerificationToken"], input[name="__RequestVerificationToken"]');
        return inp ? inp.value : '';
    }

    // Gọi API lưu tiến độ về SQL Server (bảng user_settings)
    function postJson(url, payload) {
        var headers = { 'Content-Type': 'application/json' };
        var token = getCsrfToken();
        if (token) headers['RequestVerificationToken'] = token;

        return fetch(url, {
            method: 'POST',
            headers: headers,
            credentials: 'same-origin',
            body: JSON.stringify(payload)
        })
            .then(function (r) { return r.ok ? r.json() : null; })
            .catch(function () { return null; });
    }

    function markState(partId, markPrompted) {
        if (markPrompted) state.prompted = true;
        if (partId) state.completedSet[partId.toLowerCase()] = true;
        persistLocal(state.prompted, state.completedSet);

        postJson(saveUrl, {
            scope: scope,
            partId: partId || null,
            markPrompted: !!markPrompted
        }).then(function (res) {
            if (res && res.ok) {
                state.prompted = !!res.prompted;
                state.completedSet = {};
                (res.completedParts || []).forEach(function (id) {
                    state.completedSet[String(id).toLowerCase()] = true;
                });
                persistLocal(state.prompted, state.completedSet);
                syncHelpProgressBadges();
            }
        });
        syncHelpProgressBadges();
    }

    function resetProgress() {
        state.completedSet = {};
        state.prompted = true;
        persistLocal(state.prompted, state.completedSet);
        clearActiveSession();
        syncHelpProgressBadges();
        return postJson(resetUrl, { scope: scope, keepPrompted: true });
    }

    // Lấy bộ định nghĩa Tour từ onboarding-tours-data.js
    function getCatalog() {
        var all = (w.LifeHubTourData && w.LifeHubTourData[scope]) || [];
        if (!allowedSet) return all;
        return all.filter(function (part) { return allowedSet.indexOf(part.id) !== -1; });
    }

    function findPart(partId) {
        var list = getCatalog();
        for (var i = 0; i < list.length; i++) {
            if (list[i].id === partId) return list[i];
        }
        return null;
    }

    // Lọc các bước mà tài khoản hiện tại có quyền xem (ví dụ Admin cấp dưới không vào trang không có quyền)
    function getEffectiveSteps(part) {
        if (!part || !part.steps) return [];
        if (!allowedSet) return part.steps;
        return part.steps.filter(function (st) {
            return !st.permissionPart || allowedSet.indexOf(st.permissionPart) !== -1;
        });
    }

    // Chuẩn hóa đường dẫn để so sánh URL hiện tại và URL của bước
    function normalizePath(url) {
        if (!url) return '/';
        try {
            var u = new URL(url, w.location.origin);
            return (u.pathname || '/').toLowerCase().replace(/\/+$/, '') || '/';
        } catch (e) {
            return String(url).split('?')[0].split('#')[0].toLowerCase().replace(/\/+$/, '') || '/';
        }
    }

    function resolveStepUrl(part, step, dynamicUrls) {
        if (step && step.dynamicKey && dynamicUrls && dynamicUrls[step.dynamicKey]) {
            return dynamicUrls[step.dynamicKey];
        }
        if (step && step.fallbackUrl) {
            return step.fallbackUrl;
        }
        return (step && step.url) || part.url || startPath;
    }

    // Tìm phần hướng dẫn chi tiết tương ứng với URL hiện tại (dùng cho nút "?" tại chỗ & gợi ý Hub)
    function findPartForCurrentPath() {
        var path = normalizePath(w.location.pathname);
        var list = getCatalog();
        var best = null;
        var bestLen = -1;

        for (var i = 0; i < list.length; i++) {
            var part = list[i];
            var candidateUrls = [part.url];
            if (part.id !== 'overview' && part.id !== 'admin_overview' && part.steps) {
                part.steps.forEach(function (st) {
                    if (st.url) candidateUrls.push(st.url);
                });
            }
            for (var j = 0; j < candidateUrls.length; j++) {
                var pUrl = normalizePath(candidateUrls[j]);
                if (path === pUrl || (pUrl !== '/' && path.indexOf(pUrl + '/') === 0)) {
                    // Ưu tiên phần chi tiết hơn phần overview nếu cùng khớp URL
                    var score = pUrl.length + (part.id === 'overview' || part.id === 'admin_overview' ? 0 : 100);
                    if (score > bestLen) {
                        bestLen = score;
                        best = part;
                    }
                }
            }
        }
        return best;
    }

    // Cập nhật huy hiệu Đã xem / Chưa xem trên trang Cài đặt → Trợ giúp & Hỗ trợ
    function syncHelpProgressBadges() {
        var countEl = d.getElementById('helpTourDoneCount');
        var cards = d.querySelectorAll('[data-help-tour-part]');
        if (!countEl && cards.length === 0) return;

        var catalog = getCatalog();
        var doneCount = 0;
        catalog.forEach(function (p) { if (state.completedSet[p.id]) doneCount++; });
        if (countEl) countEl.textContent = String(doneCount);

        cards.forEach(function (card) {
            var pid = (card.getAttribute('data-help-tour-part') || '').toLowerCase();
            var pill = card.querySelector('[data-help-tour-status]');
            var isDone = !!state.completedSet[pid];
            if (pill) {
                pill.textContent = isDone ? 'Đã xem' : 'Chưa xem';
                pill.classList.toggle('is-done', isDone);
            }
        });
    }

    // ========================================================================
    // KHÓA CUỘN TRANG & SPOTLIGHT PLAYER (KHÔNG NHẢY LÊN XUỐNG KHI ĐANG HƯỚNG DẪN)
    // ========================================================================
    var activeTour = null; // { part, steps, index, dynamicUrls, blocker, spot, pop }
    var RING_R = 17;
    var RING_C = 2 * Math.PI * RING_R;

    function preventWheelOrTouchScroll(e) {
        if (!activeTour) return;
        e.preventDefault();
    }

    function lockPageScroll() {
        d.documentElement.classList.add('lh-tour-locked');
        d.body.classList.add('lh-tour-locked');
        w.addEventListener('wheel', preventWheelOrTouchScroll, { passive: false });
        w.addEventListener('touchmove', preventWheelOrTouchScroll, { passive: false });
    }

    function unlockPageScroll() {
        d.documentElement.classList.remove('lh-tour-locked');
        d.body.classList.remove('lh-tour-locked');
        w.removeEventListener('wheel', preventWheelOrTouchScroll, { passive: false });
        w.removeEventListener('touchmove', preventWheelOrTouchScroll, { passive: false });
    }

    function resolveTarget(step) {
        if (!step || !step.selector) return null;
        var sels = Array.isArray(step.selector) ? step.selector : [step.selector];
        for (var i = 0; i < sels.length; i++) {
            var el = d.querySelector(sels[i]);
            if (el) {
                var rect = el.getBoundingClientRect();
                if (rect.width > 0 || rect.height > 0) return el;
            }
        }
        return null;
    }

    // Nhảy TỨC THÌ (behavior: 'auto') tới đúng vị trí phần tử trước khi đặt Spotlight,
    // tránh hiện tượng đứng ở đầu trang rồi khung bị trượt/nhảy xuống theo sau.
    function snapToTargetInstant(el) {
        if (!el) return;
        var details = el.closest ? el.closest('details.menu-group') : null;
        if (details && !details.open) details.open = true;

        try {
            el.scrollIntoView({ behavior: 'auto', block: 'center', inline: 'nearest' });
        } catch (e) {
            el.scrollIntoView(true);
        }
    }

    // Nếu bước hiện tại đứng trên trang danh sách và có cấu hình bắt link phần tử đầu tiên (chi tiết),
    // lưu link đó vào dynamicUrls để các bước sau có thể nhảy vào trang chi tiết thật.
    function captureDynamicUrlFromPage(step, dynamicUrls) {
        if (!step || !step.captureDynamic) return;
        var spec = step.captureDynamic;
        var el = d.querySelector(spec.selector);
        if (!el) return;
        var raw = spec.attr ? el.getAttribute(spec.attr) : el.getAttribute('href');
        if (raw && raw !== '#') {
            dynamicUrls[spec.key] = raw;
        }
    }

    function positionSpotlightAndPopover() {
        if (!activeTour) return;
        var step = activeTour.steps[activeTour.index];
        var spot = activeTour.spot;
        var pop = activeTour.pop;
        var target = resolveTarget(step);

        var vw = w.innerWidth;
        var vh = w.innerHeight;
        var pad = 6;

        if (!target) {
            spot.classList.add('is-center');
            spot.style.top = Math.round(vh / 2) + 'px';
            spot.style.left = Math.round(vw / 2) + 'px';

            var pwC = pop.offsetWidth || 360;
            var phC = pop.offsetHeight || 200;
            pop.style.top = Math.max(12, Math.round((vh - phC) / 2)) + 'px';
            pop.style.left = Math.max(12, Math.round((vw - pwC) / 2)) + 'px';
            return;
        }

        spot.classList.remove('is-center');
        var r = target.getBoundingClientRect();
        var sTop = Math.max(4, r.top - pad);
        var sLeft = Math.max(4, r.left - pad);
        var sWidth = Math.min(vw - sLeft - 4, r.width + pad * 2);
        var sHeight = Math.min(vh - sTop - 4, r.height + pad * 2);

        spot.style.top = Math.round(sTop) + 'px';
        spot.style.left = Math.round(sLeft) + 'px';
        spot.style.width = Math.max(24, Math.round(sWidth)) + 'px';
        spot.style.height = Math.max(24, Math.round(sHeight)) + 'px';

        var pw = pop.offsetWidth || 360;
        var ph = pop.offsetHeight || 210;
        var gap = 14;
        var pTop, pLeft;

        if (sTop + sHeight + gap + ph <= vh - 12) {
            pTop = sTop + sHeight + gap;
            pLeft = sLeft;
        } else if (sTop - gap - ph >= 12) {
            pTop = sTop - gap - ph;
            pLeft = sLeft;
        } else if (sLeft + sWidth + gap + pw <= vw - 12) {
            pLeft = sLeft + sWidth + gap;
            pTop = Math.min(vh - ph - 12, Math.max(12, sTop));
        } else if (sLeft - gap - pw >= 12) {
            pLeft = sLeft - gap - pw;
            pTop = Math.min(vh - ph - 12, Math.max(12, sTop));
        } else {
            pTop = Math.max(12, Math.round((vh - ph) / 2));
            pLeft = Math.max(12, Math.round((vw - pw) / 2));
        }

        pLeft = Math.min(Math.max(12, pLeft), Math.max(12, vw - pw - 12));
        pTop = Math.min(Math.max(12, pTop), Math.max(12, vh - ph - 12));

        pop.style.top = Math.round(pTop) + 'px';
        pop.style.left = Math.round(pLeft) + 'px';
    }

    function destroyActiveTour() {
        if (!activeTour) return;
        unlockPageScroll();
        w.removeEventListener('resize', positionSpotlightAndPopover);
        d.removeEventListener('keydown', onTourKeydown);
        if (activeTour.blocker.parentNode) activeTour.blocker.parentNode.removeChild(activeTour.blocker);
        if (activeTour.spot.parentNode) activeTour.spot.parentNode.removeChild(activeTour.spot);
        if (activeTour.pop.parentNode) activeTour.pop.parentNode.removeChild(activeTour.pop);
        activeTour = null;
    }

    function renderTourStep(isInitialMount) {
        if (!activeTour) return;
        var part = activeTour.part;
        var steps = activeTour.steps;
        var idx = activeTour.index;
        var step = steps[idx];

        captureDynamicUrlFromPage(step, activeTour.dynamicUrls);
        saveActiveSession(part.id, idx, activeTour.dynamicUrls);

        if (typeof step.beforeEnter === 'function') {
            try { step.beforeEnter(); } catch (e) { }
        }

        // Mở khóa cuộn trong khoảnh khắc ngắn để nhảy thẳng tới đúng vị trí phần tử,
        // sau đó khóa cuộn lại ngay rồi mới đo tọa độ và hiện Spotlight (không nhảy 2 nhịp).
        var target = resolveTarget(step);
        if (target) {
            d.documentElement.classList.remove('lh-tour-locked');
            d.body.classList.remove('lh-tour-locked');
            snapToTargetInstant(target);
        }
        lockPageScroll();

        // Tính tổng số bước thực sự đi qua (bỏ qua các bước requiresDynamicUrl chưa có dữ liệu)
        var reachable = getReachableIndices(steps, activeTour.dynamicUrls);
        var posInReachable = reachable.indexOf(idx);
        if (posInReachable === -1) posInReachable = idx;
        var total = reachable.length > 0 ? reachable.length : steps.length;
        var currentNum = reachable.length > 0 ? (posInReachable + 1) : (idx + 1);
        var pct = Math.round((currentNum / total) * 100);
        var offset = RING_C * (1 - currentNum / total);

        var pop = activeTour.pop;
        var spot = activeTour.spot;
        pop.querySelector('[data-tour-part]').textContent = part.badge + ' · Bước ' + currentNum + '/' + total;
        pop.querySelector('[data-tour-title]').textContent = step.title;
        pop.querySelector('[data-tour-desc]').textContent = step.desc;
        pop.querySelector('[data-tour-pct]').textContent = pct + '%';

        var ringFg = pop.querySelector('.lh-tour-ring-fg');
        ringFg.style.strokeDasharray = RING_C.toFixed(2);
        ringFg.style.strokeDashoffset = offset.toFixed(2);

        var prevBtn = pop.querySelector('[data-tour-prev]');
        var nextBtn = pop.querySelector('[data-tour-next]');
        prevBtn.disabled = posInReachable <= 0;
        nextBtn.textContent = currentNum >= total ? 'Hoàn tất' : 'Tiếp theo';

        // Tắt transition lúc mới mount (hoặc vừa nhảy từ trang khác) để không trượt từ (0,0)
        if (isInitialMount) {
            spot.classList.remove('is-anim');
            pop.classList.remove('is-anim');
        } else {
            spot.classList.add('is-anim');
            pop.classList.add('is-anim');
        }

        positionSpotlightAndPopover();
        spot.style.opacity = '1';
        pop.style.opacity = '1';
    }

    function isStepReachable(step, dynamicUrls) {
        return !step.requiresDynamicUrl || !!(dynamicUrls && dynamicUrls[step.requiresDynamicUrl]);
    }

    function getReachableIndices(steps, dynamicUrls) {
        var arr = [];
        for (var i = 0; i < steps.length; i++) {
            if (isStepReachable(steps[i], dynamicUrls)) arr.push(i);
        }
        return arr;
    }

    // Tìm bước kế tiếp/trước đó hợp lệ (tự bỏ qua bước requiresDynamicUrl nếu không có dữ liệu chi tiết)
    function findReachableIndex(steps, fromIdx, delta, dynamicUrls) {
        var i = fromIdx + delta;
        while (i >= 0 && i < steps.length) {
            if (isStepReachable(steps[i], dynamicUrls)) {
                return i;
            }
            i += delta;
        }
        return -1;
    }

    // Chuyển tới bước tiếp theo hoặc quay lại (có thể trượt tại chỗ hoặc tự nhảy sang URL khác)
    function moveToStep(targetIdx) {
        if (!activeTour) return;
        var part = activeTour.part;
        var steps = activeTour.steps;
        var nextStep = steps[targetIdx];
        var curPath = normalizePath(w.location.pathname);
        var nextUrl = resolveStepUrl(part, nextStep, activeTour.dynamicUrls);
        var nextPath = normalizePath(nextUrl);

        if (curPath === nextPath) {
            activeTour.index = targetIdx;
            renderTourStep(false);
            return;
        }

        // Khác trang -> lưu trạng thái vào sessionStorage rồi chuyển trang mượt mà
        saveActiveSession(part.id, targetIdx, activeTour.dynamicUrls);
        destroyActiveTour();
        w.location.href = nextUrl;
    }

    function goPrevStep() {
        if (!activeTour) return;
        var prevIdx = findReachableIndex(activeTour.steps, activeTour.index, -1, activeTour.dynamicUrls);
        if (prevIdx !== -1) moveToStep(prevIdx);
    }

    function goNextStep() {
        if (!activeTour) return;
        var nextIdx = findReachableIndex(activeTour.steps, activeTour.index, 1, activeTour.dynamicUrls);
        if (nextIdx !== -1) {
            moveToStep(nextIdx);
            return;
        }

        // Đã hoàn thành toàn bộ bước của phần hiện tại
        var finishedId = activeTour.part.id;
        clearActiveSession();
        destroyActiveTour();
        markState(finishedId, true);

        // Sau khi xem xong Phần 1 (Tổng quan sơ lược), hỏi người dùng có muốn xem chi tiết từng phân hệ không
        if (finishedId === 'overview' || finishedId === 'admin_overview') {
            openAfterOverviewModal();
        }
    }

    function onTourKeydown(e) {
        if (!activeTour) return;
        if (e.key === 'Escape') {
            e.preventDefault();
            clearActiveSession();
            destroyActiveTour();
        } else if (e.key === 'ArrowRight' || e.key === 'Enter') {
            e.preventDefault();
            goNextStep();
        } else if (e.key === 'ArrowLeft' && activeTour.index > 0) {
            e.preventDefault();
            goPrevStep();
        } else if (e.key === ' ' || e.key === 'PageUp' || e.key === 'PageDown' || e.key === 'Home' || e.key === 'End' || e.key === 'ArrowUp' || e.key === 'ArrowDown') {
            // Chặn các phím cuộn trang khi đang hướng dẫn
            e.preventDefault();
        }
    }

    function mountAndStartStep(part, stepIndex, dynamicUrls) {
        var steps = getEffectiveSteps(part);
        if (!steps || steps.length === 0) return;

        var safeIdx = Math.min(Math.max(stepIndex || 0, 0), steps.length - 1);
        closeAllModals();
        destroyActiveTour();

        var blocker = d.createElement('div');
        blocker.className = 'lh-tour-blocker';

        var spot = d.createElement('div');
        spot.className = 'lh-tour-spot';
        spot.style.opacity = '0';

        var pop = d.createElement('div');
        pop.className = 'lh-tour-pop';
        pop.style.opacity = '0';
        pop.setAttribute('role', 'dialog');
        pop.setAttribute('aria-modal', 'true');
        pop.innerHTML =
            '<div class="lh-tour-pop-head">' +
            '  <div class="lh-tour-pop-meta">' +
            '    <span class="lh-tour-part-tag" data-tour-part></span>' +
            '    <h3 class="lh-tour-pop-title" data-tour-title></h3>' +
            '  </div>' +
            '  <button type="button" class="lh-tour-skip" data-tour-skip aria-label="Bỏ qua hướng dẫn" title="Bỏ qua">&times;</button>' +
            '</div>' +
            '<p class="lh-tour-pop-desc" data-tour-desc></p>' +
            '<div class="lh-tour-pop-foot">' +
            '  <div class="lh-tour-ring" aria-hidden="true">' +
            '    <svg viewBox="0 0 44 44">' +
            '      <circle class="lh-tour-ring-bg" cx="22" cy="22" r="' + RING_R + '"></circle>' +
            '      <circle class="lh-tour-ring-fg" cx="22" cy="22" r="' + RING_R + '"></circle>' +
            '    </svg>' +
            '    <span class="lh-tour-ring-pct" data-tour-pct>0%</span>' +
            '  </div>' +
            '  <div class="lh-tour-actions">' +
            '    <button type="button" class="lh-tour-btn lh-tour-btn-prev" data-tour-prev>Quay lại</button>' +
            '    <button type="button" class="lh-tour-btn lh-tour-btn-next" data-tour-next>Tiếp theo</button>' +
            '  </div>' +
            '</div>';

        d.body.appendChild(blocker);
        d.body.appendChild(spot);
        d.body.appendChild(pop);

        pop.querySelector('[data-tour-skip]').addEventListener('click', function () {
            markState(null, true);
            clearActiveSession();
            destroyActiveTour();
        });
        pop.querySelector('[data-tour-prev]').addEventListener('click', goPrevStep);
        pop.querySelector('[data-tour-next]').addEventListener('click', goNextStep);

        w.addEventListener('resize', positionSpotlightAndPopover);
        d.addEventListener('keydown', onTourKeydown);

        activeTour = {
            part: part,
            steps: steps,
            index: safeIdx,
            dynamicUrls: dynamicUrls || {},
            blocker: blocker,
            spot: spot,
            pop: pop
        };
        renderTourStep(true);
    }

    // Bắt đầu chạy 1 phần hướng dẫn từ Bước 1 (nếu đang ở đúng URL bước 1 thì chạy luôn, ngược lại chuyển trang)
    function launchPart(partId) {
        var part = findPart(partId);
        if (!part) return;
        var steps = getEffectiveSteps(part);
        if (steps.length === 0) return;

        var firstUrl = resolveStepUrl(part, steps[0], {});
        var curPath = normalizePath(w.location.pathname);
        var firstPath = normalizePath(firstUrl);

        if (curPath === firstPath) {
            mountAndStartStep(part, 0, {});
            return;
        }

        saveActiveSession(partId, 0, {});
        w.location.href = firstUrl;
    }

    // ========================================================================
    // MODALS: Chào mừng lần đầu · Hỏi chuyển sang phân hệ chi tiết · Tour Hub
    // ========================================================================
    var modalBg = null;

    function ensureModalBg() {
        if (modalBg) return modalBg;
        modalBg = d.createElement('div');
        modalBg.className = 'lh-tour-modal-bg';
        modalBg.hidden = true;
        modalBg.addEventListener('click', function (e) {
            if (e.target === modalBg) closeAllModals();
        });
        d.body.appendChild(modalBg);
        return modalBg;
    }

    function closeAllModals() {
        if (modalBg) modalBg.hidden = true;
    }

    // 1. Hộp thoại chào lần đầu đăng nhập
    function openWelcomeModal() {
        var bg = ensureModalBg();
        var isAdm = scope === 'admin';
        var firstPartId = isAdm ? 'admin_overview' : 'overview';
        var title = isAdm ? 'Chào mừng đến với Khu Quản trị LifeHub!' : 'Chào mừng bạn đến với LifeHub!';
        var desc = isAdm
            ? 'Dành khoảng 2 phút dạo nhanh qua Dashboard Admin và từng trang Quản lý / Giám sát / Cấu hình nhé? Bạn luôn có thể xem lại bất cứ lúc nào ở nút Hướng dẫn trên thanh trên cùng.'
            : 'Dành khoảng 2 phút dạo một vòng qua Tổng quan và toàn bộ 12 phân hệ + Cài đặt của LifeHub nhé? Bạn luôn có thể xem lại bất cứ lúc nào ở nút ? hoặc mục Cài đặt → Trợ giúp.';

        bg.innerHTML =
            '<div class="lh-tour-modal" role="dialog" aria-modal="true" aria-labelledby="lhWelcomeTitle">' +
            '  <div class="lh-tour-modal-head">' +
            '    <div>' +
            '      <span class="lh-tour-modal-badge">Hướng dẫn lần đầu</span>' +
            '      <h2 id="lhWelcomeTitle">' + title + '</h2>' +
            '      <p class="lh-tour-modal-sub">' + desc + '</p>' +
            '    </div>' +
            '    <button type="button" class="lh-tour-modal-close" data-m-skip aria-label="Đóng">&times;</button>' +
            '  </div>' +
            '  <div class="lh-tour-modal-foot">' +
            '    <button type="button" class="lh-tbtn" data-m-skip>Bỏ qua (Để sau)</button>' +
            '    <button type="button" class="lh-tbtn is-primary" data-m-start>Bắt đầu hướng dẫn</button>' +
            '  </div>' +
            '</div>';
        bg.hidden = false;

        bg.querySelectorAll('[data-m-skip]').forEach(function (b) {
            b.addEventListener('click', function () {
                markState(null, true);
                closeAllModals();
            });
        });
        bg.querySelector('[data-m-start]').addEventListener('click', function () {
            markState(null, true);
            launchPart(firstPartId);
        });
    }

    // 2. Hộp thoại sau khi xem xong Phần 1 (Tổng quan sơ lược)
    function openAfterOverviewModal() {
        var bg = ensureModalBg();
        var isAdm = scope === 'admin';
        var detailCount = Math.max(0, getCatalog().length - 1);
        var title = isAdm ? 'Bạn đã dạo xong vòng Tổng quan Quản trị!' : 'Bạn đã dạo xong vòng Tổng quan LifeHub!';
        var desc = isAdm
            ? 'Bạn có muốn đi sâu vào hướng dẫn chi tiết từng trang trong ' + detailCount + ' phần Quản lý, Giám sát & Cấu hình còn lại không?'
            : 'Bạn có muốn tìm hiểu chi tiết từng view của 11 phân hệ chính & Cài đặt (' + detailCount + ' phần chi tiết còn lại) ngay bây giờ không?';

        bg.innerHTML =
            '<div class="lh-tour-modal" role="dialog" aria-modal="true" aria-labelledby="lhAfterTitle">' +
            '  <div class="lh-tour-modal-head">' +
            '    <div>' +
            '      <span class="lh-tour-modal-badge">Hoàn thành Phần 1</span>' +
            '      <h2 id="lhAfterTitle">' + title + '</h2>' +
            '      <p class="lh-tour-modal-sub">' + desc + '</p>' +
            '    </div>' +
            '    <button type="button" class="lh-tour-modal-close" data-m-close aria-label="Đóng">&times;</button>' +
            '  </div>' +
            '  <div class="lh-tour-modal-foot">' +
            '    <button type="button" class="lh-tbtn" data-m-close>Đóng, tự khám phá</button>' +
            '    <button type="button" class="lh-tbtn is-primary" data-m-hub>Chọn phân hệ xem chi tiết</button>' +
            '  </div>' +
            '</div>';
        bg.hidden = false;

        bg.querySelectorAll('[data-m-close]').forEach(function (b) {
            b.addEventListener('click', closeAllModals);
        });
        bg.querySelector('[data-m-hub]').addEventListener('click', openTourHubModal);
    }

    // 3. Trung tâm hướng dẫn (liệt kê đủ 13 phần User hoặc 7 phần Admin)
    function openTourHubModal() {
        var bg = ensureModalBg();
        var list = getCatalog();
        var doneCount = 0;
        list.forEach(function (p) { if (state.completedSet[p.id]) doneCount++; });
        var curPart = findPartForCurrentPath();
        var isAdm = scope === 'admin';

        var cardsHtml = list.map(function (p, idx) {
            var isDone = !!state.completedSet[p.id];
            var numStr = (idx + 1 < 10 ? '0' : '') + (idx + 1);
            var stepTotal = getEffectiveSteps(p).length;
            return (
                '<div class="lh-tour-card">' +
                '  <div class="lh-tour-card-top">' +
                '    <span class="lh-tour-card-num">' + numStr + '</span>' +
                '    <div class="lh-tour-card-title">' +
                '      <strong>' + p.title + '</strong>' +
                '      <small>' + p.summary + '</small>' +
                '    </div>' +
                '    <span class="lh-tour-done-pill ' + (isDone ? 'is-done' : '') + '">' + (isDone ? 'Đã xem' : 'Chưa xem') + '</span>' +
                '  </div>' +
                '  <div class="lh-tour-card-foot">' +
                '    <span class="lh-tour-card-steps">' + stepTotal + ' bước</span>' +
                '    <button type="button" class="lh-tbtn is-sm is-primary" data-hub-launch="' + p.id + '">Xem hướng dẫn &#9654;</button>' +
                '  </div>' +
                '</div>'
            );
        }).join('');

        var hereBanner = curPart
            ? '<div class="lh-tour-here">' +
              '  <div><strong>Đang đứng tại phân hệ: ' + curPart.title + '</strong><small>Bấm để chạy hướng dẫn chi tiết xuyên suốt các view của phân hệ này.</small></div>' +
              '  <button type="button" class="lh-tbtn is-sm is-primary" data-hub-here="' + curPart.id + '">Hướng dẫn phân hệ này</button>' +
              '</div>'
            : '';

        bg.innerHTML =
            '<div class="lh-tour-modal is-hub" role="dialog" aria-modal="true" aria-labelledby="lhHubTitle">' +
            '  <div class="lh-tour-modal-head">' +
            '    <div>' +
            '      <span class="lh-tour-modal-badge">' + (isAdm ? 'Trung tâm hướng dẫn Quản trị' : 'Trung tâm hướng dẫn LifeHub') + '</span>' +
            '      <h2 id="lhHubTitle">' + (isAdm ? 'Hướng dẫn Khu Quản trị (' + list.length + ' phần)' : 'Hướng dẫn sử dụng LifeHub (' + list.length + ' phần)') + '</h2>' +
            '      <p class="lh-tour-modal-sub">Chọn phần bạn muốn xem; hệ thống sẽ tự chuyển lần lượt qua từng màn hình và chỉ dẫn chi tiết từng bước.</p>' +
            '    </div>' +
            '    <button type="button" class="lh-tour-modal-close" data-m-close aria-label="Đóng">&times;</button>' +
            '  </div>' +
            hereBanner +
            '  <div class="lh-tour-hub-bar">' +
            '    <span class="lh-tour-hub-stat">Tiến độ đã xem: ' + doneCount + '/' + list.length + ' phần</span>' +
            '    <button type="button" class="lh-tbtn is-sm" data-m-reset>Đặt lại đã xem</button>' +
            '  </div>' +
            '  <div class="lh-tour-hub-grid">' + cardsHtml + '</div>' +
            '</div>';
        bg.hidden = false;

        bg.querySelector('[data-m-close]').addEventListener('click', closeAllModals);
        var resetBtn = bg.querySelector('[data-m-reset]');
        if (resetBtn) {
            resetBtn.addEventListener('click', function () {
                resetProgress().then(function () { openTourHubModal(); });
            });
        }
        var hereBtn = bg.querySelector('[data-hub-here]');
        if (hereBtn) {
            hereBtn.addEventListener('click', function () {
                launchPart(hereBtn.getAttribute('data-hub-here'));
            });
        }
        bg.querySelectorAll('[data-hub-launch]').forEach(function (btn) {
            btn.addEventListener('click', function () {
                launchPart(btn.getAttribute('data-hub-launch'));
            });
        });
    }

    // ========================================================================
    // ĐĂNG KÝ SỰ KIỆN & KHÔI PHỤC PHIÊN TOUR KHI NHẢY SANG TRANG MỚI
    // ========================================================================
    d.addEventListener('click', function (e) {
        var openBtn = e.target && e.target.closest ? e.target.closest('[data-tour-open]') : null;
        if (openBtn) {
            e.preventDefault();
            openTourHubModal();
            return;
        }
        var startBtn = e.target && e.target.closest ? e.target.closest('[data-tour-start]') : null;
        if (startBtn) {
            e.preventDefault();
            launchPart(startBtn.getAttribute('data-tour-start'));
            return;
        }
        var resetHelpBtn = e.target && e.target.closest ? e.target.closest('[data-tour-reset]') : null;
        if (resetHelpBtn) {
            e.preventDefault();
            resetProgress();
        }
    });

    w.LifeHubTour = {
        openHub: openTourHubModal,
        openWelcome: openWelcomeModal,
        start: launchPart,
        reset: resetProgress
    };

    function getRequestedPartFromQuery() {
        var partId = null;
        try {
            var sp = new URLSearchParams(w.location.search);
            partId = sp.get('tour');
            if (partId && w.history && w.history.replaceState) {
                sp.delete('tour');
                var nextSearch = sp.toString();
                var cleanUrl = w.location.pathname + (nextSearch ? '?' + nextSearch : '') + w.location.hash;
                w.history.replaceState(null, '', cleanUrl);
            }
        } catch (e) { }
        try {
            var pending = w.sessionStorage.getItem(sessionPendingKey);
            if (pending) {
                w.sessionStorage.removeItem(sessionPendingKey);
                if (!partId) partId = pending;
            }
        } catch (e) { }
        return partId ? partId.trim().toLowerCase() : null;
    }

    // Tự động gắn nút "?" nhỏ gọn lên header phân hệ đang đứng để chạy hướng dẫn trực tiếp
    function injectPageHeaderGuideButton() {
        var curPart = findPartForCurrentPath();
        if (!curPart || scope !== 'user') return;
        var host = d.querySelector('.page-content .heading-actions');
        if (!host || host.querySelector('[data-page-tour-btn]')) return;

        var btn = d.createElement('button');
        btn.type = 'button';
        btn.className = 'lh-page-tour-btn';
        btn.setAttribute('data-page-tour-btn', '1');
        btn.setAttribute('data-tour-start', curPart.id);
        btn.setAttribute('title', 'Hướng dẫn chi tiết: ' + curPart.title);
        btn.setAttribute('aria-label', 'Hướng dẫn chi tiết: ' + curPart.title);
        btn.textContent = '?';
        host.appendChild(btn);
    }

    syncHelpProgressBadges();
    injectPageHeaderGuideButton();

    var scheduleFrame = w.requestAnimationFrame || function (cb) { return setTimeout(cb, 0); };

    // Ưu tiên 1: Có tham số ?tour=<id> trên URL
    var requestedPart = getRequestedPartFromQuery();
    if (requestedPart && findPart(requestedPart)) {
        clearActiveSession();
        scheduleFrame(function () { launchPart(requestedPart); });
        return;
    }

    // Ưu tiên 2: Đang giữa hành trình nhảy trang của một Tour trong sessionStorage
    var activeSession = readActiveSession();
    if (activeSession && activeSession.partId) {
        var resumingPart = findPart(activeSession.partId);
        var steps = resumingPart ? getEffectiveSteps(resumingPart) : [];
        var stepObj = steps[activeSession.stepIndex];
        if (resumingPart && stepObj) {
            var expectedPath = normalizePath(resolveStepUrl(resumingPart, stepObj, activeSession.dynamicUrls));
            var curPath = normalizePath(w.location.pathname);
            if (curPath === expectedPath) {
                scheduleFrame(function () {
                    mountAndStartStep(resumingPart, activeSession.stepIndex, activeSession.dynamicUrls || {});
                });
                return;
            }
        }
        // Người dùng tự điều hướng đi trang khác không nằm trong chuỗi bước -> xóa phiên cũ
        clearActiveSession();
    }

    // Ưu tiên 3: Lần đầu đăng nhập vào Tổng quan -> bật hộp thoại chào
    if (allowAutoPrompt && !state.prompted) {
        setTimeout(openWelcomeModal, 320);
    }
})();
