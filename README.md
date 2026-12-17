# Vertix Club — Hệ thống Quản lý Phòng Gym (ASP.NET Core .NET 10 + ML.NET + Gemini AI)

Ứng dụng quản lý phòng gym tách biệt **RESTful Web API** (`QuanLyPhongGym_API`) và **Web MVC** (`QuanLyPhongGym_Web`), tích hợp SQL Server / LocalDB, mô hình dự đoán **ML.NET** (rủi ro bỏ tập, dự báo doanh thu, phân loại intent) và **ChatBoxAI** (ML.NET Offline + tùy chọn Gemini API).

## Cấu trúc thư mục

```text
WNC_QuanLyGym/
├── QuanLyPhongGym.sln          # Visual Studio Solution
├── QuanLyPhongGym_API/         # Backend ASP.NET Core Web API (.NET 10, Swagger, ML.NET, SqlClient)
├── QuanLyPhongGym_Web/         # Frontend ASP.NET Core MVC (.NET 10)
└── database/
    └── dbQUANLYPHONGGYM.sql    # Script SQL đầy đủ (DDL + dữ liệu mẫu)
```

## Yêu cầu môi trường

- [.NET 10 SDK](https://dotnet.microsoft.com/)
- SQL Server LocalDB (`(LocalDB)\MSSQLLocalDB`) hoặc SQL Server instance
- Visual Studio 2022/2026 hoặc VS Code

## Hướng dẫn chạy dự án

### 1. Cơ sở dữ liệu
- **Tự động (LocalDB)**: Khi chạy `QuanLyPhongGym_API`, hệ thống sẽ tự tạo file `App_Data/dbQUANLYPHONGGYM.mdf` (nếu chưa có), khởi tạo 8 bảng và nạp sẵn dữ liệu demo.
- **Thủ công (SQL Server)**: Chạy file `database/dbQUANLYPHONGGYM.sql` trong SSMS, sau đó cập nhật chuỗi kết nối `ConnectionStrings:DefaultConnection` trong `QuanLyPhongGym_API/appsettings.json`.

### 2. Chạy song song API và Web

**Cách 1 — Visual Studio:**
1. Mở `QuanLyPhongGym.sln`.
2. Chuột phải Solution → **Configure Startup Projects** → chọn **Multiple startup projects** → đặt **Start** cho cả `QuanLyPhongGym_API` và `QuanLyPhongGym_Web`.
3. Nhấn `F5`.

**Cách 2 — Terminal (PowerShell):**
```powershell
# Terminal 1: Chạy API (http://localhost:5023 — Swagger tại /swagger)
dotnet run --project QuanLyPhongGym_API

# Terminal 2: Chạy Web MVC (http://localhost:5168)
dotnet run --project QuanLyPhongGym_Web
```

### 3. Tài khoản đăng nhập mẫu (3 vai trò)
Khi chạy lần đầu, API sẽ tự khởi tạo bảng `tbTAIKHOAN` (mã hóa PBKDF2) với 3 tài khoản demo (có nút điền nhanh trên trang Login):

| Vai trò | Tên đăng nhập | Mật khẩu | Quyền hạn |
| :--- | :--- | :--- | :--- |
| **Admin** | `admin` | `123456` | Toàn quyền quản trị 8 phân hệ, CRUD đầy đủ, ML.NET & ChatBoxAI Quản trị |
| **Huấn luyện viên (PT)** | `hlv_hai` | `123456` | Trương Công Minh Hải — Xem học viên phụ trách, cập nhật lịch dạy & Trợ lý PT AI |
| **Hội viên (Khách hàng)** | `vinhquang` | `123456` | Hoàng Đình Vĩnh Quang — Xem thẻ, gia hạn gói, đặt lịch, Rewards & Trợ lý Cá nhân AI |

*(Khách hàng mới cũng có thể tự tạo tài khoản qua trang **Đăng ký**).*

### 4. Cấu hình Gemini API Key (tùy chọn)
ChatBoxAI mặc định chạy **ML.NET Offline AI** không cần API key. Để kết hợp Gemini AI, bạn có thể chọn 1 trong 3 cách:
- Nhập trực tiếp trên giao diện Web qua biểu tượng **Cài đặt** (lưu trên trình duyệt).
- Đặt biến môi trường `GEMINI_API_KEY`.
- Hoặc cấu hình `Gemini:ApiKey` trong `appsettings.Development.json` / User Secrets (không commit API key thật lên Git).
