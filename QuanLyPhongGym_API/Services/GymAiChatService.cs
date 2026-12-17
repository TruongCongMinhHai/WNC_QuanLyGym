using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using QuanLyPhongGym_API.Data;
using QuanLyPhongGym_API.Models;

namespace QuanLyPhongGym_API.Services;

/// <summary>
/// Chatbot AI Gym phân quyền theo 3 vai trò (Admin / Trainer / Member):
/// Ưu tiên gọi Gemini API với ngữ cảnh dữ liệu SQL Server + ML.NET đúng phạm vi vai trò;
/// tự động fallback sang bộ phân loại Intent ML.NET offline nếu chưa nhập API key hoặc Gemini lỗi.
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
        var role = NormalizeRole(req.UserRole);
        var question = req.Message?.Trim() ?? "";
        if (string.IsNullOrWhiteSpace(question))
        {
            return new ChatAskResponse
            {
                Reply = role switch
                {
                    "Trainer" => "Bạn hãy nhập câu hỏi (ví dụ: 'Lịch dạy sắp tới của tôi?', 'Danh sách học viên tôi đang phụ trách?', hoặc 'Gợi ý giáo án tăng cơ giảm mỡ').",
                    "Member" => "Bạn hãy nhập câu hỏi (ví dụ: 'Thông tin thẻ và điểm thưởng của tôi?', 'Lịch tập sắp tới của tôi?', hoặc 'Gợi ý lịch tập cho người mới').",
                    _ => "Bạn hãy nhập câu hỏi (ví dụ: 'Hội viên nào có nguy cơ nghỉ tập cao?', 'Dự báo doanh thu tháng tới?', hoặc 'Gói tập nào phù hợp cho sinh viên?')."
                },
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
            var prompt = BuildRoleScopedGeminiPrompt(role, req, question, members, overview, mlSummary, packages, trainers, schedules);
            var (geminiReply, errorReason) = await TryCallGeminiAsync(apiKey, prompt);
            if (!string.IsNullOrWhiteSpace(geminiReply))
            {
                return new ChatAskResponse
                {
                    Reply = geminiReply,
                    EngineUsed = $"Gemini AI ({role}) + Live SQL & ML.NET",
                    DetectedIntent = detectedIntent
                };
            }
            geminiFallbackNote = errorReason;
        }

        var offlineReply = role switch
        {
            "Trainer" => BuildTrainerOfflineReply(detectedIntent, req, members, mlSummary, trainers, schedules),
            "Member" => BuildMemberOfflineReply(detectedIntent, req, members, packages, trainers, schedules),
            _ => BuildAdminOfflineReply(detectedIntent, overview, mlSummary, packages, trainers, schedules)
        };

        return new ChatAskResponse
        {
            Reply = offlineReply,
            EngineUsed = string.IsNullOrWhiteSpace(geminiFallbackNote)
                ? $"ML.NET Offline AI ({role})"
                : $"ML.NET Offline AI ({role} • {geminiFallbackNote})",
            DetectedIntent = detectedIntent
        };
    }

    private static string NormalizeRole(string? role)
    {
        if (string.Equals(role, "Trainer", StringComparison.OrdinalIgnoreCase)) return "Trainer";
        if (string.Equals(role, "Member", StringComparison.OrdinalIgnoreCase)) return "Member";
        return "Admin";
    }

    private static string BuildRoleScopedGeminiPrompt(
        string role,
        ChatAskRequest req,
        string question,
        List<HoiVien> members,
        DashboardOverviewDto overview,
        MlDashboardSummaryDto mlSummary,
        List<GoiTap> packages,
        List<HuanLuyenVien> trainers,
        List<LichTapItem> schedules)
    {
        var pkgText = string.Join("; ", packages.Select(p => $"{p.TenGoi}: {p.Gia:N0}đ/{p.ThoiHanNgay} ngày ({p.SoBuoiPt} buổi HLV, +{p.DiemThuong} điểm)"));

        if (role == "Trainer")
        {
            var myHlv = req.MaHlv.HasValue ? trainers.FirstOrDefault(t => t.MaHlv == req.MaHlv.Value) : null;
            var myTrainees = req.MaHlv.HasValue ? members.Where(m => m.MaHlv == req.MaHlv.Value).ToList() : new List<HoiVien>();
            var myTraineeIds = myTrainees.Select(m => m.MaHv).ToHashSet();
            var myRisks = mlSummary.MemberPredictions.Where(p => myTraineeIds.Contains(p.MaHv)).ToList();
            var mySchedules = req.MaHlv.HasValue ? schedules.Where(s => s.MaHlv == req.MaHlv.Value).ToList() : new List<LichTapItem>();

            var traineeText = myTrainees.Count == 0
                ? "Chưa có học viên được gán"
                : string.Join("; ", myTrainees.Select(m => $"{m.HoTen} (Gói: {m.TenGoi ?? "Chưa đăng ký"}, {m.SoBuoi30Ngay} buổi/30d, vắng {m.SoNgayChuaTap} ngày)"));
            var riskText = myRisks.Count == 0
                ? "Không có"
                : string.Join("; ", myRisks.Select(r => $"{r.HoTen}: rủi ro {r.RiskLevel} ({r.ChurnProbabilityPercent}%)"));
            var schedText = mySchedules.Count == 0
                ? "Chưa có lịch dạy"
                : string.Join("; ", mySchedules.Select(s => $"{s.TieuDe} ({s.ThoiGian} - {s.PhongTap} - {s.TrangThai}, HV: {s.TenHoiVien ?? "GroupX"})"));

            return $"""
                Bạn là Trợ lý HLV AI của Vertix Club đang hỗ trợ Huấn luyện viên {myHlv?.HoTen ?? req.UserName ?? "HLV"} (Chuyên môn: {myHlv?.ChuyenMon ?? "Huấn luyện viên"}).
                Chỉ trả lời trong phạm vi công việc của HLV (lịch dạy, học viên phụ trách, cảnh báo chuyên cần, giáo án tập luyện). Không tiết lộ doanh thu tổng của CLB.
                Dữ liệu thực tế của HLV:
                - Số học viên phụ trách: {myTrainees.Count} -> {traineeText}
                - Cảnh báo chuyên cần ML.NET của học viên: {riskText}
                - Lịch dạy của tôi: {schedText}

                Câu hỏi của HLV: {question}
                """;
        }

        if (role == "Member")
        {
            var me = req.MaHv.HasValue ? members.FirstOrDefault(m => m.MaHv == req.MaHv.Value) : null;
            var mySchedules = req.MaHv.HasValue
                ? schedules.Where(s => s.MaHv == req.MaHv.Value || !s.MaHv.HasValue).Take(5).ToList()
                : schedules.Where(s => !s.MaHv.HasValue).Take(5).ToList();
            var daysLeft = me?.NgayHetHan is DateTime exp ? (int)(exp.Date - DateTime.Today).TotalDays : 0;
            var schedText = mySchedules.Count == 0
                ? "Chưa có lịch tập"
                : string.Join("; ", mySchedules.Select(s => $"{s.TieuDe} - HLV {s.TenHlv} ({s.ThoiGian}, {s.PhongTap})"));

            return $"""
                Bạn là Trợ lý Cá nhân AI của Vertix Club đang hỗ trợ Hội viên {me?.HoTen ?? req.UserName ?? "Hội viên"}.
                Chỉ cung cấp thông tin cá nhân của hội viên này, gói tập CLB, lịch tập và tư vấn tập luyện/dinh dưỡng. Không tiết lộ doanh thu CLB hay thông tin hội viên khác.
                Hồ sơ hiện tại của hội viên:
                - Họ tên: {me?.HoTen ?? req.UserName}, Mã thẻ: {me?.MaThe ?? "N/A"}, Hạng: {me?.HangThanhVien ?? "Silver"}
                - Gói hiện tại: {me?.TenGoi ?? "Chưa đăng ký"}, Còn lại: {daysLeft} ngày (HSD: {me?.NgayHetHan?.ToString("dd/MM/yyyy") ?? "Chưa có"})
                - HLV phụ trách: {me?.TenHlv ?? "Tự tập"}, Điểm tích lũy: {me?.DiemTichLuy ?? 0:N0} pts, Chuyên cần 30 ngày: {me?.SoBuoi30Ngay ?? 0} buổi
                - Lịch tập của tôi & lớp GroupX: {schedText}
                - Bảng giá gói tập: {pkgText}

                Câu hỏi của Hội viên: {question}
                """;
        }

        var highRiskText = string.Join("; ", mlSummary.MemberPredictions
            .Where(m => m.RiskLevel == "Cao")
            .Take(5)
            .Select(m => $"{m.HoTen} (xác suất bỏ tập {m.ChurnProbabilityPercent}%, {m.SoNgayChuaTap} ngày chưa tập, còn {m.NgayConLai} ngày gói)"));
        var ptText = string.Join("; ", trainers.Select(t => $"{t.HoTen} ({t.ChuyenMon}, {t.KinhNghiemNam} năm)"));
        var allSchedText = string.Join("; ", schedules.Take(5).Select(s => $"{s.TieuDe} - HLV {s.TenHlv} ({s.ThoiGian})"));

        return $"""
            Bạn là Trợ lý AI Quản lý Phòng Gym Vertix Fitness dành cho Quản trị viên (Admin). Trả lời bằng tiếng Việt ngắn gọn, rõ ràng, chuyên nghiệp dựa trên dữ liệu thực tế sau:
            - Tổng hội viên: {overview.TongHoiVien} (Hoạt động: {overview.HoiVienHoatDong}, Sắp hết hạn: {overview.SapHetHanCount}, Check-in hôm nay: {overview.CheckInHomNay})
            - Doanh thu tháng hiện tại: {overview.DoanhThuThangNay:N0} VNĐ
            - Dự báo ML.NET tháng tới: {mlSummary.PredictedNextMonthRevenue:N0} VNĐ ({mlSummary.ForecastGrowthPercent:+0.0;-0.0;0}%)
            - Hội viên nguy cơ bỏ tập cao (ML.NET): {(string.IsNullOrEmpty(highRiskText) ? "Không có" : highRiskText)}
            - Gói tập: {pkgText}
            - Huấn luyện viên: {ptText}
            - Lịch tập gần nhất: {allSchedText}

            Câu hỏi Quản trị viên: {question}
            """;
    }

    private async Task<(string? Reply, string? ErrorReason)> TryCallGeminiAsync(string apiKey, string systemPrompt)
    {
        try
        {
            var model = _config["Gemini:Model"] ?? "gemini-2.5-flash";
            var url = $"https://generativelanguage.googleapis.com/v1beta/models/{model}:generateContent";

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

    private static string BuildAdminOfflineReply(
        string intent,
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
                string.Join("\n", packages.Select(p => $"• **{p.TenGoi}**: {p.Gia:N0} đ / {p.ThoiHanNgay} ngày (+{p.DiemThuong} điểm, {p.SoBuoiPt} buổi HLV)")),
            "PT_SCHEDULE" or "TRAINER_CLIENTS" =>
                "🏋️ **Đội ngũ HLV & Lịch tập gần nhất**:\n" +
                string.Join("\n", trainers.Select(t => $"• HLV **{t.HoTen}** — {t.ChuyenMon} ({t.KinhNghiemNam} năm KN)")) +
                "\n\n📅 **Lịch sắp tới**:\n" +
                string.Join("\n", schedules.Take(4).Select(s => $"• {s.TieuDe} ({s.ThoiGian} — {s.PhongTap})")),
            "REWARDS_POINTS" =>
                "🏆 **Chương trình Khách hàng Thân thiết (Rewards Program)**:\n" +
                "• Check-in QR nhận **+50 điểm**; gia hạn gói được nhân **1.5x (Gold)** và **2x (Platinum)**.\n" +
                "• Quản trị viên có thể theo dõi và quy đổi ưu đãi trực tiếp trong mục **Rewards**.",
            "WORKOUT_ADVICE" => BuildWorkoutAdviceText(),
            _ =>
                $"🤖 **Trợ lý Quản trị Vertix Gym** (SQL Server & ML.NET):\n" +
                $"• CLB hiện có **{overview.TongHoiVien} hội viên** (**{overview.HoiVienHoatDong}** đang hoạt động, **{overview.CheckInHomNay}** lượt check-in hôm nay).\n" +
                $"• Doanh thu tháng hiện tại: **{overview.DoanhThuThangNay:N0} đ** • Dự báo tháng tới: **{mlSummary.PredictedNextMonthRevenue:N0} đ**.\n" +
                $"• ML.NET phát hiện **{mlSummary.HighRiskCount} hội viên** có nguy cơ nghỉ tập cao cần chăm sóc."
        };
    }

    private static string BuildTrainerOfflineReply(
        string intent,
        ChatAskRequest req,
        List<HoiVien> members,
        MlDashboardSummaryDto mlSummary,
        List<HuanLuyenVien> trainers,
        List<LichTapItem> schedules)
    {
        var myHlv = req.MaHlv.HasValue ? trainers.FirstOrDefault(t => t.MaHlv == req.MaHlv.Value) : null;
        var myName = myHlv?.HoTen ?? req.UserName ?? "HLV";
        var myTrainees = req.MaHlv.HasValue ? members.Where(m => m.MaHlv == req.MaHlv.Value).ToList() : new List<HoiVien>();
        var myTraineeIds = myTrainees.Select(m => m.MaHv).ToHashSet();
        var mySchedules = req.MaHlv.HasValue ? schedules.Where(s => s.MaHlv == req.MaHlv.Value).ToList() : new List<LichTapItem>();
        var myRisks = mlSummary.MemberPredictions.Where(p => myTraineeIds.Contains(p.MaHv)).ToList();

        return intent switch
        {
            "PT_SCHEDULE" => mySchedules.Count == 0
                ? $"📅 HLV **{myName}** hiện chưa có lịch dạy nào được phân công."
                : $"📅 **Lịch dạy của HLV {myName} ({mySchedules.Count} buổi)**:\n" +
                  string.Join("\n", mySchedules.Select(s => $"• **{s.TieuDe}** — {s.ThoiGian} | {s.PhongTap} | HV: {s.TenHoiVien ?? "Lớp GroupX"} ({s.TrangThai})")),
            "TRAINER_CLIENTS" or "CHURN_RISK" => myTrainees.Count == 0
                ? $"👥 HLV **{myName}** hiện chưa có học viên 1-1 nào được phân công."
                : FormatTrainerClientsReply(myName, myTrainees, myRisks),
            "WORKOUT_ADVICE" =>
                $"💪 **Gợi ý khung giáo án HLV 1-1 cho HLV {myName}**:\n" + BuildWorkoutAdviceText(),
            "REVENUE_FORECAST" =>
                "🔒 Số liệu tài chính và dự báo doanh thu tổng chỉ hiển thị cho **Quản trị viên (Admin)**.\n" +
                $"Bạn có thể hỏi về **lịch dạy**, **học viên đang phụ trách** ({myTrainees.Count} người) hoặc **gợi ý giáo án**!",
            _ =>
                $"🏋️ **Trợ lý HLV AI dành cho HLV {myName}**:\n" +
                $"• Bạn đang phụ trách **{myTrainees.Count} học viên** và có **{mySchedules.Count} buổi dạy** trong lịch.\n" +
                $"• Bạn có thể bấm nhanh các gợi ý phía trên để xem *Lịch dạy*, *Học viên phụ trách*, *Cảnh báo chuyên cần* hoặc *Giáo án tăng cơ/giảm mỡ*."
        };
    }

    private static string BuildMemberOfflineReply(
        string intent,
        ChatAskRequest req,
        List<HoiVien> members,
        List<GoiTap> packages,
        List<HuanLuyenVien> trainers,
        List<LichTapItem> schedules)
    {
        var me = req.MaHv.HasValue ? members.FirstOrDefault(m => m.MaHv == req.MaHv.Value) : null;
        var myName = me?.HoTen ?? req.UserName ?? "Hội viên";
        var daysLeft = me?.NgayHetHan is DateTime exp ? (int)(exp.Date - DateTime.Today).TotalDays : 0;
        var mySchedules = req.MaHv.HasValue
            ? schedules.Where(s => s.MaHv == req.MaHv.Value || !s.MaHv.HasValue).ToList()
            : schedules.Where(s => !s.MaHv.HasValue).ToList();

        return intent switch
        {
            "MY_PROFILE" or "REWARDS_POINTS" => me == null
                ? "Không tìm thấy hồ sơ hội viên của bạn."
                : $"🏅 **Hồ sơ Hội viên & Điểm thưởng — {me.HoTen}**:\n" +
                  $"• Mã thẻ: **{me.MaThe}** • Hạng: **{me.HangThanhVien}**\n" +
                  $"• Gói hiện tại: **{me.TenGoi ?? "Chưa đăng ký"}** (HSD: {me.NgayHetHan?.ToString("dd/MM/yyyy") ?? "Chưa có"} — còn **{Math.Max(0, daysLeft)} ngày**)\n" +
                  $"• HLV phụ trách: **{me.TenHlv ?? "Tự tập linh hoạt"}** • Chuyên cần 30 ngày: **{me.SoBuoi30Ngay} buổi**\n" +
                  $"• Điểm tích lũy hiện có: **{me.DiemTichLuy:N0} pts** (vào tab **Rewards** để đổi quà/buổi tập HLV ngay!).",
            "PT_SCHEDULE" => mySchedules.Count == 0
                ? $"📅 Bạn ({myName}) hiện chưa có lịch tập nào. Vào mục **HLV & Lịch** để đặt buổi tập cùng HLV nhé!"
                : $"📅 **Lịch tập cá nhân & Lớp GroupX của {myName}**:\n" +
                  string.Join("\n", mySchedules.Take(5).Select(s => $"• **{s.TieuDe}** — HLV {s.TenHlv} | {s.ThoiGian} ({s.PhongTap} — {s.TrangThai})")),
            "PACKAGE_INFO" =>
                "💳 **Các gói tập hiện có tại Vertix Club (có thể đăng ký/gia hạn ngay ở mục Gói tập)**:\n" +
                string.Join("\n", packages.Select(p => $"• **{p.TenGoi}**: {p.Gia:N0} đ / {p.ThoiHanNgay} ngày ({p.SoBuoiPt} buổi HLV, +{p.DiemThuong} điểm)")) +
                (me != null ? $"\n✨ Hạng **{me.HangThanhVien}** của bạn sẽ được áp dụng ưu đãi tích điểm khi gia hạn!" : ""),
            "WORKOUT_ADVICE" => BuildWorkoutAdviceText(),
            "REVENUE_FORECAST" or "CHURN_RISK" =>
                $"🔒 Thống kê doanh thu & phân tích vận hành chỉ dành cho **Quản trị viên (Admin)**.\n" +
                $"👉 Với tài khoản của **{myName}**, mình có thể hỗ trợ xem **thẻ & điểm thưởng**, **lịch tập sắp tới**, **tư vấn gia hạn gói** và **lịch tập/dinh dưỡng cá nhân**!",
            _ =>
                $"👋 **Xin chào {myName}!** Mình là Trợ lý Cá nhân Vertix Club:\n" +
                (me != null
                    ? $"• Thẻ **{me.MaThe}** ({me.HangThanhVien}) • Gói **{me.TenGoi ?? "Chưa đăng ký"}** (còn {Math.Max(0, daysLeft)} ngày) • **{me.DiemTichLuy:N0} điểm**.\n"
                    : "") +
                "• Bạn có thể hỏi về: *thẻ & điểm thưởng của tôi*, *lịch tập sắp tới*, *tư vấn gói tập* hoặc *lịch tập tăng cơ/giảm mỡ*."
        };
    }

    private static string FormatTrainerClientsReply(string trainerName, List<HoiVien> trainees, List<MemberChurnResultDto> risks)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"👥 **Học viên do HLV {trainerName} phụ trách ({trainees.Count} người)**:");
        foreach (var hv in trainees.OrderByDescending(x => x.SoNgayChuaTap))
        {
            var r = risks.FirstOrDefault(x => x.MaHv == hv.MaHv);
            var riskTag = r != null ? $" | Rủi ro bỏ tập: **{r.RiskLevel} ({r.ChurnProbabilityPercent}%)**" : "";
            sb.AppendLine($"• **{hv.HoTen}** ({hv.TenGoi ?? "Chưa đăng ký"}) — {hv.SoBuoi30Ngay} buổi/30d, vắng {hv.SoNgayChuaTap} ngày{riskTag}");
        }
        return sb.ToString().Trim();
    }

    private static string BuildWorkoutAdviceText() =>
        "💪 **Gợi ý lịch tập chuẩn 4 buổi/tuần (Tăng cơ & Giảm mỡ)**:\n" +
        "• **Thứ 2 (Push)**: Ngực – Vai – Tay sau + 15p Cardio đi bộ dốc.\n" +
        "• **Thứ 3 (Pull)**: Lưng xô – Tay trước – Core.\n" +
        "• **Thứ 5 (Legs)**: Squat, Romanian Deadlift, Leg Press, Bắp chân.\n" +
        "• **Thứ 7 (Conditioning)**: Full Body HIIT / Boxing đốt mỡ.\n" +
        "• **Dinh dưỡng**: Ngủ đủ 7–8 tiếng, nạp 1.6g–2g protein/kg cân nặng và uống 2.5–3L nước/ngày.";

    private static string FormatChurnReply(MlDashboardSummaryDto ml)
    {
        var topRisk = ml.MemberPredictions.Take(5).ToList();
        var sb = new StringBuilder();
        sb.AppendLine($"⚠️ **Phân tích Nguy cơ Bỏ tập (ML.NET Binary Classification)**: Có **{ml.HighRiskCount} hội viên** rủi ro cao:");
        foreach (var item in topRisk)
        {
            sb.AppendLine($"• **{item.HoTen}** ({item.TenGoi}): **{item.ChurnProbabilityPercent}%** ({item.RiskLevel}) — {item.SoNgayChuaTap} ngày chưa tập, còn {item.NgayConLai} ngày gói. 👉 *{item.Recommendation}*");
        }
        return sb.ToString().Trim();
    }
}
