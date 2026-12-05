/* =========================================================
   LIFEHUB DASHBOARD.JS  (Views/Dashboard/Index.cshtml)
   1. Đổi lời chào theo giờ của trình duyệt.
   2. Tick hoàn thành công việc trực tiếp ở "Việc ưu tiên hôm nay".
   3. Modal xem chi tiết cho "Việc ưu tiên hôm nay" & "Hoạt động gần đây".
   4. Chọn cột ngày (< > / nhấp cột / Cả 7 ngày) trong "Tuần này của bạn".
   ========================================================= */
(() => {
    "use strict";

    function greetingByHour(hour) {
        if (hour < 11) return "Chào buổi sáng";
        if (hour < 14) return "Chào buổi trưa";
        if (hour < 18) return "Chào buổi chiều";
        return "Chào buổi tối";
    }

    function fmtMinutes(m) {
        m = Number(m) || 0;
        if (m >= 60) {
            const h = Math.floor(m / 60);
            const r = m % 60;
            return `${h}g ${r < 10 ? "0" + r : r}p`;
        }
        return `${m}p`;
    }

    function esc(s) {
        const div = document.createElement("div");
        div.textContent = s == null ? "" : String(s);
        return div.innerHTML;
    }

    function init() {
        const el = document.querySelector("[data-greeting]");
        if (el) el.textContent = greetingByHour(new Date().getHours());

        initDetailModal();
        initTaskTicks();
        initWeeklySnapshot();
    }

    // ---- Modal chi tiết dùng chung cho Việc ưu tiên & Hoạt động gần đây ----
    function initDetailModal() {
        const modal = document.getElementById("dashDetailModal");
        if (!modal) return;
        const eyebrowEl = document.getElementById("dashDetailEyebrow");
        const titleEl = document.getElementById("dashDetailTitle");
        const listEl = document.getElementById("dashDetailList");
        const linkEl = document.getElementById("dashDetailLink");

        function openDetail(rawJson) {
            let info;
            try { info = JSON.parse(rawJson); } catch { return; }
            if (eyebrowEl) eyebrowEl.textContent = info.eyebrow || "CHI TIẾT";
            if (titleEl) titleEl.textContent = info.title || "—";
            if (listEl) {
                listEl.textContent = "";
                (info.rows || []).forEach(([lbl, val]) => {
                    const row = document.createElement("div");
                    row.className = "dash-detail-row";
                    const dt = document.createElement("dt");
                    dt.textContent = lbl || "";
                    const dd = document.createElement("dd");
                    dd.textContent = val || "—";
                    row.appendChild(dt);
                    row.appendChild(dd);
                    listEl.appendChild(row);
                });
            }
            if (linkEl) {
                if (info.linkUrl) {
                    linkEl.href = info.linkUrl;
                    linkEl.textContent = info.linkLabel || "Mở trong phân hệ";
                    linkEl.hidden = false;
                } else {
                    linkEl.hidden = true;
                }
            }
            modal.hidden = false;
            document.body.classList.add("dash-modal-open");
        }

        function closeDetail() {
            modal.hidden = true;
            document.body.classList.remove("dash-modal-open");
        }

        document.addEventListener("click", (e) => {
            if (e.target.closest("[data-dash-close]")) {
                closeDetail();
                return;
            }
            if (e.target.closest("[data-task-toggle]")) return;
            const target = e.target.closest("[data-dash-detail]");
            if (target) openDetail(target.dataset.dashDetail);
        });

        document.addEventListener("keydown", (e) => {
            if (e.key === "Escape" && !modal.hidden) {
                closeDetail();
                return;
            }
            if (e.key === "Enter" || e.key === " ") {
                const target = document.activeElement;
                if (target && target.hasAttribute("data-dash-detail") && !e.target.closest("[data-task-toggle]")) {
                    e.preventDefault();
                    openDetail(target.dataset.dashDetail);
                }
            }
        });
    }

    // ---- Tick vòng tròn ở Việc ưu tiên hôm nay ----
    function initTaskTicks() {
        const tokenInput = document.querySelector('#dashTaskTokenForm input[name="__RequestVerificationToken"]');
        const token = tokenInput ? tokenInput.value : "";
        const openCountEl = document.getElementById("dashOpenTaskCount");

        document.addEventListener("click", async (e) => {
            const btn = e.target.closest("[data-task-toggle]");
            if (!btn) return;
            e.preventDefault();
            e.stopPropagation();
            if (btn.disabled) return;

            const taskId = btn.dataset.taskId;
            const nextStatus = btn.dataset.nextStatus || "done";
            const row = btn.closest("[data-task-row]");
            if (!taskId || !row) return;

            btn.disabled = true;
            try {
                const body = new URLSearchParams();
                body.set("id", taskId);
                body.set("status", nextStatus);
                if (token) body.set("__RequestVerificationToken", token);

                const res = await fetch("/Task/UpdateStatus", {
                    method: "POST",
                    credentials: "same-origin",
                    headers: {
                        "Content-Type": "application/x-www-form-urlencoded; charset=UTF-8",
                        "X-Requested-With": "XMLHttpRequest"
                    },
                    body: body.toString()
                });
                if (!res.ok) throw new Error("HTTP " + res.status);
                const data = await res.json();
                if (!data || !data.success) throw new Error("Failed");

                const isNowDone = data.status === "done";
                row.classList.toggle("is-done", isNowDone);
                btn.classList.toggle("done", isNowDone);
                btn.textContent = isNowDone ? "✓" : "";
                btn.dataset.nextStatus = isNowDone ? "todo" : "done";
                btn.setAttribute("aria-pressed", isNowDone ? "true" : "false");
                btn.setAttribute("aria-label", isNowDone ? "Bỏ đánh dấu hoàn thành" : "Đánh dấu hoàn thành");

                const badge = row.querySelector("[data-task-status-badge]");
                const prevKey = row.dataset.prevStatusKey || "upcoming";
                const prevLabel = row.dataset.prevStatusLabel || "Chưa làm";
                const statusLabel = isNowDone ? "Hoàn thành" : (prevKey === "overdue" ? "Quá hạn" : "Chưa làm");
                if (badge) {
                    badge.className = "status " + (isNowDone ? "st-graded" : ("st-" + (prevKey === "overdue" ? "overdue" : "upcoming")));
                    badge.textContent = statusLabel;
                }

                // Đồng bộ lại JSON xem chi tiết
                if (row.dataset.dashDetail) {
                    try {
                        const info = JSON.parse(row.dataset.dashDetail);
                        if (Array.isArray(info.rows) && info.rows.length > 0 && info.rows[0][0] === "Trạng thái") {
                            info.rows[0][1] = statusLabel;
                            row.dataset.dashDetail = JSON.stringify(info);
                        }
                    } catch { /* bỏ qua */ }
                }

                if (openCountEl) {
                    const cur = parseInt(openCountEl.textContent, 10) || 0;
                    const updated = Math.max(0, cur + (isNowDone ? -1 : 1));
                    openCountEl.textContent = String(updated).padStart(2, "0");
                }

                if (window.LifeHub && window.LifeHub.toast) {
                    window.LifeHub.toast(isNowDone ? "Đã đánh dấu hoàn thành công việc." : "Đã chuyển lại trạng thái chưa hoàn thành.", "success");
                }
            } catch {
                if (window.LifeHub && window.LifeHub.toast) {
                    window.LifeHub.toast("Không thể cập nhật trạng thái công việc lúc này.", "error");
                }
            } finally {
                btn.disabled = false;
            }
        });
    }

    // ---- Tuần này của bạn: < > / click cột / Cả 7 ngày + breakdown ----
    function initWeeklySnapshot() {
        const payloadEl = document.getElementById("dashWeekPayload");
        const section = document.getElementById("dashWeekSection");
        if (!payloadEl || !section) return;

        let payload;
        try { payload = JSON.parse(payloadEl.textContent); } catch { return; }
        const days = Array.isArray(payload.days) ? payload.days : [];
        if (days.length === 0) return;

        let currentIdx = Number.isInteger(payload.todayIndex) && payload.todayIndex >= 0 && payload.todayIndex < days.length
            ? payload.todayIndex
            : days.length - 1;
        let showAll7 = false;

        const prevBtn = document.getElementById("weekPrevBtn");
        const nextBtn = document.getElementById("weekNextBtn");
        const allBtn = document.getElementById("weekAllBtn");
        const dayPill = document.getElementById("weekDayPill");
        const statTasks = document.getElementById("weekStatTasks");
        const statFocus = document.getElementById("weekStatFocus");
        const statGoal = document.getElementById("weekStatGoal");
        const statGoalSub = document.getElementById("weekStatGoalSub");
        const trendEl = document.getElementById("weekTrend");
        const breakdownEl = document.getElementById("weekBreakdown");
        const barCols = Array.from(section.querySelectorAll(".week-bar-col[data-week-idx]"));

        function renderList(items, emptyText) {
            if (!items || items.length === 0) return `<p class="wb-empty">${esc(emptyText)}</p>`;
            return `<ul class="wb-list">${items.map(x => `<li>${esc(x)}</li>`).join("")}</ul>`;
        }

        function renderGoalsHtml(goalsList, sumPct, avgPct, emptyHint, showActivityTag) {
            const goals = Array.isArray(goalsList) ? goalsList : [];
            if (goals.length === 0) return `<p class="wb-empty">${esc(emptyHint || "Không có mục tiêu nào hoạt động trong ngày này.")}</p>`;
            const formula = goals.map(g => `${g.ProgressPercent}%`).join(" + ");
            return `
                <ul class="wb-list">
                    ${goals.map(g => `<li><span>${esc(g.Title)}${showActivityTag && g.Category ? ` <small class="wb-sub">(${esc(g.Category)})</small>` : ""}</span><strong>${g.ProgressPercent}%</strong></li>`).join("")}
                </ul>
                <p class="wb-formula">Tổng: ${esc(formula)} = <strong>${sumPct}%</strong> · TB: ${avgPct}%</p>
            `;
        }

        function renderDeltaBadge(delta) {
            if (delta === null || delta === undefined) return `<span class="week-delta flat">Chưa có dữ liệu ngày trước</span>`;
            if (delta > 0) return `<span class="week-delta up">+${delta} điểm so với hôm trước</span>`;
            if (delta < 0) return `<span class="week-delta down">${delta} điểm so với hôm trước</span>`;
            return `<span class="week-delta flat">Bằng ngày hôm trước</span>`;
        }

        function render() {
            barCols.forEach((col, i) => {
                const active = showAll7 || i === currentIdx;
                col.classList.toggle("is-selected", active);
                col.setAttribute("aria-pressed", active ? "true" : "false");
            });
            if (allBtn) {
                allBtn.classList.toggle("primary", showAll7);
                allBtn.setAttribute("aria-pressed", showAll7 ? "true" : "false");
            }
            if (prevBtn) prevBtn.disabled = showAll7 || currentIdx <= 0;
            if (nextBtn) nextBtn.disabled = showAll7 || currentIdx >= days.length - 1;

            if (showAll7) {
                if (dayPill) dayPill.textContent = "Cả 7 ngày gần đây";
                if (statTasks) statTasks.textContent = String(payload.weeklyTasks || 0);
                if (statFocus) statFocus.textContent = fmtMinutes(payload.weeklyFocusMinutes || 0);
                if (statGoal) statGoal.textContent = `${payload.goalSumPercent || 0}%`;
                if (statGoalSub) statGoalSub.textContent = `Tổng ${(payload.goals || []).length} mục tiêu đang chạy (TB ${payload.goalAvgPercent || 0}%)`;
                if (trendEl) {
                    trendEl.innerHTML =
                        `Điểm năng suất trung bình 7 ngày: <strong>${payload.weeklyMomentum || 0}/100</strong> ` +
                        `<span class="week-delta flat">Tổng ${payload.weeklyTasks || 0} việc · ${fmtMinutes(payload.weeklyFocusMinutes || 0)} tập trung</span>`;
                }
                if (breakdownEl) {
                    const allTasks = days.flatMap(d => (d.completedTasks || []).map(t => `${d.label} (${d.dateLabel}): ${t}`));
                    const allHabits = days.flatMap(d => (d.checkedHabits || []).map(h => `${d.label} (${d.dateLabel}): ${h}`));
                    const allFocus = days.flatMap(d => (d.focusSessions || []).map(f => `${d.label} (${d.dateLabel}): ${f}`));
                    breakdownEl.innerHTML = `
                        <div class="wb-grid">
                            <div class="wb-card">
                                <div class="wb-head"><strong>Công việc đã xong (7 ngày)</strong><span>${allTasks.length} việc</span></div>
                                ${renderList(allTasks, "Chưa có công việc hoàn thành trong 7 ngày.")}
                            </div>
                            <div class="wb-card">
                                <div class="wb-head"><strong>Thói quen đã check-in (7 ngày)</strong><span>${allHabits.length} lượt</span></div>
                                ${renderList(allHabits, "Chưa có check-in thói quen trong 7 ngày.")}
                            </div>
                            <div class="wb-card">
                                <div class="wb-head"><strong>Thời gian tập trung (7 ngày)</strong><span>${fmtMinutes(payload.weeklyFocusMinutes)}</span></div>
                                ${renderList(allFocus, "Chưa có phiên Pomodoro hoàn thành trong 7 ngày.")}
                            </div>
                            <div class="wb-card">
                                <div class="wb-head"><strong>Tiến độ mục tiêu</strong><span>${payload.goalSumPercent}%</span></div>
                                ${renderGoalsHtml(payload.goals, payload.goalSumPercent, payload.goalAvgPercent, "Chưa có mục tiêu đang thực hiện.", false)}
                            </div>
                        </div>
                    `;
                }
                return;
            }

            const d = days[currentIdx];
            const dayGoals = Array.isArray(d.goals) ? d.goals : [];
            const dayGoalSum = d.goalSumPercent || 0;
            const dayGoalAvg = d.goalAvgPercent || 0;
            if (dayPill) dayPill.textContent = d.fullLabel;
            if (statTasks) statTasks.textContent = String(d.tasksDoneCount || 0);
            if (statFocus) statFocus.textContent = fmtMinutes(d.focusMinutes || 0);
            if (statGoal) statGoal.textContent = `${dayGoalSum}%`;
            if (statGoalSub) statGoalSub.textContent = `Tổng ${dayGoals.length} mục tiêu ngày ${d.dateLabel} (TB ${dayGoalAvg}%)`;
            if (trendEl) {
                const formulaHint = d.isStoredScore
                    ? "Điểm ghi nhận từ hệ thống"
                    : `Công việc ${d.taskPts}/40 + Thói quen ${d.habitPts}/35 + Tập trung ${d.focusPts}/25`;
                trendEl.innerHTML =
                    `Điểm năng suất ${esc(d.fullLabel)}: <strong>${d.value}/100</strong> ` +
                    `${renderDeltaBadge(d.prevDelta)} ` +
                    `<small class="week-formula-note">(${esc(formulaHint)})</small>`;
            }
            if (breakdownEl) {
                breakdownEl.innerHTML = `
                    <div class="wb-grid">
                        <div class="wb-card">
                            <div class="wb-head"><strong>Công việc đã xong</strong><span>${d.tasksDoneCount} việc · +${d.taskPts}đ</span></div>
                            ${renderList(d.completedTasks, "Không có công việc nào hoàn thành trong ngày này.")}
                        </div>
                        <div class="wb-card">
                            <div class="wb-head"><strong>Thói quen đã check-in</strong><span>${d.habitsDoneCount}/${d.habitsTotalCount} · +${d.habitPts}đ</span></div>
                            ${renderList(d.checkedHabits, "Không có thói quen nào check-in trong ngày này.")}
                        </div>
                        <div class="wb-card">
                            <div class="wb-head"><strong>Thời gian tập trung</strong><span>${fmtMinutes(d.focusMinutes)} · +${d.focusPts}đ</span></div>
                            ${renderList(d.focusSessions, "Không có phiên Pomodoro nào trong ngày này.")}
                        </div>
                        <div class="wb-card">
                            <div class="wb-head"><strong>Tiến độ mục tiêu (${esc(d.dateLabel)})</strong><span>${dayGoalSum}%</span></div>
                            ${renderGoalsHtml(dayGoals, dayGoalSum, dayGoalAvg, "Không có mục tiêu nào có hoạt động trong ngày này.", true)}
                        </div>
                    </div>
                `;
            }
        }

        if (prevBtn) prevBtn.addEventListener("click", () => {
            showAll7 = false;
            if (currentIdx > 0) currentIdx--;
            render();
        });
        if (nextBtn) nextBtn.addEventListener("click", () => {
            showAll7 = false;
            if (currentIdx < days.length - 1) currentIdx++;
            render();
        });
        if (allBtn) allBtn.addEventListener("click", () => {
            showAll7 = !showAll7;
            render();
        });
        barCols.forEach((col, i) => {
            col.addEventListener("click", () => {
                showAll7 = false;
                currentIdx = i;
                render();
            });
        });

        render();
    }

    if (document.readyState === "loading") document.addEventListener("DOMContentLoaded", init, { once: true });
    else init();
})();
