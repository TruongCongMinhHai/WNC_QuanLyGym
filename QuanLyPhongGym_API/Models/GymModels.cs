namespace QuanLyPhongGym_API.Models;

public class GoiTap
{
    public int MaGoi { get; set; }
    public string TenGoi { get; set; } = string.Empty;
    public int ThoiHanNgay { get; set; }
    public decimal Gia { get; set; }
    public int SoBuoiPt { get; set; }
    public int DiemThuong { get; set; }
    public string MoTa { get; set; } = string.Empty;
}

public class HuanLuyenVien
{
    public int MaHlv { get; set; }
    public string HoTen { get; set; } = string.Empty;
    public string ChuyenMon { get; set; } = string.Empty;
    public string Sdt { get; set; } = string.Empty;
    public int KinhNghiemNam { get; set; }
    public string TrangThai { get; set; } = "Đang làm việc";
}

public class HoiVien
{
    public int MaHv { get; set; }
    public string HoTen { get; set; } = string.Empty;
    public string Sdt { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string GioiTinh { get; set; } = "Nam";
    public DateTime? NgayHetHan { get; set; }
    public int? MaGoiHienTai { get; set; }
    public string? TenGoi { get; set; }
    public int? MaHlv { get; set; }
    public string? TenHlv { get; set; }
    public int DiemTichLuy { get; set; }
    public string HangThanhVien { get; set; } = "Silver";
    public string MaThe { get; set; } = string.Empty;
    public int ThamNienThang { get; set; } = 1;
    public string TrangThai { get; set; } = "Hoạt động";
    public int SoBuoi30Ngay { get; set; }
    public int SoNgayChuaTap { get; set; }
}

public class HoaDon
{
    public int MaHd { get; set; }
    public int MaHv { get; set; }
    public string? TenHoiVien { get; set; }
    public string LoaiGd { get; set; } = string.Empty;
    public decimal SoTien { get; set; }
    public DateTime NgayTt { get; set; }
    public string ThangNam { get; set; } = string.Empty;
    public string PhuongThuc { get; set; } = "Chuyển khoản";
}

public class CheckInItem
{
    public int MaCheckIn { get; set; }
    public int MaHv { get; set; }
    public string? TenHoiVien { get; set; }
    public string? HangThanhVien { get; set; }
    public DateTime ThoiGian { get; set; }
    public string KhuVuc { get; set; } = string.Empty;
    public string GhiChu { get; set; } = string.Empty;
}

public class LichTapItem
{
    public int MaLich { get; set; }
    public string TieuDe { get; set; } = string.Empty;
    public int MaHlv { get; set; }
    public string? TenHlv { get; set; }
    public int? MaHv { get; set; }
    public string? TenHoiVien { get; set; }
    public string ThoiGian { get; set; } = string.Empty;
    public string PhongTap { get; set; } = string.Empty;
    public string TrangThai { get; set; } = "Sắp diễn ra";
}

public class LichSuDiem
{
    public int MaDiem { get; set; }
    public int MaHv { get; set; }
    public string TieuDe { get; set; } = string.Empty;
    public string NgayGd { get; set; } = string.Empty;
    public int SoDiem { get; set; }
    public string LoaiGd { get; set; } = "EARN";
}

public class MonthlyRevenuePoint
{
    public string ThangNam { get; set; } = string.Empty;
    public string NhanThang { get; set; } = string.Empty;
    public decimal DoanhThu { get; set; }
    public int SoCheckIn { get; set; }
}

public class DashboardOverviewDto
{
    public int TongHoiVien { get; set; }
    public int HoiVienHoatDong { get; set; }
    public int CheckInHomNay { get; set; }
    public decimal DoanhThuThangNay { get; set; }
    public int SapHetHanCount { get; set; }
    public double TiLeTangTruong { get; set; }
    public List<MonthlyRevenuePoint> BieuDoDoanhThu { get; set; } = new();
    public List<CheckInItem> HoatDongGanDay { get; set; } = new();
}

public class DangKyGoiRequest
{
    public int MaHv { get; set; }
    public int MaGoi { get; set; }
    public string PhuongThuc { get; set; } = "Chuyển khoản";
}

public class DoiDiemRequest
{
    public int MaHv { get; set; }
    public int SoDiem { get; set; }
    public string TieuDe { get; set; } = "Đổi quà / Buổi tập PT";
}

public class LoginRequest
{
    public string TenDangNhap { get; set; } = string.Empty;
    public string MatKhau { get; set; } = string.Empty;
}

public class RegisterRequest
{
    public string HoTen { get; set; } = string.Empty;
    public string Sdt { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string GioiTinh { get; set; } = "Nam";
    public string TenDangNhap { get; set; } = string.Empty;
    public string MatKhau { get; set; } = string.Empty;
}

public class AuthUserDto
{
    public int MaTk { get; set; }
    public string TenDangNhap { get; set; } = string.Empty;
    public string HoTen { get; set; } = string.Empty;
    public string VaiTro { get; set; } = "Member";
    public int? MaHv { get; set; }
    public int? MaHlv { get; set; }
}

public class UpdateLichTapStatusRequest
{
    public string TrangThai { get; set; } = string.Empty;
}
