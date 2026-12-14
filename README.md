# LifeHub — All-in-One Personal & Team Management Platform

**LifeHub** là ứng dụng web quản lý cuộc sống toàn diện xây dựng trên **ASP.NET Core 10.0 MVC**, **Entity Framework Core 10** và **Microsoft SQL Server**, hợp nhất các phân hệ: Tổng quan (`Dashboard`), Học tập (`Study`), Công việc (`Task`), Dự án nhóm (`Project`), Thời gian & Pomodoro (`Time`), Tài chính (`Finance`), Mục tiêu OKR (`Goal`), Thói quen (`Habit`), Kiến thức & Tài liệu (`Knowledge`), Sinh hoạt & Sức khỏe (`Lifestyle`), Báo cáo (`Report`), Trợ lý AI (`AI`), Thông báo (`Notification`), Cài đặt & Thành tựu (`Settings`) và Quản trị hệ thống (`Admin`).

---

## Mục lục
1. [Giới thiệu hệ thống & Các chức năng nổi bật](#1-giới-thiệu-hệ-thống--các-chức-năng-nổi-bật)
2. [Yêu cầu môi trường](#2-yêu-cầu-môi-trường)
3. [Cấu trúc thư mục chính](#3-cấu-trúc-thư-mục-chính)
4. [Cài đặt & Khởi tạo cơ sở dữ liệu](#4-cài-đặt--khởi-tạo-cơ-sở-dữ-liệu)
5. [Cấu hình Google Cloud Console (Google Login, Google Drive & Gmail SMTP)](#5-cấu-hình-google-cloud-console-google-login-google-drive--gmail-smtp)
6. [Cấu hình thông tin riêng tư với `dotnet user-secrets`](#6-cấu-hình-thông-tin-riêng-tư-với-dotnet-user-secrets)
7. [Chạy ứng dụng ở môi trường phát triển (Development)](#7-chạy-ứng-dụng-ở-môi-trường-phát-triển-development)
8. [Cấu hình Trợ lý ảo AI (Ollama)](#8-cấu-hình-trợ-lý-ảo-ai-ollama)
9. [Đóng gói và Triển khai Production (IIS / Windows Server)](#9-đóng-gói-và-triển-khai-production-iis--windows-server)
10. [Các lỗi thường gặp & Cách khắc phục](#10-các-lỗi-thường-gặp--cách-khắc-phục)

---

## 1. Giới thiệu hệ thống & Các chức năng nổi bật

**LifeHub** được thiết kế nhằm giải quyết vấn đề phân mảnh công cụ (*App Fatigue*), gom toàn bộ hoạt động quản lý cá nhân, học tập và làm việc nhóm về một **Hub trung tâm duy nhất** với dữ liệu liên thông xuyên suốt:
- **Đồng bộ lịch trung tâm (`Central Calendar Dispatcher`):** Thời khóa biểu, hạn chót công việc, lịch hẹn và mốc dự án hội tụ về cùng một hệ thống lịch trình.
- **Tổng hợp thời gian thực (`Dashboard Aggregator`):** Theo dõi toàn cảnh hiệu suất ngày/tuần, điểm năng suất cá nhân và tiến độ mục tiêu tại một màn hình.
- **Giao diện SaaS hiện đại:** Hỗ trợ Responsive đa màn hình, chế độ Sáng/Tối (`Light/Dark Mode`), tìm kiếm toàn cục (`Ctrl + K`), thông báo hệ thống thời gian thực và ẩn/hiện phân hệ tùy nhu cầu.

### Các phân hệ chức năng cho Người dùng

| Phân hệ | Route chính | Tính năng nổi bật |
|---|---|---|
| **Trang chủ & Tài khoản** | `/` · `/Home/Features` · `/Auth/*` | Landing Page giới thiệu web; Đăng nhập Cookie Claims bảo mật (Rate Limiter); Đăng ký & Quên mật khẩu xác minh **OTP 6 số qua Email** (hạn 10 phút, cooldown 60 giây, khóa mã sau 5 lần sai); Đăng nhập & Liên kết **Google OAuth**. |
| **Dashboard Tổng quan** | `/Dashboard` | 4 thẻ KPI tổng quan; **Việc ưu tiên hôm nay** (tick hoàn thành trực tiếp, xem modal chi tiết); **Hoạt động gần đây**; biểu đồ **Tuần này của bạn** (điều hướng từng ngày `< >`, chọn cột ngày hoặc `Cả 7 ngày` xem chi tiết việc xong, thói quen, Pomodoro, tiến độ mục tiêu theo ngày & Điểm năng suất `/100`). |
| **Quản lý Học tập** | `/Study/*` | Quản lý học kỳ, môn học (tín chỉ, giảng viên, điểm mục tiêu); **Thời khóa biểu tuần** tự chặn buổi học trùng giờ; Bài tập & Lịch thi (trọng số, trạng thái nộp, nhập điểm & tính GPA); Lưu tài liệu học tập cục bộ an toàn ngoài `wwwroot` (`App_Data/study-uploads`) hoặc link ngoài. |
| **Quản lý Công việc** | `/Task/*` | CRUD công việc cá nhân, danh mục (`TaskCategory`), tags (tối đa 40 ký tự), mức ưu tiên, deadline, bình luận; Bảng **Kanban 4 cột** (`Cần làm`, `Đang làm`, `Chờ duyệt`, `Hoàn thành`) hỗ trợ kéo thả AJAX kèm hoàn nguyên khi lỗi mạng. |
| **Dự án nhóm** | `/Project/*` | Tạo dự án, mời thành viên qua Email & thông báo (`Chấp nhận` / `Từ chối` / `Hủy`); phân quyền **Trưởng nhóm (`Manager`)** vs **Thành viên (`Member`)**; Kanban nhiệm vụ, giao việc, việc con (`subtask`), yêu cầu làm lại kèm lý do, quản lý Cột mốc (`Milestone`), nhật ký dự án & tự động tính `%` tiến độ. |
| **Thời gian & Pomodoro** | `/Time/*` | Biểu đồ phân bổ thời gian tuần theo nhóm, Kế hoạch tuần, Lịch cá nhân & CRUD Sự kiện; **Đồng hồ Pomodoro** (Tập trung / Nghỉ ngắn / Nghỉ dài) tự lưu lịch sử 30 phiên, thống kê 7 ngày, **Top 5 mục tiêu tập trung nhiều nhất** & CRUD **Mục tiêu Pomodoro**. |
| **Tài chính cá nhân** | `/Finance/*` · `/Wallet` · `/Transaction` · `/Category` · `/SavingGoal` | Quản lý nhiều ví tiền, chuyển tiền giữa các ví an toàn giao dịch (`Serializable`); ghi nhận Thu/Chi chống âm số dư; Danh mục thu chi & Hạn mức ngân sách tháng; Quỹ tiết kiệm (`SavingGoal`) & đóng góp từ ví; Biểu đồ dòng tiền theo 6 tháng hoặc theo tuần. |
| **Mục tiêu OKR** | `/Goal/*` | Thiết lập mục tiêu ngắn/dài hạn kèm danh mục & hạn chót; chia nhỏ thành **Key Results** tự động tính trung bình `%` tiến độ mục tiêu; phân loại `Đang tiến triển tốt` / `Chưa đạt kỳ vọng` (`GoalProgress`); lưu ghi chú đánh giá (`GoalReview`). |
| **Thói quen** | `/Habit/*` | Theo dõi thói quen theo chu kỳ hằng ngày/tuần/tháng; Check-in nhanh & nhập số lượng/ghi chú; tính chuỗi **Streak** hiện tại & kỷ lục; **Heatmap lịch tháng** nhấp từng ngày xem chi tiết; biểu đồ thống kê `7 / 30 / 90` ngày. |
| **Kiến thức & Tài liệu** | `/Knowledge/*` | Soạn ghi chú rich-text (`Editor`, lọc XSS an toàn, ghim, tag), tìm nhanh bằng phím `/`, cây thư mục cha/con; kết nối **Google Drive API** (`drive.file`) để upload (tối đa 20 MB), tải xuống và xóa tài liệu trực tiếp trên Drive. |
| **Sinh hoạt & Sức khỏe** | `/Lifestyle/*` | Nhật ký giấc ngủ qua đêm (mốc khuyến nghị 8 giờ), hoạt động vận động & so sánh tuần; **Kế hoạch sinh hoạt** lặp theo thứ trong tuần (`Plan`) kèm tick hoàn thành hằng ngày; ghi nhận nhanh `+250 ml nước`, cân nặng và tâm trạng. |
| **Báo cáo & Thống kê** | `/Report/*` | 7 màn hình báo cáo (`Tổng quan`, `Học tập`, `Công việc`, `Tài chính`, `Mục tiêu & Thói quen`, `Sinh hoạt`, `Pomodoro`) vẽ bằng **SVG thuần (`ReportCharts`)**, lọc khoảng ngày, so sánh kỳ trước và xuất file **CSV UTF-8 BOM** mở trực tiếp trên Excel. |
| **Cài đặt & Thành tựu** | `/Settings/*` | Cập nhật hồ sơ, múi giờ, ẩn/hiện phân hệ (`VisibleModules`), Dark/Light Mode; **Thành tựu 7 cấp bậc** & **Điểm danh hằng ngày** tích điểm; đổi mật khẩu theo chính sách, xác minh Email OTP, liên kết Google, gửi thử Email Digest và gửi Góp ý/Báo lỗi (`Feedback`). |
| **Trợ lý ảo AI** | `/AI` | Trợ lý hỏi đáp thông minh tích hợp **Ollama Local API** (`AiChatService`) hỗ trợ ngữ cảnh dữ liệu cá nhân, quản lý lịch sử hội thoại và rate limiting theo tài khoản. |

### Phân hệ Quản trị hệ thống (`/Admin/*`)
- **Dashboard & Giám sát (`/Admin`, `/AdminActivity`, `/AdminLogs`):** Thống kê người dùng, biểu đồ đăng ký, tình trạng tài khoản, nhật ký hoạt động quản trị (`SystemLog`) và nhật ký kỹ thuật đã làm sạch dữ liệu nhạy cảm (`AppLog`).
- **Quản lý Người dùng & Phân quyền đa cấp (`/AdminUsers`, `/AdminRoles`):** Khóa/mở khóa tài khoản với hộp thoại chọn lý do mẫu hoặc nhập lý do tùy chỉnh (gửi thông báo trực tiếp tới người dùng); phân tách **Admin cấp thấp** (giới hạn quyền theo từng phân hệ qua `AdminPermissions`) và **Admin cấp cao (`IsSuperAdmin`)** có quyền nâng/hạ quyền Admin.
- **Xử lý Góp ý (`/AdminFeedback`):** Tiếp nhận, phân loại, ghi chú nội bộ và phản hồi trực tiếp các góp ý/báo lỗi từ người dùng.
- **Cấu hình & Bảo trì hệ thống (`/AdminSettings`):** Thiết lập mở/đóng đăng ký, độ dài mật khẩu tối thiểu, gửi thông báo hệ thống mẫu, **bật/tắt chế độ Bảo trì & đặt lịch bảo trì dự kiến** (hiển thị trang bảo trì nền trắng tối giản cho người dùng thường, Admin vẫn truy cập bình thường).

---

## 2. Yêu cầu môi trường

- **.NET SDK:** `.NET 10.0 SDK` (`TargetFramework: net10.0` trong `LifeHub/LifeHub.csproj`)
- **Cơ sở dữ liệu:** Microsoft SQL Server (mặc định dùng instance `.\SQLEXPRESS`, tên CSDL `LIFEHUB`)
- **Công cụ tùy chọn:**
  - Visual Studio 2022/2026 hoặc VS Code + C# Dev Kit
  - `dotnet-ef` CLI (`dotnet tool install --global dotnet-ef`)
  - **Ollama** (nếu sử dụng tính năng Trợ lý ảo AI `/AI`)
  - Tài khoản **Google Cloud Console** & **Gmail App Password** (nếu dùng đăng nhập Google, lưu tài liệu Google Drive và gửi OTP/thông báo qua Email thật)

---

## 3. Cấu trúc thư mục chính

```text
LifeHub/
├── Database/
│   └── Lifehub.sql                  # Script CSDL tham khảo
├── LifeHub/
│   ├── BusinessLogicLayer/          # Các service nghiệp vụ & MaintenanceMiddleware.cs (Auth, Email, GoogleDrive, AI, Finance, Study...)
│   ├── Controllers/                 # MVC Controllers cho 13 phân hệ người dùng, AI & cụm Admin
│   ├── DataAccessLayer/
│   │   ├── ApplicationDbContext.cs  # 53 DbSet ánh xạ SQL Server
│   │   └── MockData/                # DefaultAccountSeeder, UserDemoDataSeeder
│   ├── Extensions/                  # ClaimsPrincipalExtensions...
│   ├── Filters/                     # RequireAdminPermissionAttribute.cs (phân quyền Admin chi tiết)
│   ├── Migrations/                  # EF Core Migrations (từ InitialCreate đến SuperAdminAndPermissions)
│   ├── Models/                      # Entities, InputModels & ViewModels
│   ├── Properties/
│   │   └── launchSettings.json      # Profile http (5222) và https (7143;5222)
│   ├── Views/                       # Razor Views (.cshtml)
│   ├── wwwroot/                     # CSS, JS, Bootstrap, jQuery
│   ├── appsettings.json             # Cấu hình mặc định (không chứa secret thật)
│   ├── LifeHub.csproj               # UserSecretsId: 791f3409-1e19-4758-a68b-0d39c0350fa3
│   └── Program.cs                   # DI, Cookie Auth, Google OAuth, Rate Limiter, Seeders
└── Report/                          # Báo cáo đồ án (.docx) & Bộ Test Cases (.xlsx)
```

---

## 4. Cài đặt & Khởi tạo cơ sở dữ liệu

### Bước 1: Khôi phục gói NuGet
Mở PowerShell tại thư mục chứa solution (`D:\Ky_7\NET108\LifeHub`):
```powershell
dotnet restore LifeHub/LifeHub.csproj
```

### Bước 2: Kiểm tra chuỗi kết nối SQL Server
Mở `LifeHub/appsettings.json`:
```json
"ConnectionStrings": {
  "DefaultConnection": "Server=.\\SQLEXPRESS;Database=LIFEHUB;Trusted_Connection=True;TrustServerCertificate=True;"
}
```
Nếu máy bạn dùng tên instance khác (ví dụ `localhost`, `(localdb)\mssqllocaldb` hoặc SQL Server authentication), **không nên sửa thẳng vào `appsettings.json` để tránh lộ mật khẩu lên Git** — hãy ghi đè qua `user-secrets` ở [Mục 6](#6-cấu-hình-thông-tin-riêng-tư-với-dotnet-user-secrets).

### Bước 3: Tạo bảng CSDL bằng EF Core Migrations
Chạy lệnh từ thư mục `LifeHub` (`D:\Ky_7\NET108\LifeHub\LifeHub`):
```powershell
cd LifeHub
dotnet ef database update
```
> Khi chạy ứng dụng lần đầu, `Program.cs` cũng tự động đảm bảo schema phân quyền Admin (`AdminPermissionSchemaInitializer`), kế hoạch sinh hoạt (`LifestylePlanSchemaInitializer`), lịch/Pomodoro (`TimeSchemaInitializer`), danh mục thành tựu 7 cấp bậc (`AchievementService.EnsureCatalogAsync`) và tài khoản Admin mặc định (`DefaultAccountSeeder`).

---

## 5. Cấu hình Google Cloud Console (Google Login, Google Drive & Gmail SMTP)

Ứng dụng sử dụng Google cho **3 tính năng**:
1. **Đăng nhập / Liên kết tài khoản Google** (`Authentication:Google` trong `Program.cs`, callback `/signin-google`).
2. **Lưu trữ & tải tài liệu Knowledge lên Google Drive** (`GoogleDrive` trong `GoogleDriveService.cs`, callback `/Knowledge/GoogleDriveCallback`).
3. **Gửi mã OTP & Email thông báo qua Gmail SMTP** (`Email` trong `EmailService.cs`).

### 5.1. Tạo OAuth 2.0 Client trên Google Cloud Console
1. Truy cập **Google Cloud Console**: https://console.cloud.google.com/ và tạo (hoặc chọn) một Project (ví dụ: `LifeHub`).
2. **Bật Google Drive API:**
   - Vào **APIs & Services → Library**.
   - Tìm **Google Drive API** → bấm **Enable**.
3. **Thiết lập OAuth Consent Screen:**
   - Vào **APIs & Services → OAuth consent screen** (hoặc **Google Auth Platform → Overview/Branding/Audience**).
   - Chọn **User Type: External** → điền tên app (`LifeHub`), email hỗ trợ và email liên hệ nhà phát triển.
   - Ở phần **Data Access / Scopes**, thêm các scope:
     - `openid`
     - `.../auth/userinfo.email`
     - `.../auth/userinfo.profile`
     - `https://www.googleapis.com/auth/drive.file` *(bắt buộc cho phân hệ Knowledge upload/tải/xóa file trên Drive)*
   - Ở phần **Audience / Test users** (khi app đang ở chế độ **Testing**): bấm **Add Users** và thêm toàn bộ địa chỉ Gmail bạn sẽ dùng để đăng nhập thử nghiệm và kết nối Drive. *(Nếu bỏ qua bước này, Google sẽ chặn lỗi `403: access_denied`).*
4. **Tạo OAuth Client ID:**
   - Vào **APIs & Services → Credentials → Create Credentials → OAuth client ID**.
   - **Application type:** chọn `Web application`.
   - **Name:** `LifeHub Local & Prod`.
   - **Authorized JavaScript origins:**
     - `https://localhost:7143`
     - `http://localhost:5222` *(tùy chọn nếu chạy HTTP)*
   - **Authorized redirect URIs** *(nhập đầy đủ, khớp từng ký tự hoa/thường và cổng)*:
     - Cho **Google Sign-In (`/Auth`)**:
       ```text
       https://localhost:7143/signin-google
       ```
     - Cho **Google Drive (`/Knowledge/Documents`)**:
       ```text
       https://localhost:7143/Knowledge/GoogleDriveCallback
       ```
     - *(Nếu có chạy qua HTTP cổng `5222` hoặc triển khai tên miền thật, thêm thêm `http://localhost:5222/Knowledge/GoogleDriveCallback` và `https://ten-mien-cua-ban/signin-google`, `https://ten-mien-cua-ban/Knowledge/GoogleDriveCallback`).*
   - Bấm **Create**, lưu lại **Client ID** và **Client Secret**.

> **Gợi ý:** Bạn có thể dùng **chung 1 bộ Client ID / Client Secret** cho cả `Authentication:Google` và `GoogleDrive` (miễn là đã khai báo đủ cả `/signin-google` và `/Knowledge/GoogleDriveCallback` trong **Authorized redirect URIs**), hoặc tách làm 2 OAuth Client ID riêng trên cùng Project.

### 5.2. Tạo App Password cho Gmail SMTP (Gửi OTP & Thông báo)
Google không cho phép dùng mật khẩu Gmail thông thường để gửi SMTP. Bạn cần:
1. Bật **Xác minh 2 bước (2-Step Verification)** tại https://myaccount.google.com/security.
2. Truy cập **Mật khẩu ứng dụng (App Passwords)**: https://myaccount.google.com/apppasswords.
3. Tạo mật khẩu ứng dụng mới đặt tên `LifeHub SMTP` → sao chép **chuỗi 16 ký tự** (bỏ dấu cách khi dán vào cấu hình).

---

## 6. Cấu hình thông tin riêng tư với `dotnet user-secrets`

Project đã khai báo sẵn `<UserSecretsId>791f3409-1e19-4758-a68b-0d39c0350fa3</UserSecretsId>` trong `LifeHub/LifeHub.csproj`. Dùng `user-secrets` giúp lưu toàn bộ khóa bí mật **ngoài thư mục mã nguồn**, không bị commit nhầm lên Git.

Mở PowerShell tại thư mục `D:\Ky_7\NET108\LifeHub\LifeHub` và chạy các lệnh sau:

### 6.1. Cấu hình Chuỗi kết nối (nếu khác mặc định `.\SQLEXPRESS`)
```powershell
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=TEN_SERVER;Database=LIFEHUB;Trusted_Connection=True;TrustServerCertificate=True;"
```

### 6.2. Cấu hình Email SMTP (OTP đăng ký, Quên mật khẩu, Digest & Thông báo)
```powershell
dotnet user-secrets set "Email:Host" "smtp.gmail.com"
dotnet user-secrets set "Email:Port" "587"
dotnet user-secrets set "Email:EnableSsl" "true"
dotnet user-secrets set "Email:SenderName" "LifeHub"
dotnet user-secrets set "Email:SenderEmail" "your-gmail@gmail.com"
dotnet user-secrets set "Email:Username" "your-gmail@gmail.com"
dotnet user-secrets set "Email:Password" "xxxx xxxx xxxx xxxx"
```
> **Lưu ý:** Nếu chưa cấu hình `Email:SenderEmail` hoặc `Email:Password`, khi chạy ở chế độ `Development`, `SmtpEmailService` sẽ tự động chuyển sang chế độ **Dev Outbox** (lưu file `.html` xem trước email và mã OTP vào `App_Data/EmailOutbox` để bạn test mà không cần SMTP thật).

### 6.3. Cấu hình Đăng nhập Google (`Authentication:Google`)
```powershell
dotnet user-secrets set "Authentication:Google:ClientId" "YOUR_GOOGLE_CLIENT_ID"
dotnet user-secrets set "Authentication:Google:ClientSecret" "YOUR_GOOGLE_CLIENT_SECRET"
```
> Trong `Program.cs`, cơ chế đăng nhập Google chỉ được đăng ký khi cả `ClientId` và `ClientSecret` đều khác rỗng.

### 6.4. Cấu hình Google Drive cho Knowledge (`GoogleDrive`)
```powershell
dotnet user-secrets set "GoogleDrive:ClientId" "YOUR_GOOGLE_CLIENT_ID"
dotnet user-secrets set "GoogleDrive:ClientSecret" "YOUR_GOOGLE_CLIENT_SECRET"
dotnet user-secrets set "GoogleDrive:RedirectUri" "https://localhost:7143/Knowledge/GoogleDriveCallback"
```
> **Quan trọng:** Giá trị `GoogleDrive:RedirectUri` phải trùng khớp **100%** với URL bạn dùng để chạy ứng dụng (ví dụ `https://localhost:7143/...`) và đã được khai báo trong **Authorized redirect URIs** trên Google Cloud Console.

### 6.5. Tùy chọn: Tài khoản Admin mặc định & Model AI
```powershell
# Tùy chọn ghi đè tài khoản Admin mặc định (mặc định ở Development là admin@gmail.com / Admin@12345)
dotnet user-secrets set "DefaultAdmin:Email" "admin@gmail.com"
dotnet user-secrets set "DefaultAdmin:Password" "Admin@12345"

# Tùy chọn đổi model Ollama (mặc định: qwen3.5:4b)
dotnet user-secrets set "Ollama:Model" "qwen3.5:4b"
```

### Kiểm tra lại toàn bộ secrets đã lưu
```powershell
dotnet user-secrets list
```

---

## 7. Chạy ứng dụng ở môi trường phát triển (Development)

Từ thư mục `D:\Ky_7\NET108\LifeHub\LifeHub`, chạy bằng profile **`https`** (khuyên dùng vì Cookie Auth và Cookie Google External trong `Program.cs` cấu hình `CookieSecurePolicy.Always`):

```powershell
dotnet run --launch-profile https
```
Sau khi chạy thành công, truy cập:
- **HTTPS (khuyên dùng):** `https://localhost:7143`
- **HTTP:** `http://localhost:5222`

### Tài khoản mặc định & dữ liệu mẫu (Development)
Khi chạy ở môi trường `Development`, `DefaultAccountSeeder` (gọi tự động trong `Program.cs`) tự tạo nếu chưa có:
- **Super Admin:** `admin@gmail.com` / `Admin@12345`
- **Admin cấp dưới:** `nam.tran.admin@gmail.com`, `ha.le.support@gmail.com` / `Admin@12345`
- **User mẫu có đầy đủ dữ liệu thật:** `minhanh.nguyen2026@gmail.com`, `quocbao.tran99@gmail.com` / `User@12345`
- **User mẫu theo trạng thái:** `thaovy.le04@gmail.com` (chưa xác minh email), `hoangnam.pham98@gmail.com` (đang bị khóa) / `User@12345`
- Kèm dữ liệu mẫu cho Admin: Góp ý & Báo lỗi, Thông báo và Nhật ký hoạt động.

### Tùy chọn nạp dữ liệu mẫu cho 1 tài khoản cụ thể
```powershell
dotnet run --launch-profile https -- --SeedUserDemo="user@gmail.com"
```

---

## 8. Cấu hình Trợ lý ảo AI (Ollama)

`AiChatService` kết nối trực tiếp tới **Ollama Local API** tại `http://localhost:11434/api/chat` với timeout 5 phút.
1. Cài đặt Ollama từ https://ollama.com/.
2. Tải model mặc định (hoặc đặt tên model khác vào `Ollama:Model`):
   ```powershell
   ollama pull qwen3.5:4b
   ```
3. Đảm bảo dịch vụ Ollama đang chạy trước khi vào mục **Trợ lý AI (`/AI`)**.

---

## 9. Đóng gói và Triển khai Production (IIS / Windows Server)

### Bước 1: Chuẩn bị cơ sở dữ liệu Production
- Tạo database `LIFEHUB` trên SQL Server Production.
- Chạy `dotnet ef database update --connection "<ProductionConnectionString>"` hoặc xuất script SQL chuẩn từ EF Core:
  ```powershell
  dotnet ef migrations script --idempotent -o lifehub_prod.sql
  ```
  rồi chạy `lifehub_prod.sql` trên SSMS.

### Bước 2: Publish mã nguồn
```powershell
dotnet publish LifeHub/LifeHub.csproj -c Release -o ./publish
```

### Bước 3: Cấu hình IIS & Hosting Bundle
1. Cài đặt **.NET 10 Hosting Bundle** trên Windows Server (sau đó khởi động lại IIS bằng `iisreset`).
2. Trong **IIS Manager**:
   - Tạo **Application Pool** mới đặt `.NET CLR version = No Managed Code`.
   - Tạo **Website** trỏ đường dẫn vật lý tới thư mục `./publish`, gắn chứng chỉ **HTTPS (SSL)** *(bắt buộc do `CookieSecurePolicy.Always`)*.
3. **Cấp quyền ghi thư mục ngoài `wwwroot`:**
   - Tạo (nếu chưa có) thư mục `App_Data` bên trong thư mục publish và cấp quyền **Modify / Read & Write** cho tài khoản `IIS_IUSRS` (hoặc `IIS AppPool\<AppPoolName>`). Phân hệ **Study** lưu tệp tải lên tại `App_Data/study-uploads/` để ngăn truy cập trực tiếp qua URL tĩnh.

### Bước 4: Thiết lập Secrets & Biến môi trường trên Production
**Không dùng `dotnet user-secrets` trên Production.** Hãy cấu hình qua **Biến môi trường của Windows / IIS** (dấu `:` đổi thành dấu hai gạch dưới `__`) hoặc `appsettings.Production.json` được bảo vệ quyền đọc trên server:

| Biến môi trường | Ý nghĩa |
|---|---|
| `ASPNETCORE_ENVIRONMENT` | Đặt thành `Production` |
| `ConnectionStrings__DefaultConnection` | Chuỗi kết nối SQL Server Production |
| `DefaultAdmin__Email` | Email SuperAdmin khởi tạo lần đầu *(bắt buộc khai báo nếu muốn seed Admin ở Production)* |
| `DefaultAdmin__Password` | Mật khẩu mạnh cho SuperAdmin lần đầu |
| `Email__SenderEmail` / `Email__Username` / `Email__Password` | Thông tin Gmail & App Password 16 ký tự |
| `Authentication__Google__ClientId` & `ClientSecret` | Khóa OAuth cho `/signin-google` |
| `GoogleDrive__ClientId` & `GoogleDrive__ClientSecret` | Khóa OAuth cho Google Drive |
| `GoogleDrive__RedirectUri` | `https://ten-mien-cua-ban/Knowledge/GoogleDriveCallback` |

> Nhớ thêm `https://ten-mien-cua-ban/signin-google` và `https://ten-mien-cua-ban/Knowledge/GoogleDriveCallback` vào **Authorized redirect URIs** trên Google Cloud Console, đồng thời chuyển trạng thái OAuth Consent Screen từ **Testing** sang **In production** (hoặc thêm user vào Test users) khi phát hành rộng rãi.

---

## 10. Các lỗi thường gặp & Cách khắc phục

| Lỗi gặp phải | Nguyên nhân | Cách khắc phục |
|---|---|---|
| `Google Drive chưa được cấu hình trong ứng dụng` | Thiếu 1 trong 3 khóa `GoogleDrive:ClientId`, `ClientSecret`, `RedirectUri` | Kiểm tra lại bằng `dotnet user-secrets list` theo Mục 6.4 |
| `redirect_uri_mismatch` khi kết nối Google / Drive | URL trên trình duyệt, giá trị `RedirectUri` và Google Cloud Console không khớp nhau (khác `http`/`https` hoặc cổng) | Chạy đúng `https://localhost:7143` và kiểm tra lại Redirect URIs ở Mục 5.1 |
| `403: access_denied` khi đăng nhập Google | App trên Google Console đang ở chế độ Testing nhưng Gmail chưa có trong Test Users | Thêm Gmail đó vào **Audience / Test users** trên Google Cloud Console |
| Đăng nhập xong vẫn quay lại trang Login | Chạy qua `http://localhost:5222` bị trình duyệt chặn Cookie `Secure` (`CookieSecurePolicy.Always`) | Chạy bằng `dotnet run --launch-profile https` và mở `https://localhost:7143` |
| Không nhận được OTP qua Gmail | Chưa cấu hình `Email:*` hoặc dùng mật khẩu Gmail thường thay vì App Password | Tạo App Password 16 ký tự (Mục 5.2); hoặc mở file `.html` trong `App_Data/EmailOutbox` khi test local |
| Trợ lý AI báo lỗi kết nối | Dịch vụ Ollama chưa chạy hoặc chưa tải model | Chạy Ollama và `ollama pull qwen3.5:4b` (Mục 8) |

---

> **Lưu ý khi đẩy lên Git:** File `.gitignore` ở thư mục gốc hiện có dòng `.md`. Nếu muốn theo dõi `README.md` trên Git, hãy thêm `!README.md` vào `.gitignore` hoặc chạy `git add -f README.md`.
