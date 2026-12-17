using System.Net.Http.Json;
using QuanLyPhongGym_Web.Models;

namespace QuanLyPhongGym_Web.Services;

/// <summary>
/// Lớp cầu nối giao tiếp hoàn toàn qua RESTful API của QuanLyPhongGym_API.
/// Tích hợp cơ chế retry nhẹ giúp tránh lỗi connection refused khi Visual Studio vừa nhấn F5.
/// </summary>
public class GymApiClient
{
    private readonly HttpClient _http;

    public GymApiClient(HttpClient http) => _http = http;

    private async Task<T?> GetWithRetryAsync<T>(string path)
    {
        Exception? lastEx = null;
        for (int attempt = 0; attempt < 5; attempt++)
        {
            try
            {
                return await _http.GetFromJsonAsync<T>(path);
            }
            catch (HttpRequestException ex)
            {
                lastEx = ex;
                if (attempt < 4)
                    await Task.Delay(350 * (attempt + 1));
            }
        }
        throw lastEx ?? new HttpRequestException($"Không thể kết nối API: {path}");
    }

    public async Task<DashboardOverviewVm> GetOverviewAsync()
        => await GetWithRetryAsync<DashboardOverviewVm>("api/Dashboard/overview") ?? new();

    public async Task<List<CheckInVm>> GetCheckInsAsync(int limit = 40)
        => await GetWithRetryAsync<List<CheckInVm>>($"api/Dashboard/checkins?limit={limit}") ?? new();

    public async Task<List<LichTapVm>> GetLichTapAsync()
        => await GetWithRetryAsync<List<LichTapVm>>("api/Dashboard/lichtap") ?? new();

    public async Task<List<HoaDonVm>> GetHoaDonAsync()
        => await GetWithRetryAsync<List<HoaDonVm>>("api/Dashboard/hoadon") ?? new();

    public async Task<List<LichSuDiemVm>> GetPointHistoryAsync(int maHv)
        => await GetWithRetryAsync<List<LichSuDiemVm>>($"api/Dashboard/diem/{maHv}") ?? new();

    public async Task<List<HoiVienVm>> GetHoiViensAsync()
        => await GetWithRetryAsync<List<HoiVienVm>>("api/HoiVien") ?? new();

    public async Task<List<GoiTapVm>> GetGoiTapsAsync()
        => await GetWithRetryAsync<List<GoiTapVm>>("api/GoiTap") ?? new();

    public async Task<List<HuanLuyenVienVm>> GetHlvsAsync()
        => await GetWithRetryAsync<List<HuanLuyenVienVm>>("api/GoiTap/hlv") ?? new();

    public async Task<MlSummaryVm> GetMlPredictionsAsync()
        => await GetWithRetryAsync<MlSummaryVm>("api/AiMl/predictions") ?? new();

    public async Task<MlSummaryVm> RetrainMlAsync()
    {
        var resp = await _http.PostAsync("api/AiMl/retrain", null);
        resp.EnsureSuccessStatusCode();
        return await resp.Content.ReadFromJsonAsync<MlSummaryVm>() ?? new();
    }

    public async Task<ChatAskResponseVm> AskAiAsync(ChatAskRequestVm req)
    {
        var resp = await _http.PostAsJsonAsync("api/AiMl/chat", req);
        resp.EnsureSuccessStatusCode();
        return await resp.Content.ReadFromJsonAsync<ChatAskResponseVm>() ?? new();
    }

    public async Task<(bool Ok, string Message)> CreateHoiVienAsync(HoiVienVm hv)
    {
        var resp = await _http.PostAsJsonAsync("api/HoiVien", hv);
        return resp.IsSuccessStatusCode ? (true, "Đã thêm hội viên mới vào CSDL!") : (false, await resp.Content.ReadAsStringAsync());
    }

    public async Task<(bool Ok, string Message)> UpdateHoiVienAsync(HoiVienVm hv)
    {
        var resp = await _http.PutAsJsonAsync($"api/HoiVien/{hv.MaHv}", hv);
        return resp.IsSuccessStatusCode ? (true, "Đã cập nhật thông tin hội viên!") : (false, await resp.Content.ReadAsStringAsync());
    }

    public async Task<bool> DeleteHoiVienAsync(int id)
        => (await _http.DeleteAsync($"api/HoiVien/{id}")).IsSuccessStatusCode;

    public async Task<(bool Ok, string Message)> CheckInAsync(int maHv, string khuVuc)
    {
        var resp = await _http.PostAsync($"api/HoiVien/{maHv}/checkin?khuVuc={Uri.EscapeDataString(khuVuc)}", null);
        var raw = await resp.Content.ReadAsStringAsync();
        string msg = resp.IsSuccessStatusCode ? "Check-in thành công (+50 điểm Loyalty)!" : "Check-in thất bại.";
        if (!string.IsNullOrWhiteSpace(raw))
        {
            try
            {
                var body = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, object>>(raw);
                if (body != null && body.TryGetValue("message", out var val) && !string.IsNullOrWhiteSpace(val?.ToString()))
                    msg = val.ToString()!;
            }
            catch
            {
                msg = raw.Trim('"');
            }
        }
        return (resp.IsSuccessStatusCode, msg);
    }

    public async Task<bool> DangKyGiaHanAsync(int maHv, int maGoi, string phuongThuc)
        => (await _http.PostAsJsonAsync("api/GoiTap/dangky", new { maHv, maGoi, phuongThuc })).IsSuccessStatusCode;

    public async Task<(bool Ok, string Message)> DoiDiemAsync(int maHv, int soDiem, string tieuDe)
    {
        var resp = await _http.PostAsJsonAsync("api/HoiVien/doidiem", new { maHv, soDiem, tieuDe });
        var raw = await resp.Content.ReadAsStringAsync();
        string msg = resp.IsSuccessStatusCode ? "Đổi điểm thành công!" : $"Đổi điểm thất bại (HTTP {(int)resp.StatusCode}).";
        if (!string.IsNullOrWhiteSpace(raw))
        {
            try
            {
                var body = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, object>>(raw);
                if (body != null && body.TryGetValue("message", out var val) && !string.IsNullOrWhiteSpace(val?.ToString()))
                    msg = val.ToString()!;
            }
            catch
            {
                msg = raw.Trim('"');
            }
        }
        return (resp.IsSuccessStatusCode, msg);
    }

    public async Task<(bool Ok, string Message)> SaveGoiTapAsync(GoiTapVm g)
    {
        var resp = await _http.PostAsJsonAsync("api/GoiTap", g);
        if (resp.IsSuccessStatusCode)
            return (true, g.MaGoi > 0 ? "Đã cập nhật gói tập!" : "Đã thêm gói tập mới vào SQL Server!");
        var err = (await resp.Content.ReadAsStringAsync()).Trim('"');
        return (false, string.IsNullOrWhiteSpace(err) ? "Thông tin gói tập không hợp lệ." : err);
    }

    public async Task<(bool Ok, string Message)> CreateLichTapAsync(LichTapVm item)
    {
        var resp = await _http.PostAsJsonAsync("api/Dashboard/lichtap", item);
        if (resp.IsSuccessStatusCode)
            return (true, "Đã đặt lịch tập PT / Lớp mới!");
        var err = (await resp.Content.ReadAsStringAsync()).Trim('"');
        return (false, string.IsNullOrWhiteSpace(err) ? "Vui lòng nhập đầy đủ thông tin lịch tập." : err);
    }

    public async Task<(bool Ok, string Message)> CreateHoaDonAsync(HoaDonVm hd)
    {
        var resp = await _http.PostAsJsonAsync("api/Dashboard/hoadon", hd);
        if (resp.IsSuccessStatusCode)
            return (true, "Đã lập hóa đơn mới!");
        var err = (await resp.Content.ReadAsStringAsync()).Trim('"');
        return (false, string.IsNullOrWhiteSpace(err) ? "Thông tin hóa đơn không hợp lệ." : err);
    }

    public async Task<(bool Ok, string Message)> DeleteGoiTapAsync(int id)
    {
        var resp = await _http.DeleteAsync($"api/GoiTap/{id}");
        if (resp.IsSuccessStatusCode) return (true, "Đã xóa gói tập!");
        var err = (await resp.Content.ReadAsStringAsync()).Trim('"');
        return (false, string.IsNullOrWhiteSpace(err) ? "Không thể xóa gói tập." : err);
    }

    public async Task<(bool Ok, string Message)> SaveHlvAsync(HuanLuyenVienVm hlv)
    {
        var resp = await _http.PostAsJsonAsync("api/GoiTap/hlv", hlv);
        if (resp.IsSuccessStatusCode)
            return (true, hlv.MaHlv > 0 ? "Đã cập nhật thông tin HLV!" : "Đã thêm Huấn luyện viên mới!");
        var err = (await resp.Content.ReadAsStringAsync()).Trim('"');
        return (false, string.IsNullOrWhiteSpace(err) ? "Thông tin HLV không hợp lệ." : err);
    }

    public async Task<(bool Ok, string Message)> DeleteHlvAsync(int id)
    {
        var resp = await _http.DeleteAsync($"api/GoiTap/hlv/{id}");
        if (resp.IsSuccessStatusCode) return (true, "Đã xóa Huấn luyện viên!");
        var err = (await resp.Content.ReadAsStringAsync()).Trim('"');
        return (false, string.IsNullOrWhiteSpace(err) ? "Không thể xóa HLV." : err);
    }

    public async Task<(bool Ok, string Message)> UpdateLichTapStatusAsync(int id, string trangThai)
    {
        var resp = await _http.PutAsJsonAsync($"api/Dashboard/lichtap/{id}/status", new { trangThai });
        if (resp.IsSuccessStatusCode) return (true, $"Đã chuyển trạng thái buổi tập thành '{trangThai}'!");
        var err = (await resp.Content.ReadAsStringAsync()).Trim('"');
        return (false, string.IsNullOrWhiteSpace(err) ? "Không thể cập nhật trạng thái lịch tập." : err);
    }

    public async Task<(bool Ok, string Message)> DeleteLichTapAsync(int id)
    {
        var resp = await _http.DeleteAsync($"api/Dashboard/lichtap/{id}");
        if (resp.IsSuccessStatusCode) return (true, "Đã hủy / xóa lịch tập!");
        var err = (await resp.Content.ReadAsStringAsync()).Trim('"');
        return (false, string.IsNullOrWhiteSpace(err) ? "Không thể xóa lịch tập." : err);
    }

    public async Task<(bool Ok, string Message, AuthUserVm? User)> LoginAsync(LoginVm req)
    {
        var resp = await _http.PostAsJsonAsync("api/Auth/login", new { req.TenDangNhap, req.MatKhau });
        if (resp.IsSuccessStatusCode)
        {
            var user = await resp.Content.ReadFromJsonAsync<AuthUserVm>();
            return (true, "Đăng nhập thành công!", user);
        }
        var err = (await resp.Content.ReadAsStringAsync()).Trim('"');
        return (false, string.IsNullOrWhiteSpace(err) ? "Tên đăng nhập hoặc mật khẩu không đúng." : err, null);
    }

    public async Task<(bool Ok, string Message, AuthUserVm? User)> RegisterAsync(RegisterVm req)
    {
        var resp = await _http.PostAsJsonAsync("api/Auth/register", new
        {
            req.HoTen,
            req.Sdt,
            req.Email,
            req.GioiTinh,
            req.TenDangNhap,
            req.MatKhau
        });
        if (resp.IsSuccessStatusCode)
        {
            var user = await resp.Content.ReadFromJsonAsync<AuthUserVm>();
            return (true, "Đăng ký tài khoản thành công!", user);
        }
        var err = (await resp.Content.ReadAsStringAsync()).Trim('"');
        return (false, string.IsNullOrWhiteSpace(err) ? "Đăng ký thất bại." : err, null);
    }
}
