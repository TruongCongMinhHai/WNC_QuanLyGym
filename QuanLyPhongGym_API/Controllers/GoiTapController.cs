using Microsoft.AspNetCore.Mvc;
using QuanLyPhongGym_API.Data;
using QuanLyPhongGym_API.Models;

namespace QuanLyPhongGym_API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class GoiTapController : ControllerBase
{
    private readonly GymDbHelper _db;

    public GoiTapController(GymDbHelper db)
    {
        _db = db;
    }

    [HttpGet]
    public async Task<ActionResult<List<GoiTap>>> GetAll()
        => Ok(await _db.GetAllGoiTapAsync());

    [HttpPost]
    public async Task<IActionResult> Upsert([FromBody] GoiTap goiTap)
    {
        if (string.IsNullOrWhiteSpace(goiTap.TenGoi) || goiTap.Gia <= 0 || goiTap.ThoiHanNgay <= 0 || goiTap.SoBuoiPt < 0 || goiTap.DiemThuong < 0)
            return BadRequest("Tên gói, thời hạn (>0), giá (>0), số buổi PT và điểm thưởng phải hợp lệ.");
        var rows = await _db.UpsertGoiTapAsync(goiTap);
        if (rows == 0)
            return NotFound("Không tìm thấy gói tập cần cập nhật.");
        return Ok(goiTap);
    }

    [HttpGet("hlv")]
    public async Task<ActionResult<List<HuanLuyenVien>>> GetAllHlv()
        => Ok(await _db.GetAllHlvAsync());

    [HttpPost("dangky")]
    public async Task<IActionResult> DangKyGiaHan([FromBody] DangKyGoiRequest req)
    {
        var ok = await _db.DangKyGiaHanGoiAsync(req);
        return ok ? Ok(new { message = "Đăng ký / gia hạn gói thành công!" }) : BadRequest("Dữ liệu hội viên hoặc gói tập không tồn tại.");
    }
}
