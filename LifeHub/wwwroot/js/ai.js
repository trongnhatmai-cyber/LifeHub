/* =====================================================================
   LIFEHUB - AI ASSISTANT INTERACTIONS (wwwroot/js/ai.js)
   Xử lý giao diện cho Views/AI/Index.cshtml:
     - Đóng / mở modal Tạo mới, Đổi tên, Xóa cuộc trò chuyện
     - Kiểm tra hợp lệ tiếng Việt phía trình duyệt (bổ trợ cho Server-side)
     - Điền nhanh câu hỏi gợi ý (data-prompt), tự cuộn khung chat xuống cuối
     - Nhấn Enter để gửi, Shift + Enter xuống dòng, tự ẩn toast
   ===================================================================== */
(function () {
    "use strict";

    var page = document.querySelector(".ai-page");
    if (!page) return;

    // 1. Tự cuộn khung hội thoại xuống tin nhắn mới nhất
    var stream = document.getElementById("aiChatStream");
    if (stream) {
        stream.scrollTop = stream.scrollHeight;
    }

    // 2. Tự ẩn toast sau 4 giây
    page.querySelectorAll("[data-toast]").forEach(function (toast) {
        setTimeout(function () {
            toast.hidden = true;
        }, 4200);
    });

    // 3. Đóng / mở Modal
    function closeAllModals() {
        page.querySelectorAll(".ai-modal").forEach(function (m) {
            m.hidden = true;
            var err = m.querySelector("[data-form-error]");
            if (err) {
                err.hidden = true;
                err.textContent = "";
            }
        });
    }

    page.addEventListener("click", function (e) {
        var openBtn = e.target.closest("[data-open]");
        if (openBtn) {
            var modalId = openBtn.getAttribute("data-open");
            var modal = document.getElementById(modalId);
            if (!modal) return;

            closeAllModals();
            modal.hidden = false;

            // Điền dữ liệu khi Đổi tên
            if (modalId === "renameConvModal") {
                var idInput = modal.querySelector('input[name="Id"]');
                var titleInput = modal.querySelector('input[name="Title"]');
                if (idInput) idInput.value = openBtn.getAttribute("data-id") || "";
                if (titleInput) {
                    titleInput.value = openBtn.getAttribute("data-conv-title") || "";
                    titleInput.focus();
                    titleInput.select();
                }
            }

            // Điền dữ liệu khi Xóa
            if (modalId === "deleteConvModal") {
                var delId = modal.querySelector('input[name="Id"]');
                var nameStrong = modal.querySelector('[data-text="name"]');
                if (delId) delId.value = openBtn.getAttribute("data-id") || "";
                if (nameStrong) nameStrong.textContent = openBtn.getAttribute("data-name") || "này";
            }

            // Focus ô đầu tiên khi Tạo mới
            if (modalId === "createConvModal") {
                var firstInput = modal.querySelector('input[name="Title"]');
                if (firstInput) firstInput.focus();
            }
            return;
        }

        if (e.target.closest("[data-close]") || e.target.classList.contains("ai-modal") || e.target.classList.contains("ai-modal-backdrop")) {
            closeAllModals();
        }
    });

    document.addEventListener("keydown", function (e) {
        if (e.key === "Escape") closeAllModals();
    });

    // 4. Chọn nhanh gợi ý câu hỏi (data-prompt)
    var msgInput = document.getElementById("aiMessageInput");
    var clientError = document.getElementById("aiClientError");
    var composerForm = document.getElementById("aiComposerForm");
    var isSubmittingMessage = false;

    function autoResizeTextarea(el) {
        if (!el) return;
        el.style.height = "auto";
        el.style.height = Math.min(140, el.scrollHeight) + "px";
    }

    function createThinkingIndicator() {
        var article = document.createElement("article");
        article.className = "ai-msg is-assistant ai-msg-thinking";

        var avatar = document.createElement("div");
        avatar.className = "ai-msg-avatar";
        avatar.setAttribute("aria-hidden", "true");
        avatar.textContent = "✦";

        var body = document.createElement("div");
        body.className = "ai-msg-body";
        var meta = document.createElement("div");
        meta.className = "ai-msg-meta";
        var name = document.createElement("strong");
        name.textContent = "LifeHub AI";
        meta.append(name);

        var bubble = document.createElement("div");
        bubble.className = "ai-msg-bubble ai-thinking-bubble";
        bubble.setAttribute("role", "status");
        bubble.setAttribute("aria-live", "polite");
        var label = document.createElement("span");
        label.textContent = "Thinking";
        var dots = document.createElement("span");
        dots.className = "ai-thinking-dots";
        dots.setAttribute("aria-hidden", "true");
        var time = document.createElement("span");
        time.className = "ai-thinking-time";
        time.textContent = "0 giây";
        bubble.append(label, dots, time);
        body.append(meta, bubble);
        article.append(avatar, body);

        return { element: article, time: time };
    }

    function startThinkingTimer(timeElement) {
        var startedAt = Date.now();
        return setInterval(function () {
            var seconds = Math.floor((Date.now() - startedAt) / 1000);
            timeElement.textContent = seconds + " giây";
        }, 1000);
    }

    page.querySelectorAll("[data-prompt]").forEach(function (btn) {
        btn.addEventListener("click", function () {
            if (!msgInput || msgInput.disabled) return;
            msgInput.value = btn.getAttribute("data-prompt") || "";
            if (clientError) clientError.hidden = true;
            autoResizeTextarea(msgInput);
            msgInput.focus();
        });
    });

    // 5. Ô nhập tin nhắn: tự giãn chiều cao & Enter để gửi
    if (msgInput && composerForm) {
        autoResizeTextarea(msgInput);

        msgInput.addEventListener("input", function () {
            autoResizeTextarea(msgInput);
            if (clientError && msgInput.value.trim().length > 0) {
                clientError.hidden = true;
            }
        });

        msgInput.addEventListener("keydown", function (e) {
            if (e.key === "Enter" && !e.shiftKey) {
                e.preventDefault();
                composerForm.requestSubmit();
            }
        });

        composerForm.addEventListener("submit", function (e) {
            if (isSubmittingMessage) {
                e.preventDefault();
                return;
            }

            var val = msgInput.value.trim();
            if (!val) {
                e.preventDefault();
                if (clientError) {
                    clientError.textContent = "Vui lòng nhập nội dung câu hỏi cho Trợ lý AI.";
                    clientError.hidden = false;
                }
                msgInput.focus();
                return;
            }
            if (val.length > 2000) {
                e.preventDefault();
                if (clientError) {
                    clientError.textContent = "Nội dung tin nhắn không được vượt quá 2000 ký tự.";
                    clientError.hidden = false;
                }
                msgInput.focus();
                return;
            }

            e.preventDefault();

            // Lấy dữ liệu form trước khi khóa ô nhập; FormData cũng mang theo antiforgery token.
            var formData = new FormData(composerForm);
            var sendButton = composerForm.querySelector('button[type="submit"]');
            var originalButtonText = sendButton ? sendButton.innerHTML : "Gửi";
            var pendingMessage = null;
            var thinkingTimer = null;
            var thinking = createThinkingIndicator();

            if (stream) {
                var welcome = stream.querySelector(".ai-welcome");
                if (welcome) welcome.remove();

                pendingMessage = document.createElement("article");
                pendingMessage.className = "ai-msg is-user ai-msg-pending";

                var userBody = document.createElement("div");
                userBody.className = "ai-msg-body";
                var userMeta = document.createElement("div");
                userMeta.className = "ai-msg-meta";
                var userName = document.createElement("strong");
                userName.textContent = "Bạn";
                var userTime = document.createElement("time");
                userTime.textContent = "Đang gửi";
                userMeta.append(userName, userTime);
                var userBubble = document.createElement("div");
                userBubble.className = "ai-msg-bubble";
                userBubble.textContent = val;
                userBody.append(userMeta, userBubble);
                pendingMessage.append(userBody);

                stream.append(pendingMessage, thinking.element);
                stream.scrollTop = stream.scrollHeight;
                thinkingTimer = startThinkingTimer(thinking.time);
            }

            // Chặn gửi lặp, dọn ô nhập và hiện tiến trình trong lúc server chờ model.
            isSubmittingMessage = true;
            msgInput.disabled = true;
            if (sendButton) {
                sendButton.disabled = true;
                sendButton.textContent = "Đang nghĩ...";
            }
            msgInput.value = "";
            autoResizeTextarea(msgInput);

            fetch(composerForm.action, {
                method: "POST",
                body: formData,
                credentials: "same-origin"
            }).then(function (response) {
                if (thinkingTimer) clearInterval(thinkingTimer);

                if (response.redirected) {
                    window.location.assign(response.url);
                    return;
                }

                if (!response.ok) {
                    throw new Error("HTTP " + response.status);
                }

                // Validation server trả lại trực tiếp trang form thay vì redirect.
                return response.text().then(function (html) {
                    document.open();
                    document.write(html);
                    document.close();
                });
            }).catch(function () {
                if (thinkingTimer) clearInterval(thinkingTimer);
                thinking.element.remove();
                if (pendingMessage) pendingMessage.remove();
                msgInput.disabled = false;
                msgInput.value = val;
                autoResizeTextarea(msgInput);
                isSubmittingMessage = false;
                if (sendButton) {
                    sendButton.disabled = false;
                    sendButton.innerHTML = originalButtonText;
                }
                if (clientError) {
                    clientError.textContent = "Không gửi được tin nhắn. Hãy kiểm tra kết nối mạng hoặc cấu hình Gemini API rồi thử lại.";
                    clientError.hidden = false;
                }
            });
        });
    }

    // Nếu trang được mở lại và SQL cho biết tin nhắn cuối chưa có phản hồi,
    // gửi tiếp prompt đã lưu (tối đa 1 lần cho mỗi tin nhắn để tránh vòng lặp tải trang khi API lỗi).
    var isPausedQuery = window.location.search.indexOf("paused=true") !== -1;
    if (stream && stream.dataset.pendingAiReply === "true" && !isPausedQuery && composerForm && msgInput) {
        var conversationId = stream.dataset.conversationId;
        var latestMsgId = stream.dataset.latestMsgId || "0";
        var resumeLockKey = "lifehub.ai.resumed." + conversationId + "." + latestMsgId;
        var alreadyTried = false;
        try {
            alreadyTried = sessionStorage.getItem(resumeLockKey) === "1";
            if (!alreadyTried) sessionStorage.setItem(resumeLockKey, "1");
        } catch { /* bỏ qua nếu storage bị chặn */ }

        if (!alreadyTried) {
            var resumeUrl = stream.dataset.resumeUrl;
            var resumeThinking = createThinkingIndicator();
            var resumeTimer = startThinkingTimer(resumeThinking.time);
            var resumeButton = composerForm.querySelector('button[type="submit"]');

            stream.append(resumeThinking.element);
            stream.scrollTop = stream.scrollHeight;
            msgInput.disabled = true;
            if (resumeButton) {
                resumeButton.disabled = true;
                resumeButton.textContent = "Đang nghĩ...";
            }

            var resumeData = new FormData(composerForm);
            resumeData.set("ConversationId", conversationId);

            fetch(resumeUrl, {
                method: "POST",
                body: resumeData,
                credentials: "same-origin"
            }).then(function (response) {
                clearInterval(resumeTimer);
                if (response.redirected) {
                    window.location.assign(response.url);
                    return;
                }

                if (!response.ok) {
                    throw new Error("HTTP " + response.status);
                }

                return response.text().then(function (html) {
                    document.open();
                    document.write(html);
                    document.close();
                });
            }).catch(function () {
                clearInterval(resumeTimer);
                resumeThinking.element.remove();
                msgInput.disabled = false;
                if (resumeButton) {
                    resumeButton.disabled = false;
                    resumeButton.textContent = "Gửi →";
                }
                if (clientError) {
                    clientError.textContent = "Chưa thể tiếp tục xử lý prompt đã lưu. Hãy kiểm tra kết nối Gemini API rồi tải lại hội thoại.";
                    clientError.hidden = false;
                }
            });
        }
    }

    // 6. Kiểm tra hợp lệ tiếng Việt cho form trong Modal qua helper dùng chung
    if (window.LifeHub && typeof window.LifeHub.markRequiredLabels === "function") {
        window.LifeHub.markRequiredLabels(page);
    }
    var renameForm = page.querySelector('[data-validate="rename-conv"]');
    if (renameForm) {
        renameForm.addEventListener("submit", function (e) {
            if (window.LifeHub && typeof window.LifeHub.validateForm === "function" && !window.LifeHub.validateForm(renameForm)) {
                e.preventDefault();
                return;
            }
            var titleEl = renameForm.querySelector('input[name="Title"]');
            var errEl = renameForm.querySelector("[data-form-error]");
            var val = titleEl ? titleEl.value.trim() : "";
            if (!val) {
                e.preventDefault();
                if (errEl) {
                    errEl.textContent = "Vui lòng nhập tiêu đề cuộc trò chuyện.";
                    errEl.hidden = false;
                }
                if (titleEl) titleEl.focus();
            } else if (val.length > 150) {
                e.preventDefault();
                if (errEl) {
                    errEl.textContent = "Tiêu đề cuộc trò chuyện không được vượt quá 150 ký tự.";
                    errEl.hidden = false;
                }
                if (titleEl) titleEl.focus();
            }
        });
    }
})();
