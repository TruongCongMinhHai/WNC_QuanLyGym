-- =============================================================================
-- CSDL: dbQUANLYPHONGGYM - Hệ thống Quản lý Phòng Gym (Vertix Club / LTJVNC)
-- Export toàn bộ cấu trúc bảng (DDL) và dữ liệu thực tế từ SQL Server
-- =============================================================================

IF DB_ID(N'dbQUANLYPHONGGYM') IS NULL
BEGIN
    CREATE DATABASE dbQUANLYPHONGGYM;
END
GO

USE dbQUANLYPHONGGYM;
GO

-- 1. Bảng Gói tập
IF OBJECT_ID(N'dbo.tbGOITAP', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.tbGOITAP (
        MAGOI INT NOT NULL PRIMARY KEY,
        TENGOI NVARCHAR(150) NOT NULL,
        THOIHAN_NGAY INT NOT NULL,
        GIA NUMERIC(18, 0) NOT NULL,
        SO_BUOI_PT INT NOT NULL DEFAULT 0,
        DIEM_THUONG INT NOT NULL DEFAULT 100,
        MOTA NVARCHAR(MAX) NULL
    );
END
GO

-- 2. Bảng Huấn luyện viên (PT)
IF OBJECT_ID(N'dbo.tbHLV', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.tbHLV (
        MAHLV INT NOT NULL PRIMARY KEY,
        HOTEN NVARCHAR(150) NOT NULL,
        CHUYENMON NVARCHAR(150) NOT NULL,
        SDT NVARCHAR(20) NULL,
        KINHNGHIEM_NAM INT NOT NULL DEFAULT 1,
        TRANGTHAI NVARCHAR(50) NOT NULL DEFAULT N'Đang làm việc'
    );
END
GO

-- 3. Bảng Hội viên
IF OBJECT_ID(N'dbo.tbHOIVIEN', N'U') IS NULL
BEGIN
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
END
GO

-- 4. Bảng Đăng ký gói tập
IF OBJECT_ID(N'dbo.tbDANGKYGOI', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.tbDANGKYGOI (
        MADK INT NOT NULL PRIMARY KEY,
        MAHV INT NOT NULL CONSTRAINT FK_DK_HV FOREIGN KEY REFERENCES dbo.tbHOIVIEN(MAHV),
        MAGOI INT NOT NULL CONSTRAINT FK_DK_GOI FOREIGN KEY REFERENCES dbo.tbGOITAP(MAGOI),
        NGAY_BAT_DAU DATE NOT NULL,
        NGAY_KET_THUC DATE NOT NULL,
        TONG_TIEN NUMERIC(18, 0) NOT NULL,
        TRANGTHAI NVARCHAR(50) NOT NULL DEFAULT N'Đang hiệu lực'
    );
END
GO

-- 5. Bảng Hóa đơn & Doanh thu
IF OBJECT_ID(N'dbo.tbHOADON', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.tbHOADON (
        MAHD INT NOT NULL PRIMARY KEY,
        MAHV INT NOT NULL CONSTRAINT FK_HD_HV FOREIGN KEY REFERENCES dbo.tbHOIVIEN(MAHV),
        LOAI_GD NVARCHAR(150) NOT NULL,
        SO_TIEN NUMERIC(18, 0) NOT NULL,
        NGAY_TT DATETIME NOT NULL,
        THANG_NAM NVARCHAR(7) NOT NULL,
        PHUONG_THUC NVARCHAR(50) NOT NULL
    );
END
GO

-- 6. Bảng Lịch sử Check-in
IF OBJECT_ID(N'dbo.tbCHECKIN', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.tbCHECKIN (
        MACHECKIN INT NOT NULL PRIMARY KEY,
        MAHV INT NOT NULL CONSTRAINT FK_CI_HV FOREIGN KEY REFERENCES dbo.tbHOIVIEN(MAHV),
        THOI_GIAN DATETIME NOT NULL,
        KHU_VUC NVARCHAR(100) NOT NULL,
        GHI_CHU NVARCHAR(200) NULL
    );
END
GO

-- 7. Bảng Lịch tập PT & GroupX
IF OBJECT_ID(N'dbo.tbLICHTAP', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.tbLICHTAP (
        MALICH INT NOT NULL PRIMARY KEY,
        TIEUDE NVARCHAR(150) NOT NULL,
        MAHLV INT NOT NULL CONSTRAINT FK_LT_HLV FOREIGN KEY REFERENCES dbo.tbHLV(MAHLV),
        MAHV INT NULL CONSTRAINT FK_LT_HV FOREIGN KEY REFERENCES dbo.tbHOIVIEN(MAHV),
        THOI_GIAN NVARCHAR(100) NOT NULL,
        PHONG_TAP NVARCHAR(100) NOT NULL,
        TRANGTHAI NVARCHAR(50) NOT NULL
    );
END
GO

-- 8. Bảng Lịch sử Tích & Đổi điểm
IF OBJECT_ID(N'dbo.tbLICHSUDIEM', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.tbLICHSUDIEM (
        MADIEM INT NOT NULL PRIMARY KEY,
        MAHV INT NOT NULL CONSTRAINT FK_LD_HV FOREIGN KEY REFERENCES dbo.tbHOIVIEN(MAHV),
        TIEUDE NVARCHAR(200) NOT NULL,
        NGAY_GD NVARCHAR(50) NOT NULL,
        SO_DIEM INT NOT NULL,
        LOAI_GD NVARCHAR(30) NOT NULL
    );
END
GO

-- 9. Bảng Tài khoản đăng nhập & Phân quyền
IF OBJECT_ID(N'dbo.tbTAIKHOAN', N'U') IS NULL
BEGIN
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
    );
END
GO
-- Dữ liệu bảng dbo.tbGOITAP (8 dòng)
IF NOT EXISTS (SELECT 1 FROM dbo.tbGOITAP)
BEGIN
    INSERT INTO dbo.tbGOITAP (MAGOI, TENGOI, THOIHAN_NGAY, GIA, SO_BUOI_PT, DIEM_THUONG, MOTA) VALUES
    (1, N'Gói Starter 1 Tháng', 30, 550000, 1, 300, N'Tập tự do tất cả khung giờ, tặng 1 buổi đánh giá chỉ số InBody.'),
    (2, N'Gói Pro Fitness 3 Tháng', 90, 1450000, 3, 900, N'Không giới hạn Yoga, GroupX, Cardio & xông hơi thư giãn.'),
    (3, N'Gói VIP PT 6 Tháng', 180, 4200000, 18, 2500, N'Huấn luyện viên 1-1 chuyên sâu, giáo án dinh dưỡng cá nhân hóa.'),
    (4, N'Gói Platinum 12 Tháng', 365, 6800000, 24, 5000, N'Full đặc quyền VIP, tủ đồ riêng, khăn tập & ưu đãi PT suốt năm.'),
    (5, N'Gói Student Pass 1 Tháng', 30, 390000, 0, 200, N'Ưu đãi sinh viên khung giờ 05:30 - 16:00 hàng ngày.'),
    (6, N'Gói Boxing & Muay Thai 3 Tháng', 90, 2250000, 12, 1400, N'Tập đối kháng bao cát, đốt 800 kcal/buổi cùng võ sĩ chuyên nghiệp.'),
    (7, N'Gói CoupleFit Đôi 6 Tháng', 180, 7600000, 16, 4200, N'Đặc quyền cho 2 người tập chung khung giờ, tặng kiểm tra InBody mỗi tháng.'),
    (8, N'Gói Recovery Yoga & Sauna', 60, 1150000, 4, 750, N'Giãn cơ phục hồi chuyên sâu, Yoga Pilates, xông hơi đá muối Himalaya.');
END
GO

-- Dữ liệu bảng dbo.tbHLV (6 dòng)
IF NOT EXISTS (SELECT 1 FROM dbo.tbHLV)
BEGIN
    INSERT INTO dbo.tbHLV (MAHLV, HOTEN, CHUYENMON, SDT, KINHNGHIEM_NAM, TRANGTHAI) VALUES
    (1, N'Trương Công Minh Hải', N'Hypertrophy & Tăng cơ', N'0905123456', 6, N'Đang làm việc'),
    (2, N'Trần Thảo Vy', N'Giảm mỡ & Yoga Pilates', N'0905222333', 5, N'Đang làm việc'),
    (3, N'Phạm Hoàng Minh', N'Boxing & Cardio HIIT', N'0914888999', 4, N'Đang làm việc'),
    (4, N'Lê Tuấn Kiệt', N'Phục hồi chức năng & Core', N'0935666777', 7, N'Đang làm việc'),
    (5, N'Vũ Hải Đăng', N'Powerlifting & Strength', N'0908555111', 8, N'Đang làm việc'),
    (6, N'Đinh Ngọc Ánh', N'Yoga Flow & Stretching', N'0938777222', 4, N'Đang làm việc');
END
GO

-- Dữ liệu bảng dbo.tbHOIVIEN (20 dòng)
IF NOT EXISTS (SELECT 1 FROM dbo.tbHOIVIEN)
BEGIN
    INSERT INTO dbo.tbHOIVIEN (MAHV, HOTEN, SDT, EMAIL, GIOITINH, NGAY_HET_HAN, MAGOI_HIEN_TAI, MAHLV, DIEM_TICH_LUY, HANG_THANH_VIEN, MA_THE, THAM_NIEN_THANG, TRANGTHAI) VALUES
    (1, N'Hoàng Đình Vĩnh Quang', N'0905312231', N'quanghdv@ute.udn.vn', N'Nam', '2027-04-03', 4, 1, 12480, N'Gold', N'VTX-8842-GOLD', 14, N'Hoạt động'),
    (2, N'Lê Văn Hải', N'0905112233', N'levanhai@ute.udn.vn', N'Nam', '2026-12-14', 1, NULL, 1850, N'Silver', N'VTX-4012-SLV', 2, N'Sắp hết hạn'),
    (3, N'Nguyễn Ngọc Hân', N'0914223344', N'hannn@gmail.com', N'Nữ', '2027-01-20', 3, 2, 16200, N'Platinum', N'VTX-9910-PLT', 18, N'Hoạt động'),
    (4, N'Phạm Gia Huy', N'0935445566', N'huygp@gmail.com', N'Nam', '2026-12-12', 1, NULL, 640, N'Silver', N'VTX-2190-SLV', 1, N'Sắp hết hạn'),
    (5, N'Đặng Thu Trang', N'0905778899', N'trangdt@gmail.com', N'Nữ', '2027-04-08', 3, 2, 9400, N'Gold', N'VTX-6621-GLD', 9, N'Hoạt động'),
    (6, N'Võ Thành Đạt', N'0918334455', N'datvt@gmail.com', N'Nam', '2026-12-05', 5, NULL, 420, N'Silver', N'VTX-1104-SLV', 2, N'Hết hạn'),
    (7, N'Bùi Quang Vinh', N'0905998877', N'vinhbq@gmail.com', N'Nam', '2027-02-12', 2, 3, 5300, N'Gold', N'VTX-5120-GLD', 7, N'Hoạt động'),
    (8, N'Hoàng Mỹ Linh', N'0932114477', N'linhhm@gmail.com', N'Nữ', '2026-12-17', 2, NULL, 2100, N'Silver', N'VTX-3098-SLV', 3, N'Sắp hết hạn'),
    (9, N'Đỗ Anh Tú', N'0911223388', N'tuda@gmail.com', N'Nam', '2027-07-07', 4, 1, 18900, N'Platinum', N'VTX-9501-PLT', 24, N'Hoạt động'),
    (10, N'Lý Khánh Vy', N'0909665544', N'vylk@gmail.com', N'Nữ', '2026-12-28', 5, 4, 3450, N'Silver', N'VTX-4478-SLV', 5, N'Hoạt động'),
    (11, N'Huỳnh Tấn Phát', N'0905102938', N'phatht@gmail.com', N'Nam', '2027-05-09', 7, 5, 11800, N'Gold', N'VTX-7211-GLD', 11, N'Hoạt động'),
    (12, N'Ngô Thanh Hằng', N'0914908070', N'hangnt@gmail.com', N'Nữ', '2027-03-15', 8, 6, 7400, N'Gold', N'VTX-6802-GLD', 8, N'Hoạt động'),
    (13, N'Trương Gia Bảo', N'0935678123', N'baotg@gmail.com', N'Nam', '2026-12-14', 6, NULL, 1200, N'Silver', N'VTX-3341-SLV', 2, N'Sắp hết hạn'),
    (14, N'Phan Thị Kim Ngân', N'0909345612', N'nganptk@ute.udn.vn', N'Nữ', '2027-08-07', 4, 2, 22400, N'Platinum', N'VTX-9984-PLT', 26, N'Hoạt động'),
    (15, N'Cao Đức Mạnh', N'0918765432', N'manhcd@gmail.com', N'Nam', '2026-12-08', 1, NULL, 380, N'Silver', N'VTX-1199-SLV', 1, N'Hết hạn'),
    (16, N'Lâm Bảo Ngọc', N'0905456789', N'ngoclb@gmail.com', N'Nữ', '2027-01-31', 2, 6, 6100, N'Gold', N'VTX-5509-GLD', 6, N'Hoạt động'),
    (17, N'Đào Minh Quân', N'0932888999', N'quandm@gmail.com', N'Nam', '2027-03-30', 6, 3, 8950, N'Gold', N'VTX-6104-GLD', 10, N'Hoạt động'),
    (18, N'Tô Thị Thảo Nhi', N'0911654987', N'nhittt@gmail.com', N'Nữ', '2026-12-17', 5, NULL, 920, N'Silver', N'VTX-2207-SLV', 2, N'Sắp hết hạn'),
    (19, N'Bạch Công Khanh', N'0908112299', N'khanhbc@gmail.com', N'Nam', '2027-06-03', 3, 5, 14300, N'Platinum', N'VTX-8912-PLT', 15, N'Hoạt động'),
    (20, N'Dương Quỳnh Anh', N'0935991122', N'anhdq@gmail.com', N'Nữ', '2027-01-07', 8, 4, 4350, N'Silver', N'VTX-4890-SLV', 4, N'Hoạt động');
END
GO

-- Dữ liệu bảng dbo.tbDANGKYGOI (5 dòng)
IF NOT EXISTS (SELECT 1 FROM dbo.tbDANGKYGOI)
BEGIN
    INSERT INTO dbo.tbDANGKYGOI (MADK, MAHV, MAGOI, NGAY_BAT_DAU, NGAY_KET_THUC, TONG_TIEN, TRANGTHAI) VALUES
    (1, 1, 4, '2026-03-04', '2027-03-04', 6800000, N'Đang hiệu lực'),
    (2, 2, 1, '2026-11-14', '2026-12-14', 550000, N'Sắp hết hạn'),
    (3, 3, 3, '2026-07-24', '2027-01-20', 4200000, N'Đang hiệu lực'),
    (4, 5, 3, '2026-10-10', '2027-04-08', 4200000, N'Đang hiệu lực'),
    (5, 1, 1, '2026-12-14', '2027-04-03', 550000, N'Đang hiệu lực');
END
GO

-- Dữ liệu bảng dbo.tbHOADON (41 dòng — đúng theo giá gói tập & combo HLV thực tế 6 tháng)
IF NOT EXISTS (SELECT 1 FROM dbo.tbHOADON)
BEGIN
    INSERT INTO dbo.tbHOADON (MAHD, MAHV, LOAI_GD, SO_TIEN, NGAY_TT, THANG_NAM, PHUONG_THUC) VALUES
    -- Tháng 07/2026 (~15.79M)
    (1, 1, N'Đăng ký Gói Platinum 12 Tháng', 6800000, '2026-07-04 09:15:00.000', N'2026-07', N'Chuyển khoản'),
    (2, 3, N'Đăng ký Gói VIP PT 6 Tháng', 4200000, '2026-07-08 17:20:00.000', N'2026-07', N'Thẻ tín dụng'),
    (3, 7, N'Đăng ký Gói Pro Fitness 3 Tháng', 1450000, '2026-07-12 18:00:00.000', N'2026-07', N'Chuyển khoản'),
    (4, 12, N'Đăng ký Gói Recovery Yoga & Sauna', 1150000, '2026-07-16 10:30:00.000', N'2026-07', N'Ví VNPay'),
    (5, 16, N'Combo 5 buổi tập cùng HLV 1-1', 1250000, '2026-07-19 16:45:00.000', N'2026-07', N'Chuyển khoản'),
    (6, 2, N'Đăng ký Gói Starter 1 Tháng', 550000, '2026-07-22 08:40:00.000', N'2026-07', N'Tiền mặt'),
    (7, 10, N'Đăng ký Gói Student Pass 1 Tháng', 390000, '2026-07-25 14:10:00.000', N'2026-07', N'Tiền mặt'),
    -- Tháng 08/2026 (~18.49M)
    (8, 9, N'Đăng ký Gói Platinum 12 Tháng', 6800000, '2026-08-03 10:00:00.000', N'2026-08', N'Chuyển khoản'),
    (9, 5, N'Đăng ký Gói VIP PT 6 Tháng', 4200000, '2026-08-07 17:30:00.000', N'2026-08', N'Thẻ tín dụng'),
    (10, 17, N'Đăng ký Gói Boxing & Muay Thai 3 Tháng', 2250000, '2026-08-11 18:15:00.000', N'2026-08', N'Chuyển khoản'),
    (11, 13, N'Đăng ký Gói Boxing & Muay Thai 3 Tháng', 2250000, '2026-08-15 19:00:00.000', N'2026-08', N'Chuyển khoản'),
    (12, 8, N'Đăng ký Gói Pro Fitness 3 Tháng', 1450000, '2026-08-19 09:20:00.000', N'2026-08', N'Ví VNPay'),
    (13, 20, N'Đăng ký Gói Recovery Yoga & Sauna', 1150000, '2026-08-23 16:00:00.000', N'2026-08', N'Tiền mặt'),
    (14, 6, N'Đăng ký Gói Student Pass 1 Tháng', 390000, '2026-08-26 15:10:00.000', N'2026-08', N'Tiền mặt'),
    -- Tháng 09/2026 (~21.15M)
    (15, 11, N'Đăng ký Gói CoupleFit Đôi 6 Tháng', 7600000, '2026-09-05 11:00:00.000', N'2026-09', N'Chuyển khoản'),
    (16, 14, N'Đăng ký Gói Platinum 12 Tháng', 6800000, '2026-09-09 17:45:00.000', N'2026-09', N'Thẻ tín dụng'),
    (17, 19, N'Đăng ký Gói VIP PT 6 Tháng', 4200000, '2026-09-14 18:30:00.000', N'2026-09', N'Chuyển khoản'),
    (18, 16, N'Đăng ký Gói Pro Fitness 3 Tháng', 1450000, '2026-09-18 09:00:00.000', N'2026-09', N'Tiền mặt'),
    (19, 4, N'Đăng ký Gói Starter 1 Tháng', 550000, '2026-09-21 16:20:00.000', N'2026-09', N'Ví VNPay'),
    (20, 15, N'Đăng ký Gói Starter 1 Tháng', 550000, '2026-09-24 17:00:00.000', N'2026-09', N'Tiền mặt'),
    -- Tháng 10/2026 (~19.84M)
    (21, 1, N'Gia hạn Gói Platinum 12 Tháng', 6800000, '2026-10-04 10:15:00.000', N'2026-10', N'Chuyển khoản'),
    (22, 3, N'Gia hạn Gói VIP PT 6 Tháng', 4200000, '2026-10-08 17:00:00.000', N'2026-10', N'Thẻ tín dụng'),
    (23, 5, N'Combo 10 buổi tập cùng HLV 1-1', 3600000, '2026-10-12 18:20:00.000', N'2026-10', N'Chuyển khoản'),
    (24, 17, N'Gia hạn Gói Boxing & Muay Thai 3 Tháng', 2250000, '2026-10-16 19:10:00.000', N'2026-10', N'Chuyển khoản'),
    (25, 7, N'Gia hạn Gói Pro Fitness 3 Tháng', 1450000, '2026-10-20 08:30:00.000', N'2026-10', N'Tiền mặt'),
    (26, 12, N'Gia hạn Gói Recovery Yoga & Sauna', 1150000, '2026-10-24 15:40:00.000', N'2026-10', N'Ví VNPay'),
    (27, 18, N'Đăng ký Gói Student Pass 1 Tháng', 390000, '2026-10-27 13:30:00.000', N'2026-10', N'Tiền mặt'),
    -- Tháng 11/2026 (~23.45M)
    (28, 11, N'Gia hạn Gói CoupleFit Đôi 6 Tháng', 7600000, '2026-11-03 09:45:00.000', N'2026-11', N'Chuyển khoản'),
    (29, 9, N'Gia hạn Gói Platinum 12 Tháng', 6800000, '2026-11-07 17:15:00.000', N'2026-11', N'Thẻ tín dụng'),
    (30, 19, N'Gia hạn Gói VIP PT 6 Tháng', 4200000, '2026-11-12 18:00:00.000', N'2026-11', N'Chuyển khoản'),
    (31, 13, N'Gia hạn Gói Boxing & Muay Thai 3 Tháng', 2250000, '2026-11-17 18:40:00.000', N'2026-11', N'Ví VNPay'),
    (32, 8, N'Gia hạn Gói Pro Fitness 3 Tháng', 1450000, '2026-11-21 10:20:00.000', N'2026-11', N'Tiền mặt'),
    (33, 20, N'Gia hạn Gói Recovery Yoga & Sauna', 1150000, '2026-11-25 16:50:00.000', N'2026-11', N'Chuyển khoản'),
    -- Tháng 12/2026 (~26.60M)
    (34, 11, N'Đăng ký Gói CoupleFit Đôi 6 Tháng', 7600000, '2026-12-02 10:00:00.000', N'2026-12', N'Chuyển khoản'),
    (35, 14, N'Gia hạn Gói Platinum 12 Tháng', 6800000, '2026-12-04 16:30:00.000', N'2026-12', N'Thẻ tín dụng'),
    (36, 19, N'Đăng ký Gói VIP PT 6 Tháng', 4200000, '2026-12-06 17:45:00.000', N'2026-12', N'Chuyển khoản'),
    (37, 3, N'Combo 8 buổi tập cùng HLV 1-1', 2600000, '2026-12-08 18:10:00.000', N'2026-12', N'Chuyển khoản'),
    (38, 17, N'Đăng ký Gói Boxing & Muay Thai 3 Tháng', 2250000, '2026-12-10 18:30:00.000', N'2026-12', N'Chuyển khoản'),
    (39, 16, N'Đăng ký Gói Pro Fitness 3 Tháng', 1450000, '2026-12-12 09:15:00.000', N'2026-12', N'Tiền mặt'),
    (40, 12, N'Đăng ký Gói Recovery Yoga & Sauna', 1150000, '2026-12-14 15:20:00.000', N'2026-12', N'Ví VNPay'),
    (41, 2, N'Đăng ký Gói Starter 1 Tháng', 550000, '2026-12-15 11:05:00.000', N'2026-12', N'Tiền mặt');
END
GO

-- Dữ liệu bảng dbo.tbCHECKIN (225 dòng)
IF NOT EXISTS (SELECT 1 FROM dbo.tbCHECKIN)
BEGIN
    INSERT INTO dbo.tbCHECKIN (MACHECKIN, MAHV, THOI_GIAN, KHU_VUC, GHI_CHU) VALUES
    (1, 1, '2026-12-09 17:18:42.940', N'Khu Tạ & Máy Tầng 1', N'Check-in QR hợp lệ'),
    (2, 1, '2026-12-08 16:18:42.940', N'Phòng PT Cá Nhân', N'Check-in QR hợp lệ'),
    (3, 1, '2026-12-06 15:18:42.940', N'Cardio & Yoga Studio', N'Check-in QR hợp lệ'),
    (4, 1, '2026-12-05 14:18:42.940', N'Khu Tạ & Máy Tầng 1', N'Check-in QR hợp lệ'),
    (5, 1, '2026-12-03 13:18:42.940', N'Phòng PT Cá Nhân', N'Check-in QR hợp lệ'),
    (6, 1, '2026-12-02 17:18:42.940', N'Cardio & Yoga Studio', N'Check-in QR hợp lệ'),
    (7, 1, '2026-11-30 16:18:42.940', N'Khu Tạ & Máy Tầng 1', N'Check-in QR hợp lệ'),
    (8, 1, '2026-11-29 15:18:42.940', N'Phòng PT Cá Nhân', N'Check-in QR hợp lệ'),
    (9, 1, '2026-11-27 14:18:42.940', N'Cardio & Yoga Studio', N'Check-in QR hợp lệ'),
    (10, 1, '2026-11-25 13:18:42.940', N'Khu Tạ & Máy Tầng 1', N'Check-in QR hợp lệ'),
    (11, 1, '2026-11-24 17:18:42.940', N'Phòng PT Cá Nhân', N'Check-in QR hợp lệ'),
    (12, 1, '2026-11-22 16:18:42.940', N'Cardio & Yoga Studio', N'Check-in QR hợp lệ'),
    (13, 1, '2026-11-21 15:18:42.940', N'Khu Tạ & Máy Tầng 1', N'Check-in QR hợp lệ'),
    (14, 1, '2026-11-19 14:18:42.940', N'Phòng PT Cá Nhân', N'Check-in QR hợp lệ'),
    (15, 1, '2026-11-18 13:18:42.940', N'Cardio & Yoga Studio', N'Check-in QR hợp lệ'),
    (16, 1, '2026-11-16 17:18:42.940', N'Khu Tạ & Máy Tầng 1', N'Check-in QR hợp lệ'),
    (17, 1, '2026-11-15 16:18:42.940', N'Phòng PT Cá Nhân', N'Check-in QR hợp lệ'),
    (18, 1, '2026-11-13 15:18:42.940', N'Cardio & Yoga Studio', N'Check-in QR hợp lệ'),
    (19, 3, '2026-12-09 17:18:42.940', N'Khu Tạ & Máy Tầng 1', N'Check-in QR hợp lệ'),
    (20, 3, '2026-12-08 16:18:42.940', N'Phòng PT Cá Nhân', N'Check-in QR hợp lệ'),
    (21, 3, '2026-12-07 15:18:42.940', N'Cardio & Yoga Studio', N'Check-in QR hợp lệ'),
    (22, 3, '2026-12-05 14:18:42.940', N'Khu Tạ & Máy Tầng 1', N'Check-in QR hợp lệ'),
    (23, 3, '2026-12-04 13:18:42.940', N'Phòng PT Cá Nhân', N'Check-in QR hợp lệ'),
    (24, 3, '2026-12-03 17:18:42.940', N'Cardio & Yoga Studio', N'Check-in QR hợp lệ'),
    (25, 3, '2026-12-01 16:18:42.940', N'Khu Tạ & Máy Tầng 1', N'Check-in QR hợp lệ'),
    (26, 3, '2026-11-30 15:18:42.940', N'Phòng PT Cá Nhân', N'Check-in QR hợp lệ'),
    (27, 3, '2026-11-29 14:18:42.940', N'Cardio & Yoga Studio', N'Check-in QR hợp lệ'),
    (28, 3, '2026-11-27 13:18:42.940', N'Khu Tạ & Máy Tầng 1', N'Check-in QR hợp lệ'),
    (29, 3, '2026-11-26 17:18:42.940', N'Phòng PT Cá Nhân', N'Check-in QR hợp lệ'),
    (30, 3, '2026-11-25 16:18:42.940', N'Cardio & Yoga Studio', N'Check-in QR hợp lệ'),
    (31, 3, '2026-11-23 15:18:42.940', N'Khu Tạ & Máy Tầng 1', N'Check-in QR hợp lệ'),
    (32, 3, '2026-11-22 14:18:42.940', N'Phòng PT Cá Nhân', N'Check-in QR hợp lệ'),
    (33, 3, '2026-11-21 13:18:42.940', N'Cardio & Yoga Studio', N'Check-in QR hợp lệ'),
    (34, 3, '2026-11-19 17:18:42.940', N'Khu Tạ & Máy Tầng 1', N'Check-in QR hợp lệ'),
    (35, 3, '2026-11-18 16:18:42.940', N'Phòng PT Cá Nhân', N'Check-in QR hợp lệ'),
    (36, 3, '2026-11-17 15:18:42.940', N'Cardio & Yoga Studio', N'Check-in QR hợp lệ'),
    (37, 3, '2026-11-15 14:18:42.940', N'Khu Tạ & Máy Tầng 1', N'Check-in QR hợp lệ'),
    (38, 3, '2026-11-14 13:18:42.940', N'Phòng PT Cá Nhân', N'Check-in QR hợp lệ'),
    (39, 3, '2026-11-13 17:18:42.940', N'Cardio & Yoga Studio', N'Check-in QR hợp lệ'),
    (40, 5, '2026-12-09 17:18:42.940', N'Khu Tạ & Máy Tầng 1', N'Check-in QR hợp lệ'),
    (41, 5, '2026-12-08 16:18:42.940', N'Phòng PT Cá Nhân', N'Check-in QR hợp lệ'),
    (42, 5, '2026-12-06 15:18:42.940', N'Cardio & Yoga Studio', N'Check-in QR hợp lệ'),
    (43, 5, '2026-12-04 14:18:42.940', N'Khu Tạ & Máy Tầng 1', N'Check-in QR hợp lệ'),
    (44, 5, '2026-12-02 13:18:42.940', N'Phòng PT Cá Nhân', N'Check-in QR hợp lệ'),
    (45, 5, '2026-11-30 17:18:42.940', N'Cardio & Yoga Studio', N'Check-in QR hợp lệ'),
    (46, 5, '2026-11-28 16:18:42.940', N'Khu Tạ & Máy Tầng 1', N'Check-in QR hợp lệ'),
    (47, 5, '2026-11-26 15:18:42.940', N'Phòng PT Cá Nhân', N'Check-in QR hợp lệ'),
    (48, 5, '2026-11-25 14:18:42.940', N'Cardio & Yoga Studio', N'Check-in QR hợp lệ'),
    (49, 5, '2026-11-23 13:18:42.940', N'Khu Tạ & Máy Tầng 1', N'Check-in QR hợp lệ'),
    (50, 5, '2026-11-21 17:18:42.940', N'Phòng PT Cá Nhân', N'Check-in QR hợp lệ'),
    (51, 5, '2026-11-19 16:18:42.940', N'Cardio & Yoga Studio', N'Check-in QR hợp lệ'),
    (52, 5, '2026-11-17 15:18:42.940', N'Khu Tạ & Máy Tầng 1', N'Check-in QR hợp lệ'),
    (53, 5, '2026-11-15 14:18:42.940', N'Phòng PT Cá Nhân', N'Check-in QR hợp lệ'),
    (54, 5, '2026-11-13 13:18:42.940', N'Cardio & Yoga Studio', N'Check-in QR hợp lệ'),
    (55, 7, '2026-12-09 17:18:42.940', N'Khu Tạ & Máy Tầng 1', N'Check-in QR hợp lệ'),
    (56, 7, '2026-12-07 16:18:42.940', N'Phòng PT Cá Nhân', N'Check-in QR hợp lệ'),
    (57, 7, '2026-12-05 15:18:42.940', N'Cardio & Yoga Studio', N'Check-in QR hợp lệ'),
    (58, 7, '2026-12-03 14:18:42.940', N'Khu Tạ & Máy Tầng 1', N'Check-in QR hợp lệ'),
    (59, 7, '2026-12-01 13:18:42.940', N'Phòng PT Cá Nhân', N'Check-in QR hợp lệ'),
    (60, 7, '2026-11-29 17:18:42.940', N'Cardio & Yoga Studio', N'Check-in QR hợp lệ'),
    (61, 7, '2026-11-27 16:18:42.940', N'Khu Tạ & Máy Tầng 1', N'Check-in QR hợp lệ'),
    (62, 7, '2026-11-25 15:18:42.940', N'Phòng PT Cá Nhân', N'Check-in QR hợp lệ'),
    (63, 7, '2026-11-23 14:18:42.940', N'Cardio & Yoga Studio', N'Check-in QR hợp lệ'),
    (64, 7, '2026-11-21 13:18:42.940', N'Khu Tạ & Máy Tầng 1', N'Check-in QR hợp lệ'),
    (65, 7, '2026-11-19 17:18:42.940', N'Phòng PT Cá Nhân', N'Check-in QR hợp lệ'),
    (66, 7, '2026-11-17 16:18:42.940', N'Cardio & Yoga Studio', N'Check-in QR hợp lệ'),
    (67, 7, '2026-11-15 15:18:42.940', N'Khu Tạ & Máy Tầng 1', N'Check-in QR hợp lệ'),
    (68, 7, '2026-11-13 14:18:42.940', N'Phòng PT Cá Nhân', N'Check-in QR hợp lệ'),
    (69, 9, '2026-12-09 17:18:42.940', N'Khu Tạ & Máy Tầng 1', N'Check-in QR hợp lệ'),
    (70, 9, '2026-12-08 16:18:42.940', N'Phòng PT Cá Nhân', N'Check-in QR hợp lệ'),
    (71, 9, '2026-12-07 15:18:42.940', N'Cardio & Yoga Studio', N'Check-in QR hợp lệ'),
    (72, 9, '2026-12-06 14:18:42.940', N'Khu Tạ & Máy Tầng 1', N'Check-in QR hợp lệ'),
    (73, 9, '2026-12-04 13:18:42.940', N'Phòng PT Cá Nhân', N'Check-in QR hợp lệ'),
    (74, 9, '2026-12-03 17:18:42.940', N'Cardio & Yoga Studio', N'Check-in QR hợp lệ'),
    (75, 9, '2026-12-02 16:18:42.940', N'Khu Tạ & Máy Tầng 1', N'Check-in QR hợp lệ'),
    (76, 9, '2026-12-01 15:18:42.940', N'Phòng PT Cá Nhân', N'Check-in QR hợp lệ'),
    (77, 9, '2026-11-29 14:18:42.940', N'Cardio & Yoga Studio', N'Check-in QR hợp lệ'),
    (78, 9, '2026-11-28 13:18:42.940', N'Khu Tạ & Máy Tầng 1', N'Check-in QR hợp lệ'),
    (79, 9, '2026-11-27 17:18:42.940', N'Phòng PT Cá Nhân', N'Check-in QR hợp lệ'),
    (80, 9, '2026-11-25 16:18:42.940', N'Cardio & Yoga Studio', N'Check-in QR hợp lệ'),
    (81, 9, '2026-11-24 15:18:42.940', N'Khu Tạ & Máy Tầng 1', N'Check-in QR hợp lệ'),
    (82, 9, '2026-11-23 14:18:42.940', N'Phòng PT Cá Nhân', N'Check-in QR hợp lệ'),
    (83, 9, '2026-11-22 13:18:42.940', N'Cardio & Yoga Studio', N'Check-in QR hợp lệ'),
    (84, 9, '2026-11-20 17:18:42.940', N'Khu Tạ & Máy Tầng 1', N'Check-in QR hợp lệ'),
    (85, 9, '2026-11-19 16:18:42.940', N'Phòng PT Cá Nhân', N'Check-in QR hợp lệ'),
    (86, 9, '2026-11-18 15:18:42.940', N'Cardio & Yoga Studio', N'Check-in QR hợp lệ'),
    (87, 9, '2026-11-17 14:18:42.940', N'Khu Tạ & Máy Tầng 1', N'Check-in QR hợp lệ'),
    (88, 9, '2026-11-15 13:18:42.940', N'Phòng PT Cá Nhân', N'Check-in QR hợp lệ'),
    (89, 9, '2026-11-14 17:18:42.940', N'Cardio & Yoga Studio', N'Check-in QR hợp lệ'),
    (90, 9, '2026-11-13 16:18:42.940', N'Khu Tạ & Máy Tầng 1', N'Check-in QR hợp lệ'),
    (91, 10, '2026-12-09 17:18:42.940', N'Khu Tạ & Máy Tầng 1', N'Check-in QR hợp lệ'),
    (92, 10, '2026-12-07 16:18:42.940', N'Phòng PT Cá Nhân', N'Check-in QR hợp lệ'),
    (93, 10, '2026-12-05 15:18:42.940', N'Cardio & Yoga Studio', N'Check-in QR hợp lệ'),
    (94, 10, '2026-12-02 14:18:42.940', N'Khu Tạ & Máy Tầng 1', N'Check-in QR hợp lệ'),
    (95, 10, '2026-11-30 13:18:42.940', N'Phòng PT Cá Nhân', N'Check-in QR hợp lệ'),
    (96, 10, '2026-11-28 17:18:42.940', N'Cardio & Yoga Studio', N'Check-in QR hợp lệ'),
    (97, 10, '2026-11-25 16:18:42.940', N'Khu Tạ & Máy Tầng 1', N'Check-in QR hợp lệ'),
    (98, 10, '2026-11-23 15:18:42.940', N'Phòng PT Cá Nhân', N'Check-in QR hợp lệ'),
    (99, 10, '2026-11-21 14:18:42.940', N'Cardio & Yoga Studio', N'Check-in QR hợp lệ'),
    (100, 10, '2026-11-18 13:18:42.940', N'Khu Tạ & Máy Tầng 1', N'Check-in QR hợp lệ'),
    (101, 10, '2026-11-16 17:18:42.940', N'Phòng PT Cá Nhân', N'Check-in QR hợp lệ'),
    (102, 10, '2026-11-14 16:18:42.940', N'Cardio & Yoga Studio', N'Check-in QR hợp lệ'),
    (103, 2, '2026-11-23 18:18:42.940', N'Khu Tạ & Máy Tầng 1', N'Tập buổi tối'),
    (104, 2, '2026-11-15 18:18:42.940', N'Khu Tạ & Máy Tầng 1', N'Tập buổi tối'),
    (105, 4, '2026-11-20 18:18:42.940', N'Cardio & Yoga Studio', N'Buổi đầu'),
    (106, 6, '2026-11-14 18:18:42.940', N'Khu Tạ & Máy Tầng 1', N'Trước khi hết hạn'),
    (107, 8, '2026-11-27 18:18:42.940', N'Cardio & Yoga Studio', N'Lớp Yoga tối'),
    (108, 8, '2026-11-21 18:18:42.940', N'Cardio & Yoga Studio', N'Lớp Yoga tối'),
    (109, 8, '2026-11-13 18:18:42.940', N'Cardio & Yoga Studio', N'Lớp Yoga tối'),
    (110, 11, '2026-12-10 16:30:39.317', N'Khu Tạ & Máy Tầng 1', N'Check-in tự động QR'),
    (111, 11, '2026-12-09 15:30:39.317', N'Phòng PT Cá Nhân', N'Check-in tự động QR'),
    (112, 11, '2026-12-07 14:30:39.317', N'Sàn Boxing Zone', N'Check-in tự động QR'),
    (113, 11, '2026-12-05 13:30:39.317', N'Cardio & Yoga Studio', N'Check-in tự động QR'),
    (114, 11, '2026-12-04 12:30:39.317', N'Khu Tạ & Máy Tầng 1', N'Check-in tự động QR'),
    (115, 11, '2026-12-02 11:30:39.317', N'Phòng PT Cá Nhân', N'Check-in tự động QR'),
    (116, 11, '2026-11-30 16:30:39.317', N'Sàn Boxing Zone', N'Check-in tự động QR'),
    (117, 11, '2026-11-29 15:30:39.317', N'Cardio & Yoga Studio', N'Check-in tự động QR'),
    (118, 11, '2026-11-27 14:30:39.317', N'Khu Tạ & Máy Tầng 1', N'Check-in tự động QR'),
    (119, 11, '2026-11-25 13:30:39.317', N'Phòng PT Cá Nhân', N'Check-in tự động QR'),
    (120, 11, '2026-11-24 12:30:39.317', N'Sàn Boxing Zone', N'Check-in tự động QR'),
    (121, 11, '2026-11-22 11:30:39.317', N'Cardio & Yoga Studio', N'Check-in tự động QR'),
    (122, 11, '2026-11-20 16:30:39.317', N'Khu Tạ & Máy Tầng 1', N'Check-in tự động QR'),
    (123, 11, '2026-11-19 15:30:39.317', N'Phòng PT Cá Nhân', N'Check-in tự động QR'),
    (124, 11, '2026-11-17 14:30:39.317', N'Sàn Boxing Zone', N'Check-in tự động QR'),
    (125, 11, '2026-11-15 13:30:39.317', N'Cardio & Yoga Studio', N'Check-in tự động QR'),
    (126, 12, '2026-12-10 16:30:39.317', N'Khu Tạ & Máy Tầng 1', N'Check-in tự động QR'),
    (127, 12, '2026-12-08 15:30:39.317', N'Phòng PT Cá Nhân', N'Check-in tự động QR'),
    (128, 12, '2026-12-06 14:30:39.317', N'Sàn Boxing Zone', N'Check-in tự động QR'),
    (129, 12, '2026-12-04 13:30:39.317', N'Cardio & Yoga Studio', N'Check-in tự động QR'),
    (130, 12, '2026-12-02 12:30:39.317', N'Khu Tạ & Máy Tầng 1', N'Check-in tự động QR'),
    (131, 12, '2026-11-30 11:30:39.317', N'Phòng PT Cá Nhân', N'Check-in tự động QR'),
    (132, 12, '2026-11-28 16:30:39.317', N'Sàn Boxing Zone', N'Check-in tự động QR'),
    (133, 12, '2026-11-26 15:30:39.317', N'Cardio & Yoga Studio', N'Check-in tự động QR'),
    (134, 12, '2026-11-24 14:30:39.317', N'Khu Tạ & Máy Tầng 1', N'Check-in tự động QR'),
    (135, 12, '2026-11-22 13:30:39.317', N'Phòng PT Cá Nhân', N'Check-in tự động QR'),
    (136, 12, '2026-11-20 12:30:39.317', N'Sàn Boxing Zone', N'Check-in tự động QR'),
    (137, 12, '2026-11-18 11:30:39.317', N'Cardio & Yoga Studio', N'Check-in tự động QR'),
    (138, 12, '2026-11-16 16:30:39.317', N'Khu Tạ & Máy Tầng 1', N'Check-in tự động QR'),
    (139, 14, '2026-12-10 16:30:39.317', N'Khu Tạ & Máy Tầng 1', N'Check-in tự động QR'),
    (140, 14, '2026-12-09 15:30:39.317', N'Phòng PT Cá Nhân', N'Check-in tự động QR'),
    (141, 14, '2026-12-08 14:30:39.317', N'Sàn Boxing Zone', N'Check-in tự động QR'),
    (142, 14, '2026-12-07 13:30:39.317', N'Cardio & Yoga Studio', N'Check-in tự động QR'),
    (143, 14, '2026-12-06 12:30:39.317', N'Khu Tạ & Máy Tầng 1', N'Check-in tự động QR'),
    (144, 14, '2026-12-05 11:30:39.317', N'Phòng PT Cá Nhân', N'Check-in tự động QR'),
    (145, 14, '2026-12-04 16:30:39.317', N'Sàn Boxing Zone', N'Check-in tự động QR'),
    (146, 14, '2026-12-03 15:30:39.317', N'Cardio & Yoga Studio', N'Check-in tự động QR'),
    (147, 14, '2026-12-01 14:30:39.317', N'Khu Tạ & Máy Tầng 1', N'Check-in tự động QR'),
    (148, 14, '2026-11-30 13:30:39.317', N'Phòng PT Cá Nhân', N'Check-in tự động QR'),
    (149, 14, '2026-11-29 12:30:39.317', N'Sàn Boxing Zone', N'Check-in tự động QR'),
    (150, 14, '2026-11-28 11:30:39.317', N'Cardio & Yoga Studio', N'Check-in tự động QR'),
    (151, 14, '2026-11-27 16:30:39.317', N'Khu Tạ & Máy Tầng 1', N'Check-in tự động QR'),
    (152, 14, '2026-11-26 15:30:39.317', N'Phòng PT Cá Nhân', N'Check-in tự động QR'),
    (153, 14, '2026-11-25 14:30:39.317', N'Sàn Boxing Zone', N'Check-in tự động QR'),
    (154, 14, '2026-11-24 13:30:39.317', N'Cardio & Yoga Studio', N'Check-in tự động QR'),
    (155, 14, '2026-11-22 12:30:39.317', N'Khu Tạ & Máy Tầng 1', N'Check-in tự động QR'),
    (156, 14, '2026-11-21 11:30:39.317', N'Phòng PT Cá Nhân', N'Check-in tự động QR'),
    (157, 14, '2026-11-20 16:30:39.317', N'Sàn Boxing Zone', N'Check-in tự động QR'),
    (158, 14, '2026-11-19 15:30:39.317', N'Cardio & Yoga Studio', N'Check-in tự động QR'),
    (159, 14, '2026-11-18 14:30:39.317', N'Khu Tạ & Máy Tầng 1', N'Check-in tự động QR'),
    (160, 14, '2026-11-17 13:30:39.317', N'Phòng PT Cá Nhân', N'Check-in tự động QR'),
    (161, 14, '2026-11-16 12:30:39.317', N'Sàn Boxing Zone', N'Check-in tự động QR'),
    (162, 14, '2026-11-15 11:30:39.317', N'Cardio & Yoga Studio', N'Check-in tự động QR'),
    (163, 16, '2026-12-10 16:30:39.317', N'Khu Tạ & Máy Tầng 1', N'Check-in tự động QR'),
    (164, 16, '2026-12-08 15:30:39.317', N'Phòng PT Cá Nhân', N'Check-in tự động QR'),
    (165, 16, '2026-12-06 14:30:39.317', N'Sàn Boxing Zone', N'Check-in tự động QR'),
    (166, 16, '2026-12-04 13:30:39.317', N'Cardio & Yoga Studio', N'Check-in tự động QR'),
    (167, 16, '2026-12-01 12:30:39.317', N'Khu Tạ & Máy Tầng 1', N'Check-in tự động QR'),
    (168, 16, '2026-11-29 11:30:39.317', N'Phòng PT Cá Nhân', N'Check-in tự động QR'),
    (169, 16, '2026-11-27 16:30:39.317', N'Sàn Boxing Zone', N'Check-in tự động QR'),
    (170, 16, '2026-11-25 15:30:39.317', N'Cardio & Yoga Studio', N'Check-in tự động QR'),
    (171, 16, '2026-11-22 14:30:39.317', N'Khu Tạ & Máy Tầng 1', N'Check-in tự động QR'),
    (172, 16, '2026-11-20 13:30:39.317', N'Phòng PT Cá Nhân', N'Check-in tự động QR'),
    (173, 16, '2026-11-18 12:30:39.317', N'Sàn Boxing Zone', N'Check-in tự động QR'),
    (174, 16, '2026-11-16 11:30:39.317', N'Cardio & Yoga Studio', N'Check-in tự động QR'),
    (175, 17, '2026-12-10 16:30:39.317', N'Khu Tạ & Máy Tầng 1', N'Check-in tự động QR'),
    (176, 17, '2026-12-09 15:30:39.317', N'Phòng PT Cá Nhân', N'Check-in tự động QR'),
    (177, 17, '2026-12-07 14:30:39.317', N'Sàn Boxing Zone', N'Check-in tự động QR'),
    (178, 17, '2026-12-06 13:30:39.317', N'Cardio & Yoga Studio', N'Check-in tự động QR'),
    (179, 17, '2026-12-04 12:30:39.317', N'Khu Tạ & Máy Tầng 1', N'Check-in tự động QR'),
    (180, 17, '2026-12-03 11:30:39.317', N'Phòng PT Cá Nhân', N'Check-in tự động QR'),
    (181, 17, '2026-12-01 16:30:39.317', N'Sàn Boxing Zone', N'Check-in tự động QR'),
    (182, 17, '2026-11-29 15:30:39.317', N'Cardio & Yoga Studio', N'Check-in tự động QR'),
    (183, 17, '2026-11-28 14:30:39.317', N'Khu Tạ & Máy Tầng 1', N'Check-in tự động QR'),
    (184, 17, '2026-11-26 13:30:39.317', N'Phòng PT Cá Nhân', N'Check-in tự động QR'),
    (185, 17, '2026-11-25 12:30:39.317', N'Sàn Boxing Zone', N'Check-in tự động QR'),
    (186, 17, '2026-11-23 11:30:39.317', N'Cardio & Yoga Studio', N'Check-in tự động QR'),
    (187, 17, '2026-11-21 16:30:39.317', N'Khu Tạ & Máy Tầng 1', N'Check-in tự động QR'),
    (188, 17, '2026-11-20 15:30:39.317', N'Phòng PT Cá Nhân', N'Check-in tự động QR'),
    (189, 17, '2026-11-18 14:30:39.317', N'Sàn Boxing Zone', N'Check-in tự động QR'),
    (190, 17, '2026-11-17 13:30:39.317', N'Cardio & Yoga Studio', N'Check-in tự động QR'),
    (191, 17, '2026-11-15 12:30:39.317', N'Khu Tạ & Máy Tầng 1', N'Check-in tự động QR'),
    (192, 19, '2026-12-10 16:30:39.317', N'Khu Tạ & Máy Tầng 1', N'Check-in tự động QR'),
    (193, 19, '2026-12-09 15:30:39.317', N'Phòng PT Cá Nhân', N'Check-in tự động QR'),
    (194, 19, '2026-12-08 14:30:39.317', N'Sàn Boxing Zone', N'Check-in tự động QR'),
    (195, 19, '2026-12-06 13:30:39.317', N'Cardio & Yoga Studio', N'Check-in tự động QR'),
    (196, 19, '2026-12-05 12:30:39.317', N'Khu Tạ & Máy Tầng 1', N'Check-in tự động QR'),
    (197, 19, '2026-12-03 11:30:39.317', N'Phòng PT Cá Nhân', N'Check-in tự động QR'),
    (198, 19, '2026-12-02 16:30:39.317', N'Sàn Boxing Zone', N'Check-in tự động QR'),
    (199, 19, '2026-12-01 15:30:39.317', N'Cardio & Yoga Studio', N'Check-in tự động QR'),
    (200, 19, '2026-11-29 14:30:39.317', N'Khu Tạ & Máy Tầng 1', N'Check-in tự động QR'),
    (201, 19, '2026-11-28 13:30:39.317', N'Phòng PT Cá Nhân', N'Check-in tự động QR'),
    (202, 19, '2026-11-26 12:30:39.317', N'Sàn Boxing Zone', N'Check-in tự động QR'),
    (203, 19, '2026-11-25 11:30:39.317', N'Cardio & Yoga Studio', N'Check-in tự động QR'),
    (204, 19, '2026-11-23 16:30:39.317', N'Khu Tạ & Máy Tầng 1', N'Check-in tự động QR'),
    (205, 19, '2026-11-22 15:30:39.317', N'Phòng PT Cá Nhân', N'Check-in tự động QR'),
    (206, 19, '2026-11-21 14:30:39.317', N'Sàn Boxing Zone', N'Check-in tự động QR'),
    (207, 19, '2026-11-19 13:30:39.317', N'Cardio & Yoga Studio', N'Check-in tự động QR'),
    (208, 19, '2026-11-18 12:30:39.317', N'Khu Tạ & Máy Tầng 1', N'Check-in tự động QR'),
    (209, 19, '2026-11-16 11:30:39.317', N'Phòng PT Cá Nhân', N'Check-in tự động QR'),
    (210, 19, '2026-11-15 16:30:39.317', N'Sàn Boxing Zone', N'Check-in tự động QR'),
    (211, 20, '2026-12-10 16:30:39.317', N'Khu Tạ & Máy Tầng 1', N'Check-in tự động QR'),
    (212, 20, '2026-12-08 15:30:39.317', N'Phòng PT Cá Nhân', N'Check-in tự động QR'),
    (213, 20, '2026-12-05 14:30:39.317', N'Sàn Boxing Zone', N'Check-in tự động QR'),
    (214, 20, '2026-12-02 13:30:39.317', N'Cardio & Yoga Studio', N'Check-in tự động QR'),
    (215, 20, '2026-11-30 12:30:39.317', N'Khu Tạ & Máy Tầng 1', N'Check-in tự động QR'),
    (216, 20, '2026-11-27 11:30:39.317', N'Phòng PT Cá Nhân', N'Check-in tự động QR'),
    (217, 20, '2026-11-24 16:30:39.317', N'Sàn Boxing Zone', N'Check-in tự động QR'),
    (218, 20, '2026-11-22 15:30:39.317', N'Cardio & Yoga Studio', N'Check-in tự động QR'),
    (219, 20, '2026-11-19 14:30:39.317', N'Khu Tạ & Máy Tầng 1', N'Check-in tự động QR'),
    (220, 20, '2026-11-16 13:30:39.317', N'Phòng PT Cá Nhân', N'Check-in tự động QR'),
    (221, 13, '2026-11-23 17:30:39.317', N'Sàn Boxing Zone', N'Tập thử buổi tối'),
    (222, 15, '2026-11-16 17:30:39.317', N'Khu Tạ & Máy Tầng 1', N'Buổi cuối trước hết hạn'),
    (223, 18, '2026-11-26 17:30:39.317', N'Cardio & Yoga Studio', N'Lớp sáng sớm'),
    (224, 1, '2026-12-14 16:08:34.183', N'Khu Tạ & Máy Tầng 1', N'Check-in tại quầy'),
    (225, 1, '2026-12-14 16:33:46.127', N'Khu Tạ & Máy Tầng 1', N'Check-in tại quầy');
END
GO

-- Dữ liệu bảng dbo.tbLICHTAP (12 dòng)
IF NOT EXISTS (SELECT 1 FROM dbo.tbLICHTAP)
BEGIN
    INSERT INTO dbo.tbLICHTAP (MALICH, TIEUDE, MAHLV, MAHV, THOI_GIAN, PHONG_TAP, TRANGTHAI) VALUES
    (1, N'Upper Body Hypertrophy 1-1', 1, 1, N'Hôm nay • 17:30 - 18:30', N'Khu PT Tầng 2', N'Đang diễn ra'),
    (2, N'Fat Burn & Core Pilates', 2, 3, N'Hôm nay • 18:30 - 19:30', N'Studio Yoga A', N'Sắp diễn ra'),
    (3, N'Boxing Cardio HIIT', 3, 7, N'Ngày mai • 06:30 - 07:30', N'Sàn Boxing Zone', N'Đã đặt lịch'),
    (4, N'Đánh giá InBody & Giãn cơ', 4, 10, N'Ngày mai • 17:00 - 18:00', N'Phòng Đo Chỉ Số', N'Đã đặt lịch'),
    (5, N'Lower Body & Squat Form', 1, 9, N'Thứ 6 • 18:00 - 19:00', N'Khu Free Weight', N'Đã đặt lịch'),
    (6, N'Powerlifting Bench & Deadlift Clinic', 5, 19, N'Hôm nay • 19:00 - 20:00', N'Khu Powerlifting Rack', N'Sắp diễn ra'),
    (7, N'Sunset Vinyasa Yoga Flow', 6, 12, N'Hôm nay • 18:00 - 19:00', N'Studio Yoga B', N'Đang diễn ra'),
    (8, N'Muay Thai Padwork & Burn', 3, 17, N'Ngày mai • 17:30 - 18:30', N'Sàn Boxing Zone', N'Đã đặt lịch'),
    (9, N'CoupleFit Full Body Functional', 1, 11, N'Ngày mai • 18:30 - 19:30', N'Khu PT Tầng 2', N'Đã đặt lịch'),
    (10, N'Rehabilitation Mobility & Sauna', 4, 14, N'Thứ 6 • 16:30 - 17:30', N'Phòng Recovery Zone', N'Đã đặt lịch'),
    (11, N'Core Balance & Stretching 1-1', 6, 16, N'Thứ 7 • 08:30 - 09:30', N'Studio Yoga A', N'Đã đặt lịch'),
    (12, N'Strength PR Testing Session', 5, 1, N'Chủ nhật • 09:00 - 10:30', N'Khu Powerlifting Rack', N'Đã đặt lịch');
END
GO

-- Dữ liệu bảng dbo.tbLICHSUDIEM (24 dòng)
IF NOT EXISTS (SELECT 1 FROM dbo.tbLICHSUDIEM)
BEGIN
    INSERT INTO dbo.tbLICHSUDIEM (MADIEM, MAHV, TIEUDE, NGAY_GD, SO_DIEM, LOAI_GD) VALUES
    (1, 1, N'Đăng ký Gói Platinum 12 Tháng', N'02/12/2026', 5000, N'EARN'),
    (2, 1, N'Chuỗi Check-in 14 ngày liên tiếp', N'05/12/2026', 1200, N'EARN'),
    (3, 1, N'Đổi - Buổi PT Chuyên Sâu', N'06/12/2026', -1500, N'REDEEM'),
    (4, 1, N'Thưởng giới thiệu bạn tập mới', N'07/12/2026', 2500, N'EARN'),
    (5, 1, N'Check-in giờ vàng buổi sáng', N'08/12/2026', 450, N'EARN'),
    (6, 3, N'Gia hạn Gói VIP PT 6 Tháng', N'04/12/2026', 2500, N'EARN'),
    (7, 1, N'Đổi Combo Whey + Bình lắc thể thao', N'08/12/2026', -800, N'REDEEM'),
    (8, 1, N'Check-in Khu Powerlifting Rack', N'09/12/2026', 50, N'EARN'),
    (9, 1, N'Hoàn thành thử thách 20 buổi tháng 12', N'10/12/2026', 1000, N'EARN'),
    (10, 14, N'Gia hạn Platinum 12 Tháng (2x Bonus)', N'06/12/2026', 10000, N'EARN'),
    (11, 19, N'Đăng ký Gói VIP PT 6 Tháng', N'07/12/2026', 2500, N'EARN'),
    (12, 1, N'Thưởng Gói Starter 1 Tháng', N'14/12/2026', 300, N'EARN'),
    (13, 1, N'Đổi gói nước Whey & Khăn VIP', N'14/12/2026', -500, N'REDEEM'),
    (14, 1, N'Đổi ưu đãi - Combo Whey + Bình lắc', N'14/12/2026', -800, N'REDEEM'),
    (15, 1, N'Đổi ưu đãi - Combo Whey + Bình lắc', N'14/12/2026', -800, N'REDEEM'),
    (16, 1, N'Đổi ưu đãi - Voucher gia hạn 200K', N'14/12/2026', -2000, N'REDEEM'),
    (17, 1, N'Đổi ưu đãi - 1 buổi PT 1-1 chuyên sâu', N'14/12/2026', -1500, N'REDEEM'),
    (18, 1, N'Đổi ưu đãi - 1 buổi Muay Thai / Boxing', N'14/12/2026', -1000, N'REDEEM'),
    (19, 1, N'Đổi ưu đãi - Tư vấn Dinh dưỡng & InBody', N'14/12/2026', -500, N'REDEEM'),
    (20, 1, N'Đổi ưu đãi - Combo Whey + Bình lắc', N'14/12/2026', -800, N'REDEEM'),
    (21, 1, N'Đổi ưu đãi - Voucher gia hạn 200K', N'14/12/2026', -2000, N'REDEEM'),
    (22, 1, N'Đổi ưu đãi - Voucher gia hạn 200K', N'14/12/2026', -2000, N'REDEEM'),
    (23, 1, N'Check-in • Khu Tạ & Máy Tầng 1', N'14/12/2026 16:08', 50, N'EARN'),
    (24, 1, N'Check-in • Khu Tạ & Máy Tầng 1', N'14/12/2026 16:33', 50, N'EARN');
END
GO

