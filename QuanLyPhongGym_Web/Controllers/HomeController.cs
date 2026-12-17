using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using QuanLyPhongGym_Web.Models;
using QuanLyPhongGym_Web.Services;

namespace QuanLyPhongGym_Web.Controllers;

public class HomeController : Controller
{
    private readonly GymApiClient _api;

    public HomeController(GymApiClient api) => _api = api;

    // 1. TỔNG QUAN (Overview)
    public async Task<IActionResult> Index()
    {
        var vm = new OverviewPageVm { ActiveTab = "Overview", PageTitle = "Tổng quan Phòng Gym", IsDarkTheme = false };
        try
        {
            var tOverview = _api.GetOverviewAsync();
            var tMl = _api.GetMlPredictionsAsync();
            var tGoi = _api.GetGoiTapsAsync();
            var tHlv = _api.GetHlvsAsync();
            var tLt = _api.GetLichTapAsync();
            var tHv = _api.GetHoiViensAsync();
            await Task.WhenAll(tOverview, tMl, tGoi, tHlv, tLt, tHv);

            vm.Overview = tOverview.Result;
            vm.MlSummary = tMl.Result;
            vm.GoiTaps = tGoi.Result;
            vm.Hlvs = tHlv.Result;
            vm.LichTaps = tLt.Result;
            vm.HoiViens = tHv.Result;
            vm.AlertBadgeCount = Math.Max(vm.Overview.SapHetHanCount, vm.MlSummary.HighRiskCount);
        }
        catch (Exception ex)
        {
            vm.ErrorMessage = $"Không kết nối được tới API Phòng Gym (http://localhost:5023): {ex.Message}";
        }
        return View(vm);
    }

    // Helper dùng chung tải đầy đủ ManagePageVm cho các danh mục quản trị chuyên sâu
    private async Task<ManagePageVm> LoadFullManageVmAsync(string activeTab, string pageTitle, int? memberId = null)
    {
        var vm = new ManagePageVm { ActiveTab = activeTab, PageTitle = pageTitle, IsDarkTheme = false };
        try
        {
            var tHv = _api.GetHoiViensAsync();
            var tGoi = _api.GetGoiTapsAsync();
            var tHlv = _api.GetHlvsAsync();
            var tHd = _api.GetHoaDonAsync();
            var tLt = _api.GetLichTapAsync();
            var tMl = _api.GetMlPredictionsAsync();
            await Task.WhenAll(tHv, tGoi, tHlv, tHd, tLt, tMl);

            vm.HoiViens = tHv.Result;
            vm.GoiTaps = tGoi.Result;
            vm.Hlvs = tHlv.Result;
            vm.HoaDons = tHd.Result;
            vm.LichTaps = tLt.Result;
            vm.MlSummary = tMl.Result;
            vm.AlertBadgeCount = vm.HoiViens.Count(h => h.NgayHetHan.HasValue && (h.NgayHetHan.Value - DateTime.Today).TotalDays <= 10);
            vm.SelectedMember = memberId.HasValue
                ? vm.HoiViens.FirstOrDefault(h => h.MaHv == memberId.Value) ?? vm.HoiViens.FirstOrDefault()
                : vm.HoiViens.FirstOrDefault();
        }
        catch (Exception ex)
        {
            vm.ErrorMessage = $"Không tải được dữ liệu {pageTitle}: {ex.Message}";
        }
        return vm;
    }

    // 2. HỘI VIÊN (Members - đồng thời hỗ trợ route /Home/Manage)
    [HttpGet]
    public async Task<IActionResult> Members(int? memberId)
        => View("Members", await LoadFullManageVmAsync("Members", "Quản lý Hội viên & Thẻ", memberId));

    [HttpGet]
    public async Task<IActionResult> Manage(int? memberId)
        => View("Members", await LoadFullManageVmAsync("Members", "Quản lý Hội viên & Thẻ", memberId));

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
            vm.AlertBadgeCount = vm.HoiViens.Count(h => h.NgayHetHan.HasValue && (h.NgayHetHan.Value - DateTime.Today).TotalDays <= 10);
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
        => View("Packages", await LoadFullManageVmAsync("Packages", "Gói tập & Dịch vụ CLB"));

    // 5. HLV & LỊCH TẬP (Trainers & Schedule)
    [HttpGet]
    public async Task<IActionResult> Trainers()
        => View("Trainers", await LoadFullManageVmAsync("Trainers", "Huấn luyện viên & Lịch tập"));

    // 6. HÓA ĐƠN & DOANH THU (Invoices)
    [HttpGet]
    public async Task<IActionResult> Invoices()
        => View("Invoices", await LoadFullManageVmAsync("Invoices", "Hóa đơn & Tài chính"));

    // 7. PHÂN TÍCH ML.NET (ML Analytics)
    [HttpGet]
    public async Task<IActionResult> Analytics()
        => View("Analytics", await LoadFullManageVmAsync("Analytics", "Phân tích ML.NET & Dự báo"));

    // 8. ƯU ĐÃI & ĐỔI ĐIỂM (Rewards Program - Dark Luxury)
    [HttpGet]
    public async Task<IActionResult> Program(int hvId = 1)
    {
        var vm = new ProgramPageVm { ActiveTab = "Program", PageTitle = "Rewards Program & Đổi điểm", IsDarkTheme = true };
        try
        {
            vm.HoiViens = await _api.GetHoiViensAsync();
            vm.AlertBadgeCount = vm.HoiViens.Count(h => h.NgayHetHan.HasValue && (h.NgayHetHan.Value - DateTime.Today).TotalDays <= 10);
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
    public async Task<IActionResult> SaveMember(HoiVienVm model)
    {
        var (ok, msg) = model.MaHv > 0
            ? await _api.UpdateHoiVienAsync(model)
            : await _api.CreateHoiVienAsync(model);
        TempData["ToastOk"] = ok;
        TempData["ToastMsg"] = msg;
        return RedirectToAction(nameof(Members));
    }

    [HttpPost]
    public async Task<IActionResult> DeleteMember(int id)
    {
        var ok = await _api.DeleteHoiVienAsync(id);
        TempData["ToastOk"] = ok;
        TempData["ToastMsg"] = ok ? "Đã xóa hội viên khỏi hệ thống!" : "Không thể xóa hội viên.";
        return RedirectToAction(nameof(Members));
    }

    [HttpPost]
    public async Task<IActionResult> CheckInMember(int maHv, string khuVuc = "Khu Tạ & Máy Tầng 1", string returnAction = "Members")
    {
        var ok = await _api.CheckInAsync(maHv, khuVuc);
        TempData["ToastOk"] = ok;
        TempData["ToastMsg"] = ok ? "Check-in thành công (+50 điểm Loyalty)!" : "Check-in thất bại.";
        return RedirectToAction(returnAction);
    }

    [HttpPost]
    public async Task<IActionResult> RenewPackage(int maHv, int maGoi, string phuongThuc = "Chuyển khoản", string returnAction = "Members")
    {
        var ok = await _api.DangKyGiaHanAsync(maHv, maGoi, phuongThuc);
        TempData["ToastOk"] = ok;
        TempData["ToastMsg"] = ok ? "Gia hạn gói tập & xuất hóa đơn thành công!" : "Gia hạn thất bại.";
        return returnAction == "Members"
            ? RedirectToAction(nameof(Members), new { memberId = maHv })
            : RedirectToAction(returnAction);
    }

    [HttpPost]
    public async Task<IActionResult> SavePackage(GoiTapVm model)
    {
        var ok = await _api.SaveGoiTapAsync(model);
        TempData["ToastOk"] = ok;
        TempData["ToastMsg"] = ok ? "Đã lưu gói tập vào SQL Server!" : "Thông tin gói tập không hợp lệ.";
        return RedirectToAction(nameof(Packages));
    }

    [HttpPost]
    public async Task<IActionResult> CreateSchedule(LichTapVm model)
    {
        var ok = await _api.CreateLichTapAsync(model);
        TempData["ToastOk"] = ok;
        TempData["ToastMsg"] = ok ? "Đã đặt lịch tập PT / Lớp mới!" : "Vui lòng nhập đầy đủ thông tin lịch tập.";
        return RedirectToAction(nameof(Trainers));
    }

    [HttpPost]
    public async Task<IActionResult> CreateInvoice(HoaDonVm model)
    {
        var ok = await _api.CreateHoaDonAsync(model);
        TempData["ToastOk"] = ok;
        TempData["ToastMsg"] = ok ? "Đã lập hóa đơn mới!" : "Thông tin hóa đơn không hợp lệ.";
        return RedirectToAction(nameof(Invoices));
    }

    [HttpPost]
    public async Task<IActionResult> RedeemPoints(int maHv, int soDiem, string tieuDe)
    {
        var (ok, msg) = await _api.DoiDiemAsync(maHv, soDiem, tieuDe);
        TempData["ToastOk"] = ok;
        TempData["ToastMsg"] = msg;
        return RedirectToAction(nameof(Program), new { hvId = maHv });
    }

    [HttpPost]
    public async Task<IActionResult> RetrainMl(string returnAction = "Analytics")
    {
        await _api.RetrainMlAsync();
        TempData["ToastOk"] = true;
        TempData["ToastMsg"] = "Đã huấn luyện lại mô hình ML.NET trên dữ liệu SQL Server mới nhất!";
        return RedirectToAction(returnAction);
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
