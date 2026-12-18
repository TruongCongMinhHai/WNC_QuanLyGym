namespace QuanLyPhongGym_Web.Models;

public class GoiTapVm
{
    public int MaGoi { get; set; }
    public string TenGoi { get; set; } = "";
    public int ThoiHanNgay { get; set; }
    public decimal Gia { get; set; }
    public int SoBuoiPt { get; set; }
    public int DiemThuong { get; set; }
    public string MoTa { get; set; } = "";
}

public class HuanLuyenVienVm
{
    public int MaHlv { get; set; }
    public string HoTen { get; set; } = "";
    public string ChuyenMon { get; set; } = "";
    public string Sdt { get; set; } = "";
    public int KinhNghiemNam { get; set; }
    public string TrangThai { get; set; } = "";
}

public class HoiVienVm
{
    public int MaHv { get; set; }
    public string HoTen { get; set; } = "";
    public string Sdt { get; set; } = "";
    public string Email { get; set; } = "";
    public string GioiTinh { get; set; } = "Nam";
    public DateTime? NgayHetHan { get; set; }
    public int? MaGoiHienTai { get; set; }
    public string? TenGoi { get; set; }
    public int? MaHlv { get; set; }
    public string? TenHlv { get; set; }
    public int DiemTichLuy { get; set; }
    public string HangThanhVien { get; set; } = "Silver";
    public string MaThe { get; set; } = "";
    public int ThamNienThang { get; set; }
    public string TrangThai { get; set; } = "";
    public int SoBuoi30Ngay { get; set; }
    public int SoNgayChuaTap { get; set; }
}

public class CheckInVm
{
    public int MaCheckIn { get; set; }
    public int MaHv { get; set; }
    public string? TenHoiVien { get; set; }
    public string? HangThanhVien { get; set; }
    public DateTime ThoiGian { get; set; }
    public string KhuVuc { get; set; } = "";
    public string GhiChu { get; set; } = "";
}

public class LichTapVm
{
    public int MaLich { get; set; }
    public string TieuDe { get; set; } = "";
    public int MaHlv { get; set; }
    public string? TenHlv { get; set; }
    public int? MaHv { get; set; }
    public string? TenHoiVien { get; set; }
    public string ThoiGian { get; set; } = "";
    public string PhongTap { get; set; } = "";
    public string TrangThai { get; set; } = "";
}

public class HoaDonVm
{
    public int MaHd { get; set; }
    public int MaHv { get; set; }
    public string? TenHoiVien { get; set; }
    public string LoaiGd { get; set; } = "";
    public decimal SoTien { get; set; }
    public DateTime NgayTt { get; set; }
    public string ThangNam { get; set; } = "";
    public string PhuongThuc { get; set; } = "";
}

public class LichSuDiemVm
{
    public int MaDiem { get; set; }
    public int MaHv { get; set; }
    public string TieuDe { get; set; } = "";
    public string NgayGd { get; set; } = "";
    public int SoDiem { get; set; }
    public string LoaiGd { get; set; } = "";
}

public class MonthlyRevenueVm
{
    public string ThangNam { get; set; } = "";
    public string NhanThang { get; set; } = "";
    public decimal DoanhThu { get; set; }
    public int SoCheckIn { get; set; }
}

public class DashboardOverviewVm
{
    public int TongHoiVien { get; set; }
    public int HoiVienHoatDong { get; set; }
    public int CheckInHomNay { get; set; }
    public decimal DoanhThuThangNay { get; set; }
    public int SapHetHanCount { get; set; }
    public double TiLeTangTruong { get; set; }
    public List<MonthlyRevenueVm> BieuDoDoanhThu { get; set; } = new();
    public List<CheckInVm> HoatDongGanDay { get; set; } = new();
}

public class MemberChurnVm
{
    public int MaHv { get; set; }
    public string HoTen { get; set; } = "";
    public string TenGoi { get; set; } = "";
    public int SoBuoi30Ngay { get; set; }
    public int SoNgayChuaTap { get; set; }
    public int NgayConLai { get; set; }
    public double ChurnProbabilityPercent { get; set; }
    public string RiskLevel { get; set; } = "";
    public string Recommendation { get; set; } = "";
}

public class MlSummaryVm
{
    public string ModelInfo { get; set; } = "";
    public DateTime TrainedAt { get; set; }
    public int HighRiskCount { get; set; }
    public decimal PredictedNextMonthRevenue { get; set; }
    public double ForecastGrowthPercent { get; set; }
    public List<MemberChurnVm> MemberPredictions { get; set; } = new();
}

public class ChatHistoryItemVm
{
    public string Role { get; set; } = "user";
    public string Text { get; set; } = "";
}

public class ChatAskRequestVm
{
    public string Message { get; set; } = "";
    public string? GeminiApiKey { get; set; }
    public string UserRole { get; set; } = "Admin";
    public string? UserName { get; set; }
    public int? MaHv { get; set; }
    public int? MaHlv { get; set; }
    public List<ChatHistoryItemVm> History { get; set; } = new();
}

public class ChatAskResponseVm
{
    public string Reply { get; set; } = "";
    public string EngineUsed { get; set; } = "";
    public string DetectedIntent { get; set; } = "";
    public DateTime Timestamp { get; set; }
}

public class GymPageModel
{
    public string ActiveTab { get; set; } = "Overview";
    public string PageTitle { get; set; } = "Tổng quan Câu lạc bộ";
    public bool IsDarkTheme { get; set; }
    public int AlertBadgeCount { get; set; } = 4;
    public string? ErrorMessage { get; set; }
}

public class OverviewPageVm : GymPageModel
{
    public DashboardOverviewVm Overview { get; set; } = new();
    public MlSummaryVm MlSummary { get; set; } = new();
    public List<GoiTapVm> GoiTaps { get; set; } = new();
    public List<HuanLuyenVienVm> Hlvs { get; set; } = new();
    public List<LichTapVm> LichTaps { get; set; } = new();
    public List<HoiVienVm> HoiViens { get; set; } = new();
}

public class ActivityPageVm : GymPageModel
{
    public List<CheckInVm> CheckIns { get; set; } = new();
    public List<LichTapVm> LichTap { get; set; } = new();
    public List<HoiVienVm> HoiViens { get; set; } = new();
}

public class ManagePageVm : GymPageModel
{
    public List<HoiVienVm> HoiViens { get; set; } = new();
    public List<GoiTapVm> GoiTaps { get; set; } = new();
    public List<HuanLuyenVienVm> Hlvs { get; set; } = new();
    public List<HoaDonVm> HoaDons { get; set; } = new();
    public List<LichTapVm> LichTaps { get; set; } = new();
    public MlSummaryVm MlSummary { get; set; } = new();
    public HoiVienVm? SelectedMember { get; set; }
}

public class ProgramPageVm : GymPageModel
{
    public List<HoiVienVm> HoiViens { get; set; } = new();
    public HoiVienVm ActiveMember { get; set; } = new();
    public List<LichSuDiemVm> PointHistory { get; set; } = new();
}

public class LoginVm
{
    public string TenDangNhap { get; set; } = "";
    public string MatKhau { get; set; } = "";
    public string? ReturnUrl { get; set; }
    public string? ErrorMessage { get; set; }
}

public class RegisterVm
{
    public string HoTen { get; set; } = "";
    public string Sdt { get; set; } = "";
    public string Email { get; set; } = "";
    public string GioiTinh { get; set; } = "Nam";
    public string TenDangNhap { get; set; } = "";
    public string MatKhau { get; set; } = "";
    public string? ErrorMessage { get; set; }
}

public class AuthUserVm
{
    public int MaTk { get; set; }
    public string TenDangNhap { get; set; } = "";
    public string HoTen { get; set; } = "";
    public string VaiTro { get; set; } = "Member";
    public int? MaHv { get; set; }
    public int? MaHlv { get; set; }
}
