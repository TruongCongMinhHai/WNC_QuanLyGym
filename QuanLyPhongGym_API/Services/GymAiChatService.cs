using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using QuanLyPhongGym_API.Data;
using QuanLyPhongGym_API.Models;

namespace QuanLyPhongGym_API.Services;

/// <summary>
/// Chatbot AI Gym: ưu tiên gọi Gemini API với ngữ cảnh dữ liệu SQL Server + ML.NET;
/// tự động fallback sang bộ phân loại Intent ML.NET offline nếu chưa nhập API key.
/// </summary>
public class GymAiChatService
{
    private readonly GymDbHelper _db;
    private readonly GymMlService _ml;
    private readonly IConfiguration _config;
    private readonly HttpClient _http;

    public GymAiChatService(GymDbHelper db, GymMlService ml, IConfiguration config, IHttpClientFactory httpFactory)
    {
        _db = db;
        _ml = ml;
        _config = config;
        _http = httpFactory.CreateClient("GeminiClient");
    }

    public async Task<ChatAskResponse> AskAsync(ChatAskRequest req)
    {
        var question = req.Message?.Trim() ?? "";
        if (string.IsNullOrWhiteSpace(question))
        {
            return new ChatAskResponse
            {
                Reply = "Bạn hãy nhập câu hỏi (ví dụ: 'Hội viên nào có nguy cơ nghỉ tập cao?', 'Dự báo doanh thu tháng tới?', hoặc 'Gói tập nào phù hợp cho sinh viên?').",
                EngineUsed = "System",
                DetectedIntent = "EMPTY"
            };
        }

        var members = await _db.GetAllHoiVienAsync();
        var packages = await _db.GetAllGoiTapAsync();
        var trainers = await _db.GetAllHlvAsync();
        var schedules = await _db.GetLichTapAsync();
        var overview = await _db.GetOverviewAsync(members);
        var mlSummary = _ml.Analyze(members, overview.BieuDoDoanhThu);
        var detectedIntent = _ml.ClassifyIntent(question);

        var apiKey = !string.IsNullOrWhiteSpace(req.GeminiApiKey)
            ? req.GeminiApiKey.Trim()
            : (!string.IsNullOrWhiteSpace(_config["Gemini:ApiKey"])
                ? _config["Gemini:ApiKey"]!.Trim()
                : Environment.GetEnvironmentVariable("GEMINI_API_KEY"));

        string? geminiFallbackNote = null;
        if (!string.IsNullOrWhiteSpace(apiKey))
        {
            var (geminiReply, errorReason) = await TryCallGeminiAsync(apiKey, question, overview, mlSummary, packages, trainers, schedules);
            if (!string.IsNullOrWhiteSpace(geminiReply))
            {
                return new ChatAskResponse
                {
                    Reply = geminiReply,
                    EngineUsed = "Gemini AI + Live SQL & ML.NET",
                    DetectedIntent = detectedIntent
                };
            }
            geminiFallbackNote = errorReason;
        }

        var offlineReply = BuildOfflineMlReply(detectedIntent, question, overview, mlSummary, packages, trainers, schedules);
        return new ChatAskResponse
        {
            Reply = offlineReply,
            EngineUsed = string.IsNullOrWhiteSpace(geminiFallbackNote)
                ? "ML.NET Offline AI"
                : $"ML.NET Offline AI ({geminiFallbackNote})",
            DetectedIntent = detectedIntent
        };
    }

    private async Task<(string? Reply, string? ErrorReason)> TryCallGeminiAsync(
        string apiKey,
        string question,
        DashboardOverviewDto overview,
        MlDashboardSummaryDto mlSummary,
        List<GoiTap> packages,
        List<HuanLuyenVien> trainers,
        List<LichTapItem> schedules)
    {
        try
        {
            var model = _config["Gemini:Model"] ?? "gemini-2.5-flash";
            var url = $"https://generativelanguage.googleapis.com/v1beta/models/{model}:generateContent";

            var highRiskText = string.Join("; ", mlSummary.MemberPredictions
                .Where(m => m.RiskLevel == "Cao")
                .Take(5)
                .Select(m => $"{m.HoTen} (xác suất bỏ tập {m.ChurnProbabilityPercent}%, {m.SoNgayChuaTap} ngày chưa tập, còn {m.NgayConLai} ngày gói)"));

            var pkgText = string.Join("; ", packages.Select(p => $"{p.TenGoi}: {p.Gia:N0}đ/{p.ThoiHanNgay} ngày ({p.SoBuoiPt} PT)"));
            var ptText = string.Join("; ", trainers.Select(t => $"{t.HoTen} ({t.ChuyenMon}, {t.KinhNghiemNam} năm)"));
            var schedText = string.Join("; ", schedules.Take(4).Select(s => $"{s.TieuDe} - HLV {s.TenHlv} ({s.ThoiGian})"));

            var systemPrompt = $"""
                Bạn là Trợ lý AI Quản lý Phòng Gym Vertix Fitness. Trả lời bằng tiếng Việt ngắn gọn, rõ ràng, chuyên nghiệp dựa trên dữ liệu thực tế sau:
                - Tổng hội viên: {overview.TongHoiVien} (Hoạt động: {overview.HoiVienHoatDong}, Sắp hết hạn: {overview.SapHetHanCount})
                - Doanh thu tháng hiện tại: {overview.DoanhThuThangNay:N0} VNĐ
                - Dự báo ML.NET tháng tới: {mlSummary.PredictedNextMonthRevenue:N0} VNĐ ({mlSummary.ForecastGrowthPercent:+0.0;-0.0;0}%)
                - Hội viên nguy cơ bỏ tập cao (ML.NET): {(string.IsNullOrEmpty(highRiskText) ? "Không có" : highRiskText)}
                - Gói tập: {pkgText}
                - Huấn luyện viên: {ptText}
                - Lịch tập gần nhất: {schedText}

                Câu hỏi người dùng: {question}
                """;

            var payload = new
            {
                contents = new[]
                {
                    new { parts = new[] { new { text = systemPrompt } } }
                }
            };

            using var request = new HttpRequestMessage(HttpMethod.Post, url)
            {
                Content = JsonContent.Create(payload)
            };
            request.Headers.Add("x-goog-api-key", apiKey);

            using var resp = await _http.SendAsync(request);
            if (!resp.IsSuccessStatusCode)
                return (null, $"Gemini HTTP {(int)resp.StatusCode}");

            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
            if (doc.RootElement.TryGetProperty("candidates", out var cands) && cands.GetArrayLength() > 0)
            {
                var text = cands[0].GetProperty("content").GetProperty("parts")[0].GetProperty("text").GetString();
                return (text?.Trim(), null);
            }
            return (null, "Gemini không trả về nội dung");
        }
        catch (TaskCanceledException)
        {
            return (null, "Gemini timeout");
        }
        catch
        {
            return (null, "Không kết nối được Gemini");
        }
    }

    private static string BuildOfflineMlReply(
        string intent,
        string question,
        DashboardOverviewDto overview,
        MlDashboardSummaryDto mlSummary,
        List<GoiTap> packages,
        List<HuanLuyenVien> trainers,
        List<LichTapItem> schedules)
    {
        return intent switch
        {
            "CHURN_RISK" => FormatChurnReply(mlSummary),
            "REVENUE_FORECAST" =>
                $"📊 **Phân tích & Dự báo Doanh thu (ML.NET Regression)**\n" +
                $"• Doanh thu tháng hiện tại: **{overview.DoanhThuThangNay:N0} đ** (Tăng trưởng: {overview.TiLeTangTruong:+0.0;-0.0;0}%)\n" +
                $"• **Dự báo tháng tiếp theo**: **{mlSummary.PredictedNextMonthRevenue:N0} đ** ({mlSummary.ForecastGrowthPercent:+0.0;-0.0;0}%)\n" +
                $"• Số hội viên cần nhắc gia hạn trong 10 ngày tới: **{overview.SapHetHanCount} người**.",
            "PACKAGE_INFO" =>
                "💳 **Bảng giá Gói tập tại Vertix Gym**:\n" +
                string.Join("\n", packages.Select(p => $"• **{p.TenGoi}**: {p.Gia:N0} đ / {p.ThoiHanNgay} ngày (+{p.DiemThuong} điểm, {p.SoBuoiPt} buổi PT)")) +
                "\n💡 Sinh viên nên chọn **Student Pass (390.000đ)** hoặc **Pro Fitness 3 tháng (1.450.000đ)** để tối ưu chi phí!",
            "PT_SCHEDULE" =>
                "🏋️ **Đội ngũ HLV & Lịch tập gần nhất**:\n" +
                string.Join("\n", trainers.Select(t => $"• HLV **{t.HoTen}** — {t.ChuyenMon} ({t.KinhNghiemNam} năm KN)")) +
                "\n\n📅 **Lịch sắp tới**:\n" +
                string.Join("\n", schedules.Take(3).Select(s => $"• {s.TieuDe} ({s.ThoiGian} — {s.PhongTap})")),
            "REWARDS_POINTS" =>
                "🏆 **Chương trình Khách hàng Thân thiết (Rewards Program)**:\n" +
                "• Mỗi lần Check-in QR bạn nhận ngay **+50 điểm**; đăng ký/gia hạn gói nhận thêm **200 – 5.000 điểm**.\n" +
                "• Vào tab **Program** để đổi điểm lấy **Buổi tập PT 1-1 (-1.500 điểm)**, nước Whey hoặc voucher giảm giá gia hạn!",
            "WORKOUT_ADVICE" =>
                "💪 **Gợi ý lịch tập chuẩn cho người mới (4 buổi/tuần)**:\n" +
                "• **Thứ 2**: Ngực – Vai – Tay sau + 15p Cardio.\n" +
                "• **Thứ 3**: Lưng – Tay trước – Bụng.\n" +
                "• **Thứ 5**: Chân – Mông (Squat, RDL, Leg Press).\n" +
                "• **Thứ 7**: Full Body HIIT / Boxing cùng HLV Phạm Hoàng Minh.\n" +
                "• Ưu tiên ngủ 7–8 tiếng và nạp đủ 1.6g–2g protein/kg cân nặng mỗi ngày.",
            _ =>
                $"🤖 **Trợ lý AI Vertix Gym** (đã tổng hợp số liệu SQL Server & ML.NET):\n" +
                $"• Hiện phòng gym có **{overview.TongHoiVien} hội viên** (**{overview.HoiVienHoatDong}** đang hoạt động), doanh thu tháng **{overview.DoanhThuThangNay:N0} đ**.\n" +
                $"• ML.NET phát hiện **{mlSummary.HighRiskCount} hội viên** có nguy cơ nghỉ tập cao cần chăm sóc.\n" +
                $"Bạn có thể hỏi cụ thể về: *nguy cơ bỏ tập*, *dự báo doanh thu*, *gói tập*, *lịch PT*, *điểm thưởng* hoặc *lịch tập tăng cơ/giảm mỡ* (có thể nhập Gemini API Key ở nút cài đặt để trò chuyện tự do hơn!)."
        };
    }

    private static string FormatChurnReply(MlDashboardSummaryDto ml)
    {
        var topRisk = ml.MemberPredictions.Take(4).ToList();
        var sb = new StringBuilder();
        sb.AppendLine($"⚠️ **Phân tích Nguy cơ Bỏ tập (ML.NET Binary Classification)**: Có **{ml.HighRiskCount} hội viên** rủi ro cao:");
        foreach (var item in topRisk)
        {
            sb.AppendLine($"• **{item.HoTen}** ({item.TenGoi}): **{item.ChurnProbabilityPercent}%** ({item.RiskLevel}) — {item.SoNgayChuaTap} ngày chưa tập, còn {item.NgayConLai} ngày gói. 👉 *{item.Recommendation}*");
        }
        return sb.ToString().Trim();
    }
}
