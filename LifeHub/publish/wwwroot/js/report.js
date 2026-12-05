/* =====================================================================
   LIFEHUB - THỐNG KÊ & BÁO CÁO (wwwroot/js/report.js)
   Chức năng:
     1. Bộ lọc thời gian (tùy chỉnh từ ngày / đến ngày, tự động gửi khi đổi so sánh).
     2. Bật / tắt từng chuỗi dữ liệu trên biểu đồ qua nút chú thích.
     3. Tooltip tương tác khi rê chuột / focus vào từng điểm mốc trên biểu đồ đường cong.
     4. Xem thêm / Thu gọn bảng dữ liệu: luôn giữ nguyên số dòng ban đầu (mặc định 6 dòng).
     5. Menu xuất báo cáo CSV và hộp thoại in PDF.
   ===================================================================== */
document.addEventListener("DOMContentLoaded", () => {
    "use strict";
    const page = document.querySelector(".report-page");
    if (!page) return;

    // 1. Bộ lọc thời gian
    const custom = page.querySelector(".custom-range");
    page.querySelectorAll("[data-range-custom]").forEach(btn => btn.addEventListener("click", event => {
        event.preventDefault();
        if (custom) {
            custom.hidden = !custom.hidden;
            if (!custom.hidden) {
                const f = custom.querySelector("input");
                if (f) f.focus();
            }
        }
    }));

    page.querySelectorAll("[data-range-apply]").forEach(btn => btn.addEventListener("click", () => {
        const hidden = page.querySelector('input[name="range"]');
        if (hidden) hidden.value = "custom";
    }));

    page.querySelectorAll("[data-autosubmit]").forEach(el => el.addEventListener("change", () => {
        if (el.form) el.form.requestSubmit();
    }));

    // 2. Bật / tắt chuỗi dữ liệu trên biểu đồ
    page.querySelectorAll("[data-series-toggle]").forEach(btn => btn.addEventListener("click", () => {
        const chart = document.getElementById("chart-" + btn.dataset.chart);
        if (!chart) return;
        const on = btn.getAttribute("aria-pressed") !== "true";
        btn.setAttribute("aria-pressed", on ? "true" : "false");
        chart.querySelectorAll('.rc-series[data-series="' + btn.dataset.seriesToggle + '"]').forEach(g => g.classList.toggle("is-off", !on));
    }));

    // 3. Tooltip tương tác cho điểm mốc (.rc-dot) trên biểu đồ đường cong mượt
    page.querySelectorAll(".chart-stage").forEach(stage => {
        const tip = stage.querySelector(".rc-tooltip");
        if (!tip) return;

        function showDotTip(dot) {
            const label = dot.getAttribute("data-tip-label") || "";
            const series = dot.getAttribute("data-tip-series") || "";
            const value = dot.getAttribute("data-tip-value") || "";
            const color = dot.getAttribute("data-tip-color") || "var(--report-accent)";

            tip.textContent = "";
            const title = document.createElement("strong");
            title.textContent = label;
            const line = document.createElement("span");
            const dotColor = document.createElement("i");
            dotColor.style.background = color;
            line.appendChild(dotColor);
            line.appendChild(document.createTextNode(series + ": " + value));
            tip.appendChild(title);
            tip.appendChild(line);

            const stageRect = stage.getBoundingClientRect();
            const dotRect = dot.getBoundingClientRect();
            const left = dotRect.left - stageRect.left + dotRect.width / 2;
            const top = dotRect.top - stageRect.top;

            tip.style.left = Math.max(48, Math.min(stageRect.width - 48, left)) + "px";
            tip.style.top = Math.max(36, top) + "px";
            tip.hidden = false;
        }

        function hideDotTip() {
            tip.hidden = true;
        }

        stage.addEventListener("mouseover", e => {
            const dot = e.target.closest(".rc-dot");
            if (dot) showDotTip(dot);
        });
        stage.addEventListener("mouseout", e => {
            if (e.target.closest(".rc-dot")) hideDotTip();
        });
        stage.addEventListener("focusin", e => {
            const dot = e.target.closest(".rc-dot");
            if (dot) showDotTip(dot);
        });
        stage.addEventListener("focusout", e => {
            if (e.target.closest(".rc-dot")) hideDotTip();
        });
    });

    // 4. Xem thêm / Thu gọn bảng dữ liệu: chỉ ẩn các dòng có chỉ số >= PreviewRows (mặc định giữ nguyên 6 dòng đầu)
    page.querySelectorAll("[data-more]").forEach(btn => btn.addEventListener("click", () => {
        const table = document.getElementById(btn.dataset.more);
        if (!table) return;
        const preview = Number(table.dataset.previewRows || 6);
        const expand = btn.getAttribute("aria-expanded") !== "true";
        const rows = Array.from(table.querySelectorAll("tbody > tr"));
        rows.forEach((tr, idx) => {
            if (idx < preview) {
                tr.hidden = false;
            } else {
                tr.hidden = !expand;
            }
        });
        btn.setAttribute("aria-expanded", expand ? "true" : "false");
        btn.textContent = expand ? "Thu gọn" : "Xem thêm";
    }));

    // 5. Menu xuất báo cáo và in
    page.querySelectorAll("[data-print]").forEach(btn => btn.addEventListener("click", () => window.print()));
    document.addEventListener("click", event => {
        document.querySelectorAll("details.export-menu[open]").forEach(d => {
            if (!d.contains(event.target)) d.open = false;
        });

        const card = event.target.closest(".summary-card.is-clickable[data-href]");
        if (card && !event.target.closest(".kpi-tip")) {
            window.location.href = card.dataset.href;
        }
    });
    document.addEventListener("keydown", event => {
        if (event.key === "Escape") {
            document.querySelectorAll("details.export-menu[open]").forEach(d => { d.open = false; });
            return;
        }
        if ((event.key === "Enter" || event.key === " ") && document.activeElement && document.activeElement.matches(".summary-card.is-clickable[data-href]")) {
            if (event.target.closest(".kpi-tip")) return;
            event.preventDefault();
            window.location.href = document.activeElement.dataset.href;
        }
    });
});
