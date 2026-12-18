/* ============================================================================
   LIFEHUB — KỊCH BẢN HƯỚNG DẪN ĐA TRANG CHI TIẾT (13 PHẦN USER + 7 PHẦN ADMIN)
   - Mỗi bước (step) có:
     + url: đường dẫn trang của bước đó (khi khác trang hiện tại, engine tự nhảy sang!)
     + selector: phần tử được khoét sáng Spotlight (mảng = ưu tiên tìm từ trái qua phải)
     + title & desc: tiêu đề và giải thích tiếng Việt ngắn gọn, dễ hiểu
     + captureDynamic (tùy chọn): bắt URL chi tiết đầu tiên đang có trên danh sách
     + fallbackUrl (tùy chọn): URL xem trước dữ liệu mẫu nếu chưa có bản ghi thật
     + requiresDynamicUrl (tùy chọn): chỉ chạy nếu trang trước bắt được URL chi tiết
     + permissionPart (chỉ dùng cho Admin): lọc theo quyền chi tiết của Admin cấp dưới
   ============================================================================ */
(function (w) {
    w.LifeHubTourData = {
        // ====================================================================
        // PHẦN DÀNH CHO NGƯỜI DÙNG — USER (13 PHẦN)
        // ====================================================================
        user: [
            // ----------------------------------------------------------------
            // PHẦN 1: DẠO VÒNG TỔNG QUAN QUA DASHBOARD + 11 PHÂN HỆ + THÔNG BÁO & CÀI ĐẶT
            // ----------------------------------------------------------------
            {
                id: 'overview',
                badge: 'Phần 1/13 · Tổng quan toàn hệ thống',
                title: 'Tổng quan hệ thống (Sơ lược 12 mục)',
                summary: 'Dạo 1 vòng qua Dashboard, tất cả 11 phân hệ chính, Thông báo và Cài đặt.',
                url: '/Dashboard',
                steps: [
                    {
                        url: '/Dashboard',
                        selector: '.dash-heading',
                        title: '1. Tổng quan LifeHub (Dashboard)',
                        desc: 'Đây là màn hình trung tâm hiển thị lời chào theo giờ, nhắc nhở việc quá hạn và các nút tạo nhanh Lịch / Sự kiện / Công việc.'
                    },
                    {
                        url: '/Dashboard',
                        selector: ['#lhSearchOpen', '.lh-search-trigger'],
                        title: 'Tìm kiếm nhanh toàn hệ thống (Ctrl + K)',
                        desc: 'Dùng thanh tìm kiếm này hoặc nhấn Ctrl + K ở mọi trang để tìm nhanh môn học, công việc, dự án, ghi chú hay giao dịch.'
                    },
                    {
                        url: '/Dashboard',
                        selector: ['.dash-summary', '.page-content'],
                        title: '4 thẻ chỉ số hôm nay của bạn',
                        desc: 'Xem nhanh việc chờ xử lý, sự kiện sắp tới, thói quen hôm nay và hạn chót trong 48 giờ. Nhấp vào thẻ để nhảy thẳng sang phân hệ đó.'
                    },
                    {
                        url: '/Dashboard',
                        selector: ['#dashWeekSection', '.dash-grid'],
                        title: 'Việc ưu tiên & Hiệu suất 7 ngày',
                        desc: 'Tick hoàn thành việc ưu tiên ngay tại đây và bấm từng cột/ngày trong biểu đồ để xem điểm năng suất tuần.'
                    },
                    {
                        url: '/Study',
                        selector: ['.study-heading', '.page-content'],
                        title: '2. Phân hệ Học tập',
                        desc: 'Nơi quản lý Học kỳ, Môn học, Thời khóa biểu tuần (tự chặn trùng giờ), Bài tập, Điểm số GPA và Tài liệu môn học.'
                    },
                    {
                        url: '/Task',
                        selector: ['.task-heading', '.page-content'],
                        title: '3. Phân hệ Công việc (Hỗ trợ AI nhập việc)',
                        desc: 'Theo dõi việc cá nhân, việc từ dự án và bảng Kanban kéo thả. Bạn có thể bấm "✦ Nhập việc từ Zalo / Tin nhắn" để AI tự tách & thêm việc, không cần nhập tay từng mục.'
                    },
                    {
                        url: '/Project',
                        selector: ['.project-heading', '.page-content'],
                        title: '4. Phân hệ Dự án nhóm',
                        desc: 'Tạo dự án làm việc nhóm, mời thành viên qua Email, phân quyền Manager/Member, chia cột mốc và theo dõi tiến độ.'
                    },
                    {
                        url: '/Time',
                        selector: ['.time-heading', '.page-content'],
                        title: '5. Phân hệ Lịch và thời gian',
                        desc: 'Hội tụ lịch học, sự kiện cá nhân, hạn chót công việc về cùng 1 lịch trình kèm đồng hồ tập trung Pomodoro.'
                    },
                    {
                        url: '/Finance',
                        selector: ['.finance-heading', '.page-content'],
                        title: '6. Phân hệ Tài chính cá nhân',
                        desc: 'Quản lý nhiều ví tiền, ghi chép thu/chi, đặt hạn mức ngân sách tháng, mục tiêu tiết kiệm và biểu đồ dòng tiền.'
                    },
                    {
                        url: '/Goal',
                        selector: ['.goal-heading', '.page-content'],
                        title: '7. Phân hệ Mục tiêu (OKR)',
                        desc: 'Đặt mục tiêu ngắn/dài hạn, chia nhỏ Kết quả then chốt (Key Results) để tự động tính phần trăm tiến độ.'
                    },
                    {
                        url: '/Habit',
                        selector: ['.habit-heading', '.page-content'],
                        title: '8. Phân hệ Thói quen',
                        desc: 'Check-in thói quen hằng ngày, giữ chuỗi Streak liên tiếp và theo dõi bản đồ nhiệt (Heatmap) từng tháng.'
                    },
                    {
                        url: '/Knowledge',
                        selector: ['.know-heading', '.page-content'],
                        title: '9. Kiến thức & Tài liệu',
                        desc: 'Soạn ghi chú Rich-text, tổ chức thư mục đa cấp, tìm nhanh bằng phím "/" và lưu tài liệu lên Google Drive.'
                    },
                    {
                        url: '/Lifestyle',
                        selector: ['.life-heading', '.page-content'],
                        title: '10. Sinh hoạt cá nhân',
                        desc: 'Ghi nhận giấc ngủ, vận động, nước uống, cân nặng, xây dựng routine lặp theo thứ và dùng AI gợi ý thực đơn – lịch tập theo ngân sách ăn uống.'
                    },
                    {
                        url: '/AI',
                        selector: ['.ai-heading', '.page-content'],
                        title: '11. Trợ lý AI tự động thêm việc & lập lịch',
                        desc: 'Bạn không cần tự bấm thêm từng mục: chỉ cần nhắn yêu cầu tự nhiên hoặc dán tin nhắn giao việc từ Zalo, Trợ lý AI sẽ tự tạo Công việc, Lịch, Mục tiêu hay Giao dịch giúp bạn.'
                    },
                    {
                        url: '/Report',
                        selector: ['.report-heading', '.page-content'],
                        title: '12. Thống kê & Báo cáo',
                        desc: '7 báo cáo chuyên sâu bằng biểu đồ SVG theo kỳ (7 ngày – 12 tháng), hỗ trợ xuất file CSV mở Excel và in PDF.'
                    },
                    {
                        url: '/Notification',
                        selector: ['.notification-heading', '.page-content'],
                        title: '13a. Trung tâm Thông báo',
                        desc: 'Theo dõi toàn bộ nhắc nhở hạn chót, lời mời dự án, phản hồi từ Admin và đánh dấu đã đọc theo từng phân hệ.'
                    },
                    {
                        url: '/Settings',
                        selector: ['.settings-head', '.page-content'],
                        title: '13b. Trung tâm Cài đặt & Hướng dẫn',
                        desc: 'Tùy chỉnh hồ sơ, giao diện Sáng/Tối, bảo mật OTP, điểm danh Thành tựu và mở lại 13 phần hướng dẫn chi tiết bất cứ lúc nào.'
                    }
                ]
            },

            // ----------------------------------------------------------------
            // PHẦN 2: CHI TIẾT HỌC TẬP (7 VIEW CON - 16 BƯỚC)
            // ----------------------------------------------------------------
            {
                id: 'study',
                badge: 'Phần 2/13 · Học tập (Chi tiết)',
                title: 'Học tập (7 màn hình con)',
                summary: 'Đi qua Tổng quan, Học kỳ, Môn học, Thời khóa biểu, Bài tập, Điểm số & Tài liệu.',
                url: '/Study',
                steps: [
                    {
                        url: '/Study',
                        selector: '.study-heading .heading-actions',
                        title: 'Tạo nhanh Môn học & Bài tập',
                        desc: 'Từ trang Tổng quan Học tập, bấm hai nút này để mở popup thêm môn học hoặc bài tập mới mà không cần chuyển trang.'
                    },
                    {
                        url: '/Study',
                        selector: '.study-summary',
                        title: '4 chỉ số học tập nổi bật',
                        desc: 'Hiển thị GPA hiện tại (thang 4), tổng tín chỉ đang học, số bài tập chưa nộp và đếm ngược ngày đến kỳ thi gần nhất.'
                    },
                    {
                        url: '/Study',
                        selector: '.study-grid .study-card',
                        title: 'Thời khóa biểu tuần thu gọn',
                        desc: 'Xem nhanh lịch học trong tuần, nhấp vào từng ngày để mở chi tiết phòng học và giờ học.'
                    },
                    {
                        url: '/Study/Semesters',
                        selector: '.study-heading',
                        title: 'Quản lý Học kỳ',
                        desc: 'Chuyển sang trang Học kỳ: nơi tạo các học kỳ theo năm học và đánh dấu học kỳ nào đang là "Học kỳ hiện tại".'
                    },
                    {
                        url: '/Study/Semesters',
                        selector: ['.study-summary', '.study-page'],
                        title: 'Theo dõi tổng kết từng học kỳ',
                        desc: 'Mỗi học kỳ lưu riêng danh sách môn học, số tín chỉ và GPA mục tiêu để dễ đối chiếu qua từng kỳ.'
                    },
                    {
                        url: '/Study/Courses',
                        selector: '.study-heading .heading-actions',
                        title: 'Trang Môn học & Khóa học',
                        desc: 'Tại đây bạn có thể đổi nhanh học kỳ đang xem hoặc thêm môn học với mã môn, số tín chỉ, giảng viên và điểm mục tiêu.'
                    },
                    {
                        url: '/Study/Courses',
                        selector: ['.study-filter-bar', '.study-summary'],
                        title: 'Lọc môn Đang học / Hoàn thành',
                        desc: 'Dùng các chip lọc hoặc ô tìm kiếm để xem các môn đang học, đã hoàn thành hoặc lọc theo học kỳ.'
                    },
                    {
                        url: '/Study/Schedule',
                        selector: '.study-heading',
                        title: 'Trang Thời khóa biểu chi tiết',
                        desc: 'Hiển thị đầy đủ lưới lịch học từ Thứ 2 đến Chủ nhật, hỗ trợ thêm buổi học và tự động chặn trùng giờ học.'
                    },
                    {
                        url: '/Study/Schedule',
                        selector: ['.study-page .study-card', '.study-page'],
                        title: 'Kiểm tra lịch rảnh & phòng học',
                        desc: 'Nhấp vào từng tiết học để xem giảng viên, phòng học hoặc chỉnh sửa/xóa buổi học dễ dàng.'
                    },
                    {
                        url: '/Study/Assignments',
                        selector: '.study-heading .heading-actions',
                        title: 'Trang Bài tập & Kỳ thi',
                        desc: 'Quản lý toàn bộ bài tập, đồ án và lịch thi; hỗ trợ đính kèm tài liệu qua Google Drive.'
                    },
                    {
                        url: '/Study/Assignments',
                        selector: ['.study-toolbar', '.study-summary'],
                        title: 'Lọc theo môn & Đánh dấu đã nộp',
                        desc: 'Lọc bài tập theo từng môn học, theo dõi bài quá hạn/chưa nộp và cập nhật điểm sau khi hoàn thành.'
                    },
                    {
                        url: '/Study/Grades',
                        selector: '.study-summary',
                        title: 'Trang Điểm số & GPA',
                        desc: 'Hiển thị GPA học kỳ thang 4, GPA mục tiêu, tổng tín chỉ đã có điểm và số môn đang đạt kỳ vọng.'
                    },
                    {
                        url: '/Study/Grades',
                        selector: ['.grade-chart', '.study-card'],
                        title: 'Biểu đồ điểm Hiện tại vs Mục tiêu',
                        desc: 'So sánh trực quan điểm hiện tại (thang 10) với điểm mục tiêu của từng môn học đang theo.'
                    },
                    {
                        url: '/Study/Grades',
                        selector: ['.grade-list', '.study-page'],
                        title: 'Chi tiết đầu điểm theo trọng số',
                        desc: 'Mở từng môn để nhập điểm chuyên cần, giữa kỳ, cuối kỳ theo % trọng số — hệ thống tự tính điểm tổng kết.'
                    },
                    {
                        url: '/Study/Documents',
                        selector: '.study-heading',
                        title: 'Kho Tài liệu môn học',
                        desc: 'Tập trung toàn bộ slide, đề cương và tài liệu học tập của từng môn.'
                    },
                    {
                        url: '/Study/Documents',
                        selector: ['.study-page .study-card', '.study-page'],
                        title: 'Upload an toàn & Tìm tài liệu',
                        desc: 'Lưu trữ tệp cục bộ an toàn ngoài thư mục tĩnh hoặc gắn link tham khảo cho từng môn học.'
                    }
                ]
            },

            // ----------------------------------------------------------------
            // PHẦN 3: CHI TIẾT CÔNG VIỆC (3 VIEW CON - 10 BƯỚC)
            // ----------------------------------------------------------------
            {
                id: 'task',
                badge: 'Phần 3/13 · Công việc (Chi tiết)',
                title: 'Công việc (Tổng quan, Zalo AI, Kanban & Danh mục)',
                summary: 'Từ tạo việc thủ công, dán tin nhắn Zalo cho AI tách việc đến Bảng Kanban 4 cột và Danh mục.',
                url: '/Task',
                steps: [
                    {
                        url: '/Task',
                        selector: '[data-open-zalo-import]',
                        title: 'Dán tin nhắn Zalo để AI tự thêm việc',
                        desc: 'Không cần tự gõ từng việc: bấm nút này, dán đoạn chat giao việc từ Zalo để AI tự tách tiêu đề, deadline, ưu tiên, xem trước rồi lưu hàng loạt.'
                    },
                    {
                        url: '/Task',
                        selector: '.task-heading .heading-actions',
                        title: 'Tạo công việc & Mở bảng Kanban',
                        desc: 'Nhấn "+ Thêm công việc" để tạo việc mới thủ công hoặc bấm "Xem danh sách công việc" để vào bảng Kanban.'
                    },
                    {
                        url: '/Task',
                        selector: '.task-summary',
                        title: '4 chỉ số khối lượng công việc',
                        desc: 'Theo dõi tổng công việc, đang thực hiện, đã hoàn thành và công việc bị quá hạn cần xử lý trước.'
                    },
                    {
                        url: '/Task',
                        selector: '.task-overview-page .task-card',
                        title: 'Phân loại nguồn công việc',
                        desc: 'Phân tách rõ công việc cá nhân, việc được giao và việc thuộc dự án nhóm.'
                    },
                    {
                        url: '/Task/Task',
                        selector: '.task-scope-filter',
                        title: 'Lọc phạm vi công việc',
                        desc: 'Chuyển nhanh giữa Tất cả, Cá nhân, Được giao hoặc Việc thuộc Dự án.'
                    },
                    {
                        url: '/Task/Task',
                        selector: '.task-toolbar',
                        title: 'Thanh tìm kiếm & Bộ lọc đa chiều',
                        desc: 'Tìm theo tên/mô tả hoặc lọc kết hợp theo Hạn chót, Mức ưu tiên, Dự án và Danh mục.'
                    },
                    {
                        url: '/Task/Task',
                        selector: '.task-kanban-board',
                        title: 'Bảng Kanban 4 cột kéo thả',
                        desc: 'Kéo thả thẻ công việc giữa 4 cột: Cần làm → Đang làm → Chờ duyệt → Đã hoàn thành; hệ thống tự lưu trạng thái qua AJAX.'
                    },
                    {
                        url: '/Task/Task',
                        selector: ['.task-item', '.task-kanban-column'],
                        title: 'Xem chi tiết, bình luận & việc con',
                        desc: 'Nhấp vào bất kỳ thẻ công việc nào để chỉnh sửa hạn chót, gắn tag hoặc trao đổi bình luận.'
                    },
                    {
                        url: '/Task/Category',
                        selector: '.task-heading',
                        title: 'Trang Danh mục công việc',
                        desc: 'Tạo và quản lý các danh mục riêng (Học tập, Cá nhân, Việc nhà...) kèm màu sắc nhận diện.'
                    },
                    {
                        url: '/Task/Category',
                        selector: ['.task-page', '.task-heading'],
                        title: 'Sắp xếp & Phân nhóm khoa học',
                        desc: 'Mỗi danh mục giúp bạn lọc nhanh các công việc liên quan trên bảng Kanban.'
                    }
                ]
            },

            // ----------------------------------------------------------------
            // PHẦN 4: CHI TIẾT DỰ ÁN NHÓM (3 VIEW CON - 9 BƯỚC)
            // ----------------------------------------------------------------
            // PHẦN 4: CHI TIẾT DỰ ÁN NHÓM (TỔNG QUAN, DANH SÁCH & CHI TIẾT MẪU/THẬT - 10 BƯỚC)
            // ----------------------------------------------------------------
            {
                id: 'project',
                badge: 'Phần 4/13 · Dự án (Chi tiết)',
                title: 'Dự án nhóm (Tổng quan, Danh sách & Chi tiết)',
                summary: 'Từ tạo dự án, lọc danh sách đến trang chi tiết cột mốc, thành viên và Kanban nhóm (tự mở bản mẫu nếu chưa có dự án).',
                url: '/Project',
                steps: [
                    {
                        url: '/Project',
                        selector: '#createProjectBtn',
                        title: 'Tạo không gian Dự án mới',
                        desc: 'Bấm "+ Tạo dự án" để đặt tên, mã dự án, ngày bắt đầu, hạn chót và mô tả mục tiêu chung của nhóm.'
                    },
                    {
                        url: '/Project',
                        selector: '.project-summary',
                        title: '4 chỉ số quy mô dự án',
                        desc: 'Theo dõi tổng dự án, dự án đang chạy, dự án hoàn thành và tổng số thành viên đang cộng tác.'
                    },
                    {
                        url: '/Project',
                        selector: '.project-block',
                        title: 'Dự án cần chú ý',
                        desc: 'Liệt kê các dự án đã quá hạn hoặc còn không quá 7 ngày đến hạn chót để nhóm ưu tiên hoàn thành.'
                    },
                    {
                        url: '/Project/All',
                        selector: '.project-toolbar',
                        title: 'Trang Tất cả dự án & Bộ lọc',
                        desc: 'Tìm kiếm theo tên/mã dự án, lọc theo vai trò (Manager/Member/Viewer), sắp xếp theo hạn chót và đổi kiểu xem Lưới/Danh sách.',
                        captureDynamic: { key: 'projectDetail', selector: 'a[href*="/Project/Details/"]', attr: 'href' }
                    },
                    {
                        url: '/Project/All',
                        selector: '.project-chips',
                        title: 'Lọc theo trạng thái dự án',
                        desc: 'Lọc nhanh các dự án Đang chuẩn bị, Đang chạy, Hoàn thành hoặc Tạm dừng.'
                    },
                    {
                        dynamicKey: 'projectDetail',
                        fallbackUrl: '/Project/TourPreview',
                        selector: ['.detail-stats', '.project-heading'],
                        title: 'Không gian chi tiết & Tiến độ Dự án',
                        desc: 'Nếu chưa có dự án, hệ thống tự mở bản minh họa để bạn xem trước % tiến độ tự động, số nhiệm vụ hoàn thành và hạn chót.'
                    },
                    {
                        dynamicKey: 'projectDetail',
                        fallbackUrl: '/Project/TourPreview',
                        selector: ['.ws-tabs', '.project-page'],
                        title: '6 khu vực làm việc của Dự án',
                        desc: 'Thanh tab chuyển nhanh giữa Tổng quan, Bảng Kanban, Danh sách công việc, Cột mốc, Thành viên và Nhật ký hoạt động.',
                        beforeEnter: function () {
                            var tab = document.getElementById('tab-overview');
                            if (tab) tab.click();
                        }
                    },
                    {
                        dynamicKey: 'projectDetail',
                        fallbackUrl: '/Project/TourPreview',
                        selector: ['#panel-board', '.project-page'],
                        title: 'Bảng Kanban kéo thả theo trạng thái',
                        desc: 'Kéo thả thẻ nhiệm vụ qua 4 cột Cần làm → Đang làm → Chờ duyệt → Hoàn thành; mở từng thẻ để phân việc con và bình luận.',
                        beforeEnter: function () {
                            var tab = document.getElementById('tab-board');
                            if (tab) tab.click();
                        }
                    },
                    {
                        dynamicKey: 'projectDetail',
                        fallbackUrl: '/Project/TourPreview',
                        selector: ['#panel-milestones', '.project-page'],
                        title: 'Cột mốc quan trọng (Milestones)',
                        desc: 'Đặt các mốc nghiệm thu theo từng giai đoạn và tick hoàn thành để tính tiến độ chung của cả dự án.',
                        beforeEnter: function () {
                            var tab = document.getElementById('tab-milestones');
                            if (tab) tab.click();
                        }
                    },
                    {
                        dynamicKey: 'projectDetail',
                        fallbackUrl: '/Project/TourPreview',
                        selector: ['#panel-members', '.project-page'],
                        title: 'Thành viên, Lời mời & Phân quyền',
                        desc: 'Mời đồng đội qua Email và phân vai trò Manager (quản lý), Member (thực hiện) hoặc Viewer (chỉ xem).',
                        beforeEnter: function () {
                            var tab = document.getElementById('tab-members');
                            if (tab) tab.click();
                        }
                    }
                ]
            },

            // ----------------------------------------------------------------
            // PHẦN 5: CHI TIẾT LỊCH & THỜI GIAN (4 VIEW CON - 11 BƯỚC)
            // ----------------------------------------------------------------
            {
                id: 'time',
                badge: 'Phần 5/13 · Thời gian (Chi tiết)',
                title: 'Lịch và thời gian (4 màn hình con)',
                summary: 'Tổng quan ngày, Lịch tháng/tuần hợp nhất, Sự kiện cá nhân & Đồng hồ Pomodoro.',
                url: '/Time',
                steps: [
                    {
                        url: '/Time',
                        selector: '.time-heading .heading-actions',
                        title: 'Điều hướng ngày & Tạo sự kiện',
                        desc: 'Chọn ngày cần xem lịch trình, mở Lịch đầy đủ hoặc bấm "+ Tạo sự kiện" mới.'
                    },
                    {
                        url: '/Time',
                        selector: '.time-summary',
                        title: '4 chỉ số thời gian trong ngày',
                        desc: 'Tổng hợp số sự kiện, số giờ đã lên lịch, tiến độ hoàn thành và thời gian tập trung Pomodoro.'
                    },
                    {
                        url: '/Time',
                        selector: ['.time-page .time-card', '.time-grid'],
                        title: 'Lịch trình hợp nhất & Phân bổ tuần',
                        desc: 'Tự động gom lịch học, hạn chót công việc, mốc dự án và sự kiện cá nhân về cùng 1 dòng thời gian.'
                    },
                    {
                        url: '/Time/Calendar',
                        selector: '.time-heading',
                        title: 'Trang Lịch cá nhân',
                        desc: 'Xem lịch theo Tháng / Tuần / Ngày với đầy đủ sự kiện đồng bộ màu sắc từ các phân hệ khác.'
                    },
                    {
                        url: '/Time/Calendar',
                        selector: ['.calendar-grid', '.time-page'],
                        title: 'Thao tác trực tiếp trên Lịch',
                        desc: 'Nhấp vào từng ngày hoặc sự kiện trên lịch để xem chi tiết, đánh dấu hoàn thành hoặc cập nhật giờ.'
                    },
                    {
                        url: '/Time/Events',
                        selector: '.time-heading',
                        title: 'Trang Danh sách Sự kiện',
                        desc: 'Quản lý toàn bộ sự kiện họp, học tập, sức khỏe, cá nhân theo bộ lọc loại và trạng thái.'
                    },
                    {
                        url: '/Time/Events',
                        selector: ['.time-page', '.time-heading'],
                        title: 'Tạo & Cập nhật sự kiện hàng loạt',
                        desc: 'Dễ dàng lọc sự kiện sắp tới, sự kiện đã qua và chỉnh sửa địa điểm, ghi chú.'
                    },
                    {
                        url: '/Time/Pomodoro',
                        selector: '.time-summary',
                        title: 'Trang Đồng hồ Pomodoro',
                        desc: 'Theo dõi tổng số phiên tập trung hôm nay, trong tuần và tổng thời gian tích lũy.'
                    },
                    {
                        url: '/Time/Pomodoro',
                        selector: '.pomo-timer-card',
                        title: 'Bộ đếm Tập trung / Nghỉ ngắn / Nghỉ dài',
                        desc: 'Chọn chế độ 25p Tập trung – 5p Nghỉ ngắn – 15p Nghỉ dài rồi nhấn Bắt đầu để đếm ngược.'
                    },
                    {
                        url: '/Time/Pomodoro',
                        selector: '#pomoTarget',
                        title: 'Gắn phiên Pomodoro với Công việc / Môn học',
                        desc: 'Chọn mục tiêu đang làm trước khi bấm Bắt đầu để thống kê chính xác thời gian tập trung cho từng đầu việc.'
                    },
                    {
                        url: '/Time/Pomodoro',
                        selector: ['.pomo-top-grid', '.time-page'],
                        title: 'Lịch sử 30 phiên & Mục tiêu tập trung',
                        desc: 'Mỗi phiên hoàn tất tự động lưu vào SQL Server để vẽ biểu đồ 7 ngày và Top 5 mục tiêu tập trung nhiều nhất.'
                    }
                ]
            },

            // ----------------------------------------------------------------
            // PHẦN 6: CHI TIẾT TÀI CHÍNH (5 VIEW CON - 13 BƯỚC)
            // ----------------------------------------------------------------
            {
                id: 'finance',
                badge: 'Phần 6/13 · Tài chính (Chi tiết)',
                title: 'Tài chính cá nhân (5 màn hình con)',
                summary: 'Tổng quan, Giao dịch thu/chi, Danh mục & Ngân sách, Ví tiền & Quỹ tiết kiệm.',
                url: '/Finance',
                steps: [
                    {
                        url: '/Finance',
                        selector: '.finance-heading .heading-actions',
                        title: 'Lọc tháng & Thêm giao dịch nhanh',
                        desc: 'Chọn tháng muốn thống kê hoặc nhấn "+ Thêm giao dịch" để ghi ngay khoản thu/chi mới.'
                    },
                    {
                        url: '/Finance',
                        selector: '.finance-summary',
                        title: '4 chỉ số tài chính trong tháng',
                        desc: 'Nắm ngay Tổng thu nhập, Tổng chi tiêu, Chênh lệch tháng (Balance) và Tổng tiền Tiết kiệm.'
                    },
                    {
                        url: '/Finance',
                        selector: '.finance-grid',
                        title: 'Biểu đồ Dòng tiền & Phân bổ chi tiêu',
                        desc: 'So sánh thu/chi theo 6 tháng hoặc theo tuần; thanh phân bổ tự cảnh báo vàng (≥80%) và đỏ (≥90%) hạn mức.'
                    },
                    {
                        url: '/Transaction',
                        selector: '.finance-heading',
                        title: 'Trang Quản lý Giao dịch',
                        desc: 'Xem toàn bộ lịch sử giao dịch thu/chi chi tiết kèm ví sử dụng và danh mục tương ứng.'
                    },
                    {
                        url: '/Transaction',
                        selector: ['.finance-toolbar', '.finance-table', '.finance-page'],
                        title: 'Tìm kiếm & Lọc theo ngày / loại',
                        desc: 'Lọc riêng khoản Thu hoặc Chi, lọc khoảng từ ngày – đến ngày và chỉnh sửa/xóa giao dịch dễ dàng.'
                    },
                    {
                        url: '/Category',
                        selector: '.finance-heading',
                        title: 'Trang Danh mục & Ngân sách tháng',
                        desc: 'Tùy biến các nhóm Thu nhập (Lương, Thưởng...) và Chi tiêu (Ăn uống, Học tập, Di chuyển...).'
                    },
                    {
                        url: '/Category',
                        selector: ['.finance-summary', '.finance-page'],
                        title: 'Thiết lập hạn mức Ngân sách',
                        desc: 'Đặt hạn mức tối đa mỗi tháng cho từng danh mục để kiểm soát bội chi hiệu quả.'
                    },
                    {
                        url: '/Wallet',
                        selector: '.finance-summary',
                        title: 'Trang Ví và tài khoản',
                        desc: 'Phân tách Tổng tài sản, Tiền có thể sử dụng (Spendable) và Tiền đang khóa trong Quỹ tiết kiệm.'
                    },
                    {
                        url: '/Wallet',
                        selector: ['.section-tools', '.finance-heading .heading-actions'],
                        title: 'Chuyển tiền giữa các ví',
                        desc: 'Thêm ví Tiền mặt/Ngân hàng mới hoặc bấm "Chuyển tiền" để chuyển khoản nội bộ an toàn giữa các ví.'
                    },
                    {
                        url: '/SavingGoal',
                        selector: '.finance-heading',
                        title: 'Trang Mục tiêu tiết kiệm',
                        desc: 'Tạo các quỹ tiết kiệm riêng (mua thiết bị học tập, du lịch, quỹ dự phòng...) với số tiền đích.'
                    },
                    {
                        url: '/SavingGoal',
                        selector: '.finance-summary',
                        title: 'Đóng góp từ ví vào Quỹ tiết kiệm',
                        desc: 'Nạp tiền định kỳ từ ví chính vào quỹ và theo dõi tỷ lệ hoàn thành từng mục tiêu tiết kiệm.'
                    }
                ]
            },

            // ----------------------------------------------------------------
            // PHẦN 7: CHI TIẾT MỤC TIÊU OKR (5 VIEW CON - 11 BƯỚC)
            // ----------------------------------------------------------------
            {
                id: 'goal',
                badge: 'Phần 7/13 · Mục tiêu OKR (Chi tiết)',
                title: 'Mục tiêu OKR (5 màn hình con)',
                summary: 'Tổng quan, Danh sách mục tiêu, Kết quả then chốt (KR), Tiến độ & Đánh giá.',
                url: '/Goal',
                steps: [
                    {
                        url: '/Goal',
                        selector: '.goal-heading .heading-actions',
                        title: 'Tạo Mục tiêu mới',
                        desc: 'Nhấn "+ Tạo mục tiêu" để đặt mục tiêu theo danh mục (Học tập, Sự nghiệp, Tài chính, Sức khỏe...) và hạn chót.'
                    },
                    {
                        url: '/Goal',
                        selector: '.goal-summary',
                        title: '4 chỉ số Mục tiêu & Key Results',
                        desc: 'Theo dõi tổng mục tiêu, đang chạy, đã hoàn thành và số lượng Kết quả then chốt.'
                    },
                    {
                        url: '/Goal',
                        selector: '.goal-grid',
                        title: 'Gần hạn & Tiến độ trung bình',
                        desc: 'Cảnh báo các mục tiêu sắp tới hạn và thống kê % tiến độ trung bình theo từng danh mục.'
                    },
                    {
                        url: '/Goal/GoalList',
                        selector: '.goal-heading',
                        title: 'Trang Danh sách mục tiêu',
                        desc: 'Xem toàn bộ mục tiêu, lọc theo trạng thái/danh mục và nhấp vào từng mục tiêu để cập nhật.'
                    },
                    {
                        url: '/Goal/GoalList',
                        selector: ['.goal-toolbar', '.goal-page'],
                        title: 'Tìm kiếm & Quản lý OKR',
                        desc: 'Dễ dàng chỉnh sửa mục tiêu, thay đổi trạng thái hoặc xóa mục tiêu không còn phù hợp.'
                    },
                    {
                        url: '/Goal/KeyResult',
                        selector: '.goal-heading .heading-actions',
                        title: 'Trang Kết quả then chốt (Key Results)',
                        desc: 'Chia nhỏ mỗi mục tiêu lớn thành các chỉ số đo lường được (VD: Đọc 12 cuốn sách, Đạt GPA 3.6).'
                    },
                    {
                        url: '/Goal/KeyResult',
                        selector: '.goal-toolbar',
                        title: 'Lọc KR theo Mục tiêu & Tự tính %',
                        desc: 'Mỗi lần bạn cập nhật giá trị đạt được của Key Result, % hoàn thành của mục tiêu cha sẽ tự động cập nhật theo.'
                    },
                    {
                        url: '/Goal/GoalProgress',
                        selector: '.goal-heading',
                        title: 'Trang Tiến độ mục tiêu',
                        desc: 'Phân loại các mục tiêu "Đang tiến triển tốt" và "Chưa đạt kỳ vọng" để điều chỉnh kế hoạch kịp thời.'
                    },
                    {
                        url: '/Goal/GoalProgress',
                        selector: ['.goal-summary', '.goal-page'],
                        title: 'Theo dõi tỷ lệ hoàn thành tổng thể',
                        desc: 'Quan sát nhanh mục tiêu nào đang bám sát tiến độ và mục tiêu nào bị chậm so với mốc thời gian.'
                    },
                    {
                        url: '/Goal/GoalReview',
                        selector: '.goal-heading',
                        title: 'Trang Đánh giá mục tiêu',
                        desc: 'Ghi chép lại nhận xét, bài học rút ra và đánh giá sau từng giai đoạn thực hiện mục tiêu.'
                    },
                    {
                        url: '/Goal/GoalReview',
                        selector: ['.goal-page', '.goal-heading'],
                        title: 'Lưu nhật ký phản hồi bản thân',
                        desc: 'Giúp bạn nhìn lại hành trình phát triển của mỗi mục tiêu qua từng tháng/quý.'
                    }
                ]
            },

            // ----------------------------------------------------------------
            // PHẦN 8: CHI TIẾT THÓI QUEN (5 VIEW CON - 11 BƯỚC)
            // ----------------------------------------------------------------
            {
                id: 'habit',
                badge: 'Phần 8/13 · Thói quen (Chi tiết)',
                title: 'Thói quen (5 màn hình con)',
                summary: 'Tổng quan, Danh sách thói quen, Check-in, Chuỗi Streak & Thống kê biểu đồ.',
                url: '/Habit',
                steps: [
                    {
                        url: '/Habit',
                        selector: '.habit-heading .heading-actions',
                        title: 'Tạo Thói quen mới',
                        desc: 'Đặt thói quen mới theo chu kỳ hằng ngày/tuần/tháng kèm màu sắc, giờ nhắc nhở và mục tiêu liên kết.'
                    },
                    {
                        url: '/Habit',
                        selector: '.habit-summary',
                        title: 'Tỷ lệ hôm nay & Streak kỷ lục',
                        desc: 'Hiển thị số thói quen đang bật, đã xong hôm nay, tỷ lệ % và chuỗi ngày liên tiếp dài nhất.'
                    },
                    {
                        url: '/Habit',
                        selector: ['.habit-grid .habit-card', '.habit-stack'],
                        title: 'Check-in nhanh & Nhắc giữ chuỗi',
                        desc: 'Tick hoàn thành ngay các thói quen hôm nay và ưu tiên những thói quen sắp đứt chuỗi.'
                    },
                    {
                        url: '/Habit/HabitList',
                        selector: '.habit-heading',
                        title: 'Trang Danh sách thói quen',
                        desc: 'Quản lý tất cả thói quen (đang bật & tạm ngưng), chỉnh sửa tần suất hoặc chỉ tiêu mỗi kỳ.'
                    },
                    {
                        url: '/Habit/HabitList',
                        selector: ['.habit-toolbar', '.habit-page'],
                        title: 'Bật / Tạm dừng thói quen linh hoạt',
                        desc: 'Tìm kiếm, lọc theo chu kỳ thực hiện và tùy chỉnh chi tiết từng thói quen.'
                    },
                    {
                        url: '/Habit/HabitTracking',
                        selector: '.habit-heading',
                        title: 'Trang Check-in chi tiết',
                        desc: 'Ghi nhận số lượng hoàn thành (VD: 2/2 lít nước, 30/30 phút đọc sách) và thêm ghi chú cảm nhận từng ngày.'
                    },
                    {
                        url: '/Habit/HabitTracking',
                        selector: ['.habit-page', '.habit-heading'],
                        title: 'Chuyển ngày check-in bổ sung',
                        desc: 'Hỗ trợ chọn ngày trước đó để check-in bù nếu hôm qua bạn quên đánh dấu.'
                    },
                    {
                        url: '/Habit/HabitStreak',
                        selector: '.habit-summary',
                        title: 'Trang Chuỗi duy trì (Streak)',
                        desc: 'Thống kê streak hiện tại, streak dài nhất mọi thời đại và số thói quen đang giữ chuỗi.'
                    },
                    {
                        url: '/Habit/HabitStreak',
                        selector: ['.streak-card', '.habit-page'],
                        title: 'Bản đồ nhiệt 30 ngày (Heatmap)',
                        desc: 'Nhìn vào các ô màu 30 ngày gần nhất của từng thói quen để thấy mức độ đều đặn và nhấp "Chi tiết" để xem phân tích.'
                    },
                    {
                        url: '/Habit/HabitStatistics',
                        selector: '.habit-heading',
                        title: 'Trang Thống kê thói quen',
                        desc: 'Phân tích tỷ lệ hoàn thành thói quen theo khung 7 ngày, 30 ngày và 90 ngày.'
                    },
                    {
                        url: '/Habit/HabitStatistics',
                        selector: ['.habit-page', '.habit-heading'],
                        title: 'Biểu đồ hiệu suất duy trì',
                        desc: 'Xác định ngày nào trong tuần bạn hay bỏ sót thói quen nhất để sắp xếp lại giờ nhắc phù hợp.'
                    }
                ]
            },

            // ----------------------------------------------------------------
            // PHẦN 9: CHI TIẾT KIẾN THỨC & TÀI LIỆU (5 VIEW CON - 11 BƯỚC)
            // ----------------------------------------------------------------
            {
                id: 'knowledge',
                badge: 'Phần 9/13 · Kiến thức (Chi tiết)',
                title: 'Kiến thức & Tài liệu (5 màn hình con)',
                summary: 'Tổng quan, Ghi chú, Trình soạn thảo Rich-text, Danh mục thư mục & Google Drive.',
                url: '/Knowledge',
                steps: [
                    {
                        url: '/Knowledge',
                        selector: '.know-heading .heading-actions',
                        title: 'Tạo Ghi chú & Tải tài liệu',
                        desc: 'Bắt đầu viết ghi chú mới bằng trình soạn thảo Rich-text hoặc tải tệp tài liệu lên thư viện.'
                    },
                    {
                        url: '/Knowledge',
                        selector: '.know-search',
                        title: 'Tìm kiếm tức thì với phím "/"',
                        desc: 'Ở Không gian kiến thức, nhấn phím "/" để nhảy thẳng vào ô tìm kiếm tiêu đề, nội dung ghi chú và tài liệu.'
                    },
                    {
                        url: '/Knowledge',
                        selector: ['.know-summary', '.know-grid'],
                        title: 'Chỉ số & Ghi chú gần đây',
                        desc: 'Xem tổng số ghi chú, ghi chú đã ghim, danh mục và nhấp vào từng ghi chú để xem nhanh tóm tắt.'
                    },
                    {
                        url: '/Knowledge/Notes',
                        selector: '.know-heading',
                        title: 'Trang Thư viện Ghi chú',
                        desc: 'Duyệt toàn bộ ghi chú dưới dạng thẻ hoặc danh sách, lọc theo danh mục, thẻ #tag hoặc ghi chú đã ghim.'
                    },
                    {
                        url: '/Knowledge/Notes',
                        selector: ['.know-toolbar', '.know-page', '.knowledge-page'],
                        title: 'Tìm kiếm & Ghim ghi chú quan trọng',
                        desc: 'Ghim các ghi chú hay dùng lên đầu danh sách để mở lại chỉ với 1 cú nhấp.'
                    },
                    {
                        url: '/Knowledge/Editor',
                        selector: '.know-heading',
                        title: 'Trình soạn thảo Rich-text',
                        desc: 'Soạn thảo định dạng tiêu đề, in đậm/nghiêng, danh sách, code block, gắn danh mục và thêm #tag tìm kiếm.'
                    },
                    {
                        url: '/Knowledge/Editor',
                        selector: ['.knowledge-page form', '.knowledge-page'],
                        title: 'Lưu & Bảo vệ nội dung an toàn',
                        desc: 'Nội dung HTML được lọc XSS tự động khi lưu để đảm bảo an toàn tuyệt đối.'
                    },
                    {
                        url: '/Knowledge/Categories',
                        selector: '.know-heading',
                        title: 'Trang Danh mục thư mục (Tree)',
                        desc: 'Tổ chức cây thư mục cha – con phân cấp cho ghi chú của bạn theo từng môn học hoặc chủ đề.'
                    },
                    {
                        url: '/Knowledge/Categories',
                        selector: ['.knowledge-page', '.know-heading'],
                        title: 'Quản lý cấu trúc thư mục',
                        desc: 'Tạo thư mục mới, đổi tên hoặc gom nhóm các ghi chú có liên quan.'
                    },
                    {
                        url: '/Knowledge/Documents',
                        selector: '.upload-zone',
                        title: 'Trang Thư viện Tài liệu & Google Drive',
                        desc: 'Kéo thả hoặc chọn tệp để tải trực tiếp lên Google Drive cá nhân của bạn (hỗ trợ PDF, Word, Excel, PowerPoint, Ảnh).'
                    },
                    {
                        url: '/Knowledge/Documents',
                        selector: '.know-chips',
                        title: 'Lọc tài liệu theo phân hệ & định dạng',
                        desc: 'Lọc nhanh tài liệu thuộc Học tập, Dự án, Công việc hoặc theo loại file PDF/Word/Excel.'
                    }
                ]
            },

            // ----------------------------------------------------------------
            // PHẦN 10: CHI TIẾT SINH HOẠT CÁ NHÂN (4 VIEW CON - 10 BƯỚC)
            // ----------------------------------------------------------------
            {
                id: 'lifestyle',
                badge: 'Phần 10/13 · Sinh hoạt (Chi tiết)',
                title: 'Sinh hoạt cá nhân (4 màn hình con)',
                summary: 'Tổng quan, Nhật ký Giấc ngủ, Hoạt động thể chất & Kế hoạch sinh hoạt theo thứ.',
                url: '/Lifestyle',
                steps: [
                    {
                        url: '/Lifestyle',
                        selector: '[data-open="healthSuggestModal"]',
                        title: 'Gợi ý Thực đơn & Sinh hoạt theo Ngân sách',
                        desc: 'Chọn mục tiêu sức khỏe (giảm cân, giữ dáng...) và mức chi ăn uống khả dụng từ Tài chính; AI sẽ gợi ý thực đơn, kcal và lịch tập để áp dụng 1 chạm.'
                    },
                    {
                        url: '/Lifestyle',
                        selector: '.life-heading .heading-actions',
                        title: 'Chọn ngày & Ghi nhận nhanh',
                        desc: 'Chuyển đổi ngày bằng mũi tên hoặc bấm "+ Ghi nhận hoạt động" để cập nhật sinh hoạt hôm nay.'
                    },
                    {
                        url: '/Lifestyle',
                        selector: '.life-summary',
                        title: '4 chỉ số Sức khỏe & Kế hoạch',
                        desc: 'Theo dõi giấc ngủ gần nhất, phút vận động trong ngày và số hoạt động đã hoàn thành theo kế hoạch.'
                    },
                    {
                        url: '/Lifestyle',
                        selector: '[aria-labelledby="todayPlanTitle"]',
                        title: 'Tick hoàn thành Kế hoạch sinh hoạt',
                        desc: 'Bấm trực tiếp vào vòng tròn trước mỗi khung giờ (chạy bộ, uống nước, đọc sách...) để đánh dấu đã xong.'
                    },
                    {
                        url: '/Lifestyle/Sleep',
                        selector: '.life-heading',
                        title: 'Trang Nhật ký Giấc ngủ',
                        desc: 'Ghi nhận giờ đi ngủ, giờ thức dậy (hỗ trợ ngủ qua đêm) và chất lượng giấc ngủ so với mốc khuyến nghị 8 giờ.'
                    },
                    {
                        url: '/Lifestyle/Sleep',
                        selector: ['.life-summary', '.life-page'],
                        title: 'Biểu đồ & Xu hướng giấc ngủ',
                        desc: 'Theo dõi độ đều đặn của giờ ngủ – dậy qua từng ngày để cải thiện năng lượng học tập và làm việc.'
                    },
                    {
                        url: '/Lifestyle/Activity',
                        selector: '.life-heading',
                        title: 'Trang Hoạt động thể chất & Chỉ số cơ thể',
                        desc: 'Lưu lại loại hình thể thao, số phút vận động, bổ sung nhanh +250ml nước uống, cân nặng và tâm trạng.'
                    },
                    {
                        url: '/Lifestyle/Activity',
                        selector: ['.life-summary', '.life-page'],
                        title: 'So sánh mức vận động theo tuần',
                        desc: 'Đối chiếu tổng phút vận động tuần này với tuần trước để giữ nhịp sống năng động.'
                    },
                    {
                        url: '/Lifestyle/Plan',
                        selector: '.life-heading',
                        title: 'Trang Kế hoạch sinh hoạt (Routine)',
                        desc: 'Thiết lập các lịch sinh hoạt mẫu tự động lặp lại vào những thứ trong tuần bạn chọn.'
                    },
                    {
                        url: '/Lifestyle/Plan',
                        selector: ['.life-page', '.life-heading'],
                        title: 'Tạo khung giờ & Nhắc nhở',
                        desc: 'Thêm từng hoạt động nhỏ trong kế hoạch kèm giờ bắt đầu và thời lượng thực hiện.'
                    }
                ]
            },

            // ----------------------------------------------------------------
            // PHẦN 11: CHI TIẾT TRỢ LÝ AI (7 BƯỚC)
            // ----------------------------------------------------------------
            {
                id: 'ai',
                badge: 'Phần 11/13 · Trợ lý AI (Chi tiết)',
                title: 'Trợ lý AI (Tự thêm việc, Zalo AI & Lịch sử)',
                summary: 'Chat để AI tự tạo việc/lịch/giao dịch, dán tin nhắn Zalo và quản lý lịch sử hội thoại.',
                url: '/AI',
                steps: [
                    {
                        url: '/AI',
                        selector: '[data-open-zalo-import]',
                        title: 'Nhập việc nhanh từ Zalo / Tin nhắn',
                        desc: 'Dán thẳng đoạn tin nhắn công việc từ Zalo vào đây để AI tách thành từng Task/Sự kiện có sẵn deadline, duyệt qua rồi thêm hàng loạt không cần nhập tay.'
                    },
                    {
                        url: '/AI',
                        selector: '.ai-heading .heading-actions',
                        title: 'Tạo cuộc trò chuyện mới',
                        desc: 'Bấm "+ Cuộc trò chuyện mới" để đặt tiêu đề và bắt đầu một luồng trao đổi riêng với Trợ lý AI.'
                    },
                    {
                        url: '/AI',
                        selector: '.ai-summary',
                        title: 'Ngữ cảnh dữ liệu cá nhân trực tiếp',
                        desc: 'AI đọc số liệu thực tế của bạn (số việc đang mở, hạn chót quá hạn, mục tiêu & thói quen) để trả lời đúng tình hình.'
                    },
                    {
                        url: '/AI',
                        selector: '.ai-side-stack',
                        title: 'Lịch sử trò chuyện & Ngữ cảnh hôm nay',
                        desc: 'Xem danh sách các cuộc hội thoại đã lưu ở cột trái để mở lại, đổi tên hoặc xóa khi không cần.'
                    },
                    {
                        url: '/AI',
                        selector: ['#aiChatStream', '.ai-workspace'],
                        title: 'Gợi ý câu hỏi nhanh & Khung hiển thị',
                        desc: 'Khi mới tạo cuộc trò chuyện, bạn có thể bấm trực tiếp vào các thẻ gợi ý (Lập lịch hôm nay, Tóm tắt deadline...) để hỏi ngay.'
                    },
                    {
                        url: '/AI',
                        selector: ['#aiComposerForm', '#aiMessageInput'],
                        title: 'Chat ra lệnh cho Trợ lý AI tự thêm việc',
                        desc: 'Nhập yêu cầu tiếng Việt (VD: "Thêm việc nộp báo cáo trước 17h ngày mai" hoặc "Tạo lịch ôn thi thứ 6") — Trợ lý AI sẽ tự tạo dữ liệu trực tiếp vào hệ thống giúp bạn.'
                    },
                    {
                        url: '/AI',
                        selector: 'a[href*="/Report"]',
                        title: 'Đối chiếu số liệu qua Báo cáo',
                        desc: 'Kết hợp giữa gợi ý lập kế hoạch từ AI và các biểu đồ thực tế tại mục Thống kê & Báo cáo.'
                    }
                ]
            },

            // ----------------------------------------------------------------
            // PHẦN 12: CHI TIẾT THỐNG KÊ & BÁO CÁO (7 MÀN HÌNH BÁO CÁO - 10 BƯỚC)
            // ----------------------------------------------------------------
            {
                id: 'report',
                badge: 'Phần 12/13 · Báo cáo (Chi tiết)',
                title: 'Thống kê & Báo cáo (7 màn hình)',
                summary: 'Lần lượt đi qua 7 loại báo cáo SVG, bộ lọc kỳ và xuất CSV / lưu PDF.',
                url: '/Report',
                steps: [
                    {
                        url: '/Report',
                        selector: '.report-nav',
                        title: 'Thanh điều hướng 7 báo cáo',
                        desc: 'Chuyển đổi nhanh qua 7 màn hình báo cáo chuyên sâu cho từng lĩnh vực cuộc sống.'
                    },
                    {
                        url: '/Report',
                        selector: '.report-filter',
                        title: 'Bộ lọc khoảng thời gian & So sánh kỳ',
                        desc: 'Chọn nhanh 7 ngày, 30 ngày, 90 ngày, 12 tháng hoặc nhập khoảng ngày tùy chỉnh để so sánh tăng/giảm với kỳ trước.'
                    },
                    {
                        url: '/Report',
                        selector: '.report-heading .export-menu',
                        title: 'Xuất CSV (Excel) & In / Lưu PDF',
                        desc: 'Tải về file CSV chuẩn UTF-8 BOM (mở trực tiếp trên Excel không lỗi dấu tiếng Việt) hoặc in ra PDF.'
                    },
                    {
                        url: '/Report/Study',
                        selector: '.report-page',
                        title: 'Báo cáo Học tập',
                        desc: 'Phân tích tiến độ bài tập đã nộp, điểm số trung bình và khối lượng học tập theo môn trong kỳ.'
                    },
                    {
                        url: '/Report/Tasks',
                        selector: '.report-page',
                        title: 'Báo cáo Công việc & Dự án',
                        desc: 'Thống kê tỷ lệ hoàn thành công việc đúng hạn, phân bổ mức ưu tiên và hiệu suất dự án.'
                    },
                    {
                        url: '/Report/Finance',
                        selector: '.report-page',
                        title: 'Báo cáo Tài chính',
                        desc: 'Theo dõi tổng thu – tổng chi – tiết kiệm ròng và cơ cấu chi tiêu theo từng danh mục trong kỳ.'
                    },
                    {
                        url: '/Report/Productivity',
                        selector: '.report-page',
                        title: 'Báo cáo Mục tiêu & Thói quen',
                        desc: 'Đánh giá mức độ hoàn thành Key Results và tỷ lệ check-in duy trì thói quen.'
                    },
                    {
                        url: '/Report/Lifestyle',
                        selector: '.report-page',
                        title: 'Báo cáo Sinh hoạt & Sức khỏe',
                        desc: 'Theo dõi trung bình giờ ngủ, phút vận động, lượng nước uống và điểm năng suất sinh hoạt.'
                    },
                    {
                        url: '/Report/Pomodoro',
                        selector: '.report-page',
                        title: 'Báo cáo Tập trung Pomodoro',
                        desc: 'Tổng hợp số phiên tập trung hoàn thành, thời gian học/làm việc sâu và xu hướng theo ngày.'
                    }
                ]
            },

            // ----------------------------------------------------------------
            // PHẦN 13: CHI TIẾT THÔNG BÁO & CÀI ĐẶT (10 VIEW CON - 14 BƯỚC)
            // ----------------------------------------------------------------
            {
                id: 'settings',
                badge: 'Phần 13/13 · Thông báo & Cài đặt (Chi tiết)',
                title: 'Thông báo & Cài đặt (10 màn hình)',
                summary: 'Thông báo, Hồ sơ, Thành tựu & Điểm danh, Giao diện, Bảo mật OTP, Chia sẻ, Nhật ký & Trợ giúp.',
                url: '/Notification',
                steps: [
                    {
                        url: '/Notification',
                        selector: '.notification-heading',
                        title: 'Trang Trung tâm Thông báo',
                        desc: 'Xem toàn bộ thông báo từ hệ thống và Admin, bấm "Đánh dấu tất cả đã đọc" để dọn sạch badge.'
                    },
                    {
                        url: '/Notification',
                        selector: ['.notification-page', '.notification-heading'],
                        title: 'Lọc thông báo theo phân hệ',
                        desc: 'Tách riêng thông báo Hệ thống, Học tập, Công việc, Dự án, Tài chính... để không bỏ sót việc quan trọng.'
                    },
                    {
                        url: '/Settings',
                        selector: '.settings-searchbar',
                        title: 'Trang Cài đặt tổng quan & Tìm nhanh',
                        desc: 'Gõ từ khóa (VD: "mật khẩu", "điểm danh", "hướng dẫn") vào ô tìm kiếm để lọc nhanh khu vực cài đặt.'
                    },
                    {
                        url: '/Settings',
                        selector: '#settingsCards',
                        title: '8 khu vực Cài đặt tài khoản',
                        desc: 'Bao gồm Hồ sơ, Thành tựu, Giao diện, Thông báo, Bảo mật, Chia sẻ, Nhật ký hoạt động và Trợ giúp.'
                    },
                    {
                        url: '/Settings/Profile',
                        selector: '.settings-content',
                        title: 'Tài khoản cá nhân, Avatar & Hồ sơ cộng tác',
                        desc: 'Chọn ảnh đại diện từ máy, cập nhật họ tên và bật/tắt những thông tin (Cấp bậc, Thành tựu, Bio, Email) bạn muốn cho đồng đội xem.'
                    },
                    {
                        url: '/Settings/Achievements',
                        selector: '.ach-rank-card',
                        title: 'Hệ thống 7 cấp bậc danh hiệu LifeHub',
                        desc: 'Tích lũy điểm từ huy hiệu và điểm danh để thăng cấp từ Tân binh tới Tinh hoa LifeHub; nhấp vào thẻ để xem đủ 7 cấp.'
                    },
                    {
                        url: '/Settings/Achievements',
                        selector: '.ach-checkin-card',
                        title: 'Điểm danh hằng ngày nhận +10 điểm',
                        desc: 'Nhấn nút Điểm danh mỗi ngày để nhận +10 điểm (thưởng +15 điểm ở các mốc chuỗi 7 ngày) và mở khóa huy hiệu.'
                    },
                    {
                        url: '/Settings/Appearance',
                        selector: '.settings-content',
                        title: 'Cài đặt Giao diện & Phân hệ hiển thị',
                        desc: 'Chọn chủ đề Sáng/Tối, múi giờ, thời lượng Pomodoro mặc định và ẩn/hiện các phân hệ không dùng tới.'
                    },
                    {
                        url: '/Settings/Notifications',
                        selector: '.settings-content',
                        title: 'Tùy chỉnh nhận Thông báo',
                        desc: 'Bật/tắt nhận thông báo qua Email, thông báo đẩy trong ứng dụng và thử gửi Email tổng hợp (Digest).'
                    },
                    {
                        url: '/Settings/Security',
                        selector: '.settings-content',
                        title: 'Bảo mật, Đổi mật khẩu & Xác minh OTP',
                        desc: 'Đổi mật khẩu đáp ứng độ dài tối thiểu hệ thống, liên kết Google và xác thực Email qua mã OTP 6 số.'
                    },
                    {
                        url: '/Settings/Sharing',
                        selector: '.settings-content',
                        title: 'Chia sẻ & Phân quyền nội dung',
                        desc: 'Kiểm soát danh sách các mục/dự án bạn đã chia sẻ với người khác và thu hồi quyền bất kỳ lúc nào.'
                    },
                    {
                        url: '/Settings/ActivityLog',
                        selector: '.settings-content',
                        title: 'Nhật ký hoạt động cá nhân',
                        desc: 'Theo dõi lại lịch sử đăng nhập, đổi mật khẩu và các thay đổi quan trọng trên tài khoản của bạn.'
                    },
                    {
                        url: '/Settings/Help',
                        selector: '#tourGuide',
                        title: 'Xem lại 13 phần hướng dẫn tại đây',
                        desc: 'Bảng điều khiển cho phép xem tiến độ Đã xem / Chưa xem và chạy lại bất kỳ phần hướng dẫn nào bất cứ lúc nào.'
                    },
                    {
                        url: '/Settings/Help',
                        selector: '#feedbackForm',
                        title: 'Gửi Góp ý & Báo lỗi cho Admin',
                        desc: 'Chọn loại phản hồi (Ý tưởng, Báo lỗi, Trải nghiệm, Khác) và gửi trực tiếp để đội ngũ Admin tiếp nhận và trả lời.'
                    }
                ]
            }
        ],

        // ====================================================================
        // PHẦN DÀNH CHO QUẢN TRỊ VIÊN — ADMIN (7 PHẦN ĐA TRANG)
        // ====================================================================
        admin: [
            // ----------------------------------------------------------------
            // PHẦN 1 ADMIN: DẠO VÒNG TỔNG QUAN QUA DASHBOARD + CÁC TRANG QUẢN TRỊ ĐƯỢC PHÉP
            // ----------------------------------------------------------------
            {
                id: 'admin_overview',
                badge: 'Phần 1/7 · Tổng quan Khu Quản trị',
                title: 'Tổng quan Khu Quản trị (Dạo vòng)',
                summary: 'Đi qua Dashboard Admin và lướt nhanh từng trang Quản lý, Giám sát & Cấu hình.',
                url: '/Admin',
                steps: [
                    {
                        url: '/Admin',
                        selector: '.ad-top-right',
                        title: 'Thanh công cụ Quản trị viên',
                        desc: 'Hiển thị cấp bậc của bạn, nút "? Hướng dẫn" để xem lại bất kỳ phần nào, nút "Xem ứng dụng" và nút Đăng xuất.'
                    },
                    {
                        url: '/Admin',
                        selector: '.ad-stats',
                        title: '6 thẻ thống kê nhanh (Bấm để mở danh sách)',
                        desc: 'Nhấp trực tiếp vào từng thẻ (Tổng tài khoản, Đang hoạt động, Bị khóa, Đăng ký mới 7/30 ngày, Góp ý chờ, Báo lỗi chờ) để nhảy sang danh sách đã lọc sẵn.'
                    },
                    {
                        url: '/Admin',
                        selector: '.ad-row-wide',
                        title: 'Biểu đồ đăng ký & Trạng thái hệ thống',
                        desc: 'Chuyển xem số người đăng ký theo ngày/tháng, biểu đồ tròn tài khoản và các phân hệ bị báo lỗi nhiều nhất.'
                    },
                    {
                        url: '/Admin/Users',
                        permissionPart: 'admin_users',
                        selector: ['.ad-head', '.ad-filters'],
                        title: 'Trang Quản lý Người dùng',
                        desc: 'Nơi tìm kiếm, lọc tài khoản, xem chi tiết, khóa/mở khóa kèm lý do, đổi vai trò và gửi thông báo tới người dùng.'
                    },
                    {
                        url: '/Admin/Feedback',
                        permissionPart: 'admin_feedback',
                        selector: ['.ad-head', '.ad-chips'],
                        title: 'Trang Xử lý Góp ý & Báo lỗi',
                        desc: 'Tiếp nhận phản hồi của người dùng, phân công người phụ trách, ghi chú nội bộ và trả lời bằng mẫu có sẵn.'
                    },
                    {
                        url: '/Admin/Roles',
                        permissionPart: 'admin_roles',
                        selector: ['.ad-head', '.ad-role-grid'],
                        title: 'Trang Vai trò & Phân quyền',
                        desc: 'Dành cho Quản trị viên cấp cao: bật/tắt 6 quyền chi tiết cho Admin cấp dưới hoặc cấp/gỡ quyền Admin.'
                    },
                    {
                        url: '/Admin/Activity',
                        permissionPart: 'admin_activity',
                        selector: ['.ad-head', '.ad-stats'],
                        title: 'Trang Hoạt động hệ thống',
                        desc: 'Giám sát nhật ký thao tác quản trị (ai đã khóa tài khoản, cấp quyền, đổi cài đặt hay xử lý góp ý).'
                    },
                    {
                        url: '/Admin/Logs',
                        permissionPart: 'admin_logs',
                        selector: ['.ad-head', '.ad-stats'],
                        title: 'Trang Nhật ký hệ thống (AppLog)',
                        desc: 'Theo dõi các cảnh báo và lỗi kỹ thuật đã che dữ liệu nhạy cảm, hỗ trợ lọc mức độ và xuất CSV.'
                    },
                    {
                        url: '/Admin/Settings',
                        permissionPart: 'admin_settings',
                        selector: ['.ad-head', '.ad-stats'],
                        title: 'Trang Cài đặt & Bảo trì hệ thống',
                        desc: 'Quản lý đóng/mở đăng ký mới, độ dài mật khẩu tối thiểu, biểu ngữ thông báo toàn hệ thống và đặt lịch Bảo trì.'
                    }
                ]
            },

            // ----------------------------------------------------------------
            // PHẦN 2 ADMIN: QUẢN LÝ NGƯỜI DÙNG (DANH SÁCH + TRANG CHI TIẾT)
            // ----------------------------------------------------------------
            {
                id: 'admin_users',
                badge: 'Phần 2/7 · Quản lý Người dùng',
                title: 'Quản lý Người dùng (Danh sách & Chi tiết)',
                summary: 'Lọc danh sách, khóa/mở khóa có lý do và vào trang Chi tiết tài khoản để đổi vai trò / gửi thông báo.',
                url: '/Admin/Users',
                steps: [
                    {
                        url: '/Admin/Users',
                        selector: '.ad-filters',
                        title: 'Bộ lọc & Tìm kiếm đa tiêu chí',
                        desc: 'Lọc theo tên/email, vai trò (User/Admin), trạng thái (Hoạt động, Chưa xác minh, Bị khóa), khoảng ngày và kiểu sắp xếp.'
                    },
                    {
                        url: '/Admin/Users',
                        selector: '.ad-table-card',
                        title: 'Danh sách tài khoản hệ thống',
                        desc: 'Mỗi dòng hiển thị thông tin định danh & trạng thái. Hệ thống tự bắt dòng đầu tiên để chuyển sang trang Chi tiết ở bước sau.',
                        captureDynamic: { key: 'adminUserDetail', selector: 'tr[data-href]', attr: 'data-href' }
                    },
                    {
                        url: '/Admin/Users',
                        selector: ['.ad-td-act', '.ad-table-wrap'],
                        title: 'Thao tác nhanh Khóa / Mở khóa',
                        desc: 'Bấm "Khóa" để mở hộp thoại chọn lý do mẫu hoặc nhập lý do riêng; hệ thống sẽ khóa tài khoản, ghi log và gửi thông báo cho người dùng.'
                    },
                    {
                        dynamicKey: 'adminUserDetail',
                        requiresDynamicUrl: 'adminUserDetail',
                        selector: '.ad-profile',
                        title: 'Hồ sơ Chi tiết tài khoản',
                        desc: 'Trang chi tiết cho thấy ảnh đại diện, trạng thái xác minh email, vai trò hiện tại và lịch sử đăng nhập.'
                    },
                    {
                        dynamicKey: 'adminUserDetail',
                        requiresDynamicUrl: 'adminUserDetail',
                        selector: ['[aria-labelledby="histTitle"]', '.ad-detail-main'],
                        title: 'Lịch sử thao tác quản trị trên tài khoản',
                        desc: 'Ghi lại đầy đủ mọi lần Admin đã khóa, mở khóa, đổi vai trò hoặc gửi thông báo tới tài khoản này.'
                    },
                    {
                        dynamicKey: 'adminUserDetail',
                        requiresDynamicUrl: 'adminUserDetail',
                        selector: '.ad-detail-side',
                        title: 'Khóa/Mở khóa, Đổi vai trò & Mẫu thông báo nhanh',
                        desc: 'Ở cột phải, bạn có thể khóa/mở khóa, cấp quyền Admin cấp dưới/nâng lên Super Admin, hoặc chọn Mẫu thông báo nhanh (cảnh báo hack, vi phạm, chúc mừng...) để gửi ngay.'
                    }
                ]
            },

            // ----------------------------------------------------------------
            // PHẦN 3 ADMIN: XỬ LÝ GÓP Ý & BÁO LỖI (DANH SÁCH + TRANG CHI TIẾT)
            // ----------------------------------------------------------------
            {
                id: 'admin_feedback',
                badge: 'Phần 3/7 · Góp ý & Báo lỗi',
                title: 'Góp ý & Báo lỗi (Danh sách & Chi tiết)',
                summary: 'Lọc theo chip, tiếp nhận xử lý, ghi chú nội bộ và trả lời bằng Mẫu phản hồi nhanh.',
                url: '/Admin/Feedback',
                steps: [
                    {
                        url: '/Admin/Feedback',
                        selector: '.ad-chips',
                        title: 'Chip lọc nhanh Trạng thái & Loại',
                        desc: 'Lọc ngay phản hồi Chờ xử lý, Đang xử lý, Đã giải quyết, Đã đóng hoặc lọc theo Góp ý tính năng / Báo lỗi / Trải nghiệm / Khác.'
                    },
                    {
                        url: '/Admin/Feedback',
                        selector: '.ad-filter',
                        title: 'Tìm kiếm theo mã FB & Người phụ trách',
                        desc: 'Tìm theo mã (VD: FB-0001), tiêu đề, email người gửi hoặc lọc riêng các phản hồi do bạn phụ trách ("Của tôi").'
                    },
                    {
                        url: '/Admin/Feedback',
                        selector: ['.ad-table-wrap', '.ad-card'],
                        title: 'Danh sách phản hồi người dùng',
                        desc: 'Nhấp vào bất kỳ dòng nào để mở chi tiết phản hồi; hệ thống sẽ tự mở phản hồi đầu tiên ở bước kế tiếp.',
                        captureDynamic: { key: 'adminFeedbackDetail', selector: 'tr[data-href]', attr: 'data-href' }
                    },
                    {
                        dynamicKey: 'adminFeedbackDetail',
                        requiresDynamicUrl: 'adminFeedbackDetail',
                        selector: '[aria-labelledby="fbInfo"]',
                        title: 'Thông tin người gửi & Nội dung góp ý',
                        desc: 'Xem chi tiết người gửi, email liên hệ, loại phản hồi và phân hệ mà người dùng đang đứng khi gửi.'
                    },
                    {
                        dynamicKey: 'adminFeedbackDetail',
                        requiresDynamicUrl: 'adminFeedbackDetail',
                        selector: '.ad-preset-box',
                        title: 'Mẫu phản hồi nhanh (Đánh giá Tốt/Xấu & Loại)',
                        desc: 'Chọn sẵn câu trả lời chuẩn cho Đánh giá tốt, Đánh giá chưa hài lòng/xấu hoặc theo từng loại Góp ý/Báo lỗi để điền vào ô trả lời chỉ với 1 cú click.'
                    },
                    {
                        dynamicKey: 'adminFeedbackDetail',
                        requiresDynamicUrl: 'adminFeedbackDetail',
                        selector: ['[aria-labelledby="fbAct"]', '[aria-labelledby="fbNote"]'],
                        title: 'Xử lý trạng thái & Ghi chú nội bộ',
                        desc: 'Tiếp nhận xử lý, chuyển trạng thái Đã giải quyết / Đóng trùng lặp và trao đổi Ghi chú nội bộ giữa các Admin (người dùng không thấy).'
                    }
                ]
            },

            // ----------------------------------------------------------------
            // PHẦN 4 ADMIN: VAI TRÒ & PHÂN QUYỀN
            // ----------------------------------------------------------------
            {
                id: 'admin_roles',
                badge: 'Phần 4/7 · Vai trò & Phân quyền',
                title: 'Vai trò & Phân quyền Admin',
                summary: 'Phân cấp Super Admin vs Admin cấp dưới, bật tắt 6 quyền chi tiết và cấp/gỡ quyền.',
                url: '/Admin/Roles',
                steps: [
                    {
                        url: '/Admin/Roles',
                        selector: '.ad-role-grid',
                        title: 'Tổng quan 2 nhóm vai trò',
                        desc: 'Phân biệt User (chỉ dùng ứng dụng) và Admin / Super Admin (truy cập Khu Quản trị theo quyền được cấp).'
                    },
                    {
                        url: '/Admin/Roles',
                        selector: '[aria-labelledby="adminListTitle"]',
                        title: 'Bật / Tắt 6 quyền chi tiết cho Admin cấp dưới',
                        desc: 'Super Admin tích chọn từng quyền (Người dùng, Góp ý, Hoạt động, Nhật ký, Cài đặt) cho từng Admin cấp dưới rồi bấm "Lưu quyền" để áp dụng ngay.'
                    },
                    {
                        url: '/Admin/Roles',
                        selector: '[aria-labelledby="adminListTitle"] .ad-btn-danger',
                        title: 'Gỡ quyền Admin (có hộp thoại xác nhận)',
                        desc: 'Tài khoản Super Admin luôn được bảo vệ; với Admin cấp dưới khác, bạn có thể gỡ quyền Admin để đưa về User thường.'
                    },
                    {
                        url: '/Admin/Roles',
                        selector: '[aria-labelledby="grantTitle"]',
                        title: 'Tìm kiếm & Cấp quyền Admin mới',
                        desc: 'Tìm tài khoản User đang hoạt động và đã xác minh email, chọn sẵn quyền được phép rồi bấm "Cấp quyền Admin".'
                    }
                ]
            },

            // ----------------------------------------------------------------
            // PHẦN 5 ADMIN: HOẠT ĐỘNG HỆ THỐNG
            // ----------------------------------------------------------------
            {
                id: 'admin_activity',
                badge: 'Phần 5/7 · Hoạt động hệ thống',
                title: 'Giám sát Hoạt động quản trị',
                summary: 'Theo dõi mọi thao tác quản trị (khóa, mở khóa, đổi quyền, xử lý góp ý, cấu hình).',
                url: '/Admin/Activity',
                steps: [
                    {
                        url: '/Admin/Activity',
                        selector: '.ad-stats',
                        title: 'Tóm tắt 24 giờ & 7 ngày qua',
                        desc: 'Nắm nhanh số hoạt động quản trị trong 24h, số thao tác thất bại cần kiểm tra và số Admin hoạt động gần đây.'
                    },
                    {
                        url: '/Admin/Activity',
                        selector: '.ad-chips',
                        title: 'Lọc theo Kết quả Thành công / Thất bại',
                        desc: 'Tách riêng các thao tác thất bại để kiểm tra nguyên nhân bất thường.'
                    },
                    {
                        url: '/Admin/Activity',
                        selector: '.ad-filter',
                        title: 'Lọc theo Người thực hiện & Loại hành động',
                        desc: 'Chọn chính xác Admin nào đã thao tác gì (Đăng nhập, Khóa tài khoản, Phân quyền, Cấu hình...) trong khoảng ngày.'
                    },
                    {
                        url: '/Admin/Activity',
                        selector: ['.ad-table-wrap', '.ad-card'],
                        title: 'Bảng nhật ký & Liên kết đối tượng',
                        desc: 'Nhấp vào cột Đối tượng để nhảy thẳng tới hồ sơ tài khoản hoặc phản hồi vừa được tác động.'
                    }
                ]
            },

            // ----------------------------------------------------------------
            // PHẦN 6 ADMIN: NHẬT KÝ HỆ THỐNG (APPLOG + CHI TIẾT LOG)
            // ----------------------------------------------------------------
            {
                id: 'admin_logs',
                badge: 'Phần 6/7 · Nhật ký kỹ thuật',
                title: 'Nhật ký hệ thống (Danh sách & Chi tiết)',
                summary: 'Theo dõi lỗi kỹ thuật đã che dữ liệu nhạy cảm, lọc mức độ, xem chi tiết Request ID & xuất CSV.',
                url: '/Admin/Logs',
                steps: [
                    {
                        url: '/Admin/Logs',
                        selector: '.ad-head a[href*="Export"]',
                        title: 'Xuất file CSV nhật ký kỹ thuật',
                        desc: 'Tải về tối đa 5.000 dòng log theo bộ lọc đang chọn để đội kỹ thuật phân tích.'
                    },
                    {
                        url: '/Admin/Logs',
                        selector: '.ad-stats',
                        title: 'Theo dõi Critical / Error / Warning 24h',
                        desc: 'Cảnh báo nhanh số lỗi nghiêm trọng phát sinh trong 24 giờ gần nhất.'
                    },
                    {
                        url: '/Admin/Logs',
                        selector: '.ad-chips',
                        title: 'Lọc theo mức độ log',
                        desc: 'Chuyển giữa Tất cả, Information, Warning, Error và Critical.'
                    },
                    {
                        url: '/Admin/Logs',
                        selector: ['.ad-table-syslog', '.ad-card'],
                        title: 'Danh sách log & Mã tương quan (Request ID)',
                        desc: 'Mỗi dòng log đều tự động che mật khẩu, token, email; nhấp vào 1 dòng để xem stack trace rút gọn.',
                        captureDynamic: { key: 'adminLogDetail', selector: 'tr[data-href]', attr: 'data-href' }
                    },
                    {
                        dynamicKey: 'adminLogDetail',
                        requiresDynamicUrl: 'adminLogDetail',
                        selector: '.ad-main',
                        title: 'Trang Chi tiết log & Các log cùng Request ID',
                        desc: 'Hiển thị module phát sinh, đường dẫn request, chi tiết kỹ thuật và các log khác xảy ra trong cùng 1 lượt truy cập.'
                    }
                ]
            },

            // ----------------------------------------------------------------
            // PHẦN 7 ADMIN: CÀI ĐẶT & BẢO TRÌ HỆ THỐNG
            // ----------------------------------------------------------------
            {
                id: 'admin_settings',
                badge: 'Phần 7/7 · Cài đặt hệ thống',
                title: 'Cài đặt & Bảo trì hệ thống',
                summary: 'Thông tin hệ thống, mở/đóng đăng ký, mật khẩu tối thiểu, biểu ngữ thông báo & Bảo trì.',
                url: '/Admin/Settings',
                steps: [
                    {
                        url: '/Admin/Settings',
                        selector: '.ad-stats',
                        title: '3 thẻ trạng thái vận hành',
                        desc: 'Kiểm tra phiên bản hiện tại, trạng thái Mở/Tạm dừng đăng ký mới và chế độ Bảo trì.'
                    },
                    {
                        url: '/Admin/Settings',
                        selector: '#info',
                        title: 'Thông tin hệ thống',
                        desc: 'Tùy chỉnh tên ứng dụng và mô tả hiển thị trên trang bảo trì và thông báo.'
                    },
                    {
                        url: '/Admin/Settings',
                        selector: '#registration',
                        title: 'Đăng ký mới & Độ dài mật khẩu tối thiểu',
                        desc: 'Tạm dừng đăng ký tài khoản mới khi cần hoặc đặt độ dài mật khẩu tối thiểu (8–64 ký tự); sẽ chuyển sang trang Xác nhận trước khi lưu.'
                    },
                    {
                        url: '/Admin/Settings',
                        selector: '#notifications',
                        title: 'Biểu ngữ Thông báo toàn hệ thống',
                        desc: 'Hiển thị biểu ngữ thông báo chung ở đầu trang cho toàn bộ người dùng đang đăng nhập hoặc bật báo trước lịch bảo trì.'
                    },
                    {
                        url: '/Admin/Settings',
                        selector: '#maintenance',
                        title: 'Bật ngay & Đặt lịch Bảo trì nhanh',
                        desc: 'Bật chế độ bảo trì ngay lập tức hoặc chọn nhanh thời lượng (15 phút, 30 phút, 1 giờ, 2 giờ). Khi bảo trì bật, chỉ Admin truy cập được web.'
                    }
                ]
            }
        ]
    };
})(window);
