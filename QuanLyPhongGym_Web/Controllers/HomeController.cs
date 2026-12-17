using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using QuanLyPhongGym_Web.Models;
using QuanLyPhongGym_Web.Services;

namespace QuanLyPhongGym_Web.Controllers;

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

    // 1. TỔNG QUAN (Overview)
    public async Task<IActionResult> Index()
    {
        var vm = new OverviewPageVm { ActiveTab = "Overview", PageTitle = "Tổng quan Phòng Gym", IsDarkTheme = false };
        try
        {
            var tOverview = _api.GetOverviewAsync();
            var tMl = _api.GetMlPredictionsAsync();
            var tGoi = _api.GetGoiTapsAsync();
            await Task.WhenAll(tOverview, tMl, tGoi);

            vm.Overview = tOverview.Result;
            vm.MlSummary = tMl.Result;
            vm.GoiTaps = tGoi.Result;
            vm.AlertBadgeCount = Math.Max(vm.Overview.SapHetHanCount, vm.MlSummary.HighRiskCount);
        }
        catch (Exception ex)
        {
            vm.ErrorMessage = $"Không kết nối được tới API Phòng Gym ({_apiBaseUrl}): {ex.Message}";
        }
        return View(vm);
    }

    // 2. HỘI VIÊN (Members - đồng thời hỗ trợ route /Home/Manage)
    [HttpGet]
    public async Task<IActionResult> Members(int? memberId)
        => View("Members", await LoadMembersVmAsync(memberId));

    [HttpGet]
    public async Task<IActionResult> Manage(int? memberId)
        => View("Members", await LoadMembersVmAsync(memberId));

    private async Task<ManagePageVm> LoadMembersVmAsync(int? memberId)
    {
        var vm = new ManagePageVm { ActiveTab = "Members", PageTitle = "Quản lý Hội viên & Thẻ", IsDarkTheme = false };
        try
        {
            var tHv = _api.GetHoiViensAsync();
            var tGoi = _api.GetGoiTapsAsync();
            var tHlv = _api.GetHlvsAsync();
            await Task.WhenAll(tHv, tGoi, tHlv);

            vm.HoiViens = tHv.Result;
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

            vm.CheckIns = tCi.Result;
            vm.LichTap = tLt.Result;
            vm.HoiViens = tHv.Result;
            vm.AlertBadgeCount = CountExpiringSoon(vm.HoiViens);
        }
        catch (Exception ex)
        {
            vm.ErrorMessage = $"Không tải được dữ liệu hoạt động: {ex.Message}";
        }
        return View(vm);
    }

    // 4. GÓI TẬP & DỊCH VỤ (Packages)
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
            vm.HoiViens = tHv.Result;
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
            vm.LichTaps = tLt.Result;
            vm.HoiViens = tHv.Result;
            vm.AlertBadgeCount = CountExpiringSoon(vm.HoiViens);
        }
        catch (Exception ex)
        {
            vm.ErrorMessage = $"Không tải được dữ liệu {vm.PageTitle}: {ex.Message}";
        }
        return View("Trainers", vm);
    }

    // 6. HÓA ĐƠN & DOANH THU (Invoices)
    [HttpGet]
    public async Task<IActionResult> Invoices()
    {
        var vm = new ManagePageVm { ActiveTab = "Invoices", PageTitle = "Hóa đơn & Tài chính", IsDarkTheme = false };
        try
        {
            var tHd = _api.GetHoaDonAsync();
            var tHv = _api.GetHoiViensAsync();
            await Task.WhenAll(tHd, tHv);

            vm.HoaDons = tHd.Result;
            vm.HoiViens = tHv.Result;
            vm.AlertBadgeCount = CountExpiringSoon(vm.HoiViens);
        }
        catch (Exception ex)
        {
            vm.ErrorMessage = $"Không tải được dữ liệu {vm.PageTitle}: {ex.Message}";
        }
        return View("Invoices", vm);
    }

    // 7. PHÂN TÍCH ML.NET (ML Analytics)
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

    // 8. ƯU ĐÃI & ĐỔI ĐIỂM (Rewards Program - Dark Luxury)
    [HttpGet]
    public async Task<IActionResult> Program(int hvId = 1)
    {
        var vm = new ProgramPageVm { ActiveTab = "Program", PageTitle = "Rewards Program & Đổi điểm", IsDarkTheme = true };
        try
        {
            vm.HoiViens = await _api.GetHoiViensAsync();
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
        var safeAction = SanitizeReturnAction(returnAction, nameof(Members));
        try
        {
            var ok = await _api.CheckInAsync(maHv, khuVuc);
            TempData["ToastOk"] = ok;
            TempData["ToastMsg"] = ok ? "Check-in thành công (+50 điểm Loyalty)!" : "Check-in thất bại.";
        }
        catch (Exception ex)
        {
            TempData["ToastOk"] = false;
            TempData["ToastMsg"] = $"Lỗi kết nối API khi check-in: {ex.Message}";
        }
        return RedirectToAction(safeAction);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RenewPackage(int maHv, int maGoi, string phuongThuc = "Chuyển khoản", string returnAction = "Members")
    {
        var safeAction = SanitizeReturnAction(returnAction, nameof(Members));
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
        return safeAction.Equals(nameof(Members), StringComparison.OrdinalIgnoreCase)
            ? RedirectToAction(nameof(Members), new { memberId = maHv })
            : RedirectToAction(safeAction);
    }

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

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateSchedule(LichTapVm model)
    {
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

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RedeemPoints(int maHv, int soDiem, string tieuDe)
    {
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
