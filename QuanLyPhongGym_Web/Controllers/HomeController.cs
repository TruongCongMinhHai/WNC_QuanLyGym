using System.Diagnostics;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QuanLyPhongGym_Web.Models;
using QuanLyPhongGym_Web.Services;

namespace QuanLyPhongGym_Web.Controllers;

[Authorize]
public class HomeController : Controller
{
    private static readonly HashSet<string> AllowedReturnActions = new(StringComparer.OrdinalIgnoreCase)
    {
        nameof(Index), nameof(Members), nameof(Activity), nameof(Packages),
        nameof(Trainers), nameof(Invoices), nameof(Analytics), nameof(Program)
    };

    private readonly GymApiClient _api;
    private readonly string _apiBaseUrl;

    public HomeController(GymApiClient api, IConfiguration configuration)
    {
        _api = api;
        _apiBaseUrl = configuration["ApiBaseUrl"] ?? "http://localhost:5023";
    }

    private static int CountExpiringSoon(List<HoiVienVm> members)
        => members.Count(h => h.NgayHetHan.HasValue && (h.NgayHetHan.Value.Date - DateTime.Today).TotalDays is >= 0 and <= 10);

    private static string SanitizeReturnAction(string? returnAction, string fallback)
        => !string.IsNullOrWhiteSpace(returnAction) && AllowedReturnActions.Contains(returnAction)
            ? returnAction
            : fallback;

    private string CurrentRole => User.FindFirstValue(ClaimTypes.Role) ?? "Member";
    private bool IsAdmin => string.Equals(CurrentRole, "Admin", StringComparison.OrdinalIgnoreCase);
    private bool IsTrainer => string.Equals(CurrentRole, "Trainer", StringComparison.OrdinalIgnoreCase);
    private bool IsMember => string.Equals(CurrentRole, "Member", StringComparison.OrdinalIgnoreCase);

    private int? CurrentMaHv => int.TryParse(User.FindFirstValue("MaHv"), out var id) ? id : null;
    private int? CurrentMaHlv => int.TryParse(User.FindFirstValue("MaHlv"), out var id) ? id : null;

    // 1. TỔNG QUAN (Overview)
    public async Task<IActionResult> Index()
    {
        var vm = new OverviewPageVm { ActiveTab = "Overview", PageTitle = "Tổng quan Phòng Gym", IsDarkTheme = false };
        try
        {
            if (IsMember)
            {
                var tGoi = _api.GetGoiTapsAsync();
                var tHv = _api.GetHoiViensAsync();
                var tLt = _api.GetLichTapAsync();
                await Task.WhenAll(tGoi, tHv, tLt);

                vm.GoiTaps = tGoi.Result;
                var me = CurrentMaHv.HasValue ? tHv.Result.FirstOrDefault(h => h.MaHv == CurrentMaHv.Value) : null;
                vm.HoiViens = me != null ? new List<HoiVienVm> { me } : new List<HoiVienVm>();
                vm.LichTaps = CurrentMaHv.HasValue
                    ? tLt.Result.Where(l => l.MaHv == CurrentMaHv.Value || !l.MaHv.HasValue).ToList()
                    : new List<LichTapVm>();
                vm.AlertBadgeCount = me?.NgayHetHan is DateTime exp && (exp.Date - DateTime.Today).TotalDays <= 10 ? 1 : 0;
                return View(vm);
            }

            if (IsTrainer)
            {
                var tHv = _api.GetHoiViensAsync();
                var tLt = _api.GetLichTapAsync();
                var tGoi = _api.GetGoiTapsAsync();
                await Task.WhenAll(tHv, tLt, tGoi);

                vm.HoiViens = CurrentMaHlv.HasValue
                    ? tHv.Result.Where(h => h.MaHlv == CurrentMaHlv.Value).ToList()
                    : new List<HoiVienVm>();
                vm.LichTaps = CurrentMaHlv.HasValue
                    ? tLt.Result.Where(l => l.MaHlv == CurrentMaHlv.Value).ToList()
                    : new List<LichTapVm>();
                vm.GoiTaps = tGoi.Result;
                vm.AlertBadgeCount = vm.LichTaps.Count(l => l.TrangThai == "Đang diễn ra" || l.TrangThai == "Sắp diễn ra");
                return View(vm);
            }

            var tOverview = _api.GetOverviewAsync();
            var tMl = _api.GetMlPredictionsAsync();
            var tAdminGoi = _api.GetGoiTapsAsync();
            await Task.WhenAll(tOverview, tMl, tAdminGoi);

            vm.Overview = tOverview.Result;
            vm.MlSummary = tMl.Result;
            vm.GoiTaps = tAdminGoi.Result;
            vm.AlertBadgeCount = Math.Max(vm.Overview.SapHetHanCount, vm.MlSummary.HighRiskCount);
        }
        catch (Exception ex)
        {
            vm.ErrorMessage = $"Không kết nối được tới API Phòng Gym ({_apiBaseUrl}): {ex.Message}";
        }
        return View(vm);
    }

    // 2. HỘI VIÊN (Admin: tất cả | Trainer: học viên phụ trách)
    [Authorize(Roles = "Admin,Trainer")]
    [HttpGet]
    public async Task<IActionResult> Members(int? memberId)
        => View("Members", await LoadMembersVmAsync(memberId));

    [Authorize(Roles = "Admin,Trainer")]
    [HttpGet]
    public async Task<IActionResult> Manage(int? memberId)
        => View("Members", await LoadMembersVmAsync(memberId));

    private async Task<ManagePageVm> LoadMembersVmAsync(int? memberId)
    {
        var vm = new ManagePageVm { ActiveTab = "Members", PageTitle = IsTrainer ? "Học viên phụ trách" : "Quản lý Hội viên & Thẻ", IsDarkTheme = false };
        try
        {
            var tHv = _api.GetHoiViensAsync();
            var tGoi = _api.GetGoiTapsAsync();
            var tHlv = _api.GetHlvsAsync();
            await Task.WhenAll(tHv, tGoi, tHlv);

            vm.HoiViens = IsTrainer && CurrentMaHlv.HasValue
                ? tHv.Result.Where(h => h.MaHlv == CurrentMaHlv.Value).ToList()
                : tHv.Result;
            vm.GoiTaps = tGoi.Result;
            vm.Hlvs = tHlv.Result;
            vm.AlertBadgeCount = CountExpiringSoon(vm.HoiViens);
            vm.SelectedMember = memberId.HasValue
                ? vm.HoiViens.FirstOrDefault(h => h.MaHv == memberId.Value) ?? vm.HoiViens.FirstOrDefault()
                : vm.HoiViens.FirstOrDefault();
        }
        catch (Exception ex)
        {
            vm.ErrorMessage = $"Không tải được dữ liệu {vm.PageTitle}: {ex.Message}";
        }
        return vm;
    }

    // 3. CHECK-IN & CHATBOX AI (Activity)
    [HttpGet]
    public async Task<IActionResult> Activity()
    {
        var vm = new ActivityPageVm { ActiveTab = "Activity", PageTitle = "Check-in & Trợ lý ChatBoxAI", IsDarkTheme = false };
        try
        {
            var tCi = _api.GetCheckInsAsync(40);
            var tLt = _api.GetLichTapAsync();
            var tHv = _api.GetHoiViensAsync();
            await Task.WhenAll(tCi, tLt, tHv);

            if (IsMember && CurrentMaHv.HasValue)
            {
                vm.CheckIns = tCi.Result.Where(c => c.MaHv == CurrentMaHv.Value).ToList();
                vm.LichTap = tLt.Result.Where(l => l.MaHv == CurrentMaHv.Value || !l.MaHv.HasValue).ToList();
                vm.HoiViens = tHv.Result.Where(h => h.MaHv == CurrentMaHv.Value).ToList();
            }
            else if (IsTrainer && CurrentMaHlv.HasValue)
            {
                var traineeIds = tHv.Result.Where(h => h.MaHlv == CurrentMaHlv.Value).Select(h => h.MaHv).ToHashSet();
                vm.CheckIns = tCi.Result.Where(c => traineeIds.Contains(c.MaHv)).ToList();
                vm.LichTap = tLt.Result.Where(l => l.MaHlv == CurrentMaHlv.Value).ToList();
                vm.HoiViens = tHv.Result.Where(h => h.MaHlv == CurrentMaHlv.Value).ToList();
            }
            else
            {
                vm.CheckIns = tCi.Result;
                vm.LichTap = tLt.Result;
                vm.HoiViens = tHv.Result;
            }
            vm.AlertBadgeCount = CountExpiringSoon(vm.HoiViens);
        }
        catch (Exception ex)
        {
            vm.ErrorMessage = $"Không tải được dữ liệu hoạt động: {ex.Message}";
        }
        return View(vm);
    }

    // 4. GÓI TẬP & DỊCH VỤ (Packages — Admin & Member)
    [Authorize(Roles = "Admin,Member")]
    [HttpGet]
    public async Task<IActionResult> Packages()
    {
        var vm = new ManagePageVm { ActiveTab = "Packages", PageTitle = "Gói tập & Dịch vụ CLB", IsDarkTheme = false };
        try
        {
            var tGoi = _api.GetGoiTapsAsync();
            var tHv = _api.GetHoiViensAsync();
            await Task.WhenAll(tGoi, tHv);

            vm.GoiTaps = tGoi.Result;
            vm.HoiViens = IsMember && CurrentMaHv.HasValue
                ? tHv.Result.Where(h => h.MaHv == CurrentMaHv.Value).ToList()
                : tHv.Result;
            vm.AlertBadgeCount = CountExpiringSoon(vm.HoiViens);
        }
        catch (Exception ex)
        {
            vm.ErrorMessage = $"Không tải được dữ liệu {vm.PageTitle}: {ex.Message}";
        }
        return View("Packages", vm);
    }

    // 5. HLV & LỊCH TẬP (Trainers & Schedule)
    [HttpGet]
    public async Task<IActionResult> Trainers()
    {
        var vm = new ManagePageVm { ActiveTab = "Trainers", PageTitle = "Huấn luyện viên & Lịch tập", IsDarkTheme = false };
        try
        {
            var tHlv = _api.GetHlvsAsync();
            var tLt = _api.GetLichTapAsync();
            var tHv = _api.GetHoiViensAsync();
            await Task.WhenAll(tHlv, tLt, tHv);

            vm.Hlvs = tHlv.Result;
            if (IsTrainer && CurrentMaHlv.HasValue)
            {
                vm.LichTaps = tLt.Result.Where(l => l.MaHlv == CurrentMaHlv.Value).ToList();
                vm.HoiViens = tHv.Result.Where(h => h.MaHlv == CurrentMaHlv.Value).ToList();
            }
            else if (IsMember && CurrentMaHv.HasValue)
            {
                vm.LichTaps = tLt.Result.Where(l => l.MaHv == CurrentMaHv.Value || !l.MaHv.HasValue).ToList();
                vm.HoiViens = tHv.Result.Where(h => h.MaHv == CurrentMaHv.Value).ToList();
            }
            else
            {
                vm.LichTaps = tLt.Result;
                vm.HoiViens = tHv.Result;
            }
            vm.AlertBadgeCount = CountExpiringSoon(vm.HoiViens);
        }
        catch (Exception ex)
        {
            vm.ErrorMessage = $"Không tải được dữ liệu {vm.PageTitle}: {ex.Message}";
        }
        return View("Trainers", vm);
    }

    // 6. HÓA ĐƠN & DOANH THU (Admin: tất cả | Member: hóa đơn của tôi)
    [Authorize(Roles = "Admin,Member")]
    [HttpGet]
    public async Task<IActionResult> Invoices()
    {
        var vm = new ManagePageVm { ActiveTab = "Invoices", PageTitle = IsMember ? "Hóa đơn của tôi" : "Hóa đơn & Tài chính", IsDarkTheme = false };
        try
        {
            var tHd = _api.GetHoaDonAsync();
            var tHv = _api.GetHoiViensAsync();
            await Task.WhenAll(tHd, tHv);

            if (IsMember && CurrentMaHv.HasValue)
            {
                vm.HoaDons = tHd.Result.Where(h => h.MaHv == CurrentMaHv.Value).ToList();
                vm.HoiViens = tHv.Result.Where(h => h.MaHv == CurrentMaHv.Value).ToList();
            }
            else
            {
                vm.HoaDons = tHd.Result;
                vm.HoiViens = tHv.Result;
            }
            vm.AlertBadgeCount = CountExpiringSoon(vm.HoiViens);
        }
        catch (Exception ex)
        {
            vm.ErrorMessage = $"Không tải được dữ liệu {vm.PageTitle}: {ex.Message}";
        }
        return View("Invoices", vm);
    }

    // 7. PHÂN TÍCH ML.NET (Chỉ Admin)
    [Authorize(Roles = "Admin")]
    [HttpGet]
    public async Task<IActionResult> Analytics()
    {
        var vm = new ManagePageVm { ActiveTab = "Analytics", PageTitle = "Phân tích ML.NET & Dự báo", IsDarkTheme = false };
        try
        {
            var tMl = _api.GetMlPredictionsAsync();
            var tHv = _api.GetHoiViensAsync();
            await Task.WhenAll(tMl, tHv);

            vm.MlSummary = tMl.Result;
            vm.HoiViens = tHv.Result;
            vm.AlertBadgeCount = Math.Max(CountExpiringSoon(vm.HoiViens), vm.MlSummary.HighRiskCount);
        }
        catch (Exception ex)
        {
            vm.ErrorMessage = $"Không tải được dữ liệu {vm.PageTitle}: {ex.Message}";
        }
        return View("Analytics", vm);
    }

    // 8. ƯU ĐÃI & ĐỔI ĐIỂM (Admin & Member)
    [Authorize(Roles = "Admin,Member")]
    [HttpGet]
    public async Task<IActionResult> Program(int hvId = 1)
    {
        var vm = new ProgramPageVm { ActiveTab = "Program", PageTitle = "Rewards Program & Đổi điểm", IsDarkTheme = false };
        try
        {
            var allMembers = await _api.GetHoiViensAsync();
            if (IsMember && CurrentMaHv.HasValue)
            {
                hvId = CurrentMaHv.Value;
                vm.HoiViens = allMembers.Where(h => h.MaHv == hvId).ToList();
            }
            else
            {
                vm.HoiViens = allMembers;
            }

            vm.AlertBadgeCount = CountExpiringSoon(vm.HoiViens);
            vm.ActiveMember = vm.HoiViens.FirstOrDefault(h => h.MaHv == hvId)
                              ?? vm.HoiViens.FirstOrDefault()
                              ?? new HoiVienVm();
            if (vm.ActiveMember.MaHv > 0)
            {
                vm.PointHistory = await _api.GetPointHistoryAsync(vm.ActiveMember.MaHv);
            }
        }
        catch (Exception ex)
        {
            vm.ErrorMessage = $"Không tải được Rewards Program: {ex.Message}";
        }
        return View(vm);
    }

    // ==================== FORM & AJAX ACTIONS PROXYING API ====================

    [Authorize(Roles = "Admin")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveMember(HoiVienVm model)
    {
        try
        {
            var (ok, msg) = model.MaHv > 0
                ? await _api.UpdateHoiVienAsync(model)
                : await _api.CreateHoiVienAsync(model);
            TempData["ToastOk"] = ok;
            TempData["ToastMsg"] = msg;
        }
        catch (Exception ex)
        {
            TempData["ToastOk"] = false;
            TempData["ToastMsg"] = $"Lỗi kết nối API khi lưu hội viên: {ex.Message}";
        }
        return RedirectToAction(nameof(Members));
    }

    [Authorize(Roles = "Admin")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteMember(int id)
    {
        try
        {
            var ok = await _api.DeleteHoiVienAsync(id);
            TempData["ToastOk"] = ok;
            TempData["ToastMsg"] = ok ? "Đã xóa hội viên khỏi hệ thống!" : "Không thể xóa hội viên.";
        }
        catch (Exception ex)
        {
            TempData["ToastOk"] = false;
            TempData["ToastMsg"] = $"Lỗi kết nối API khi xóa hội viên: {ex.Message}";
        }
        return RedirectToAction(nameof(Members));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CheckInMember(int maHv, string khuVuc = "Khu Tạ & Máy Tầng 1", string returnAction = "Members")
    {
        if (IsMember && CurrentMaHv.HasValue)
            maHv = CurrentMaHv.Value;

        var safeAction = SanitizeReturnAction(returnAction, IsMember ? nameof(Activity) : nameof(Members));
        try
        {
            var (ok, msg) = await _api.CheckInAsync(maHv, khuVuc);
            TempData["ToastOk"] = ok;
            TempData["ToastMsg"] = msg;
        }
        catch (Exception ex)
        {
            TempData["ToastOk"] = false;
            TempData["ToastMsg"] = $"Lỗi kết nối API khi check-in: {ex.Message}";
        }
        return RedirectToAction(safeAction);
    }

    [Authorize(Roles = "Admin,Member")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RenewPackage(int maHv, int maGoi, string phuongThuc = "Chuyển khoản", string returnAction = "Members")
    {
        if (IsMember && CurrentMaHv.HasValue)
            maHv = CurrentMaHv.Value;

        var safeAction = SanitizeReturnAction(returnAction, IsMember ? nameof(Packages) : nameof(Members));
        try
        {
            var ok = await _api.DangKyGiaHanAsync(maHv, maGoi, phuongThuc);
            TempData["ToastOk"] = ok;
            TempData["ToastMsg"] = ok ? "Gia hạn gói tập & xuất hóa đơn thành công!" : "Gia hạn thất bại.";
        }
        catch (Exception ex)
        {
            TempData["ToastOk"] = false;
            TempData["ToastMsg"] = $"Lỗi kết nối API khi gia hạn gói: {ex.Message}";
        }
        return safeAction.Equals(nameof(Members), StringComparison.OrdinalIgnoreCase) && !IsMember
            ? RedirectToAction(nameof(Members), new { memberId = maHv })
            : RedirectToAction(safeAction);
    }

    [Authorize(Roles = "Admin")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SavePackage(GoiTapVm model)
    {
        try
        {
            var (ok, msg) = await _api.SaveGoiTapAsync(model);
            TempData["ToastOk"] = ok;
            TempData["ToastMsg"] = msg;
        }
        catch (Exception ex)
        {
            TempData["ToastOk"] = false;
            TempData["ToastMsg"] = $"Lỗi kết nối API khi lưu gói tập: {ex.Message}";
        }
        return RedirectToAction(nameof(Packages));
    }

    [Authorize(Roles = "Admin")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeletePackage(int id)
    {
        try
        {
            var (ok, msg) = await _api.DeleteGoiTapAsync(id);
            TempData["ToastOk"] = ok;
            TempData["ToastMsg"] = msg;
        }
        catch (Exception ex)
        {
            TempData["ToastOk"] = false;
            TempData["ToastMsg"] = $"Lỗi kết nối API khi xóa gói tập: {ex.Message}";
        }
        return RedirectToAction(nameof(Packages));
    }

    [Authorize(Roles = "Admin")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveTrainer(HuanLuyenVienVm model)
    {
        try
        {
            var (ok, msg) = await _api.SaveHlvAsync(model);
            TempData["ToastOk"] = ok;
            TempData["ToastMsg"] = msg;
        }
        catch (Exception ex)
        {
            TempData["ToastOk"] = false;
            TempData["ToastMsg"] = $"Lỗi kết nối API khi lưu HLV: {ex.Message}";
        }
        return RedirectToAction(nameof(Trainers));
    }

    [Authorize(Roles = "Admin")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteTrainer(int id)
    {
        try
        {
            var (ok, msg) = await _api.DeleteHlvAsync(id);
            TempData["ToastOk"] = ok;
            TempData["ToastMsg"] = msg;
        }
        catch (Exception ex)
        {
            TempData["ToastOk"] = false;
            TempData["ToastMsg"] = $"Lỗi kết nối API khi xóa HLV: {ex.Message}";
        }
        return RedirectToAction(nameof(Trainers));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateSchedule(LichTapVm model)
    {
        if (IsTrainer && CurrentMaHlv.HasValue)
            model.MaHlv = CurrentMaHlv.Value;
        if (IsMember && CurrentMaHv.HasValue)
        {
            model.MaHv = CurrentMaHv.Value;
            model.TrangThai = "Đã đặt lịch";
        }

        try
        {
            var (ok, msg) = await _api.CreateLichTapAsync(model);
            TempData["ToastOk"] = ok;
            TempData["ToastMsg"] = msg;
        }
        catch (Exception ex)
        {
            TempData["ToastOk"] = false;
            TempData["ToastMsg"] = $"Lỗi kết nối API khi tạo lịch tập: {ex.Message}";
        }
        return RedirectToAction(nameof(Trainers));
    }

    [Authorize(Roles = "Admin,Trainer")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateScheduleStatus(int maLich, string trangThai)
    {
        try
        {
            if (IsTrainer && CurrentMaHlv.HasValue)
            {
                var schedules = await _api.GetLichTapAsync();
                if (!schedules.Any(s => s.MaLich == maLich && s.MaHlv == CurrentMaHlv.Value))
                {
                    TempData["ToastOk"] = false;
                    TempData["ToastMsg"] = "Bạn chỉ có thể cập nhật trạng thái các buổi tập do mình phụ trách.";
                    return RedirectToAction(nameof(Trainers));
                }
            }

            var (ok, msg) = await _api.UpdateLichTapStatusAsync(maLich, trangThai);
            TempData["ToastOk"] = ok;
            TempData["ToastMsg"] = msg;
        }
        catch (Exception ex)
        {
            TempData["ToastOk"] = false;
            TempData["ToastMsg"] = $"Lỗi kết nối API khi cập nhật lịch tập: {ex.Message}";
        }
        return RedirectToAction(nameof(Trainers));
    }

    [Authorize(Roles = "Admin,Trainer")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteSchedule(int id)
    {
        try
        {
            if (IsTrainer && CurrentMaHlv.HasValue)
            {
                var schedules = await _api.GetLichTapAsync();
                if (!schedules.Any(s => s.MaLich == id && s.MaHlv == CurrentMaHlv.Value))
                {
                    TempData["ToastOk"] = false;
                    TempData["ToastMsg"] = "Bạn chỉ có thể hủy các buổi tập do mình phụ trách.";
                    return RedirectToAction(nameof(Trainers));
                }
            }

            var (ok, msg) = await _api.DeleteLichTapAsync(id);
            TempData["ToastOk"] = ok;
            TempData["ToastMsg"] = msg;
        }
        catch (Exception ex)
        {
            TempData["ToastOk"] = false;
            TempData["ToastMsg"] = $"Lỗi kết nối API khi hủy lịch tập: {ex.Message}";
        }
        return RedirectToAction(nameof(Trainers));
    }

    [Authorize(Roles = "Admin")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateInvoice(HoaDonVm model)
    {
        try
        {
            var (ok, msg) = await _api.CreateHoaDonAsync(model);
            TempData["ToastOk"] = ok;
            TempData["ToastMsg"] = msg;
        }
        catch (Exception ex)
        {
            TempData["ToastOk"] = false;
            TempData["ToastMsg"] = $"Lỗi kết nối API khi lập hóa đơn: {ex.Message}";
        }
        return RedirectToAction(nameof(Invoices));
    }

    [Authorize(Roles = "Admin,Member")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RedeemPoints(int maHv, int soDiem, string tieuDe)
    {
        if (IsMember && CurrentMaHv.HasValue)
            maHv = CurrentMaHv.Value;

        try
        {
            var (ok, msg) = await _api.DoiDiemAsync(maHv, soDiem, tieuDe);
            TempData["ToastOk"] = ok;
            TempData["ToastMsg"] = msg;
        }
        catch (Exception ex)
        {
            TempData["ToastOk"] = false;
            TempData["ToastMsg"] = $"Lỗi kết nối API khi đổi điểm: {ex.Message}";
        }
        return RedirectToAction(nameof(Program), new { hvId = maHv });
    }

    [Authorize(Roles = "Admin")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RetrainMl(string returnAction = "Analytics")
    {
        var safeAction = SanitizeReturnAction(returnAction, nameof(Analytics));
        try
        {
            await _api.RetrainMlAsync();
            TempData["ToastOk"] = true;
            TempData["ToastMsg"] = "Đã huấn luyện lại mô hình ML.NET trên dữ liệu SQL Server mới nhất!";
        }
        catch (Exception ex)
        {
            TempData["ToastOk"] = false;
            TempData["ToastMsg"] = $"Không thể huấn luyện lại ML.NET: {ex.Message}";
        }
        return RedirectToAction(safeAction);
    }

    [HttpPost]
    public async Task<IActionResult> AskAi([FromBody] ChatAskRequestVm req)
    {
        try
        {
            req.UserRole = CurrentRole;
            req.UserName = User.Identity?.Name;
            req.MaHv = CurrentMaHv;
            req.MaHlv = CurrentMaHlv;
            var res = await _api.AskAiAsync(req);
            return Json(res);
        }
        catch (Exception ex)
        {
            return Json(new ChatAskResponseVm
            {
                Reply = $"Lỗi kết nối AI API: {ex.Message}",
                EngineUsed = "Error"
            });
        }
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
        => View(new ErrorViewModel { RequestId = System.Diagnostics.Activity.Current?.Id ?? HttpContext.TraceIdentifier });
}
