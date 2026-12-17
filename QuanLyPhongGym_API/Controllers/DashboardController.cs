using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using QuanLyPhongGym_API.Data;
using QuanLyPhongGym_API.Models;

namespace QuanLyPhongGym_API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class DashboardController : ControllerBase
{
    private readonly GymDbHelper _db;

    public DashboardController(GymDbHelper db)
    {
        _db = db;
    }

    [HttpGet("overview")]
    public async Task<ActionResult<DashboardOverviewDto>> GetOverview()
        => Ok(await _db.GetOverviewAsync());

    [HttpGet("checkins")]
    public async Task<ActionResult<List<CheckInItem>>> GetCheckIns([FromQuery] int limit = 20)
        => Ok(await _db.GetRecentCheckInsAsync(Math.Clamp(limit, 1, 100)));

    [HttpGet("lichtap")]
    public async Task<ActionResult<List<LichTapItem>>> GetLichTap()
        => Ok(await _db.GetLichTapAsync());

    [HttpGet("hoadon")]
    public async Task<ActionResult<List<HoaDon>>> GetHoaDon()
        => Ok(await _db.GetHoaDonAsync());

    [HttpGet("diem/{maHv:int}")]
    public async Task<ActionResult<List<LichSuDiem>>> GetDiemHistory(int maHv)
        => Ok(await _db.GetLichSuDiemAsync(maHv));

    [HttpPost("lichtap")]
    public async Task<ActionResult> CreateLichTap([FromBody] LichTapItem item)
    {
        if (string.IsNullOrWhiteSpace(item.TieuDe) || item.MaHlv <= 0 || string.IsNullOrWhiteSpace(item.ThoiGian))
            return BadRequest("Vui lòng nhập tiêu đề, thời gian buổi tập và chọn HLV.");
        try
        {
            var id = await _db.InsertLichTapAsync(item);
            return Ok(new { message = "Đã thêm lịch tập mới!", maLich = id });
        }
        catch (SqlException ex) when (ex.Number == 547)
        {
            return BadRequest("Huấn luyện viên hoặc hội viên được chọn không tồn tại.");
        }
    }

    [HttpPut("lichtap/{id:int}/status")]
    public async Task<IActionResult> UpdateLichTapStatus(int id, [FromBody] UpdateLichTapStatusRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.TrangThai))
            return BadRequest("Trạng thái lịch tập không hợp lệ.");
        var rows = await _db.UpdateLichTapStatusAsync(id, req.TrangThai.Trim());
        return rows == 0 ? NotFound("Không tìm thấy lịch tập.") : Ok(new { message = "Đã cập nhật trạng thái buổi tập!" });
    }

    [HttpDelete("lichtap/{id:int}")]
    public async Task<IActionResult> DeleteLichTap(int id)
    {
        var rows = await _db.DeleteLichTapAsync(id);
        return rows == 0 ? NotFound("Không tìm thấy lịch tập.") : NoContent();
    }

    [HttpPost("hoadon")]
    public async Task<ActionResult> CreateHoaDon([FromBody] HoaDon hd)
    {
        if (hd.MaHv <= 0 || hd.SoTien <= 0 || string.IsNullOrWhiteSpace(hd.LoaiGd))
            return BadRequest("Thông tin hóa đơn không hợp lệ.");
        try
        {
            var id = await _db.InsertHoaDonAsync(hd);
            return Ok(new { message = "Đã lập hóa đơn mới!", maHd = id });
        }
        catch (SqlException ex) when (ex.Number == 547)
        {
            return BadRequest("Hội viên thanh toán không tồn tại.");
        }
    }
}
