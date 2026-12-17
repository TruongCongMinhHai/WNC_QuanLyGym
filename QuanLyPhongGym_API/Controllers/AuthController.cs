using Microsoft.AspNetCore.Mvc;
using QuanLyPhongGym_API.Data;
using QuanLyPhongGym_API.Models;

namespace QuanLyPhongGym_API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly GymDbHelper _db;

    public AuthController(GymDbHelper db)
    {
        _db = db;
    }

    [HttpPost("login")]
    public async Task<ActionResult<AuthUserDto>> Login([FromBody] LoginRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.TenDangNhap) || string.IsNullOrWhiteSpace(req.MatKhau))
            return BadRequest("Vui lòng nhập tên đăng nhập và mật khẩu.");

        var user = await _db.AuthenticateAsync(req);
        if (user is null)
            return Unauthorized("Tên đăng nhập hoặc mật khẩu không đúng.");

        return Ok(user);
    }

    [HttpPost("register")]
    public async Task<ActionResult<AuthUserDto>> Register([FromBody] RegisterRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.HoTen) || string.IsNullOrWhiteSpace(req.Sdt)
            || string.IsNullOrWhiteSpace(req.TenDangNhap) || string.IsNullOrWhiteSpace(req.MatKhau))
        {
            return BadRequest("Vui lòng nhập đầy đủ họ tên, SĐT, tên đăng nhập và mật khẩu.");
        }

        if (req.MatKhau.Trim().Length < 6)
            return BadRequest("Mật khẩu phải có ít nhất 6 ký tự.");

        var (ok, message, user) = await _db.RegisterMemberAccountAsync(req);
        if (!ok) return BadRequest(message);
        return Ok(user);
    }
}
