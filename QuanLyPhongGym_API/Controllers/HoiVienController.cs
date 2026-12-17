using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using QuanLyPhongGym_API.Data;
using QuanLyPhongGym_API.Models;

namespace QuanLyPhongGym_API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class HoiVienController : ControllerBase
{
    private readonly GymDbHelper _db;

    public HoiVienController(GymDbHelper db)
    {
        _db = db;
    }

    [HttpGet]
    public async Task<ActionResult<List<HoiVien>>> GetAll()
        => Ok(await _db.GetAllHoiVienAsync());

    [HttpGet("{id:int}")]
    public async Task<ActionResult<HoiVien>> GetById(int id)
    {
        var hv = await _db.GetHoiVienByIdAsync(id);
        return hv is null ? NotFound() : Ok(hv);
    }

    [HttpPost]
    public async Task<ActionResult<HoiVien>> Create([FromBody] HoiVien hv)
    {
        if (string.IsNullOrWhiteSpace(hv.HoTen) || string.IsNullOrWhiteSpace(hv.Sdt))
            return BadRequest("Vui lòng nhập họ tên và số điện thoại hội viên.");
        try
        {
            var newId = await _db.InsertHoiVienAsync(hv);
            var created = await _db.GetHoiVienByIdAsync(newId);
            return CreatedAtAction(nameof(GetById), new { id = newId }, created);
        }
        catch (SqlException ex) when (ex.Number == 547)
        {
            return BadRequest("Gói tập hoặc huấn luyện viên được chọn không tồn tại.");
        }
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, [FromBody] HoiVien hv)
    {
        if (string.IsNullOrWhiteSpace(hv.HoTen) || string.IsNullOrWhiteSpace(hv.Sdt))
            return BadRequest("Vui lòng nhập họ tên và số điện thoại hội viên.");
        hv.MaHv = id;
        try
        {
            var rows = await _db.UpdateHoiVienAsync(hv);
            return rows == 0 ? NotFound() : Ok(await _db.GetHoiVienByIdAsync(id));
        }
        catch (SqlException ex) when (ex.Number == 547)
        {
            return BadRequest("Gói tập hoặc huấn luyện viên được chọn không tồn tại.");
        }
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var rows = await _db.DeleteHoiVienAsync(id);
        return rows == 0 ? NotFound() : NoContent();
    }

    [HttpPost("{id:int}/checkin")]
    public async Task<IActionResult> CheckIn(int id, [FromQuery] string khuVuc = "Khu Tạ & Máy Tầng 1")
    {
        var (ok, message) = await _db.CheckInAsync(id, khuVuc);
        if (!ok)
            return message.Contains("Không tìm thấy") ? NotFound(new { message }) : BadRequest(new { message });
        return Ok(new { message });
    }

    [HttpPost("doidiem")]
    public async Task<IActionResult> DoiDiem([FromBody] DoiDiemRequest req)
    {
        var (ok, message, remaining) = await _db.DoiDiemAsync(req);
        if (!ok) return BadRequest(new { message, remaining });
        return Ok(new { message, remaining });
    }
}
