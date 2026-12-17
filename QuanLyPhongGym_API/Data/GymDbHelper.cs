using System.Data;
using System.Security.Cryptography;
using Microsoft.Data.SqlClient;
using QuanLyPhongGym_API.Models;

namespace QuanLyPhongGym_API.Data;

/// <summary>
/// Lớp kết nối và thao tác CSDL dbQUANLYPHONGGYM dùng SqlConnection + SqlParameter an toàn.
/// </summary>
public class GymDbHelper
{
    private readonly string _primaryConnectionString;
    private readonly string? _fallbackConnectionString;
    private string? _resolvedConnectionString;
    private readonly SemaphoreSlim _initGate = new(1, 1);
    private volatile bool _isInitialized;

    public GymDbHelper(IConfiguration configuration)
    {
        _primaryConnectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Chưa cấu hình DefaultConnection.");
        _fallbackConnectionString = configuration.GetConnectionString("FallbackConnection");
    }

    public SqlConnection GetConnection() => new(_resolvedConnectionString ?? _primaryConnectionString);

    private async Task<string> ResolveConnectionAsync()
    {
        if (!string.IsNullOrWhiteSpace(_resolvedConnectionString))
            return _resolvedConnectionString;

        var primaryTask = CanConnectAsync(_primaryConnectionString);
        var fallbackTask = !string.IsNullOrWhiteSpace(_fallbackConnectionString)
            ? CanConnectAsync(_fallbackConnectionString)
            : Task.FromResult(false);

        await Task.WhenAll(primaryTask, fallbackTask);

        if (primaryTask.Result)
        {
            _resolvedConnectionString = _primaryConnectionString;
            return _resolvedConnectionString;
        }

        if (fallbackTask.Result && !string.IsNullOrWhiteSpace(_fallbackConnectionString))
        {
            _resolvedConnectionString = _fallbackConnectionString;
            return _resolvedConnectionString;
        }

        _resolvedConnectionString = _primaryConnectionString;
        return _resolvedConnectionString;
    }

    private static async Task<bool> CanConnectAsync(string connStr)
    {
        try
        {
            var sb = new SqlConnectionStringBuilder(connStr)
            {
                InitialCatalog = "master",
                ConnectTimeout = 4
            };
            sb.Remove("AttachDbFilename");
            using var conn = new SqlConnection(sb.ConnectionString);
            await conn.OpenAsync();
            return true;
        }
        catch
        {
            return false;
        }
    }

    private async Task EnsureReadyAsync()
    {
        if (_isInitialized) return;
        await EnsureDatabaseAndSeedAsync();
    }

    public async Task<DataTable> GetDataTableAsync(string sql, params SqlParameter[] parameters)
    {
        await EnsureReadyAsync();
        return await GetDataTableRawAsync(sql, parameters);
    }

    public async Task<int> ExecuteNonQueryAsync(string sql, params SqlParameter[] parameters)
    {
        await EnsureReadyAsync();
        return await ExecuteNonQueryRawAsync(sql, parameters);
    }

    public async Task<object?> ExecuteScalarAsync(string sql, params SqlParameter[] parameters)
    {
        await EnsureReadyAsync();
        return await ExecuteScalarRawAsync(sql, parameters);
    }

    private async Task<DataTable> GetDataTableRawAsync(string sql, params SqlParameter[] parameters)
    {
        using var conn = GetConnection();
        using var cmd = new SqlCommand(sql, conn);
        if (parameters.Length > 0) cmd.Parameters.AddRange(parameters);
        await conn.OpenAsync();
        using var reader = await cmd.ExecuteReaderAsync();
        var dt = new DataTable();
        dt.Load(reader);
        return dt;
    }

    private async Task<int> ExecuteNonQueryRawAsync(string sql, params SqlParameter[] parameters)
    {
        using var conn = GetConnection();
        using var cmd = new SqlCommand(sql, conn);
        if (parameters.Length > 0) cmd.Parameters.AddRange(parameters);
        await conn.OpenAsync();
        return await cmd.ExecuteNonQueryAsync();
    }

    private async Task<object?> ExecuteScalarRawAsync(string sql, params SqlParameter[] parameters)
    {
        using var conn = GetConnection();
        using var cmd = new SqlCommand(sql, conn);
        if (parameters.Length > 0) cmd.Parameters.AddRange(parameters);
        await conn.OpenAsync();
        return await cmd.ExecuteScalarAsync();
    }

    public async Task EnsureDatabaseAndSeedAsync()
    {
        if (_isInitialized) return;
        await _initGate.WaitAsync();
        try
        {
            if (_isInitialized) return;
            var active = await ResolveConnectionAsync();
            var sb = new SqlConnectionStringBuilder(active);
            if (string.IsNullOrWhiteSpace(sb.AttachDBFilename))
            {
                var dbName = string.IsNullOrWhiteSpace(sb.InitialCatalog) ? "dbQUANLYPHONGGYM" : sb.InitialCatalog;
                sb.InitialCatalog = "master";
                using var masterConn = new SqlConnection(sb.ConnectionString);
                await masterConn.OpenAsync();
                const string createDbSql = @"
                    IF DB_ID(@dbName) IS NULL
                    BEGIN
                        DECLARE @q NVARCHAR(MAX) = N'CREATE DATABASE ' + QUOTENAME(@dbName);
                        EXEC sp_executesql @q;
                    END";
                using var cmd = new SqlCommand(createDbSql, masterConn);
                cmd.Parameters.AddWithValue("@dbName", dbName);
                await cmd.ExecuteNonQueryAsync();
            }
            else
            {
                await EnsureAttachDbFileExistsAsync(sb);
            }

            const string schemaSql = @"
            IF OBJECT_ID(N'dbo.tbGOITAP', N'U') IS NULL
            CREATE TABLE dbo.tbGOITAP (
                MAGOI INT NOT NULL PRIMARY KEY,
                TENGOI NVARCHAR(150) NOT NULL,
                THOIHAN_NGAY INT NOT NULL,
                GIA NUMERIC(18, 0) NOT NULL,
                SO_BUOI_PT INT NOT NULL DEFAULT 0,
                DIEM_THUONG INT NOT NULL DEFAULT 100,
                MOTA NVARCHAR(MAX) NULL
            );

            IF OBJECT_ID(N'dbo.tbHLV', N'U') IS NULL
            CREATE TABLE dbo.tbHLV (
                MAHLV INT NOT NULL PRIMARY KEY,
                HOTEN NVARCHAR(150) NOT NULL,
                CHUYENMON NVARCHAR(150) NOT NULL,
                SDT NVARCHAR(20) NULL,
                KINHNGHIEM_NAM INT NOT NULL DEFAULT 1,
                TRANGTHAI NVARCHAR(50) NOT NULL DEFAULT N'Đang làm việc'
            );

            IF OBJECT_ID(N'dbo.tbHOIVIEN', N'U') IS NULL
            CREATE TABLE dbo.tbHOIVIEN (
                MAHV INT NOT NULL PRIMARY KEY,
                HOTEN NVARCHAR(150) NOT NULL,
                SDT NVARCHAR(20) NOT NULL,
                EMAIL NVARCHAR(150) NULL,
                GIOITINH NVARCHAR(10) NULL,
                NGAY_HET_HAN DATE NULL,
                MAGOI_HIEN_TAI INT NULL CONSTRAINT FK_HOIVIEN_GOI FOREIGN KEY REFERENCES dbo.tbGOITAP(MAGOI),
                MAHLV INT NULL CONSTRAINT FK_HOIVIEN_HLV FOREIGN KEY REFERENCES dbo.tbHLV(MAHLV),
                DIEM_TICH_LUY INT NOT NULL DEFAULT 0,
                HANG_THANH_VIEN NVARCHAR(30) NOT NULL DEFAULT N'Silver',
                MA_THE NVARCHAR(30) NOT NULL,
                THAM_NIEN_THANG INT NOT NULL DEFAULT 1,
                TRANGTHAI NVARCHAR(50) NOT NULL DEFAULT N'Hoạt động'
            );

            IF OBJECT_ID(N'dbo.tbDANGKYGOI', N'U') IS NULL
            CREATE TABLE dbo.tbDANGKYGOI (
                MADK INT NOT NULL PRIMARY KEY,
                MAHV INT NOT NULL CONSTRAINT FK_DK_HV FOREIGN KEY REFERENCES dbo.tbHOIVIEN(MAHV),
                MAGOI INT NOT NULL CONSTRAINT FK_DK_GOI FOREIGN KEY REFERENCES dbo.tbGOITAP(MAGOI),
                NGAY_BAT_DAU DATE NOT NULL,
                NGAY_KET_THUC DATE NOT NULL,
                TONG_TIEN NUMERIC(18, 0) NOT NULL,
                TRANGTHAI NVARCHAR(50) NOT NULL DEFAULT N'Đang hiệu lực'
            );

            IF OBJECT_ID(N'dbo.tbHOADON', N'U') IS NULL
            CREATE TABLE dbo.tbHOADON (
                MAHD INT NOT NULL PRIMARY KEY,
                MAHV INT NOT NULL CONSTRAINT FK_HD_HV FOREIGN KEY REFERENCES dbo.tbHOIVIEN(MAHV),
                LOAI_GD NVARCHAR(150) NOT NULL,
                SO_TIEN NUMERIC(18, 0) NOT NULL,
                NGAY_TT DATETIME NOT NULL,
                THANG_NAM NVARCHAR(7) NOT NULL,
                PHUONG_THUC NVARCHAR(50) NOT NULL
            );

            IF OBJECT_ID(N'dbo.tbCHECKIN', N'U') IS NULL
            CREATE TABLE dbo.tbCHECKIN (
                MACHECKIN INT NOT NULL PRIMARY KEY,
                MAHV INT NOT NULL CONSTRAINT FK_CI_HV FOREIGN KEY REFERENCES dbo.tbHOIVIEN(MAHV),
                THOI_GIAN DATETIME NOT NULL,
                KHU_VUC NVARCHAR(100) NOT NULL,
                GHI_CHU NVARCHAR(200) NULL
            );

            IF OBJECT_ID(N'dbo.tbLICHTAP', N'U') IS NULL
            CREATE TABLE dbo.tbLICHTAP (
                MALICH INT NOT NULL PRIMARY KEY,
                TIEUDE NVARCHAR(150) NOT NULL,
                MAHLV INT NOT NULL CONSTRAINT FK_LT_HLV FOREIGN KEY REFERENCES dbo.tbHLV(MAHLV),
                MAHV INT NULL CONSTRAINT FK_LT_HV FOREIGN KEY REFERENCES dbo.tbHOIVIEN(MAHV),
                THOI_GIAN NVARCHAR(100) NOT NULL,
                PHONG_TAP NVARCHAR(100) NOT NULL,
                TRANGTHAI NVARCHAR(50) NOT NULL
            );

            IF OBJECT_ID(N'dbo.tbLICHSUDIEM', N'U') IS NULL
            CREATE TABLE dbo.tbLICHSUDIEM (
                MADIEM INT NOT NULL PRIMARY KEY,
                MAHV INT NOT NULL CONSTRAINT FK_LD_HV FOREIGN KEY REFERENCES dbo.tbHOIVIEN(MAHV),
                TIEUDE NVARCHAR(200) NOT NULL,
                NGAY_GD NVARCHAR(50) NOT NULL,
                SO_DIEM INT NOT NULL,
                LOAI_GD NVARCHAR(30) NOT NULL
            );

            IF OBJECT_ID(N'dbo.tbTAIKHOAN', N'U') IS NULL
            CREATE TABLE dbo.tbTAIKHOAN (
                MATK INT NOT NULL PRIMARY KEY,
                TENDANGNHAP NVARCHAR(100) NOT NULL UNIQUE,
                MATKHAU_HASH NVARCHAR(256) NOT NULL,
                HOTEN NVARCHAR(150) NOT NULL,
                VAITRO NVARCHAR(30) NOT NULL,
                MAHV INT NULL CONSTRAINT FK_TK_HV FOREIGN KEY REFERENCES dbo.tbHOIVIEN(MAHV),
                MAHLV INT NULL CONSTRAINT FK_TK_HLV FOREIGN KEY REFERENCES dbo.tbHLV(MAHLV),
                TRANGTHAI NVARCHAR(50) NOT NULL DEFAULT N'Hoạt động',
                NGAY_TAO DATETIME NOT NULL DEFAULT GETDATE()
            );";
        await ExecuteNonQueryRawAsync(schemaSql);

            var hasGoi = Convert.ToInt32(await ExecuteScalarRawAsync("SELECT COUNT(*) FROM dbo.tbGOITAP"));
            if (hasGoi == 0)
            {
                await SeedInitialDataAsync();
                await EnsureRichDemoDataAsync();
            }
            await EnsureDefaultAccountsAsync();
            await EnsureRealisticRevenueAndCheckInsAsync();
            _isInitialized = true;
        }
        finally
        {
            _initGate.Release();
        }
    }

    private static async Task EnsureAttachDbFileExistsAsync(SqlConnectionStringBuilder sb)
    {
        var attachPath = sb.AttachDBFilename;
        if (string.IsNullOrWhiteSpace(attachPath)) return;

        if (attachPath.Contains("|DataDirectory|", StringComparison.OrdinalIgnoreCase))
        {
            var dataDir = AppDomain.CurrentDomain.GetData("DataDirectory")?.ToString()
                          ?? Path.Combine(AppContext.BaseDirectory, "App_Data");
            attachPath = attachPath.Replace("|DataDirectory|", dataDir, StringComparison.OrdinalIgnoreCase);
        }

        var fullPath = Path.GetFullPath(attachPath);
        if (File.Exists(fullPath)) return;

        var dir = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrWhiteSpace(dir))
            Directory.CreateDirectory(dir);

        var masterSb = new SqlConnectionStringBuilder(sb.ConnectionString)
        {
            InitialCatalog = "master"
        };
        masterSb.Remove("AttachDbFilename");

        var tempDbName = "dbQUANLYPHONGGYM_Init_" + Guid.NewGuid().ToString("N")[..8];
        var escapedPath = fullPath.Replace("'", "''");

        using var masterConn = new SqlConnection(masterSb.ConnectionString);
        await masterConn.OpenAsync();

        var createSql = $@"
            CREATE DATABASE [{tempDbName}]
            ON (NAME = N'dbQUANLYPHONGGYM', FILENAME = N'{escapedPath}');
            ALTER DATABASE [{tempDbName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
            EXEC sp_detach_db N'{tempDbName}', 'true';";
        using var cmd = new SqlCommand(createSql, masterConn);
        await cmd.ExecuteNonQueryAsync();
    }

    private async Task EnsureRichDemoDataAsync()
    {
        // Idempotent enrichment: bảo đảm luôn có 8 gói tập, 6 HLV, 20 hội viên, 12 lịch tập & hóa đơn đa dạng
        await ExecuteNonQueryRawAsync(@"
            IF NOT EXISTS (SELECT 1 FROM dbo.tbGOITAP WHERE MAGOI = 6)
            INSERT INTO dbo.tbGOITAP (MAGOI, TENGOI, THOIHAN_NGAY, GIA, SO_BUOI_PT, DIEM_THUONG, MOTA) VALUES
            (6, N'Gói Boxing & Muay Thai 3 Tháng', 90, 2250000, 12, 1400, N'Tập đối kháng bao cát, đốt 800 kcal/buổi cùng võ sĩ chuyên nghiệp.'),
            (7, N'Gói CoupleFit Đôi 6 Tháng', 180, 7600000, 16, 4200, N'Đặc quyền cho 2 người tập chung khung giờ, tặng kiểm tra InBody mỗi tháng.'),
            (8, N'Gói Recovery Yoga & Sauna', 60, 1150000, 4, 750, N'Giãn cơ phục hồi chuyên sâu, Yoga Pilates, xông hơi đá muối Himalaya.');

            IF NOT EXISTS (SELECT 1 FROM dbo.tbHLV WHERE MAHLV = 5)
            INSERT INTO dbo.tbHLV (MAHLV, HOTEN, CHUYENMON, SDT, KINHNGHIEM_NAM, TRANGTHAI) VALUES
            (5, N'Vũ Hải Đăng', N'Powerlifting & Strength', '0908555111', 8, N'Đang làm việc'),
            (6, N'Đinh Ngọc Ánh', N'Yoga Flow & Stretching', '0938777222', 4, N'Đang làm việc');
        ");

        var memberCount = Convert.ToInt32(await ExecuteScalarRawAsync("SELECT COUNT(*) FROM dbo.tbHOIVIEN"));
        if (memberCount < 16)
        {
            await ExecuteNonQueryRawAsync(@"
                IF NOT EXISTS (SELECT 1 FROM dbo.tbHOIVIEN WHERE MAHV = 11)
                INSERT INTO dbo.tbHOIVIEN (MAHV, HOTEN, SDT, EMAIL, GIOITINH, NGAY_HET_HAN, MAGOI_HIEN_TAI, MAHLV, DIEM_TICH_LUY, HANG_THANH_VIEN, MA_THE, THAM_NIEN_THANG, TRANGTHAI) VALUES
                (11, N'Huỳnh Tấn Phát', '0905102938', 'phatht@gmail.com', N'Nam', DATEADD(DAY, 150, GETDATE()), 7, 5, 11800, N'Gold', 'VTX-7211-GLD', 11, N'Hoạt động'),
                (12, N'Ngô Thanh Hằng', '0914908070', 'hangnt@gmail.com', N'Nữ', DATEADD(DAY, 95, GETDATE()), 8, 6, 7400, N'Gold', 'VTX-6802-GLD', 8, N'Hoạt động'),
                (13, N'Trương Gia Bảo', '0935678123', 'baotg@gmail.com', N'Nam', DATEADD(DAY, 4, GETDATE()), 6, NULL, 1200, N'Silver', 'VTX-3341-SLV', 2, N'Sắp hết hạn'),
                (14, N'Phan Thị Kim Ngân', '0909345612', 'nganptk@ute.udn.vn', N'Nữ', DATEADD(DAY, 240, GETDATE()), 4, 2, 22400, N'Platinum', 'VTX-9984-PLT', 26, N'Hoạt động'),
                (15, N'Cao Đức Mạnh', '0918765432', 'manhcd@gmail.com', N'Nam', DATEADD(DAY, -2, GETDATE()), 1, NULL, 380, N'Silver', 'VTX-1199-SLV', 1, N'Hết hạn'),
                (16, N'Lâm Bảo Ngọc', '0905456789', 'ngoclb@gmail.com', N'Nữ', DATEADD(DAY, 52, GETDATE()), 2, 6, 6100, N'Gold', 'VTX-5509-GLD', 6, N'Hoạt động'),
                (17, N'Đào Minh Quân', '0932888999', 'quandm@gmail.com', N'Nam', DATEADD(DAY, 110, GETDATE()), 6, 3, 8950, N'Gold', 'VTX-6104-GLD', 10, N'Hoạt động'),
                (18, N'Tô Thị Thảo Nhi', '0911654987', 'nhittt@gmail.com', N'Nữ', DATEADD(DAY, 7, GETDATE()), 5, NULL, 920, N'Silver', 'VTX-2207-SLV', 2, N'Sắp hết hạn'),
                (19, N'Bạch Công Khanh', '0908112299', 'khanhbc@gmail.com', N'Nam', DATEADD(DAY, 175, GETDATE()), 3, 5, 14300, N'Platinum', 'VTX-8912-PLT', 15, N'Hoạt động'),
                (20, N'Dương Quỳnh Anh', '0935991122', 'anhdq@gmail.com', N'Nữ', DATEADD(DAY, 28, GETDATE()), 8, 4, 4350, N'Silver', 'VTX-4890-SLV', 4, N'Hoạt động');
            ");

            var extraCi = new System.Text.StringBuilder("INSERT INTO dbo.tbCHECKIN (MACHECKIN, MAHV, THOI_GIAN, KHU_VUC, GHI_CHU) VALUES ");
            var nextCi = Convert.ToInt32(await ExecuteScalarRawAsync("SELECT ISNULL(MAX(MACHECKIN), 0) + 1 FROM dbo.tbCHECKIN"));
            var extraRows = new List<string>();
            var activeMore = new Dictionary<int, int> { { 11, 16 }, { 12, 13 }, { 14, 24 }, { 16, 12 }, { 17, 17 }, { 19, 19 }, { 20, 10 } };
            foreach (var kv in activeMore)
            {
                for (int i = 0; i < kv.Value; i++)
                {
                    int daysAgo = i == 0 ? 0 : (i * 27 / kv.Value);
                    string zone = (i % 4) switch
                    {
                        0 => "N'Khu Tạ & Máy Tầng 1'",
                        1 => "N'Phòng PT Cá Nhân'",
                        2 => "N'Sàn Boxing Zone'",
                        _ => "N'Cardio & Yoga Studio'"
                    };
                    extraRows.Add($"({nextCi++}, {kv.Key}, DATEADD(HOUR, -{(daysAgo * 24) + (i % 6) + 1}, GETDATE()), {zone}, N'Check-in tự động QR')");
                }
            }
            extraRows.Add($"({nextCi++}, 13, DATEADD(DAY, -17, GETDATE()), N'Sàn Boxing Zone', N'Tập thử buổi tối')");
            extraRows.Add($"({nextCi++}, 15, DATEADD(DAY, -24, GETDATE()), N'Khu Tạ & Máy Tầng 1', N'Buổi cuối trước hết hạn')");
            extraRows.Add($"({nextCi++}, 18, DATEADD(DAY, -14, GETDATE()), N'Cardio & Yoga Studio', N'Lớp sáng sớm')");
            extraCi.Append(string.Join(", ", extraRows)).Append(";");
            await ExecuteNonQueryRawAsync(extraCi.ToString());
        }

        await ExecuteNonQueryRawAsync(@"
            IF NOT EXISTS (SELECT 1 FROM dbo.tbLICHTAP WHERE MALICH = 6)
            INSERT INTO dbo.tbLICHTAP (MALICH, TIEUDE, MAHLV, MAHV, THOI_GIAN, PHONG_TAP, TRANGTHAI) VALUES
            (6, N'Powerlifting Bench & Deadlift Clinic', 5, 19, N'Hôm nay • 19:00 - 20:00', N'Khu Powerlifting Rack', N'Sắp diễn ra'),
            (7, N'Sunset Vinyasa Yoga Flow', 6, 12, N'Hôm nay • 18:00 - 19:00', N'Studio Yoga B', N'Đang diễn ra'),
            (8, N'Muay Thai Padwork & Burn', 3, 17, N'Ngày mai • 17:30 - 18:30', N'Sàn Boxing Zone', N'Đã đặt lịch'),
            (9, N'CoupleFit Full Body Functional', 1, 11, N'Ngày mai • 18:30 - 19:30', N'Khu PT Tầng 2', N'Đã đặt lịch'),
            (10, N'Rehabilitation Mobility & Sauna', 4, 14, N'Thứ 6 • 16:30 - 17:30', N'Phòng Recovery Zone', N'Đã đặt lịch'),
            (11, N'Core Balance & Stretching 1-1', 6, 16, N'Thứ 7 • 08:30 - 09:30', N'Studio Yoga A', N'Đã đặt lịch'),
            (12, N'Strength PR Testing Session', 5, 1, N'Chủ nhật • 09:00 - 10:30', N'Khu Powerlifting Rack', N'Đã đặt lịch');

            IF NOT EXISTS (SELECT 1 FROM dbo.tbLICHSUDIEM WHERE MADIEM = 7)
            INSERT INTO dbo.tbLICHSUDIEM (MADIEM, MAHV, TIEUDE, NGAY_GD, SO_DIEM, LOAI_GD) VALUES
            (7, 1, N'Đổi Combo Whey + Bình lắc thể thao', N'08/12/2026', -800, 'REDEEM'),
            (8, 1, N'Check-in Khu Powerlifting Rack', N'09/12/2026', 50, 'EARN'),
            (9, 1, N'Hoàn thành thử thách 20 buổi tháng 12', N'10/12/2026', 1000, 'EARN'),
            (10, 14, N'Gia hạn Platinum 12 Tháng (2x Bonus)', N'06/12/2026', 10000, 'EARN'),
            (11, 19, N'Đăng ký Gói VIP PT 6 Tháng', N'07/12/2026', 2500, 'EARN');
        ");

        await SeedRealistic6MonthInvoicesAsync();
        await SeedHistoricalCheckInsAsync();
    }

    private async Task EnsureRealisticRevenueAndCheckInsAsync()
    {
        // Nếu DB cũ còn chứa các hóa đơn giả lập gộp 11M–20M/hóa đơn hoặc thiếu check-in các tháng cũ, tự chuẩn hóa lại 1 lần
        var hasLegacyInflated = Convert.ToInt32(await ExecuteScalarRawAsync(
            "SELECT COUNT(*) FROM dbo.tbHOADON WHERE (LOAI_GD LIKE N'Đăng ký gói thành viên tháng %' OR LOAI_GD LIKE N'Gia hạn gói PT & Tiện ích VIP') AND SO_TIEN >= 7000000"));
        if (hasLegacyInflated > 0)
        {
            await ExecuteNonQueryRawAsync(
                "DELETE FROM dbo.tbHOADON WHERE LOAI_GD LIKE N'Đăng ký gói thành viên tháng %' OR LOAI_GD LIKE N'Gia hạn gói PT & Tiện ích VIP'");
            var curCount = Convert.ToInt32(await ExecuteScalarRawAsync("SELECT COUNT(*) FROM dbo.tbHOADON"));
            if (curCount < 25)
            {
                await ExecuteNonQueryRawAsync("DELETE FROM dbo.tbHOADON");
                await SeedRealistic6MonthInvoicesAsync();
            }
        }

        await SeedHistoricalCheckInsAsync();
    }

    private async Task SeedRealistic6MonthInvoicesAsync()
    {
        var now = DateTime.Now;
        var m0 = now.AddMonths(-5);
        var m1 = now.AddMonths(-4);
        var m2 = now.AddMonths(-3);
        var m3 = now.AddMonths(-2);
        var m4 = now.AddMonths(-1);
        var m5 = now;

        var invoices = new (int MaHv, string LoaiGd, decimal SoTien, DateTime NgayTt, string PhuongThuc)[]
        {
            // Tháng -5 (~15.79M)
            (1, "Đăng ký Gói Platinum 12 Tháng", 6800000m, new DateTime(m0.Year, m0.Month, 4, 9, 15, 0), "Chuyển khoản"),
            (3, "Đăng ký Gói VIP PT 6 Tháng", 4200000m, new DateTime(m0.Year, m0.Month, 8, 17, 20, 0), "Thẻ tín dụng"),
            (7, "Đăng ký Gói Pro Fitness 3 Tháng", 1450000m, new DateTime(m0.Year, m0.Month, 12, 18, 0, 0), "Chuyển khoản"),
            (12, "Đăng ký Gói Recovery Yoga & Sauna", 1150000m, new DateTime(m0.Year, m0.Month, 16, 10, 30, 0), "Ví VNPay"),
            (16, "Combo 5 buổi tập cùng HLV 1-1", 1250000m, new DateTime(m0.Year, m0.Month, 19, 16, 45, 0), "Chuyển khoản"),
            (2, "Đăng ký Gói Starter 1 Tháng", 550000m, new DateTime(m0.Year, m0.Month, 22, 8, 40, 0), "Tiền mặt"),
            (10, "Đăng ký Gói Student Pass 1 Tháng", 390000m, new DateTime(m0.Year, m0.Month, 25, 14, 10, 0), "Tiền mặt"),

            // Tháng -4 (~18.49M)
            (9, "Đăng ký Gói Platinum 12 Tháng", 6800000m, new DateTime(m1.Year, m1.Month, 3, 10, 0, 0), "Chuyển khoản"),
            (5, "Đăng ký Gói VIP PT 6 Tháng", 4200000m, new DateTime(m1.Year, m1.Month, 7, 17, 30, 0), "Thẻ tín dụng"),
            (17, "Đăng ký Gói Boxing & Muay Thai 3 Tháng", 2250000m, new DateTime(m1.Year, m1.Month, 11, 18, 15, 0), "Chuyển khoản"),
            (13, "Đăng ký Gói Boxing & Muay Thai 3 Tháng", 2250000m, new DateTime(m1.Year, m1.Month, 15, 19, 0, 0), "Chuyển khoản"),
            (8, "Đăng ký Gói Pro Fitness 3 Tháng", 1450000m, new DateTime(m1.Year, m1.Month, 19, 9, 20, 0), "Ví VNPay"),
            (20, "Đăng ký Gói Recovery Yoga & Sauna", 1150000m, new DateTime(m1.Year, m1.Month, 23, 16, 0, 0), "Tiền mặt"),
            (6, "Đăng ký Gói Student Pass 1 Tháng", 390000m, new DateTime(m1.Year, m1.Month, 26, 15, 10, 0), "Tiền mặt"),

            // Tháng -3 (~21.15M)
            (11, "Đăng ký Gói CoupleFit Đôi 6 Tháng", 7600000m, new DateTime(m2.Year, m2.Month, 5, 11, 0, 0), "Chuyển khoản"),
            (14, "Đăng ký Gói Platinum 12 Tháng", 6800000m, new DateTime(m2.Year, m2.Month, 9, 17, 45, 0), "Thẻ tín dụng"),
            (19, "Đăng ký Gói VIP PT 6 Tháng", 4200000m, new DateTime(m2.Year, m2.Month, 14, 18, 30, 0), "Chuyển khoản"),
            (16, "Đăng ký Gói Pro Fitness 3 Tháng", 1450000m, new DateTime(m2.Year, m2.Month, 18, 9, 0, 0), "Tiền mặt"),
            (4, "Đăng ký Gói Starter 1 Tháng", 550000m, new DateTime(m2.Year, m2.Month, 21, 16, 20, 0), "Ví VNPay"),
            (15, "Đăng ký Gói Starter 1 Tháng", 550000m, new DateTime(m2.Year, m2.Month, 24, 17, 0, 0), "Tiền mặt"),

            // Tháng -2 (~19.84M)
            (1, "Gia hạn Gói Platinum 12 Tháng", 6800000m, new DateTime(m3.Year, m3.Month, 4, 10, 15, 0), "Chuyển khoản"),
            (3, "Gia hạn Gói VIP PT 6 Tháng", 4200000m, new DateTime(m3.Year, m3.Month, 8, 17, 0, 0), "Thẻ tín dụng"),
            (5, "Combo 10 buổi tập cùng HLV 1-1", 3600000m, new DateTime(m3.Year, m3.Month, 12, 18, 20, 0), "Chuyển khoản"),
            (17, "Gia hạn Gói Boxing & Muay Thai 3 Tháng", 2250000m, new DateTime(m3.Year, m3.Month, 16, 19, 10, 0), "Chuyển khoản"),
            (7, "Gia hạn Gói Pro Fitness 3 Tháng", 1450000m, new DateTime(m3.Year, m3.Month, 20, 8, 30, 0), "Tiền mặt"),
            (12, "Gia hạn Gói Recovery Yoga & Sauna", 1150000m, new DateTime(m3.Year, m3.Month, 24, 15, 40, 0), "Ví VNPay"),
            (18, "Đăng ký Gói Student Pass 1 Tháng", 390000m, new DateTime(m3.Year, m3.Month, 27, 13, 30, 0), "Tiền mặt"),

            // Tháng -1 (~23.45M)
            (11, "Gia hạn Gói CoupleFit Đôi 6 Tháng", 7600000m, new DateTime(m4.Year, m4.Month, 3, 9, 45, 0), "Chuyển khoản"),
            (9, "Gia hạn Gói Platinum 12 Tháng", 6800000m, new DateTime(m4.Year, m4.Month, 7, 17, 15, 0), "Thẻ tín dụng"),
            (19, "Gia hạn Gói VIP PT 6 Tháng", 4200000m, new DateTime(m4.Year, m4.Month, 12, 18, 0, 0), "Chuyển khoản"),
            (13, "Gia hạn Gói Boxing & Muay Thai 3 Tháng", 2250000m, new DateTime(m4.Year, m4.Month, 17, 18, 40, 0), "Ví VNPay"),
            (8, "Gia hạn Gói Pro Fitness 3 Tháng", 1450000m, new DateTime(m4.Year, m4.Month, 21, 10, 20, 0), "Tiền mặt"),
            (20, "Gia hạn Gói Recovery Yoga & Sauna", 1150000m, new DateTime(m4.Year, m4.Month, 25, 16, 50, 0), "Chuyển khoản"),

            // Tháng hiện tại (~26.60M)
            (11, "Đăng ký Gói CoupleFit Đôi 6 Tháng", 7600000m, new DateTime(m5.Year, m5.Month, Math.Min(2, now.Day), 10, 0, 0), "Chuyển khoản"),
            (14, "Gia hạn Gói Platinum 12 Tháng", 6800000m, new DateTime(m5.Year, m5.Month, Math.Min(4, now.Day), 16, 30, 0), "Thẻ tín dụng"),
            (19, "Đăng ký Gói VIP PT 6 Tháng", 4200000m, new DateTime(m5.Year, m5.Month, Math.Min(6, now.Day), 17, 45, 0), "Chuyển khoản"),
            (3, "Combo 8 buổi tập cùng HLV 1-1", 2600000m, new DateTime(m5.Year, m5.Month, Math.Min(8, now.Day), 18, 10, 0), "Chuyển khoản"),
            (17, "Đăng ký Gói Boxing & Muay Thai 3 Tháng", 2250000m, new DateTime(m5.Year, m5.Month, Math.Min(10, now.Day), 18, 30, 0), "Chuyển khoản"),
            (16, "Đăng ký Gói Pro Fitness 3 Tháng", 1450000m, new DateTime(m5.Year, m5.Month, Math.Min(12, now.Day), 9, 15, 0), "Tiền mặt"),
            (12, "Đăng ký Gói Recovery Yoga & Sauna", 1150000m, new DateTime(m5.Year, m5.Month, Math.Min(14, now.Day), 15, 20, 0), "Ví VNPay"),
            (2, "Đăng ký Gói Starter 1 Tháng", 550000m, new DateTime(m5.Year, m5.Month, Math.Min(15, now.Day), 11, 5, 0), "Tiền mặt")
        };

        var existingHvDt = await GetDataTableRawAsync("SELECT MAHV FROM dbo.tbHOIVIEN");
        var validHvIds = new HashSet<int>();
        foreach (DataRow r in existingHvDt.Rows) validHvIds.Add(Convert.ToInt32(r["MAHV"]));
        if (validHvIds.Count == 0) return;
        int fallbackHv = validHvIds.First();

        var nextHd = Convert.ToInt32(await ExecuteScalarRawAsync("SELECT ISNULL(MAX(MAHD), 0) + 1 FROM dbo.tbHOADON"));
        foreach (var inv in invoices)
        {
            int hvId = validHvIds.Contains(inv.MaHv) ? inv.MaHv : fallbackHv;
            await ExecuteNonQueryRawAsync(
                "INSERT INTO dbo.tbHOADON (MAHD, MAHV, LOAI_GD, SO_TIEN, NGAY_TT, THANG_NAM, PHUONG_THUC) VALUES (@id, @hv, @loai, @tien, @ngay, @ym, @pt)",
                new SqlParameter("@id", nextHd++),
                new SqlParameter("@hv", hvId),
                new SqlParameter("@loai", inv.LoaiGd),
                new SqlParameter("@tien", inv.SoTien),
                new SqlParameter("@ngay", inv.NgayTt),
                new SqlParameter("@ym", inv.NgayTt.ToString("yyyy-MM")),
                new SqlParameter("@pt", inv.PhuongThuc));
        }
    }

    private async Task SeedHistoricalCheckInsAsync()
    {
        // Bảo đảm các tháng trước (-5 đến -2) có dữ liệu check-in thật trong tbCHECKIN để hồi quy doanh thu ổn định
        var oldCheckIns = Convert.ToInt32(await ExecuteScalarRawAsync(
            "SELECT COUNT(*) FROM dbo.tbCHECKIN WHERE THOI_GIAN < DATEADD(DAY, -45, GETDATE())"));
        if (oldCheckIns >= 20) return;

        var existingHvDt = await GetDataTableRawAsync("SELECT MAHV FROM dbo.tbHOIVIEN ORDER BY MAHV ASC");
        var hvIds = new List<int>();
        foreach (DataRow r in existingHvDt.Rows) hvIds.Add(Convert.ToInt32(r["MAHV"]));
        if (hvIds.Count == 0) return;

        var zones = new[] { "Khu Tạ & Máy Tầng 1", "Phòng PT Cá Nhân", "Cardio & Yoga Studio", "Sàn Boxing Zone" };
        var monthTargets = new (int Offset, int Count)[] { (-5, 32), (-4, 38), (-3, 44), (-2, 42) };
        var nextCi = Convert.ToInt32(await ExecuteScalarRawAsync("SELECT ISNULL(MAX(MACHECKIN), 0) + 1 FROM dbo.tbCHECKIN"));
        var now = DateTime.Now;
        var rows = new List<string>();

        foreach (var (offset, count) in monthTargets)
        {
            var m = now.AddMonths(offset);
            int daysInMonth = DateTime.DaysInMonth(m.Year, m.Month);
            for (int i = 0; i < count; i++)
            {
                int hv = hvIds[i % Math.Min(hvIds.Count, 12)];
                int day = Math.Clamp((i * (daysInMonth - 2) / count) + 1, 1, daysInMonth);
                int hour = 7 + (i % 12);
                var ts = new DateTime(m.Year, m.Month, day, hour, (i * 7) % 60, 0);
                var zone = zones[i % zones.Length];
                rows.Add($"({nextCi++}, {hv}, '{ts:yyyy-MM-dd HH:mm:ss}', N'{zone}', N'Check-in lịch sử')");
            }
        }

        if (rows.Count > 0)
        {
            await ExecuteNonQueryRawAsync(
                $"INSERT INTO dbo.tbCHECKIN (MACHECKIN, MAHV, THOI_GIAN, KHU_VUC, GHI_CHU) VALUES {string.Join(", ", rows)};");
        }
    }

    private async Task SeedInitialDataAsync()
    {
        const string seedGoiHlv = @"
            INSERT INTO dbo.tbGOITAP (MAGOI, TENGOI, THOIHAN_NGAY, GIA, SO_BUOI_PT, DIEM_THUONG, MOTA) VALUES
            (1, N'Gói Starter 1 Tháng', 30, 550000, 1, 300, N'Tập tự do tất cả khung giờ, tặng 1 buổi đánh giá chỉ số InBody.'),
            (2, N'Gói Pro Fitness 3 Tháng', 90, 1450000, 3, 900, N'Không giới hạn Yoga, GroupX, Cardio & xông hơi thư giãn.'),
            (3, N'Gói VIP PT 6 Tháng', 180, 4200000, 18, 2500, N'Huấn luyện viên 1-1 chuyên sâu, giáo án dinh dưỡng cá nhân hóa.'),
            (4, N'Gói Platinum 12 Tháng', 365, 6800000, 24, 5000, N'Full đặc quyền VIP, tủ đồ riêng, khăn tập & ưu đãi PT suốt năm.'),
            (5, N'Gói Student Pass 1 Tháng', 30, 390000, 0, 200, N'Ưu đãi sinh viên khung giờ 05:30 - 16:00 hàng ngày.');

            INSERT INTO dbo.tbHLV (MAHLV, HOTEN, CHUYENMON, SDT, KINHNGHIEM_NAM, TRANGTHAI) VALUES
            (1, N'Trương Công Minh Hải', N'Hypertrophy & Tăng cơ', '0905123456', 6, N'Đang làm việc'),
            (2, N'Trần Thảo Vy', N'Giảm mỡ & Yoga Pilates', '0905222333', 5, N'Đang làm việc'),
            (3, N'Phạm Hoàng Minh', N'Boxing & Cardio HIIT', '0914888999', 4, N'Đang làm việc'),
            (4, N'Lê Tuấn Kiệt', N'Phục hồi chức năng & Core', '0935666777', 7, N'Đang làm việc');";
        await ExecuteNonQueryRawAsync(seedGoiHlv);

        const string seedMembers = @"
            INSERT INTO dbo.tbHOIVIEN (MAHV, HOTEN, SDT, EMAIL, GIOITINH, NGAY_HET_HAN, MAGOI_HIEN_TAI, MAHLV, DIEM_TICH_LUY, HANG_THANH_VIEN, MA_THE, THAM_NIEN_THANG, TRANGTHAI) VALUES
            (1, N'Hoàng Đình Vĩnh Quang', '0905312231', 'quanghdv@ute.udn.vn', N'Nam', DATEADD(DAY, 85, GETDATE()), 4, 1, 12480, N'Gold', 'VTX-8842-GOLD', 14, N'Hoạt động'),
            (2, N'Lê Văn Hải', '0905112233', 'levanhai@ute.udn.vn', N'Nam', DATEADD(DAY, 5, GETDATE()), 1, NULL, 1850, N'Silver', 'VTX-4012-SLV', 2, N'Sắp hết hạn'),
            (3, N'Nguyễn Ngọc Hân', '0914223344', 'hannn@gmail.com', N'Nữ', DATEADD(DAY, 42, GETDATE()), 3, 2, 16200, N'Platinum', 'VTX-9910-PLT', 18, N'Hoạt động'),
            (4, N'Phạm Gia Huy', '0935445566', 'huygp@gmail.com', N'Nam', DATEADD(DAY, 3, GETDATE()), 1, NULL, 640, N'Silver', 'VTX-2190-SLV', 1, N'Sắp hết hạn'),
            (5, N'Đặng Thu Trang', '0905778899', 'trangdt@gmail.com', N'Nữ', DATEADD(DAY, 120, GETDATE()), 3, 2, 9400, N'Gold', 'VTX-6621-GLD', 9, N'Hoạt động'),
            (6, N'Võ Thành Đạt', '0918334455', 'datvt@gmail.com', N'Nam', DATEADD(DAY, -4, GETDATE()), 5, NULL, 420, N'Silver', 'VTX-1104-SLV', 2, N'Hết hạn'),
            (7, N'Bùi Quang Vinh', '0905998877', 'vinhbq@gmail.com', N'Nam', DATEADD(DAY, 65, GETDATE()), 2, 3, 5300, N'Gold', 'VTX-5120-GLD', 7, N'Hoạt động'),
            (8, N'Hoàng Mỹ Linh', '0932114477', 'linhhm@gmail.com', N'Nữ', DATEADD(DAY, 8, GETDATE()), 2, NULL, 2100, N'Silver', 'VTX-3098-SLV', 3, N'Sắp hết hạn'),
            (9, N'Đỗ Anh Tú', '0911223388', 'tuda@gmail.com', N'Nam', DATEADD(DAY, 210, GETDATE()), 4, 1, 18900, N'Platinum', 'VTX-9501-PLT', 24, N'Hoạt động'),
            (10, N'Lý Khánh Vy', '0909665544', 'vylk@gmail.com', N'Nữ', DATEADD(DAY, 19, GETDATE()), 5, 4, 3450, N'Silver', 'VTX-4478-SLV', 5, N'Hoạt động');";
        await ExecuteNonQueryRawAsync(seedMembers);

        const string seedSchedulesAndPoints = @"
            INSERT INTO dbo.tbLICHTAP (MALICH, TIEUDE, MAHLV, MAHV, THOI_GIAN, PHONG_TAP, TRANGTHAI) VALUES
            (1, N'Upper Body Hypertrophy 1-1', 1, 1, N'Hôm nay • 17:30 - 18:30', N'Khu PT Tầng 2', N'Đang diễn ra'),
            (2, N'Fat Burn & Core Pilates', 2, 3, N'Hôm nay • 18:30 - 19:30', N'Studio Yoga A', N'Sắp diễn ra'),
            (3, N'Boxing Cardio HIIT', 3, 7, N'Ngày mai • 06:30 - 07:30', N'Sàn Boxing Zone', N'Đã đặt lịch'),
            (4, N'Đánh giá InBody & Giãn cơ', 4, 10, N'Ngày mai • 17:00 - 18:00', N'Phòng Đo Chỉ Số', N'Đã đặt lịch'),
            (5, N'Lower Body & Squat Form', 1, 9, N'Thứ 6 • 18:00 - 19:00', N'Khu Free Weight', N'Đã đặt lịch');

            INSERT INTO dbo.tbLICHSUDIEM (MADIEM, MAHV, TIEUDE, NGAY_GD, SO_DIEM, LOAI_GD) VALUES
            (1, 1, N'Đăng ký Gói Platinum 12 Tháng', N'02/12/2026', 5000, 'EARN'),
            (2, 1, N'Chuỗi Check-in 14 ngày liên tiếp', N'05/12/2026', 1200, 'EARN'),
            (3, 1, N'Đổi - Buổi PT Chuyên Sâu', N'06/12/2026', -1500, 'REDEEM'),
            (4, 1, N'Thưởng giới thiệu bạn tập mới', N'07/12/2026', 2500, 'EARN'),
            (5, 1, N'Check-in giờ vàng buổi sáng', N'08/12/2026', 450, 'EARN'),
            (6, 3, N'Gia hạn Gói VIP PT 6 Tháng', N'04/12/2026', 2500, 'EARN');";
        await ExecuteNonQueryRawAsync(seedSchedulesAndPoints);

        // Seed check-in lượt tập 30 ngày (tạo phân bố rõ cho ML.NET phân loại Active vs Churn Risk)
        var ciSql = new System.Text.StringBuilder("INSERT INTO dbo.tbCHECKIN (MACHECKIN, MAHV, THOI_GIAN, KHU_VUC, GHI_CHU) VALUES ");
        var values = new List<string>();
        int ciId = 1;
        // Hội viên chăm chỉ (1, 3, 5, 7, 9, 10)
        var diligent = new Dictionary<int, int> { { 1, 18 }, { 3, 21 }, { 5, 15 }, { 7, 14 }, { 9, 22 }, { 10, 12 } };
        foreach (var kv in diligent)
        {
            for (int i = 0; i < kv.Value; i++)
            {
                int daysAgo = i == 0 ? 0 : (i * 28 / kv.Value);
                string zone = (i % 3) switch { 0 => "N'Khu Tạ & Máy Tầng 1'", 1 => "N'Phòng PT Cá Nhân'", _ => "N'Cardio & Yoga Studio'" };
                values.Add($"({ciId++}, {kv.Key}, DATEADD(HOUR, -{(daysAgo * 24) + (i % 5) + 1}, GETDATE()), {zone}, N'Check-in QR hợp lệ')");
            }
        }
        // Hội viên có dấu hiệu bỏ tập (2, 4, 6, 8)
        values.Add($"({ciId++}, 2, DATEADD(DAY, -16, GETDATE()), N'Khu Tạ & Máy Tầng 1', N'Tập buổi tối')");
        values.Add($"({ciId++}, 2, DATEADD(DAY, -24, GETDATE()), N'Khu Tạ & Máy Tầng 1', N'Tập buổi tối')");
        values.Add($"({ciId++}, 4, DATEADD(DAY, -19, GETDATE()), N'Cardio & Yoga Studio', N'Buổi đầu')");
        values.Add($"({ciId++}, 6, DATEADD(DAY, -25, GETDATE()), N'Khu Tạ & Máy Tầng 1', N'Trước khi hết hạn')");
        values.Add($"({ciId++}, 8, DATEADD(DAY, -12, GETDATE()), N'Cardio & Yoga Studio', N'Lớp Yoga tối')");
        values.Add($"({ciId++}, 8, DATEADD(DAY, -18, GETDATE()), N'Cardio & Yoga Studio', N'Lớp Yoga tối')");
        values.Add($"({ciId++}, 8, DATEADD(DAY, -26, GETDATE()), N'Cardio & Yoga Studio', N'Lớp Yoga tối')");
        ciSql.Append(string.Join(",\n", values)).Append(";");
        await ExecuteNonQueryRawAsync(ciSql.ToString());

        // Hóa đơn 6 tháng thực tế sẽ được nạp đầy đủ trong EnsureRichDemoDataAsync / SeedRealistic6MonthInvoicesAsync

        const string seedDk = @"
            INSERT INTO dbo.tbDANGKYGOI (MADK, MAHV, MAGOI, NGAY_BAT_DAU, NGAY_KET_THUC, TONG_TIEN, TRANGTHAI) VALUES
            (1, 1, 4, DATEADD(DAY, -280, GETDATE()), DATEADD(DAY, 85, GETDATE()), 6800000, N'Đang hiệu lực'),
            (2, 2, 1, DATEADD(DAY, -25, GETDATE()), DATEADD(DAY, 5, GETDATE()), 550000, N'Sắp hết hạn'),
            (3, 3, 3, DATEADD(DAY, -138, GETDATE()), DATEADD(DAY, 42, GETDATE()), 4200000, N'Đang hiệu lực'),
            (4, 5, 3, DATEADD(DAY, -60, GETDATE()), DATEADD(DAY, 120, GETDATE()), 4200000, N'Đang hiệu lực');";
        await ExecuteNonQueryRawAsync(seedDk);
    }

    public async Task<List<GoiTap>> GetAllGoiTapAsync()
    {
        var dt = await GetDataTableAsync("SELECT * FROM dbo.tbGOITAP ORDER BY MAGOI ASC");
        var list = new List<GoiTap>();
        foreach (DataRow r in dt.Rows)
        {
            list.Add(new GoiTap
            {
                MaGoi = Convert.ToInt32(r["MAGOI"]),
                TenGoi = r["TENGOI"].ToString() ?? "",
                ThoiHanNgay = Convert.ToInt32(r["THOIHAN_NGAY"]),
                Gia = Convert.ToDecimal(r["GIA"]),
                SoBuoiPt = Convert.ToInt32(r["SO_BUOI_PT"]),
                DiemThuong = Convert.ToInt32(r["DIEM_THUONG"]),
                MoTa = r["MOTA"]?.ToString() ?? ""
            });
        }
        return list;
    }

    public async Task<int> UpsertGoiTapAsync(GoiTap g)
    {
        if (g.MaGoi <= 0)
        {
            g.MaGoi = Convert.ToInt32(await ExecuteScalarAsync("SELECT ISNULL(MAX(MAGOI), 0) + 1 FROM dbo.tbGOITAP"));
            const string insertSql = @"INSERT INTO dbo.tbGOITAP (MAGOI, TENGOI, THOIHAN_NGAY, GIA, SO_BUOI_PT, DIEM_THUONG, MOTA)
                                       VALUES (@id, @ten, @ngay, @gia, @pt, @diem, @mota)";
            return await ExecuteNonQueryAsync(insertSql,
                new SqlParameter("@id", g.MaGoi),
                new SqlParameter("@ten", g.TenGoi),
                new SqlParameter("@ngay", g.ThoiHanNgay),
                new SqlParameter("@gia", g.Gia),
                new SqlParameter("@pt", g.SoBuoiPt),
                new SqlParameter("@diem", g.DiemThuong),
                new SqlParameter("@mota", g.MoTa));
        }

        const string updateSql = @"UPDATE dbo.tbGOITAP SET TENGOI=@ten, THOIHAN_NGAY=@ngay, GIA=@gia, SO_BUOI_PT=@pt, DIEM_THUONG=@diem, MOTA=@mota WHERE MAGOI=@id";
        return await ExecuteNonQueryAsync(updateSql,
            new SqlParameter("@id", g.MaGoi),
            new SqlParameter("@ten", g.TenGoi),
            new SqlParameter("@ngay", g.ThoiHanNgay),
            new SqlParameter("@gia", g.Gia),
            new SqlParameter("@pt", g.SoBuoiPt),
            new SqlParameter("@diem", g.DiemThuong),
            new SqlParameter("@mota", g.MoTa));
    }

    public async Task<int> DeleteGoiTapAsync(int maGoi)
        => await ExecuteNonQueryAsync("DELETE FROM dbo.tbGOITAP WHERE MAGOI = @id", new SqlParameter("@id", maGoi));

    public async Task<List<HuanLuyenVien>> GetAllHlvAsync()
    {
        var dt = await GetDataTableAsync("SELECT * FROM dbo.tbHLV ORDER BY MAHLV ASC");
        var list = new List<HuanLuyenVien>();
        foreach (DataRow r in dt.Rows)
        {
            list.Add(new HuanLuyenVien
            {
                MaHlv = Convert.ToInt32(r["MAHLV"]),
                HoTen = r["HOTEN"].ToString() ?? "",
                ChuyenMon = r["CHUYENMON"].ToString() ?? "",
                Sdt = r["SDT"]?.ToString() ?? "",
                KinhNghiemNam = Convert.ToInt32(r["KINHNGHIEM_NAM"]),
                TrangThai = r["TRANGTHAI"]?.ToString() ?? "Đang làm việc"
            });
        }
        return list;
    }

    public async Task<int> UpsertHlvAsync(HuanLuyenVien hlv)
    {
        if (hlv.MaHlv <= 0)
        {
            hlv.MaHlv = Convert.ToInt32(await ExecuteScalarAsync("SELECT ISNULL(MAX(MAHLV), 0) + 1 FROM dbo.tbHLV"));
            const string insertSql = @"INSERT INTO dbo.tbHLV (MAHLV, HOTEN, CHUYENMON, SDT, KINHNGHIEM_NAM, TRANGTHAI)
                                       VALUES (@id, @ten, @cm, @sdt, @kn, @tt)";
            return await ExecuteNonQueryAsync(insertSql,
                new SqlParameter("@id", hlv.MaHlv),
                new SqlParameter("@ten", hlv.HoTen),
                new SqlParameter("@cm", hlv.ChuyenMon),
                new SqlParameter("@sdt", hlv.Sdt),
                new SqlParameter("@kn", hlv.KinhNghiemNam),
                new SqlParameter("@tt", string.IsNullOrWhiteSpace(hlv.TrangThai) ? "Đang làm việc" : hlv.TrangThai));
        }

        const string updateSql = @"UPDATE dbo.tbHLV SET HOTEN=@ten, CHUYENMON=@cm, SDT=@sdt, KINHNGHIEM_NAM=@kn, TRANGTHAI=@tt WHERE MAHLV=@id";
        return await ExecuteNonQueryAsync(updateSql,
            new SqlParameter("@id", hlv.MaHlv),
            new SqlParameter("@ten", hlv.HoTen),
            new SqlParameter("@cm", hlv.ChuyenMon),
            new SqlParameter("@sdt", hlv.Sdt),
            new SqlParameter("@kn", hlv.KinhNghiemNam),
            new SqlParameter("@tt", string.IsNullOrWhiteSpace(hlv.TrangThai) ? "Đang làm việc" : hlv.TrangThai));
    }

    public async Task<int> DeleteHlvAsync(int maHlv)
        => await ExecuteNonQueryAsync("DELETE FROM dbo.tbHLV WHERE MAHLV = @id", new SqlParameter("@id", maHlv));

    public async Task<List<HoiVien>> GetAllHoiVienAsync()
    {
        const string sql = @"
            SELECT hv.*,
                   g.TENGOI,
                   hlv.HOTEN AS TENHLV,
                   ISNULL((SELECT COUNT(*) FROM dbo.tbCHECKIN c WHERE c.MAHV = hv.MAHV AND c.THOI_GIAN >= DATEADD(DAY, -30, GETDATE())), 0) AS SO_BUOI_30,
                   ISNULL((SELECT DATEDIFF(DAY, MAX(c.THOI_GIAN), GETDATE()) FROM dbo.tbCHECKIN c WHERE c.MAHV = hv.MAHV), 30) AS NGAY_CHUA_TAP
            FROM dbo.tbHOIVIEN hv
            LEFT JOIN dbo.tbGOITAP g ON hv.MAGOI_HIEN_TAI = g.MAGOI
            LEFT JOIN dbo.tbHLV hlv ON hv.MAHLV = hlv.MAHLV
            ORDER BY hv.MAHV ASC";
        var dt = await GetDataTableAsync(sql);
        var list = new List<HoiVien>();
        foreach (DataRow r in dt.Rows)
        {
            var ngayHetHan = r["NGAY_HET_HAN"] == DBNull.Value ? (DateTime?)null : Convert.ToDateTime(r["NGAY_HET_HAN"]);
            var dbTrangThai = r["TRANGTHAI"]?.ToString() ?? "Hoạt động";
            list.Add(new HoiVien
            {
                MaHv = Convert.ToInt32(r["MAHV"]),
                HoTen = r["HOTEN"].ToString() ?? "",
                Sdt = r["SDT"].ToString() ?? "",
                Email = r["EMAIL"]?.ToString() ?? "",
                GioiTinh = r["GIOITINH"]?.ToString() ?? "Nam",
                NgayHetHan = ngayHetHan,
                MaGoiHienTai = r["MAGOI_HIEN_TAI"] == DBNull.Value ? null : Convert.ToInt32(r["MAGOI_HIEN_TAI"]),
                TenGoi = r["TENGOI"]?.ToString(),
                MaHlv = r["MAHLV"] == DBNull.Value ? null : Convert.ToInt32(r["MAHLV"]),
                TenHlv = r["TENHLV"]?.ToString(),
                DiemTichLuy = Convert.ToInt32(r["DIEM_TICH_LUY"]),
                HangThanhVien = r["HANG_THANH_VIEN"]?.ToString() ?? "Silver",
                MaThe = r["MA_THE"]?.ToString() ?? "",
                ThamNienThang = Convert.ToInt32(r["THAM_NIEN_THANG"]),
                TrangThai = ComputeMemberStatus(ngayHetHan, dbTrangThai),
                SoBuoi30Ngay = Convert.ToInt32(r["SO_BUOI_30"]),
                SoNgayChuaTap = Math.Max(0, Convert.ToInt32(r["NGAY_CHUA_TAP"]))
            });
        }
        return list;
    }

    public async Task<HoiVien?> GetHoiVienByIdAsync(int maHv)
    {
        const string sql = @"
            SELECT hv.*,
                   g.TENGOI,
                   hlv.HOTEN AS TENHLV,
                   ISNULL((SELECT COUNT(*) FROM dbo.tbCHECKIN c WHERE c.MAHV = hv.MAHV AND c.THOI_GIAN >= DATEADD(DAY, -30, GETDATE())), 0) AS SO_BUOI_30,
                   ISNULL((SELECT DATEDIFF(DAY, MAX(c.THOI_GIAN), GETDATE()) FROM dbo.tbCHECKIN c WHERE c.MAHV = hv.MAHV), 30) AS NGAY_CHUA_TAP
            FROM dbo.tbHOIVIEN hv
            LEFT JOIN dbo.tbGOITAP g ON hv.MAGOI_HIEN_TAI = g.MAGOI
            LEFT JOIN dbo.tbHLV hlv ON hv.MAHLV = hlv.MAHLV
            WHERE hv.MAHV = @id";
        var dt = await GetDataTableAsync(sql, new SqlParameter("@id", maHv));
        if (dt.Rows.Count == 0) return null;

        var r = dt.Rows[0];
        var ngayHetHan = r["NGAY_HET_HAN"] == DBNull.Value ? (DateTime?)null : Convert.ToDateTime(r["NGAY_HET_HAN"]);
        var dbTrangThai = r["TRANGTHAI"]?.ToString() ?? "Hoạt động";
        return new HoiVien
        {
            MaHv = Convert.ToInt32(r["MAHV"]),
            HoTen = r["HOTEN"].ToString() ?? "",
            Sdt = r["SDT"].ToString() ?? "",
            Email = r["EMAIL"]?.ToString() ?? "",
            GioiTinh = r["GIOITINH"]?.ToString() ?? "Nam",
            NgayHetHan = ngayHetHan,
            MaGoiHienTai = r["MAGOI_HIEN_TAI"] == DBNull.Value ? null : Convert.ToInt32(r["MAGOI_HIEN_TAI"]),
            TenGoi = r["TENGOI"]?.ToString(),
            MaHlv = r["MAHLV"] == DBNull.Value ? null : Convert.ToInt32(r["MAHLV"]),
            TenHlv = r["TENHLV"]?.ToString(),
            DiemTichLuy = Convert.ToInt32(r["DIEM_TICH_LUY"]),
            HangThanhVien = r["HANG_THANH_VIEN"]?.ToString() ?? "Silver",
            MaThe = r["MA_THE"]?.ToString() ?? "",
            ThamNienThang = Convert.ToInt32(r["THAM_NIEN_THANG"]),
            TrangThai = ComputeMemberStatus(ngayHetHan, dbTrangThai),
            SoBuoi30Ngay = Convert.ToInt32(r["SO_BUOI_30"]),
            SoNgayChuaTap = Math.Max(0, Convert.ToInt32(r["NGAY_CHUA_TAP"]))
        };
    }

    private static string ComputeMemberStatus(DateTime? ngayHetHan, string fallbackStatus)
    {
        if (!ngayHetHan.HasValue) return fallbackStatus;
        var daysLeft = (ngayHetHan.Value.Date - DateTime.Today).TotalDays;
        if (daysLeft < 0) return "Hết hạn";
        if (daysLeft <= 10) return "Sắp hết hạn";
        return "Hoạt động";
    }

    public async Task<int> InsertHoiVienAsync(HoiVien hv)
    {
        int defaultDays = 30;
        if (!hv.NgayHetHan.HasValue && hv.MaGoiHienTai.HasValue)
        {
            var pkgDays = await ExecuteScalarAsync(
                "SELECT THOIHAN_NGAY FROM dbo.tbGOITAP WHERE MAGOI = @g",
                new SqlParameter("@g", hv.MaGoiHienTai.Value));
            if (pkgDays != null && pkgDays != DBNull.Value)
                defaultDays = Math.Max(1, Convert.ToInt32(pkgDays));
        }

        hv.MaHv = Convert.ToInt32(await ExecuteScalarAsync("SELECT ISNULL(MAX(MAHV), 0) + 1 FROM dbo.tbHOIVIEN"));
        if (string.IsNullOrWhiteSpace(hv.MaThe))
        {
            hv.MaThe = $"VTX-{1000 + hv.MaHv * 17}-MEM";
        }
        const string sql = @"
            INSERT INTO dbo.tbHOIVIEN (MAHV, HOTEN, SDT, EMAIL, GIOITINH, NGAY_HET_HAN, MAGOI_HIEN_TAI, MAHLV, DIEM_TICH_LUY, HANG_THANH_VIEN, MA_THE, THAM_NIEN_THANG, TRANGTHAI)
            VALUES (@id, @ten, @sdt, @email, @gt, @hetHan, @maGoi, @maHlv, @diem, @hang, @maThe, @thamNien, @tt)";
        await ExecuteNonQueryAsync(sql,
            new SqlParameter("@id", hv.MaHv),
            new SqlParameter("@ten", hv.HoTen),
            new SqlParameter("@sdt", hv.Sdt),
            new SqlParameter("@email", hv.Email),
            new SqlParameter("@gt", hv.GioiTinh),
            new SqlParameter("@hetHan", (object?)hv.NgayHetHan ?? DateTime.Today.AddDays(defaultDays)),
            new SqlParameter("@maGoi", (object?)hv.MaGoiHienTai ?? DBNull.Value),
            new SqlParameter("@maHlv", (object?)hv.MaHlv ?? DBNull.Value),
            new SqlParameter("@diem", hv.DiemTichLuy),
            new SqlParameter("@hang", hv.HangThanhVien),
            new SqlParameter("@maThe", hv.MaThe),
            new SqlParameter("@thamNien", hv.ThamNienThang),
            new SqlParameter("@tt", hv.TrangThai));
        return hv.MaHv;
    }

    public async Task<int> UpdateHoiVienAsync(HoiVien hv)
    {
        const string sql = @"
            UPDATE dbo.tbHOIVIEN
            SET HOTEN=@ten, SDT=@sdt, EMAIL=@email, GIOITINH=@gt,
                NGAY_HET_HAN=ISNULL(@hetHan, NGAY_HET_HAN),
                MAGOI_HIEN_TAI=@maGoi, MAHLV=@maHlv, HANG_THANH_VIEN=@hang, TRANGTHAI=@tt
            WHERE MAHV=@id";
        return await ExecuteNonQueryAsync(sql,
            new SqlParameter("@id", hv.MaHv),
            new SqlParameter("@ten", hv.HoTen),
            new SqlParameter("@sdt", hv.Sdt),
            new SqlParameter("@email", hv.Email),
            new SqlParameter("@gt", hv.GioiTinh),
            new SqlParameter("@hetHan", (object?)hv.NgayHetHan ?? DBNull.Value),
            new SqlParameter("@maGoi", (object?)hv.MaGoiHienTai ?? DBNull.Value),
            new SqlParameter("@maHlv", (object?)hv.MaHlv ?? DBNull.Value),
            new SqlParameter("@hang", hv.HangThanhVien),
            new SqlParameter("@tt", hv.TrangThai));
    }

    public async Task<int> DeleteHoiVienAsync(int maHv)
    {
        await EnsureReadyAsync();
        using var conn = GetConnection();
        await conn.OpenAsync();
        using var tx = conn.BeginTransaction();
        try
        {
            await ExecuteNonQueryTxAsync(conn, tx, "DELETE FROM dbo.tbTAIKHOAN WHERE MAHV=@id", new SqlParameter("@id", maHv));
            await ExecuteNonQueryTxAsync(conn, tx, "DELETE FROM dbo.tbLICHSUDIEM WHERE MAHV=@id", new SqlParameter("@id", maHv));
            await ExecuteNonQueryTxAsync(conn, tx, "DELETE FROM dbo.tbLICHTAP WHERE MAHV=@id", new SqlParameter("@id", maHv));
            await ExecuteNonQueryTxAsync(conn, tx, "DELETE FROM dbo.tbCHECKIN WHERE MAHV=@id", new SqlParameter("@id", maHv));
            await ExecuteNonQueryTxAsync(conn, tx, "DELETE FROM dbo.tbHOADON WHERE MAHV=@id", new SqlParameter("@id", maHv));
            await ExecuteNonQueryTxAsync(conn, tx, "DELETE FROM dbo.tbDANGKYGOI WHERE MAHV=@id", new SqlParameter("@id", maHv));
            var rows = await ExecuteNonQueryTxAsync(conn, tx, "DELETE FROM dbo.tbHOIVIEN WHERE MAHV=@id", new SqlParameter("@id", maHv));
            await tx.CommitAsync();
            return rows;
        }
        catch
        {
            await tx.RollbackAsync();
            throw;
        }
    }

    public async Task<(bool Ok, string Message)> CheckInAsync(int maHv, string khuVuc, string ghiChu = "Check-in tại quầy")
    {
        await EnsureReadyAsync();
        using var conn = GetConnection();
        await conn.OpenAsync();
        using var tx = conn.BeginTransaction();
        try
        {
            using var checkCmd = new SqlCommand("SELECT NGAY_HET_HAN, TRANGTHAI FROM dbo.tbHOIVIEN WHERE MAHV=@id", conn, tx);
            checkCmd.Parameters.Add(new SqlParameter("@id", maHv));
            DateTime? ngayHetHan = null;
            string dbStatus = "Hoạt động";
            bool found = false;
            using (var reader = await checkCmd.ExecuteReaderAsync())
            {
                if (await reader.ReadAsync())
                {
                    found = true;
                    if (!reader.IsDBNull(0)) ngayHetHan = reader.GetDateTime(0);
                    if (!reader.IsDBNull(1)) dbStatus = reader.GetString(1);
                }
            }

            if (!found)
            {
                await tx.RollbackAsync();
                return (false, "Không tìm thấy hội viên.");
            }

            if (ComputeMemberStatus(ngayHetHan, dbStatus) == "Hết hạn")
            {
                await tx.RollbackAsync();
                return (false, "Gói tập của hội viên đã hết hạn! Vui lòng gia hạn trước khi check-in.");
            }

            var newId = Convert.ToInt32(await ExecuteScalarTxAsync(conn, tx, "SELECT ISNULL(MAX(MACHECKIN), 0) + 1 FROM dbo.tbCHECKIN"));
            await ExecuteNonQueryTxAsync(conn, tx,
                "INSERT INTO dbo.tbCHECKIN (MACHECKIN, MAHV, THOI_GIAN, KHU_VUC, GHI_CHU) VALUES (@id, @hv, GETDATE(), @kv, @gc)",
                new SqlParameter("@id", newId),
                new SqlParameter("@hv", maHv),
                new SqlParameter("@kv", khuVuc),
                new SqlParameter("@gc", ghiChu));

            await ExecuteNonQueryTxAsync(conn, tx, "UPDATE dbo.tbHOIVIEN SET DIEM_TICH_LUY = DIEM_TICH_LUY + 50 WHERE MAHV=@hv", new SqlParameter("@hv", maHv));

            var ptId = Convert.ToInt32(await ExecuteScalarTxAsync(conn, tx, "SELECT ISNULL(MAX(MADIEM), 0) + 1 FROM dbo.tbLICHSUDIEM"));
            await ExecuteNonQueryTxAsync(conn, tx,
                "INSERT INTO dbo.tbLICHSUDIEM (MADIEM, MAHV, TIEUDE, NGAY_GD, SO_DIEM, LOAI_GD) VALUES (@id, @hv, @td, @ngay, 50, 'EARN')",
                new SqlParameter("@id", ptId),
                new SqlParameter("@hv", maHv),
                new SqlParameter("@td", $"Check-in • {khuVuc}"),
                new SqlParameter("@ngay", DateTime.Now.ToString("dd/MM/yyyy HH:mm")));

            await tx.CommitAsync();
            return (true, "Check-in thành công (+50 điểm Loyalty)!");
        }
        catch
        {
            await tx.RollbackAsync();
            throw;
        }
    }

    public async Task<bool> DangKyGiaHanGoiAsync(DangKyGoiRequest req)
    {
        var goiList = await GetAllGoiTapAsync();
        var goi = goiList.FirstOrDefault(g => g.MaGoi == req.MaGoi);
        var hv = await GetHoiVienByIdAsync(req.MaHv);
        if (goi == null || hv == null) return false;

        var startDate = (hv.NgayHetHan.HasValue && hv.NgayHetHan.Value.Date > DateTime.Today) ? hv.NgayHetHan.Value.Date : DateTime.Today;
        var newEndDate = startDate.AddDays(goi.ThoiHanNgay);

        // Nâng hạng theo giá trị gói, không bao giờ làm tụt hạng hiện tại của hội viên
        int currentRank = GetTierRank(hv.HangThanhVien);
        int packageRank = goi.Gia >= 6_000_000m ? 3 : goi.Gia >= 3_500_000m ? 2 : 1;
        string newTier = Math.Max(currentRank, packageRank) switch
        {
            3 => "Platinum",
            2 => "Gold",
            _ => "Silver"
        };

        // Áp dụng hệ số nhân điểm Loyalty theo hạng thành viên (Gold 1.5x, Platinum 2x)
        double multiplier = newTier switch
        {
            "Platinum" => 2.0,
            "Gold" => 1.5,
            _ => 1.0
        };
        int earnedPoints = (int)Math.Round(goi.DiemThuong * multiplier);
        string bonusNote = multiplier > 1.0 ? $" ({multiplier:0.#}x {newTier})" : "";

        await EnsureReadyAsync();
        using var conn = GetConnection();
        await conn.OpenAsync();
        using var tx = conn.BeginTransaction();
        try
        {
            await ExecuteNonQueryTxAsync(conn, tx,
                "UPDATE dbo.tbHOIVIEN SET MAGOI_HIEN_TAI=@g, NGAY_HET_HAN=@hh, DIEM_TICH_LUY=DIEM_TICH_LUY+@d, HANG_THANH_VIEN=@hang, TRANGTHAI=N'Hoạt động' WHERE MAHV=@hv",
                new SqlParameter("@g", goi.MaGoi),
                new SqlParameter("@hh", newEndDate),
                new SqlParameter("@d", earnedPoints),
                new SqlParameter("@hang", newTier),
                new SqlParameter("@hv", hv.MaHv));

            int dkId = Convert.ToInt32(await ExecuteScalarTxAsync(conn, tx, "SELECT ISNULL(MAX(MADK), 0) + 1 FROM dbo.tbDANGKYGOI"));
            await ExecuteNonQueryTxAsync(conn, tx,
                "INSERT INTO dbo.tbDANGKYGOI (MADK, MAHV, MAGOI, NGAY_BAT_DAU, NGAY_KET_THUC, TONG_TIEN, TRANGTHAI) VALUES (@id, @hv, @g, @bd, @kt, @tien, N'Đang hiệu lực')",
                new SqlParameter("@id", dkId),
                new SqlParameter("@hv", hv.MaHv),
                new SqlParameter("@g", goi.MaGoi),
                new SqlParameter("@bd", startDate),
                new SqlParameter("@kt", newEndDate),
                new SqlParameter("@tien", goi.Gia));

            int hdId = Convert.ToInt32(await ExecuteScalarTxAsync(conn, tx, "SELECT ISNULL(MAX(MAHD), 0) + 1 FROM dbo.tbHOADON"));
            await ExecuteNonQueryTxAsync(conn, tx,
                "INSERT INTO dbo.tbHOADON (MAHD, MAHV, LOAI_GD, SO_TIEN, NGAY_TT, THANG_NAM, PHUONG_THUC) VALUES (@id, @hv, @loai, @tien, GETDATE(), @ym, @pt)",
                new SqlParameter("@id", hdId),
                new SqlParameter("@hv", hv.MaHv),
                new SqlParameter("@loai", $"Đăng ký / Gia hạn {goi.TenGoi}"),
                new SqlParameter("@tien", goi.Gia),
                new SqlParameter("@ym", DateTime.Now.ToString("yyyy-MM")),
                new SqlParameter("@pt", string.IsNullOrWhiteSpace(req.PhuongThuc) ? "Chuyển khoản" : req.PhuongThuc));

            int ptId = Convert.ToInt32(await ExecuteScalarTxAsync(conn, tx, "SELECT ISNULL(MAX(MADIEM), 0) + 1 FROM dbo.tbLICHSUDIEM"));
            await ExecuteNonQueryTxAsync(conn, tx,
                "INSERT INTO dbo.tbLICHSUDIEM (MADIEM, MAHV, TIEUDE, NGAY_GD, SO_DIEM, LOAI_GD) VALUES (@id, @hv, @td, @ngay, @diem, 'EARN')",
                new SqlParameter("@id", ptId),
                new SqlParameter("@hv", hv.MaHv),
                new SqlParameter("@td", $"Thưởng {goi.TenGoi}{bonusNote}"),
                new SqlParameter("@ngay", DateTime.Now.ToString("dd/MM/yyyy")),
                new SqlParameter("@diem", earnedPoints));

            await tx.CommitAsync();
            return true;
        }
        catch
        {
            await tx.RollbackAsync();
            throw;
        }
    }

    public async Task<(bool Ok, string Message, int RemainingPoints)> DoiDiemAsync(DoiDiemRequest req)
    {
        if (req.SoDiem <= 0) return (false, "Số điểm đổi phải lớn hơn 0.", 0);
        if (string.IsNullOrWhiteSpace(req.TieuDe)) req.TieuDe = "Đổi quà / Buổi tập PT";

        await EnsureReadyAsync();
        using var conn = GetConnection();
        await conn.OpenAsync();
        using var tx = conn.BeginTransaction();
        try
        {
            var currentObj = await ExecuteScalarTxAsync(conn, tx,
                "SELECT DIEM_TICH_LUY FROM dbo.tbHOIVIEN WHERE MAHV=@hv",
                new SqlParameter("@hv", req.MaHv));
            if (currentObj == null || currentObj == DBNull.Value)
            {
                await tx.RollbackAsync();
                return (false, "Không tìm thấy hội viên.", 0);
            }

            int currentPoints = Convert.ToInt32(currentObj);
            var affected = await ExecuteNonQueryTxAsync(conn, tx,
                "UPDATE dbo.tbHOIVIEN SET DIEM_TICH_LUY = DIEM_TICH_LUY - @d WHERE MAHV=@hv AND DIEM_TICH_LUY >= @d",
                new SqlParameter("@d", req.SoDiem),
                new SqlParameter("@hv", req.MaHv));

            if (affected == 0)
            {
                await tx.RollbackAsync();
                return (false, $"Số điểm hiện có ({currentPoints:N0}) không đủ.", currentPoints);
            }

            int ptId = Convert.ToInt32(await ExecuteScalarTxAsync(conn, tx, "SELECT ISNULL(MAX(MADIEM), 0) + 1 FROM dbo.tbLICHSUDIEM"));
            await ExecuteNonQueryTxAsync(conn, tx,
                "INSERT INTO dbo.tbLICHSUDIEM (MADIEM, MAHV, TIEUDE, NGAY_GD, SO_DIEM, LOAI_GD) VALUES (@id, @hv, @td, @ngay, @diem, 'REDEEM')",
                new SqlParameter("@id", ptId),
                new SqlParameter("@hv", req.MaHv),
                new SqlParameter("@td", req.TieuDe.Trim()),
                new SqlParameter("@ngay", DateTime.Now.ToString("dd/MM/yyyy")),
                new SqlParameter("@diem", -req.SoDiem));

            await tx.CommitAsync();
            return (true, $"Đổi thành công '{req.TieuDe.Trim()}' (-{req.SoDiem:N0} điểm)!", currentPoints - req.SoDiem);
        }
        catch
        {
            await tx.RollbackAsync();
            throw;
        }
    }

    private static int GetTierRank(string? tier) => tier?.Trim().ToLowerInvariant() switch
    {
        "platinum" => 3,
        "gold" => 2,
        _ => 1
    };

    private static async Task<int> ExecuteNonQueryTxAsync(SqlConnection conn, SqlTransaction tx, string sql, params SqlParameter[] parameters)
    {
        using var cmd = new SqlCommand(sql, conn, tx);
        if (parameters.Length > 0) cmd.Parameters.AddRange(parameters);
        return await cmd.ExecuteNonQueryAsync();
    }

    private static async Task<object?> ExecuteScalarTxAsync(SqlConnection conn, SqlTransaction tx, string sql, params SqlParameter[] parameters)
    {
        using var cmd = new SqlCommand(sql, conn, tx);
        if (parameters.Length > 0) cmd.Parameters.AddRange(parameters);
        return await cmd.ExecuteScalarAsync();
    }

    public async Task<List<CheckInItem>> GetRecentCheckInsAsync(int limit = 20)
    {
        var sql = $@"
            SELECT TOP ({limit}) c.MACHECKIN, c.MAHV, hv.HOTEN, hv.HANG_THANH_VIEN, c.THOI_GIAN, c.KHU_VUC, c.GHI_CHU
            FROM dbo.tbCHECKIN c
            INNER JOIN dbo.tbHOIVIEN hv ON c.MAHV = hv.MAHV
            ORDER BY c.THOI_GIAN DESC, c.MACHECKIN DESC";
        var dt = await GetDataTableAsync(sql);
        var list = new List<CheckInItem>();
        foreach (DataRow r in dt.Rows)
        {
            list.Add(new CheckInItem
            {
                MaCheckIn = Convert.ToInt32(r["MACHECKIN"]),
                MaHv = Convert.ToInt32(r["MAHV"]),
                TenHoiVien = r["HOTEN"].ToString(),
                HangThanhVien = r["HANG_THANH_VIEN"].ToString(),
                ThoiGian = Convert.ToDateTime(r["THOI_GIAN"]),
                KhuVuc = r["KHU_VUC"].ToString() ?? "",
                GhiChu = r["GHI_CHU"]?.ToString() ?? ""
            });
        }
        return list;
    }

    public async Task<List<LichTapItem>> GetLichTapAsync()
    {
        const string sql = @"
            SELECT l.*, hlv.HOTEN AS TEN_HLV, hv.HOTEN AS TEN_HV
            FROM dbo.tbLICHTAP l
            INNER JOIN dbo.tbHLV hlv ON l.MAHLV = hlv.MAHLV
            LEFT JOIN dbo.tbHOIVIEN hv ON l.MAHV = hv.MAHV
            ORDER BY l.MALICH ASC";
        var dt = await GetDataTableAsync(sql);
        var list = new List<LichTapItem>();
        foreach (DataRow r in dt.Rows)
        {
            list.Add(new LichTapItem
            {
                MaLich = Convert.ToInt32(r["MALICH"]),
                TieuDe = r["TIEUDE"].ToString() ?? "",
                MaHlv = Convert.ToInt32(r["MAHLV"]),
                TenHlv = r["TEN_HLV"].ToString(),
                MaHv = r["MAHV"] == DBNull.Value ? null : Convert.ToInt32(r["MAHV"]),
                TenHoiVien = r["TEN_HV"]?.ToString(),
                ThoiGian = r["THOI_GIAN"].ToString() ?? "",
                PhongTap = r["PHONG_TAP"].ToString() ?? "",
                TrangThai = r["TRANGTHAI"].ToString() ?? ""
            });
        }
        return list;
    }

    public async Task<List<HoaDon>> GetHoaDonAsync()
    {
        const string sql = @"
            SELECT hd.*, hv.HOTEN
            FROM dbo.tbHOADON hd
            INNER JOIN dbo.tbHOIVIEN hv ON hd.MAHV = hv.MAHV
            ORDER BY hd.NGAY_TT DESC, hd.MAHD DESC";
        var dt = await GetDataTableAsync(sql);
        var list = new List<HoaDon>();
        foreach (DataRow r in dt.Rows)
        {
            list.Add(new HoaDon
            {
                MaHd = Convert.ToInt32(r["MAHD"]),
                MaHv = Convert.ToInt32(r["MAHV"]),
                TenHoiVien = r["HOTEN"].ToString(),
                LoaiGd = r["LOAI_GD"].ToString() ?? "",
                SoTien = Convert.ToDecimal(r["SO_TIEN"]),
                NgayTt = Convert.ToDateTime(r["NGAY_TT"]),
                ThangNam = r["THANG_NAM"].ToString() ?? "",
                PhuongThuc = r["PHUONG_THUC"].ToString() ?? ""
            });
        }
        return list;
    }

    public async Task<List<LichSuDiem>> GetLichSuDiemAsync(int maHv)
    {
        var dt = await GetDataTableAsync(
            "SELECT * FROM dbo.tbLICHSUDIEM WHERE MAHV=@hv ORDER BY MADIEM DESC",
            new SqlParameter("@hv", maHv));
        var list = new List<LichSuDiem>();
        foreach (DataRow r in dt.Rows)
        {
            list.Add(new LichSuDiem
            {
                MaDiem = Convert.ToInt32(r["MADIEM"]),
                MaHv = Convert.ToInt32(r["MAHV"]),
                TieuDe = r["TIEUDE"].ToString() ?? "",
                NgayGd = r["NGAY_GD"].ToString() ?? "",
                SoDiem = Convert.ToInt32(r["SO_DIEM"]),
                LoaiGd = r["LOAI_GD"].ToString() ?? "EARN"
            });
        }
        return list;
    }

    public async Task<List<MonthlyRevenuePoint>> GetMonthlyRevenueSeriesAsync()
    {
        const string sql = @"
            SELECT hd.THANG_NAM,
                   SUM(hd.SO_TIEN) AS DOANH_THU,
                   ISNULL(ci.SO_CHECKIN, 0) AS SO_CHECKIN
            FROM dbo.tbHOADON hd
            LEFT JOIN (
                SELECT FORMAT(THOI_GIAN, 'yyyy-MM') AS THANG_NAM, COUNT(*) AS SO_CHECKIN
                FROM dbo.tbCHECKIN
                GROUP BY FORMAT(THOI_GIAN, 'yyyy-MM')
            ) ci ON hd.THANG_NAM = ci.THANG_NAM
            GROUP BY hd.THANG_NAM, ci.SO_CHECKIN
            ORDER BY hd.THANG_NAM ASC";
        var dt = await GetDataTableAsync(sql);
        var list = new List<MonthlyRevenuePoint>();
        foreach (DataRow r in dt.Rows)
        {
            var ym = r["THANG_NAM"].ToString() ?? "";
            var parts = ym.Split('-');
            var label = parts.Length == 2 && parts[0].Length >= 4 ? $"T{parts[1]}/{parts[0][2..]}" : ym;
            list.Add(new MonthlyRevenuePoint
            {
                ThangNam = ym,
                NhanThang = label,
                DoanhThu = Convert.ToDecimal(r["DOANH_THU"]),
                SoCheckIn = Convert.ToInt32(r["SO_CHECKIN"])
            });
        }
        return list;
    }

    public async Task<int> InsertLichTapAsync(LichTapItem item)
    {
        item.MaLich = Convert.ToInt32(await ExecuteScalarAsync("SELECT ISNULL(MAX(MALICH), 0) + 1 FROM dbo.tbLICHTAP"));
        const string sql = @"INSERT INTO dbo.tbLICHTAP (MALICH, TIEUDE, MAHLV, MAHV, THOI_GIAN, PHONG_TAP, TRANGTHAI)
                             VALUES (@id, @td, @hlv, @hv, @tg, @pt, @tt)";
        await ExecuteNonQueryAsync(sql,
            new SqlParameter("@id", item.MaLich),
            new SqlParameter("@td", item.TieuDe),
            new SqlParameter("@hlv", item.MaHlv),
            new SqlParameter("@hv", (object?)item.MaHv ?? DBNull.Value),
            new SqlParameter("@tg", item.ThoiGian),
            new SqlParameter("@pt", item.PhongTap),
            new SqlParameter("@tt", string.IsNullOrWhiteSpace(item.TrangThai) ? "Đã đặt lịch" : item.TrangThai));
        return item.MaLich;
    }

    public async Task<int> UpdateLichTapStatusAsync(int maLich, string trangThai)
        => await ExecuteNonQueryAsync(
            "UPDATE dbo.tbLICHTAP SET TRANGTHAI = @tt WHERE MALICH = @id",
            new SqlParameter("@id", maLich),
            new SqlParameter("@tt", trangThai));

    public async Task<int> DeleteLichTapAsync(int maLich)
        => await ExecuteNonQueryAsync("DELETE FROM dbo.tbLICHTAP WHERE MALICH = @id", new SqlParameter("@id", maLich));

    private static string HashPassword(string password)
    {
        byte[] salt = RandomNumberGenerator.GetBytes(16);
        byte[] hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, 100_000, HashAlgorithmName.SHA256, 32);
        return $"{Convert.ToBase64String(salt)}:{Convert.ToBase64String(hash)}";
    }

    private static bool VerifyPassword(string password, string storedHash)
    {
        var parts = storedHash.Split(':');
        if (parts.Length != 2) return false;
        try
        {
            byte[] salt = Convert.FromBase64String(parts[0]);
            byte[] expected = Convert.FromBase64String(parts[1]);
            byte[] actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, 100_000, HashAlgorithmName.SHA256, 32);
            return CryptographicOperations.FixedTimeEquals(actual, expected);
        }
        catch
        {
            return false;
        }
    }

    private async Task EnsureDefaultAccountsAsync()
    {
        // Đồng bộ tên HLV (MAHLV=1) và Hội viên (MAHV=1) kể cả trên file .mdf đã tạo trước đó
        await ExecuteNonQueryRawAsync(@"
            UPDATE dbo.tbHLV SET HOTEN = N'Trương Công Minh Hải' WHERE MAHLV = 1 AND HOTEN = N'Nguyễn Quốc Bảo';
            UPDATE dbo.tbHOIVIEN SET HOTEN = N'Hoàng Đình Vĩnh Quang', EMAIL = N'quanghdv@ute.udn.vn' WHERE MAHV = 1 AND HOTEN = N'Lê Văn Hải';
            UPDATE dbo.tbHOIVIEN SET HOTEN = N'Lê Văn Hải', EMAIL = N'levanhai@ute.udn.vn' WHERE MAHV = 2 AND HOTEN = N'Trần Minh Khoa';
            UPDATE dbo.tbTAIKHOAN SET TENDANGNHAP = N'hlv_hai', HOTEN = N'Trương Công Minh Hải' WHERE MATK = 2 AND TENDANGNHAP = N'hlv_bao';
            UPDATE dbo.tbTAIKHOAN SET TENDANGNHAP = N'vinhquang', HOTEN = N'Hoàng Đình Vĩnh Quang' WHERE MATK = 3 AND TENDANGNHAP = N'levanhai';
        ");

        var count = Convert.ToInt32(await ExecuteScalarRawAsync("SELECT COUNT(*) FROM dbo.tbTAIKHOAN"));
        if (count > 0) return;

        var adminHash = HashPassword("123456");
        var trainerHash = HashPassword("123456");
        var memberHash = HashPassword("123456");

        var hasHlv1 = Convert.ToInt32(await ExecuteScalarRawAsync("SELECT COUNT(*) FROM dbo.tbHLV WHERE MAHLV = 1")) > 0;
        var hasHv1 = Convert.ToInt32(await ExecuteScalarRawAsync("SELECT COUNT(*) FROM dbo.tbHOIVIEN WHERE MAHV = 1")) > 0;

        const string sql = @"
            INSERT INTO dbo.tbTAIKHOAN (MATK, TENDANGNHAP, MATKHAU_HASH, HOTEN, VAITRO, MAHV, MAHLV, TRANGTHAI)
            VALUES (1, N'admin', @adminHash, N'Quản trị viên Vertix', N'Admin', NULL, NULL, N'Hoạt động');";
        await ExecuteNonQueryRawAsync(sql, new SqlParameter("@adminHash", adminHash));

        if (hasHlv1)
        {
            await ExecuteNonQueryRawAsync(
                "INSERT INTO dbo.tbTAIKHOAN (MATK, TENDANGNHAP, MATKHAU_HASH, HOTEN, VAITRO, MAHV, MAHLV, TRANGTHAI) VALUES (2, N'hlv_hai', @h, N'Trương Công Minh Hải', N'Trainer', NULL, 1, N'Hoạt động')",
                new SqlParameter("@h", trainerHash));
        }

        if (hasHv1)
        {
            await ExecuteNonQueryRawAsync(
                "INSERT INTO dbo.tbTAIKHOAN (MATK, TENDANGNHAP, MATKHAU_HASH, HOTEN, VAITRO, MAHV, MAHLV, TRANGTHAI) VALUES (3, N'vinhquang', @h, N'Hoàng Đình Vĩnh Quang', N'Member', 1, NULL, N'Hoạt động')",
                new SqlParameter("@h", memberHash));
        }
    }

    public async Task<AuthUserDto?> AuthenticateAsync(LoginRequest req)
    {
        var username = req.TenDangNhap.Trim();
        var dt = await GetDataTableAsync(
            "SELECT TOP 1 * FROM dbo.tbTAIKHOAN WHERE TENDANGNHAP = @u AND TRANGTHAI = N'Hoạt động'",
            new SqlParameter("@u", username));
        if (dt.Rows.Count == 0) return null;

        var r = dt.Rows[0];
        var hash = r["MATKHAU_HASH"]?.ToString() ?? "";
        if (!VerifyPassword(req.MatKhau, hash)) return null;

        return new AuthUserDto
        {
            MaTk = Convert.ToInt32(r["MATK"]),
            TenDangNhap = r["TENDANGNHAP"].ToString() ?? "",
            HoTen = r["HOTEN"].ToString() ?? "",
            VaiTro = r["VAITRO"].ToString() ?? "Member",
            MaHv = r["MAHV"] == DBNull.Value ? null : Convert.ToInt32(r["MAHV"]),
            MaHlv = r["MAHLV"] == DBNull.Value ? null : Convert.ToInt32(r["MAHLV"])
        };
    }

    public async Task<(bool Ok, string Message, AuthUserDto? User)> RegisterMemberAccountAsync(RegisterRequest req)
    {
        var username = req.TenDangNhap.Trim();
        var fullName = req.HoTen.Trim();
        var sdt = req.Sdt.Trim();
        var email = req.Email?.Trim() ?? "";
        var gender = string.IsNullOrWhiteSpace(req.GioiTinh) ? "Nam" : req.GioiTinh.Trim();

        await EnsureReadyAsync();
        using var conn = GetConnection();
        await conn.OpenAsync();
        using var tx = conn.BeginTransaction();
        try
        {
            var exists = Convert.ToInt32(await ExecuteScalarTxAsync(conn, tx,
                "SELECT COUNT(*) FROM dbo.tbTAIKHOAN WHERE TENDANGNHAP = @u",
                new SqlParameter("@u", username)));
            if (exists > 0)
            {
                await tx.RollbackAsync();
                return (false, "Tên đăng nhập đã tồn tại. Vui lòng chọn tên khác.", null);
            }

            int maHv = Convert.ToInt32(await ExecuteScalarTxAsync(conn, tx, "SELECT ISNULL(MAX(MAHV), 0) + 1 FROM dbo.tbHOIVIEN"));
            string maThe = $"VTX-{1000 + maHv * 17}-MEM";

            await ExecuteNonQueryTxAsync(conn, tx, @"
                INSERT INTO dbo.tbHOIVIEN (MAHV, HOTEN, SDT, EMAIL, GIOITINH, NGAY_HET_HAN, MAGOI_HIEN_TAI, MAHLV, DIEM_TICH_LUY, HANG_THANH_VIEN, MA_THE, THAM_NIEN_THANG, TRANGTHAI)
                VALUES (@id, @ten, @sdt, @email, @gt, @hetHan, NULL, NULL, 100, N'Silver', @maThe, 1, N'Hoạt động')",
                new SqlParameter("@id", maHv),
                new SqlParameter("@ten", fullName),
                new SqlParameter("@sdt", sdt),
                new SqlParameter("@email", email),
                new SqlParameter("@gt", gender),
                new SqlParameter("@hetHan", DateTime.Today.AddDays(30)),
                new SqlParameter("@maThe", maThe));

            int maTk = Convert.ToInt32(await ExecuteScalarTxAsync(conn, tx, "SELECT ISNULL(MAX(MATK), 0) + 1 FROM dbo.tbTAIKHOAN"));
            var hash = HashPassword(req.MatKhau);
            await ExecuteNonQueryTxAsync(conn, tx, @"
                INSERT INTO dbo.tbTAIKHOAN (MATK, TENDANGNHAP, MATKHAU_HASH, HOTEN, VAITRO, MAHV, MAHLV, TRANGTHAI)
                VALUES (@tk, @u, @h, @ten, N'Member', @hv, NULL, N'Hoạt động')",
                new SqlParameter("@tk", maTk),
                new SqlParameter("@u", username),
                new SqlParameter("@h", hash),
                new SqlParameter("@ten", fullName),
                new SqlParameter("@hv", maHv));

            await tx.CommitAsync();
            return (true, "Đăng ký tài khoản hội viên thành công!", new AuthUserDto
            {
                MaTk = maTk,
                TenDangNhap = username,
                HoTen = fullName,
                VaiTro = "Member",
                MaHv = maHv,
                MaHlv = null
            });
        }
        catch
        {
            await tx.RollbackAsync();
            throw;
        }
    }

    public async Task<int> InsertHoaDonAsync(HoaDon hd)
    {
        hd.MaHd = Convert.ToInt32(await ExecuteScalarAsync("SELECT ISNULL(MAX(MAHD), 0) + 1 FROM dbo.tbHOADON"));
        var now = DateTime.Now;
        const string sql = @"INSERT INTO dbo.tbHOADON (MAHD, MAHV, LOAI_GD, SO_TIEN, NGAY_TT, THANG_NAM, PHUONG_THUC)
                             VALUES (@id, @hv, @loai, @tien, GETDATE(), @ym, @pt)";
        await ExecuteNonQueryAsync(sql,
            new SqlParameter("@id", hd.MaHd),
            new SqlParameter("@hv", hd.MaHv),
            new SqlParameter("@loai", hd.LoaiGd),
            new SqlParameter("@tien", hd.SoTien),
            new SqlParameter("@ym", now.ToString("yyyy-MM")),
            new SqlParameter("@pt", string.IsNullOrWhiteSpace(hd.PhuongThuc) ? "Chuyển khoản" : hd.PhuongThuc));
        return hd.MaHd;
    }

    public async Task<DashboardOverviewDto> GetOverviewAsync(List<HoiVien>? preloadedMembers = null)
    {
        var members = preloadedMembers ?? await GetAllHoiVienAsync();
        var series = await GetMonthlyRevenueSeriesAsync();
        var checkIns = await GetRecentCheckInsAsync(40);
        var todayCount = Convert.ToInt32(await ExecuteScalarAsync(
            "SELECT COUNT(*) FROM dbo.tbCHECKIN WHERE THOI_GIAN >= CAST(GETDATE() AS DATE) AND THOI_GIAN < DATEADD(DAY, 1, CAST(GETDATE() AS DATE))"));

        var currentMonth = DateTime.Now.ToString("yyyy-MM");
        int currentIdx = series.FindIndex(s => s.ThangNam == currentMonth);
        if (currentIdx < 0) currentIdx = series.Count - 1;

        var thisMonthRev = currentIdx >= 0 ? series[currentIdx].DoanhThu : 0m;
        var prevRev = currentIdx > 0 ? series[currentIdx - 1].DoanhThu : thisMonthRev;
        double growth = prevRev > 0 ? Math.Round((double)((thisMonthRev - prevRev) / prevRev) * 100.0, 1) : 0.0;

        return new DashboardOverviewDto
        {
            TongHoiVien = members.Count,
            HoiVienHoatDong = members.Count(m => m.TrangThai != "Hết hạn" && (!m.NgayHetHan.HasValue || m.NgayHetHan.Value.Date >= DateTime.Today)),
            CheckInHomNay = todayCount,
            DoanhThuThangNay = thisMonthRev,
            SapHetHanCount = members.Count(m => m.NgayHetHan.HasValue && (m.NgayHetHan.Value.Date - DateTime.Today).TotalDays is >= 0 and <= 10),
            TiLeTangTruong = growth,
            BieuDoDoanhThu = series,
            HoatDongGanDay = checkIns
        };
    }
}
