using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QuanLyPhongGym_Web.Models;
using QuanLyPhongGym_Web.Services;

namespace QuanLyPhongGym_Web.Controllers;

[AllowAnonymous]
public class AccountController : Controller
{
    private readonly GymApiClient _api;

    public AccountController(GymApiClient api) => _api = api;

    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
            return RedirectToAction("Index", "Home");

        return View(new LoginVm { ReturnUrl = returnUrl });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginVm model)
    {
        if (string.IsNullOrWhiteSpace(model.TenDangNhap) || string.IsNullOrWhiteSpace(model.MatKhau))
        {
            model.ErrorMessage = "Vui lòng nhập tên đăng nhập và mật khẩu.";
            return View(model);
        }

        try
        {
            var (ok, msg, user) = await _api.LoginAsync(model);
            if (!ok || user == null)
            {
                model.ErrorMessage = msg;
                return View(model);
            }

            await SignInUserAsync(user);
            if (!string.IsNullOrWhiteSpace(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl))
                return Redirect(model.ReturnUrl);

            return RedirectToAction("Index", "Home");
        }
        catch (Exception ex)
        {
            model.ErrorMessage = $"Không kết nối được tới API xác thực: {ex.Message}";
            return View(model);
        }
    }

    [HttpGet]
    public IActionResult Register()
    {
        if (User.Identity?.IsAuthenticated == true)
            return RedirectToAction("Index", "Home");

        return View(new RegisterVm());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterVm model)
    {
        if (string.IsNullOrWhiteSpace(model.HoTen) || string.IsNullOrWhiteSpace(model.Sdt)
            || string.IsNullOrWhiteSpace(model.TenDangNhap) || string.IsNullOrWhiteSpace(model.MatKhau))
        {
            model.ErrorMessage = "Vui lòng nhập đầy đủ họ tên, SĐT, tên đăng nhập và mật khẩu.";
            return View(model);
        }

        try
        {
            var (ok, msg, user) = await _api.RegisterAsync(model);
            if (!ok || user == null)
            {
                model.ErrorMessage = msg;
                return View(model);
            }

            await SignInUserAsync(user);
            TempData["ToastOk"] = true;
            TempData["ToastMsg"] = "Chào mừng bạn gia nhập Vertix Club!";
            return RedirectToAction("Index", "Home");
        }
        catch (Exception ex)
        {
            model.ErrorMessage = $"Không kết nối được tới API đăng ký: {ex.Message}";
            return View(model);
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction(nameof(Login));
    }

    [HttpGet]
    public IActionResult AccessDenied()
        => View(new GymPageModel { ActiveTab = "", PageTitle = "Không có quyền truy cập" });

    private async Task SignInUserAsync(AuthUserVm user)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.MaTk.ToString()),
            new(ClaimTypes.Name, user.HoTen),
            new("Username", user.TenDangNhap),
            new(ClaimTypes.Role, user.VaiTro)
        };

        if (user.MaHv.HasValue)
            claims.Add(new Claim("MaHv", user.MaHv.Value.ToString()));
        if (user.MaHlv.HasValue)
            claims.Add(new Claim("MaHlv", user.MaHlv.Value.ToString()));

        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        var principal = new ClaimsPrincipal(identity);
        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            principal,
            new AuthenticationProperties { IsPersistent = true });
    }
}
