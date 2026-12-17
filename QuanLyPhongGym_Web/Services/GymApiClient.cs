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

    public async Task<bool> CheckInAsync(int maHv, string khuVuc)
        => (await _http.PostAsync($"api/HoiVien/{maHv}/checkin?khuVuc={Uri.EscapeDataString(khuVuc)}", null)).IsSuccessStatusCode;

    public async Task<bool> DangKyGiaHanAsync(int maHv, int maGoi, string phuongThuc)
        => (await _http.PostAsJsonAsync("api/GoiTap/dangky", new { maHv, maGoi, phuongThuc })).IsSuccessStatusCode;

    public async Task<(bool Ok, string Message)> DoiDiemAsync(int maHv, int soDiem, string tieuDe)
    {
        var resp = await _http.PostAsJsonAsync("api/HoiVien/doidiem", new { maHv, soDiem, tieuDe });
        var body = await resp.Content.ReadFromJsonAsync<Dictionary<string, object>>();
        var msg = body != null && body.TryGetValue("message", out var val) ? val?.ToString() ?? "" : "Hoàn tất.";
        return (resp.IsSuccessStatusCode, msg);
    }

    public async Task<bool> SaveGoiTapAsync(GoiTapVm g)
        => (await _http.PostAsJsonAsync("api/GoiTap", g)).IsSuccessStatusCode;

    public async Task<bool> CreateLichTapAsync(LichTapVm item)
        => (await _http.PostAsJsonAsync("api/Dashboard/lichtap", item)).IsSuccessStatusCode;

    public async Task<bool> CreateHoaDonAsync(HoaDonVm hd)
        => (await _http.PostAsJsonAsync("api/Dashboard/hoadon", hd)).IsSuccessStatusCode;
}
