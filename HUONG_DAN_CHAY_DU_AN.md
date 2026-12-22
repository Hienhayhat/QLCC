# Hướng Dẫn Cài Đặt & Chạy Dự Án QLCC (`ApartmentManager`)

Tài liệu hướng dẫn từng bước để cài đặt, nạp cơ sở dữ liệu và chạy hoàn chỉnh phần mềm **Quản Lý Khu Chung Cư (QLCC)** trên Windows.

---

## 1. Yêu cầu môi trường

Cài đặt sẵn các công cụ sau trên Windows (khuyến nghị **Windows 10/11 64-bit**):

1. **.NET 9 SDK (x64)**: Tải bản *Windows x64 Installer* tại https://dotnet.microsoft.com/download/dotnet/9.0  
   Kiểm tra sau khi cài:
   ```powershell
   dotnet --list-sdks
   ```
2. **Docker Desktop** *(khuyên dùng — gọn nhẹ, chạy sẵn SQL Server 2022)*  
   *(Hoặc cài **SQL Server 2022 Express** trực tiếp trên Windows nếu không dùng Docker.)*
3. **Git** (để clone mã nguồn).

---

## 2. Tải mã nguồn (Clone)

```powershell
git clone https://github.com/Hienhayhat/QLCC.git
cd QLCC
```

---

## 3. Khởi động SQL Server & Import dữ liệu

### Cách A: Chạy bằng Docker *(Khuyến nghị — đã cấu hình sẵn)*

1. Mở **Docker Desktop** và chờ trạng thái *Engine running*.
2. Khởi chạy container **SQL Server 2022 Express** ở port `1433` (tự động lưu dữ liệu vào volume và mount thư mục `./backups`):
   ```powershell
   docker compose up -d
   ```
3. Chờ khoảng 10–15 giây để SQL Server khởi động xong, sau đó chạy script tạo database và nạp toàn bộ dữ liệu mẫu (`ApartmentManagerDB`):
   ```powershell
   powershell -ExecutionPolicy Bypass -File ".\Database\Import-SqlExpress.ps1" -ServerInstance "localhost,1433" -Username "sa" -Password "Qlcc@Sql2024!"
   ```
   Khi thấy dòng `Import completed successfully.` là hoàn tất.

> Chuỗi kết nối mặc định trong `ApartmentManager\app.config` đã trỏ sẵn về Docker (`Server=localhost,1433;Database=ApartmentManagerDB;User Id=sa;Password=Qlcc@Sql2024!;...`).

### Cách B: Dùng SQL Server Express cài trực tiếp trên Windows

1. Đảm bảo Windows Service `SQL Server (SQLEXPRESS)` đang chạy.
2. Chạy script import bằng Windows Authentication:
   ```powershell
   powershell -ExecutionPolicy Bypass -File ".\Database\Import-SqlExpress.ps1"
   ```
3. Cập nhật chuỗi kết nối trong `ApartmentManager\app.config` (hoặc nhập trực tiếp trên hộp thoại cấu hình kết nối khi mở app):
   ```xml
   <add name="ApartmentManagerDB"
        connectionString="Server=.\SQLEXPRESS;Database=ApartmentManagerDB;Trusted_Connection=True;Encrypt=False;TrustServerCertificate=True;"
        providerName="Microsoft.Data.SqlClient" />
   ```

---

## 4. Khôi phục gói NuGet, Build & Chạy ứng dụng

Chạy lần lượt các lệnh sau tại thư mục gốc `QLCC`:

```powershell
# 1. Tải các thư viện NuGet (chỉ cần chạy lần đầu)
dotnet restore ApartmentManager.sln

# 2. Build toàn bộ solution
dotnet build ApartmentManager.sln

# 3. Khởi chạy ứng dụng WinForms
dotnet run --project ApartmentManager\ApartmentManager.csproj --no-build
```

---

## 5. Tài khoản đăng nhập mẫu (theo từng vai trò RBAC)

Sau khi import dữ liệu, bạn có thể đăng nhập để kiểm tra phân quyền trên các vai trò sau:

| Vai trò | Tên đăng nhập | Mật khẩu | Phạm vi chính |
| :--- | :--- | :--- | :--- |
| **Super Admin** | `superadmin` | `Admin@123456` | Toàn quyền (gồm Backup/Restore, SMTP, AI, Phân quyền, Log) |
| **Manager** | `manager1` | `Manager@123` | Quản lý căn hộ, cư dân, chỉ số điện nước, hóa đơn, sơ đồ căn hộ, cảnh báo & gửi Email |
| **Resident (Cư dân)** | `resident1` | `Resident@123` | Chỉ xem căn hộ của mình, lịch sử điện nước, hóa đơn (VietQR), phản ánh, xe/khách |

*(Ngoài ra hệ thống tự khởi tạo thêm các tài khoản demo nhân sự như `admin1`, `ketoan01`, `letan01`, `kythuat01`, `baove01` qua `RolePermissionDAL`.)*

---

## 6. Cấu hình các tính năng nâng cao

### A. Bật Trợ lý AI Gemini (Chat RBAC, Quét ảnh công tơ OCR, Kiểm tra bất thường, Soạn Email AI)
1. Đăng nhập bằng tài khoản **Super Admin** (`superadmin`).
2. Vào menu **Cấu hình hệ thống** → nhấn nút **🤖 AI**.
3. Tick **Bật tính năng Gemini AI (`EnableAiFeatures`)**, dán **Gemini API Key** và giữ model mặc định **`gemini-3.5-flash-lite`** → nhấn **Lưu cấu hình AI**.
   *(Key sẽ được lưu an toàn trong bảng `SystemConfig` của database cục bộ, không bị đẩy lên Git.)*

### B. Bật gửi Email nhắc nợ / gia hạn hợp đồng qua SMTP
1. Đăng nhập **Super Admin** → vào **Cấu hình hệ thống** → nhấn nút **✉ SMTP**.
2. Tick **Bật gửi Email (`EnableEmailNotification`)**, nhập `SmtpHost` (ví dụ `smtp.gmail.com`), `SmtpPort` (`587`), tài khoản & **App Password**, rồi nhấn **Lưu cấu hình SMTP**.

### C. Sao lưu & Khôi phục CSDL (Admin)
- Vào **Cấu hình hệ thống** → mục **Cấu hình sao lưu tự động**:
  - Nhấn **▤ Sao lưu ngay** để tạo file `.bak` thật trong SQL Server Docker (`/var/opt/mssql/backup`, đồng bộ ra thư mục `QLCC\backups\`).
  - Nhấn **↺ Khôi phục** để chọn bản `.bak` cần khôi phục.

### D. Chuyển đổi Light / Dark Mode
- Nhấn biểu tượng **`☾` / `☀`** ở góc trên bên phải thanh Header — giao diện đổi tức thì trên mọi màn hình và tự động lưu lại cho lần mở sau.

---

## 7. Xử lý một số lỗi thường gặp

- **Lỗi `Kết nối SQL Server bị timeout`:** Kiểm tra Docker Desktop đã bật và chạy `docker ps` để chắc chắn container `qlcc-sqlserver` đang `Up` ở port `1433`.
- **Lỗi `MSB3021 / MSB3027: ApartmentManager.exe is being used by another process` khi build:** Đóng cửa sổ ứng dụng `ApartmentManager` đang chạy trước khi chạy `dotnet build`.
- **Chạy kiểm thử đơn vị (Unit Tests):**
  ```powershell
  dotnet test ApartmentManager.sln --no-build --filter "FullyQualifiedName~ApartmentBLLTests"
  ```
