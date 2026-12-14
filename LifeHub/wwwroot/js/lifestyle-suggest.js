/* =====================================================================
   LIFEHUB - GỢI Ý SỨC KHỎE & THỰC ĐƠN GẮN NGÂN SÁCH (lifestyle-suggest.js)
   ===================================================================== */
(function () {
    "use strict";

    var form = document.getElementById("healthSuggestForm");
    if (!form) return;

    var submitBtn = document.getElementById("hsSubmitBtn");
    var formError = document.getElementById("hsFormError");
    var resultBox = document.getElementById("hsResultBox");
    var mealsList = document.getElementById("hsMealsList");
    var actsList = document.getElementById("hsActivitiesList");
    var resKcal = document.getElementById("hsResKcal");
    var resCost = document.getElementById("hsResCost");
    var resBudgetNote = document.getElementById("hsResBudgetNote");
    var resDisclaimer = document.getElementById("hsResDisclaimer");
    var goalOptWrap = document.getElementById("hsGoalOptWrap");
    var createWeightGoalCb = document.getElementById("hsCreateWeightGoal");
    var applyBtn = document.getElementById("hsApplyBtn");
    var applyError = document.getElementById("hsApplyError");

    var currentSuggestion = null;

    function getToken() {
        var inp = form.querySelector('input[name="__RequestVerificationToken"]');
        return inp ? inp.value : "";
    }

    function showError(el, msg) {
        if (!el) return;
        el.textContent = msg || "";
        el.hidden = !msg;
    }

    function fmtVnd(num) {
        return Math.round(Number(num || 0)).toLocaleString("vi-VN") + " ₫";
    }

    function createEl(tag, className, text) {
        var el = document.createElement(tag);
        if (className) el.className = className;
        if (text !== undefined && text !== null) el.textContent = String(text);
        return el;
    }

    function renderSuggestion(s) {
        currentSuggestion = s;
        resKcal.textContent = (s.dailyCalories || 0).toLocaleString("vi-VN") + " kcal/ngày";
        resCost.textContent = fmtVnd(s.estimatedDailyCostVnd);
        resBudgetNote.textContent = s.budgetNote || "";
        resDisclaimer.textContent = s.safetyDisclaimer || "";

        mealsList.innerHTML = "";
        (s.meals || []).forEach(function (m) {
            var row = createEl("div", "life-meal-row");
            var main = createEl("div", "life-meal-main");
            main.appendChild(createEl("strong", "", (m.mealType ? m.mealType + ": " : "") + (m.dishName || "")));
            main.appendChild(createEl("small", "", m.portion || ""));
            var meta = createEl("div", "life-meal-meta");
            meta.appendChild(createEl("b", "", fmtVnd(m.estimatedCostVnd)));
            meta.appendChild(createEl("span", "", (m.calories || 0) + " kcal"));
            row.appendChild(main);
            row.appendChild(meta);
            mealsList.appendChild(row);
        });

        actsList.innerHTML = "";
        (s.activities || []).forEach(function (a, idx) {
            var label = createEl("label", "life-act-pick");
            var cb = document.createElement("input");
            cb.type = "checkbox";
            cb.checked = true;
            cb.dataset.actIndex = String(idx);

            var main = createEl("div", "life-act-main");
            main.appendChild(createEl("strong", "", (a.time || "07:00") + " · " + (a.name || "") + " (" + (a.durationMinutes || 30) + " phút)"));
            if (a.notes) {
                main.appendChild(createEl("small", "", a.notes));
            }
            label.appendChild(cb);
            label.appendChild(main);
            actsList.appendChild(label);
        });

        var targetWeightVal = parseFloat(document.getElementById("hsTargetWeight").value);
        if (!isNaN(targetWeightVal) && targetWeightVal >= 25 && targetWeightVal <= 300) {
            goalOptWrap.hidden = false;
        } else {
            goalOptWrap.hidden = true;
            createWeightGoalCb.checked = false;
        }

        showError(applyError, "");
        resultBox.hidden = false;
    }

    form.addEventListener("submit", async function (e) {
        e.preventDefault();
        showError(formError, "");

        var budget = parseFloat(document.getElementById("hsBudget").value);
        if (isNaN(budget) || budget < 10000 || budget > 5000000) {
            showError(formError, "Ngân sách ăn uống/ngày phải từ 10.000 đến 5.000.000 VNĐ.");
            return;
        }

        var heightRaw = document.getElementById("hsHeight").value.trim();
        var curWeightRaw = document.getElementById("hsCurrentWeight").value.trim();
        var targetWeightRaw = document.getElementById("hsTargetWeight").value.trim();

        var payload = {
            goalType: document.getElementById("hsGoalType").value,
            heightCm: heightRaw ? parseFloat(heightRaw) : null,
            currentWeightKg: curWeightRaw ? parseFloat(curWeightRaw) : null,
            targetWeightKg: targetWeightRaw ? parseFloat(targetWeightRaw) : null,
            dailyFoodBudgetVnd: budget,
            notesOrAllergies: document.getElementById("hsNotes").value.trim() || null
        };

        var origText = submitBtn.textContent;
        submitBtn.disabled = true;
        submitBtn.textContent = "Đang phân tích & gợi ý...";

        try {
            var res = await fetch("/Lifestyle/SuggestHealthPlan", {
                method: "POST",
                headers: {
                    "Content-Type": "application/json",
                    "RequestVerificationToken": getToken()
                },
                body: JSON.stringify(payload)
            });

            var data = await res.json().catch(function () { return null; });
            if (!res.ok || !data || !data.success) {
                showError(formError, (data && data.message) || "Không thể lấy gợi ý từ AI lúc này. Vui lòng thử lại.");
                return;
            }
            renderSuggestion(data.suggestion);
        } catch (err) {
            showError(formError, "Mất kết nối máy chủ khi gọi gợi ý AI. Vui lòng thử lại.");
        } finally {
            submitBtn.disabled = false;
            submitBtn.textContent = origText;
        }
    });

    if (applyBtn) {
        applyBtn.addEventListener("click", async function () {
            if (!currentSuggestion) return;
            showError(applyError, "");

            var selectedActs = [];
            actsList.querySelectorAll('input[type="checkbox"]').forEach(function (cb) {
                var idx = parseInt(cb.dataset.actIndex || "-1", 10);
                var act = (currentSuggestion.activities || [])[idx];
                if (cb.checked && act) {
                    selectedActs.push({
                        selected: true,
                        name: act.name,
                        time: act.time || "07:00",
                        durationMinutes: act.durationMinutes || 30
                    });
                }
            });

            if (selectedActs.length === 0) {
                showError(applyError, "Vui lòng tick chọn ít nhất một hoạt động để lưu vào Kế hoạch sinh hoạt.");
                return;
            }

            var targetWeightRaw = document.getElementById("hsTargetWeight").value.trim();
            var payload = {
                planTitle: currentSuggestion.planTitle || "Kế hoạch sinh hoạt từ gợi ý AI",
                planDescription: "Thực đơn tham khảo ~" + (currentSuggestion.dailyCalories || 0) + " kcal/ngày, dự kiến " + fmtVnd(currentSuggestion.estimatedDailyCostVnd),
                createWeightGoal: Boolean(createWeightGoalCb && createWeightGoalCb.checked),
                targetWeightKg: targetWeightRaw ? parseFloat(targetWeightRaw) : null,
                activities: selectedActs
            };

            var origText = applyBtn.textContent;
            applyBtn.disabled = true;
            applyBtn.textContent = "Đang lưu kế hoạch...";

            try {
                var res = await fetch("/Lifestyle/ApplySuggestedPlan", {
                    method: "POST",
                    headers: {
                        "Content-Type": "application/json",
                        "RequestVerificationToken": getToken()
                    },
                    body: JSON.stringify(payload)
                });
                var data = await res.json().catch(function () { return null; });
                if (!res.ok || !data || !data.success) {
                    showError(applyError, (data && data.message) || "Không thể áp dụng kế hoạch.");
                    return;
                }
                window.location.href = data.redirectUrl || "/Lifestyle/Plan";
            } catch (err) {
                showError(applyError, "Mất kết nối máy chủ khi lưu kế hoạch.");
            } finally {
                applyBtn.disabled = false;
                applyBtn.textContent = origText;
            }
        });
    }
})();
