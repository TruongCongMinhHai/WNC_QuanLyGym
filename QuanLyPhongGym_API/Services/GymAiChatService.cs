using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using QuanLyPhongGym_API.Data;
using QuanLyPhongGym_API.Models;

namespace QuanLyPhongGym_API.Services;

/// <summary>
/// Chatbot AI Gym phân quyền theo 3 vai trò (Admin / Trainer / Member):
/// Nạp ngữ cảnh dữ liệu SQL Server + ML.NET đầy đủ theo đúng phạm vi vai trò vào Gemini API (hỗ trợ hội thoại nhiều lượt);
/// tự động fallback sang xử lý dữ liệu SQL + phân loại Intent ML.NET offline nếu chưa có API key hoặc Gemini lỗi.
/// </summary>
public class GymAiChatService
{
    private static readonly string[] FallbackGeminiModels =
    [
        "gemini-2.5-flash-lite",
        "gemini-3.5-flash-lite"
    ];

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
                    "Trainer" => "Bạn hãy nhập câu hỏi (ví dụ: 'Hôm nay tôi có buổi dạy nào?', 'Danh sách học viên tôi đang phụ trách?', hoặc 'Gợi ý giáo án tăng cơ giảm mỡ').",
                    "Member" => "Bạn hãy nhập câu hỏi (ví dụ: 'Hôm nay có lớp tập nào?', 'Thẻ và điểm thưởng của tôi?', hoặc 'Gợi ý lịch tập cho người mới').",
                    _ => "Bạn hãy nhập câu hỏi bất kỳ (ví dụ: 'Hôm nay có buổi tập nào?', 'Hội viên nào sắp hết hạn?', 'Doanh thu tháng này bao nhiêu?')."
                },
                EngineUsed = "System",
                DetectedIntent = "EMPTY"
            };
        }

        var tMembers = _db.GetAllHoiVienAsync();
        var tPackages = _db.GetAllGoiTapAsync();
        var tTrainers = _db.GetAllHlvAsync();
        var tSchedules = _db.GetLichTapAsync();
        await Task.WhenAll(tMembers, tPackages, tTrainers, tSchedules);

        var members = tMembers.Result;
        var packages = tPackages.Result;
        var trainers = tTrainers.Result;
        var schedules = tSchedules.Result;
        var overview = await _db.GetOverviewAsync(members);
        var mlSummary = _ml.Analyze(members, overview.BieuDoDoanhThu);
        var detectedIntent = _ml.ClassifyIntent(question);

        var invoices = role is "Admin" or "Member" ? await _db.GetHoaDonAsync() : new List<HoaDon>();
        var pointHistory = role == "Member" && req.MaHv.HasValue
            ? await _db.GetLichSuDiemAsync(req.MaHv.Value)
            : new List<LichSuDiem>();

        var apiKey = ResolveApiKey(req.GeminiApiKey);
        string? geminiFallbackNote = null;

        if (!string.IsNullOrWhiteSpace(apiKey))
        {
            var systemInstruction = BuildRoleScopedSystemInstruction(
                role, req, members, overview, mlSummary, packages, trainers, schedules, invoices, pointHistory);

            var (geminiReply, modelUsed, errorReason) = await TryCallGeminiAsync(apiKey, systemInstruction, req.History, question);
            if (!string.IsNullOrWhiteSpace(geminiReply))
            {
                return new ChatAskResponse
                {
                    Reply = geminiReply,
                    EngineUsed = $"Gemini AI ({modelUsed} • {role}) + Live SQL & ML.NET",
                    DetectedIntent = detectedIntent
                };
            }
            geminiFallbackNote = errorReason;
        }

        var offlineReply = role switch
        {
            "Trainer" => BuildTrainerOfflineReply(detectedIntent, question, req, members, overview.HoatDongGanDay, mlSummary, trainers, schedules),
            "Member" => BuildMemberOfflineReply(detectedIntent, question, req, members, packages, trainers, schedules, pointHistory),
            _ => BuildAdminOfflineReply(detectedIntent, question, members, overview, mlSummary, packages, trainers, schedules)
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

    private string? ResolveApiKey(string? requestKey)
    {
        if (!string.IsNullOrWhiteSpace(requestKey)) return requestKey.Trim();
        if (!string.IsNullOrWhiteSpace(_config["Gemini:ApiKey"])) return _config["Gemini:ApiKey"]!.Trim();
        var env = Environment.GetEnvironmentVariable("GEMINI_API_KEY");
        return string.IsNullOrWhiteSpace(env) ? null : env.Trim();
    }

    private static string NormalizeRole(string? role)
    {
        if (string.Equals(role, "Trainer", StringComparison.OrdinalIgnoreCase)) return "Trainer";
        if (string.Equals(role, "Member", StringComparison.OrdinalIgnoreCase)) return "Member";
        return "Admin";
    }

    private static string GetVietnameseWeekday(DateTime dt) => dt.DayOfWeek switch
    {
        DayOfWeek.Monday => "Thứ 2",
        DayOfWeek.Tuesday => "Thứ 3",
        DayOfWeek.Wednesday => "Thứ 4",
        DayOfWeek.Thursday => "Thứ 5",
        DayOfWeek.Friday => "Thứ 6",
        DayOfWeek.Saturday => "Thứ 7",
        _ => "Chủ nhật"
    };

    private static string FormatScheduleLine(LichTapItem s)
    {
        var participant = string.IsNullOrWhiteSpace(s.TenHoiVien) ? "Lớp GroupX mở nhiều người" : $"Hội viên: {s.TenHoiVien}";
        return $"[#{s.MaLich}] {s.TieuDe} | Thời gian: {s.ThoiGian} | Phòng: {s.PhongTap} | HLV: {s.TenHlv ?? "Chưa gán"} | {participant} | Trạng thái: {s.TrangThai}";
    }

    private static string FormatMemberLine(HoiVien m, MemberChurnResultDto? risk)
    {
        var exp = m.NgayHetHan?.ToString("dd/MM/yyyy") ?? "Chưa có";
        var riskText = risk != null ? $", Rủi ro ML: {risk.RiskLevel} ({risk.ChurnProbabilityPercent}%)" : "";
        return $"[#{m.MaHv}] {m.HoTen} | Thẻ: {m.MaThe} | Hạng: {m.HangThanhVien} | Trạng thái: {m.TrangThai} | Gói: {m.TenGoi ?? "Chưa đăng ký"} (HSD: {exp}) | HLV: {m.TenHlv ?? "Tự tập"} | Điểm: {m.DiemTichLuy:N0} | Chuyên cần 30d: {m.SoBuoi30Ngay} buổi, vắng {m.SoNgayChuaTap} ngày{riskText}";
    }

    private static string BuildRoleScopedSystemInstruction(
        string role,
        ChatAskRequest req,
        List<HoiVien> members,
        DashboardOverviewDto overview,
        MlDashboardSummaryDto mlSummary,
        List<GoiTap> packages,
        List<HuanLuyenVien> trainers,
        List<LichTapItem> schedules,
        List<HoaDon> invoices,
        List<LichSuDiem> pointHistory)
    {
        var now = DateTime.Now;
        var todayHeader = $"Thời gian hệ thống hiện tại: {GetVietnameseWeekday(now)}, ngày {now:dd/MM/yyyy HH:mm}.";
        var pkgText = string.Join("\n", packages.Select(p =>
            $"- [#{p.MaGoi}] {p.TenGoi}: {p.Gia:N0}đ / {p.ThoiHanNgay} ngày | {p.SoBuoiPt} buổi HLV | +{p.DiemThuong} điểm | {p.MoTa}"));
        var ptText = string.Join("\n", trainers.Select(t =>
            $"- [#{t.MaHlv}] {t.HoTen} | Chuyên môn: {t.ChuyenMon} | KN: {t.KinhNghiemNam} năm | SĐT: {t.Sdt} | {t.TrangThai}"));

        const string commonGuidance = """
            Quy tắc trả lời ("hỏi gì đáp nấy"):
            1. Trả lời tự nhiên, chính xác bằng tiếng Việt cho MỌI câu hỏi: từ tra cứu dữ liệu thực tế phòng gym đến tư vấn tập luyện, dinh dưỡng, gợi ý giáo án, chăm sóc hội viên hay vận hành CLB.
            2. Khi câu hỏi liên quan đến dữ liệu trong hệ thống (ví dụ "hôm nay có buổi tập nào", thông tin hội viên, check-in, gói tập, HLV, doanh thu, điểm thưởng...), PHẢI kiểm tra toàn bộ danh sách dữ liệu bên dưới và liệt kê ĐẦY ĐỦ các mục khớp (ghi rõ tên, giờ, phòng, HLV, trạng thái).
            3. Tuyệt đối KHÔNG bịa đặt dữ liệu SQL không có trong ngữ cảnh. Nếu dữ liệu hệ thống không có mục người dùng hỏi, hãy nói rõ là hiện chưa có dữ liệu đó trong hệ thống.
            4. Trình bày gọn, rõ ràng (dùng gạch đầu dòng khi liệt kê nhiều mục).
            """;

        if (role == "Trainer")
        {
            var myHlv = req.MaHlv.HasValue ? trainers.FirstOrDefault(t => t.MaHlv == req.MaHlv.Value) : null;
            var myTrainees = req.MaHlv.HasValue ? members.Where(m => m.MaHlv == req.MaHlv.Value).ToList() : new List<HoiVien>();
            var myTraineeIds = myTrainees.Select(m => m.MaHv).ToHashSet();
            var riskById = mlSummary.MemberPredictions.ToDictionary(p => p.MaHv);
            var mySchedules = req.MaHlv.HasValue
                ? schedules.Where(s => s.MaHlv == req.MaHlv.Value || !s.MaHv.HasValue).ToList()
                : schedules.Where(s => !s.MaHv.HasValue).ToList();
            var myCheckIns = overview.HoatDongGanDay.Where(c => myTraineeIds.Contains(c.MaHv)).Take(20).ToList();

            var traineeText = myTrainees.Count == 0
                ? "(Chưa có học viên nào được gán)"
                : string.Join("\n", myTrainees.Select(m => "- " + FormatMemberLine(m, riskById.GetValueOrDefault(m.MaHv))));
            var schedText = mySchedules.Count == 0
                ? "(Chưa có lịch tập)"
                : string.Join("\n", mySchedules.Select(s => "- " + FormatScheduleLine(s)));
            var ciText = myCheckIns.Count == 0
                ? "(Chưa có lượt check-in gần đây của học viên phụ trách)"
                : string.Join("\n", myCheckIns.Select(c => $"- {c.TenHoiVien} | {c.KhuVuc} | {c.ThoiGian:dd/MM/yyyy HH:mm} | {c.GhiChu}"));

            return $"""
                Bạn là Trợ lý AI dành cho Huấn luyện viên của Vertix Club, đang hỗ trợ HLV {myHlv?.HoTen ?? req.UserName ?? "HLV"} (Chuyên môn: {myHlv?.ChuyenMon ?? "HLV Gym"}).
                {todayHeader}
                {commonGuidance}
                Phạm vi bảo mật của HLV: Chỉ cung cấp thông tin về lịch dạy của HLV, lớp GroupX chung, học viên do HLV phụ trách, gói tập, đội ngũ HLV và kiến thức chuyên môn. KHÔNG tiết lộ doanh thu tổng CLB, hóa đơn hay thông tin học viên của HLV khác.

                === DỮ LIỆU THỰC TẾ ===
                [HỌC VIÊN PHỤ TRÁCH ({myTrainees.Count})]:
                {traineeText}

                [LỊCH DẠY CỦA TÔI & LỚP GROUPX ({mySchedules.Count})]:
                {schedText}

                [CHECK-IN GẦN ĐÂY CỦA HỌC VIÊN PHỤ TRÁCH]:
                {ciText}

                [ĐỘI NGŨ HLV CLB]:
                {ptText}

                [BẢNG GIÁ GÓI TẬP CLB]:
                {pkgText}
                """;
        }

        if (role == "Member")
        {
            var me = req.MaHv.HasValue ? members.FirstOrDefault(m => m.MaHv == req.MaHv.Value) : null;
            var daysLeft = me?.NgayHetHan is DateTime exp ? (int)(exp.Date - DateTime.Today).TotalDays : 0;
            var mySchedules = req.MaHv.HasValue
                ? schedules.Where(s => s.MaHv == req.MaHv.Value || !s.MaHv.HasValue).ToList()
                : schedules.Where(s => !s.MaHv.HasValue).ToList();
            var myCheckIns = req.MaHv.HasValue
                ? overview.HoatDongGanDay.Where(c => c.MaHv == req.MaHv.Value).Take(15).ToList()
                : new List<CheckInItem>();
            var myInvoices = req.MaHv.HasValue
                ? invoices.Where(i => i.MaHv == req.MaHv.Value).Take(10).ToList()
                : new List<HoaDon>();

            var schedText = mySchedules.Count == 0
                ? "(Chưa có lịch tập nào)"
                : string.Join("\n", mySchedules.Select(s => "- " + FormatScheduleLine(s)));
            var ciText = myCheckIns.Count == 0
                ? "(Chưa có lượt check-in gần đây)"
                : string.Join("\n", myCheckIns.Select(c => $"- {c.KhuVuc} | {c.ThoiGian:dd/MM/yyyy HH:mm} | {c.GhiChu}"));
            var invText = myInvoices.Count == 0
                ? "(Chưa có hóa đơn)"
                : string.Join("\n", myInvoices.Select(i => $"- #{i.MaHd} | {i.LoaiGd} | {i.SoTien:N0}đ | {i.NgayTt:dd/MM/yyyy} | {i.PhuongThuc}"));
            var ptHistText = pointHistory.Count == 0
                ? "(Chưa có giao dịch điểm)"
                : string.Join("\n", pointHistory.Take(12).Select(p => $"- {p.TieuDe}: {(p.SoDiem >= 0 ? "+" : "")}{p.SoDiem:N0} pts ({p.NgayGd})"));

            return $"""
                Bạn là Trợ lý Cá nhân AI của Vertix Club đang hỗ trợ Hội viên {me?.HoTen ?? req.UserName ?? "Hội viên"}.
                {todayHeader}
                {commonGuidance}
                Phạm vi bảo mật của Hội viên: Chỉ cung cấp thông tin cá nhân của chính hội viên này, lớp GroupX chung, bảng giá gói tập, đội ngũ HLV và tư vấn tập luyện/dinh dưỡng. KHÔNG tiết lộ doanh thu CLB hay dữ liệu cá nhân của hội viên khác.

                === HỒ SƠ CỦA TÔI ===
                - Họ tên: {me?.HoTen ?? req.UserName} | Mã thẻ: {me?.MaThe ?? "N/A"} | Hạng: {me?.HangThanhVien ?? "Silver"} | Trạng thái: {me?.TrangThai ?? "Hoạt động"}
                - Gói hiện tại: {me?.TenGoi ?? "Chưa đăng ký"} | HSD: {me?.NgayHetHan?.ToString("dd/MM/yyyy") ?? "Chưa có"} (còn {Math.Max(0, daysLeft)} ngày)
                - HLV phụ trách: {me?.TenHlv ?? "Tự tập linh hoạt"} | Điểm tích lũy: {me?.DiemTichLuy ?? 0:N0} pts | Chuyên cần 30 ngày: {me?.SoBuoi30Ngay ?? 0} buổi

                [LỊCH TẬP CỦA TÔI & LỚP GROUPX ({mySchedules.Count})]:
                {schedText}

                [LỊCH SỬ CHECK-IN GẦN ĐÂY CỦA TÔI]:
                {ciText}

                [HÓA ĐƠN CỦA TÔI]:
                {invText}

                [LỊCH SỬ ĐIỂM REWARDS]:
                {ptHistText}

                [ĐỘI NGŨ HLV CLB]:
                {ptText}

                [BẢNG GIÁ GÓI TẬP CLB]:
                {pkgText}
                """;
        }

        // Admin: toàn quyền dữ liệu vận hành CLB
        var riskMap = mlSummary.MemberPredictions.ToDictionary(p => p.MaHv);
        var allMembersText = string.Join("\n", members.Select(m => "- " + FormatMemberLine(m, riskMap.GetValueOrDefault(m.MaHv))));
        var allSchedulesText = schedules.Count == 0
            ? "(Chưa có lịch tập)"
            : string.Join("\n", schedules.Select(s => "- " + FormatScheduleLine(s)));
        var recentCheckInsText = overview.HoatDongGanDay.Count == 0
            ? "(Chưa có lượt check-in)"
            : string.Join("\n", overview.HoatDongGanDay.Take(25).Select(c =>
                $"- {c.TenHoiVien} ({c.HangThanhVien}) | {c.KhuVuc} | {c.ThoiGian:dd/MM/yyyy HH:mm} | {c.GhiChu}"));
        var monthlyRevText = string.Join("\n", overview.BieuDoDoanhThu.Select(b =>
            $"- Tháng {b.NhanThang} ({b.ThangNam}): {b.DoanhThu:N0}đ | {b.SoCheckIn} lượt check-in"));
        var recentInvoicesText = string.Join("\n", invoices.Take(20).Select(i =>
            $"- [#{i.MaHd}] {i.TenHoiVien} | {i.LoaiGd} | {i.SoTien:N0}đ | {i.NgayTt:dd/MM/yyyy HH:mm} | {i.PhuongThuc}"));

        return $"""
            Bạn là Trợ lý AI Quản lý Phòng Gym Vertix Club dành cho Quản trị viên (Admin).
            {todayHeader}
            {commonGuidance}

            === TỔNG QUAN VẬN HÀNH & ML.NET ===
            - Tổng hội viên: {overview.TongHoiVien} (Hoạt động: {overview.HoiVienHoatDong}, Sắp hết hạn <=10 ngày: {overview.SapHetHanCount}, Check-in hôm nay: {overview.CheckInHomNay})
            - Doanh thu tháng hiện tại: {overview.DoanhThuThangNay:N0}đ (Tăng trưởng so với tháng trước: {overview.TiLeTangTruong:+0.0;-0.0;0}%)
            - Dự báo ML.NET tháng tới: {mlSummary.PredictedNextMonthRevenue:N0}đ ({mlSummary.ForecastGrowthPercent:+0.0;-0.0;0}%) | Số hội viên rủi ro bỏ tập cao: {mlSummary.HighRiskCount}

            [TẤT CẢ LỊCH TẬP PT & LỚP GROUPX ({schedules.Count} buổi)]:
            {allSchedulesText}

            [DANH SÁCH HỘI VIÊN ({members.Count} người)]:
            {allMembersText}

            [ĐỘI NGŨ HUẤN LUYỆN VIÊN ({trainers.Count} người)]:
            {ptText}

            [BẢNG GIÁ GÓI TẬP ({packages.Count} gói)]:
            {pkgText}

            [CHECK-IN GẦN ĐÂY (25 lượt mới nhất)]:
            {recentCheckInsText}

            [DOANH THU 6 THÁNG]:
            {monthlyRevText}

            [HÓA ĐƠN GẦN ĐÂY (20 chứng từ mới nhất)]:
            {recentInvoicesText}
            """;
    }

    private async Task<(string? Reply, string? ModelUsed, string? ErrorReason)> TryCallGeminiAsync(
        string apiKey,
        string systemInstruction,
        List<ChatHistoryItem>? history,
        string currentQuestion)
    {
        var configuredModel = string.IsNullOrWhiteSpace(_config["Gemini:Model"])
            ? "gemini-2.5-flash"
            : _config["Gemini:Model"]!.Trim();

        var candidateModels = new List<string> { configuredModel };
        foreach (var fb in FallbackGeminiModels)
        {
            if (!candidateModels.Contains(fb, StringComparer.OrdinalIgnoreCase))
                candidateModels.Add(fb);
        }

        var contents = new List<object>();
        if (history != null && history.Count > 0)
        {
            foreach (var turn in history.Where(h => !string.IsNullOrWhiteSpace(h.Text)).TakeLast(10))
            {
                var turnRole = string.Equals(turn.Role, "model", StringComparison.OrdinalIgnoreCase) ? "model" : "user";
                contents.Add(new
                {
                    role = turnRole,
                    parts = new[] { new { text = turn.Text.Trim() } }
                });
            }
        }
        contents.Add(new
        {
            role = "user",
            parts = new[] { new { text = currentQuestion } }
        });

        var payload = new
        {
            systemInstruction = new
            {
                parts = new[] { new { text = systemInstruction } }
            },
            contents,
            generationConfig = new
            {
                temperature = 0.4,
                maxOutputTokens = 1200
            }
        };

        string? lastError = null;
        foreach (var model in candidateModels)
        {
            var (reply, retryOtherModel, errorReason) = await SendGeminiRequestAsync(apiKey, model, payload);
            if (!string.IsNullOrWhiteSpace(reply))
                return (reply, model, null);

            lastError = errorReason;
            if (!retryOtherModel)
                break;
        }

        return (null, null, lastError);
    }

    private async Task<(string? Reply, bool RetryOtherModel, string? ErrorReason)> SendGeminiRequestAsync(
        string apiKey,
        string model,
        object payload)
    {
        try
        {
            var url = $"https://generativelanguage.googleapis.com/v1beta/models/{model}:generateContent";
            using var request = new HttpRequestMessage(HttpMethod.Post, url)
            {
                Content = JsonContent.Create(payload)
            };
            request.Headers.Add("x-goog-api-key", apiKey);

            using var resp = await _http.SendAsync(request);
            var rawBody = await resp.Content.ReadAsStringAsync();

            if (!resp.IsSuccessStatusCode)
            {
                var apiMsg = ExtractGeminiErrorMessage(rawBody);
                bool canRetryModel = resp.StatusCode == HttpStatusCode.NotFound
                    || (resp.StatusCode == HttpStatusCode.BadRequest && apiMsg.Contains("model", StringComparison.OrdinalIgnoreCase))
                    || (resp.StatusCode == HttpStatusCode.Forbidden && apiMsg.Contains("model", StringComparison.OrdinalIgnoreCase));

                var reason = string.IsNullOrWhiteSpace(apiMsg)
                    ? $"Gemini HTTP {(int)resp.StatusCode}"
                    : $"Gemini HTTP {(int)resp.StatusCode}: {apiMsg}";
                return (null, canRetryModel, reason);
            }

            using var doc = JsonDocument.Parse(rawBody);
            if (doc.RootElement.TryGetProperty("candidates", out var cands) && cands.GetArrayLength() > 0)
            {
                var candidate = cands[0];
                if (candidate.TryGetProperty("content", out var content) &&
                    content.TryGetProperty("parts", out var parts) &&
                    parts.GetArrayLength() > 0)
                {
                    var sb = new StringBuilder();
                    foreach (var p in parts.EnumerateArray())
                    {
                        if (p.TryGetProperty("text", out var t))
                            sb.Append(t.GetString());
                    }
                    var text = sb.ToString().Trim();
                    if (!string.IsNullOrWhiteSpace(text))
                        return (text, false, null);
                }
            }
            return (null, false, "Gemini không trả về nội dung");
        }
        catch (TaskCanceledException)
        {
            return (null, false, "Gemini timeout");
        }
        catch
        {
            return (null, false, "Không kết nối được Gemini");
        }
    }

    private static string ExtractGeminiErrorMessage(string rawBody)
    {
        if (string.IsNullOrWhiteSpace(rawBody)) return "";
        try
        {
            using var doc = JsonDocument.Parse(rawBody);
            if (doc.RootElement.TryGetProperty("error", out var err) &&
                err.TryGetProperty("message", out var msg))
            {
                var s = msg.GetString() ?? "";
                return s.Length > 120 ? s[..120] : s;
            }
        }
        catch
        {
            // Bỏ qua lỗi parse JSON phản hồi lỗi
        }
        return "";
    }

    private static List<LichTapItem> FilterSchedulesByQuestion(string question, List<LichTapItem> schedules, out string? filterLabel)
    {
        var q = question.ToLowerInvariant();
        if (q.Contains("hôm nay"))
        {
            filterLabel = "hôm nay";
            return schedules.Where(s => s.ThoiGian.Contains("hôm nay", StringComparison.OrdinalIgnoreCase)).ToList();
        }
        if (q.Contains("ngày mai"))
        {
            filterLabel = "ngày mai";
            return schedules.Where(s => s.ThoiGian.Contains("ngày mai", StringComparison.OrdinalIgnoreCase)).ToList();
        }
        if (q.Contains("đang diễn ra"))
        {
            filterLabel = "đang diễn ra";
            return schedules.Where(s => s.TrangThai.Equals("Đang diễn ra", StringComparison.OrdinalIgnoreCase)).ToList();
        }
        foreach (var day in new[] { "thứ 2", "thứ 3", "thứ 4", "thứ 5", "thứ 6", "thứ 7", "chủ nhật" })
        {
            if (q.Contains(day))
            {
                filterLabel = day;
                return schedules.Where(s => s.ThoiGian.Contains(day, StringComparison.OrdinalIgnoreCase)).ToList();
            }
        }

        filterLabel = null;
        return schedules;
    }

    private static bool IsScheduleQuestion(string question, string intent)
    {
        if (intent == "PT_SCHEDULE") return true;
        var q = question.ToLowerInvariant();
        return q.Contains("buổi tập") || q.Contains("lịch tập") || q.Contains("lịch dạy")
            || q.Contains("hôm nay") || q.Contains("ngày mai") || q.Contains("lớp nào") || q.Contains("ai dạy");
    }

    private static string BuildScheduleOfflineText(string title, List<LichTapItem> items, string? filterLabel)
    {
        if (items.Count == 0)
        {
            return filterLabel != null
                ? $"📅 Hiện không có buổi tập nào khớp với **{filterLabel}**."
                : "📅 Hiện chưa có buổi tập nào trong lịch.";
        }

        var header = filterLabel != null
            ? $"📅 **{title} ({filterLabel} — {items.Count} buổi)**:"
            : $"📅 **{title} ({items.Count} buổi)**:";
        return header + "\n" + string.Join("\n", items.Select(s =>
            $"• **{s.TieuDe}** — {s.ThoiGian} | {s.PhongTap} | HLV {s.TenHlv} | {(s.TenHoiVien ?? "Lớp GroupX")} (*{s.TrangThai}*)"));
    }

    private static string BuildAdminOfflineReply(
        string intent,
        string question,
        List<HoiVien> members,
        DashboardOverviewDto overview,
        MlDashboardSummaryDto mlSummary,
        List<GoiTap> packages,
        List<HuanLuyenVien> trainers,
        List<LichTapItem> schedules)
    {
        var q = question.ToLowerInvariant();
        if (IsScheduleQuestion(question, intent))
        {
            var matched = FilterSchedulesByQuestion(question, schedules, out var label);
            return BuildScheduleOfflineText("Lịch tập Vertix Club", matched, label);
        }

        if (q.Contains("sắp hết hạn") || q.Contains("hết hạn"))
        {
            var expiring = members.Where(m => m.TrangThai is "Sắp hết hạn" or "Hết hạn").ToList();
            if (expiring.Count == 0)
                return "✅ Hiện tại không có hội viên nào sắp hết hạn hoặc đã hết hạn.";
            return $"⚠️ **Hội viên Sắp hết hạn / Hết hạn ({expiring.Count} người)**:\n" +
                   string.Join("\n", expiring.Select(m =>
                       $"• **{m.HoTen}** ({m.MaThe}) — {m.TrangThai} | HSD: {m.NgayHetHan?.ToString("dd/MM/yyyy") ?? "Chưa có"} | Gói: {m.TenGoi ?? "Chưa đăng ký"}"));
        }

        if (q.Contains("check-in") || q.Contains("vào cổng"))
        {
            var recent = overview.HoatDongGanDay.Take(8).ToList();
            return $"🚪 **Check-in hôm nay: {overview.CheckInHomNay} lượt** • **Gần nhất ({recent.Count} lượt)**:\n" +
                   string.Join("\n", recent.Select(c => $"• **{c.TenHoiVien}** — {c.KhuVuc} ({c.ThoiGian:dd/MM HH:mm})"));
        }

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
            "TRAINER_CLIENTS" =>
                "🏋️ **Đội ngũ Huấn luyện viên Vertix Club**:\n" +
                string.Join("\n", trainers.Select(t => $"• HLV **{t.HoTen}** — {t.ChuyenMon} ({t.KinhNghiemNam} năm KN • {t.Sdt})")),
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
        string question,
        ChatAskRequest req,
        List<HoiVien> members,
        List<CheckInItem> checkIns,
        MlDashboardSummaryDto mlSummary,
        List<HuanLuyenVien> trainers,
        List<LichTapItem> schedules)
    {
        var myHlv = req.MaHlv.HasValue ? trainers.FirstOrDefault(t => t.MaHlv == req.MaHlv.Value) : null;
        var myName = myHlv?.HoTen ?? req.UserName ?? "HLV";
        var myTrainees = req.MaHlv.HasValue ? members.Where(m => m.MaHlv == req.MaHlv.Value).ToList() : new List<HoiVien>();
        var myTraineeIds = myTrainees.Select(m => m.MaHv).ToHashSet();
        var mySchedules = req.MaHlv.HasValue
            ? schedules.Where(s => s.MaHlv == req.MaHlv.Value || !s.MaHv.HasValue).ToList()
            : schedules.Where(s => !s.MaHv.HasValue).ToList();
        var myRisks = mlSummary.MemberPredictions.Where(p => myTraineeIds.Contains(p.MaHv)).ToList();

        if (intent == "REVENUE_FORECAST")
        {
            return "🔒 Số liệu tài chính và dự báo doanh thu tổng chỉ hiển thị cho **Quản trị viên (Admin)**.\n" +
                   $"Bạn có thể hỏi về **lịch dạy**, **học viên đang phụ trách** ({myTrainees.Count} người) hoặc **gợi ý giáo án**!";
        }

        if (IsScheduleQuestion(question, intent))
        {
            var matched = FilterSchedulesByQuestion(question, mySchedules, out var label);
            return BuildScheduleOfflineText($"Lịch dạy của HLV {myName} & GroupX", matched, label);
        }

        if (question.Contains("check-in", StringComparison.OrdinalIgnoreCase))
        {
            var traineeCi = checkIns.Where(c => myTraineeIds.Contains(c.MaHv)).Take(6).ToList();
            return traineeCi.Count == 0
                ? $"🚪 Chưa ghi nhận lượt check-in gần đây của học viên do HLV **{myName}** phụ trách."
                : $"🚪 **Check-in gần đây của học viên HLV {myName}**:\n" +
                  string.Join("\n", traineeCi.Select(c => $"• **{c.TenHoiVien}** — {c.KhuVuc} ({c.ThoiGian:dd/MM HH:mm})"));
        }

        return intent switch
        {
            "TRAINER_CLIENTS" or "CHURN_RISK" => myTrainees.Count == 0
                ? $"👥 HLV **{myName}** hiện chưa có học viên 1-1 nào được phân công."
                : FormatTrainerClientsReply(myName, myTrainees, myRisks),
            "WORKOUT_ADVICE" =>
                $"💪 **Gợi ý khung giáo án HLV 1-1 cho HLV {myName}**:\n" + BuildWorkoutAdviceText(),
            _ =>
                $"🏋️ **Trợ lý HLV AI dành cho HLV {myName}**:\n" +
                $"• Bạn đang phụ trách **{myTrainees.Count} học viên** và có **{mySchedules.Count} buổi dạy / lớp GroupX**.\n" +
                $"• Hãy hỏi tự nhiên về *lịch dạy hôm nay*, *học viên phụ trách*, *cảnh báo chuyên cần* hoặc *giáo án tập luyện*."
        };
    }

    private static string BuildMemberOfflineReply(
        string intent,
        string question,
        ChatAskRequest req,
        List<HoiVien> members,
        List<GoiTap> packages,
        List<HuanLuyenVien> trainers,
        List<LichTapItem> schedules,
        List<LichSuDiem> pointHistory)
    {
        var me = req.MaHv.HasValue ? members.FirstOrDefault(m => m.MaHv == req.MaHv.Value) : null;
        var myName = me?.HoTen ?? req.UserName ?? "Hội viên";
        var daysLeft = me?.NgayHetHan is DateTime exp ? (int)(exp.Date - DateTime.Today).TotalDays : 0;
        var mySchedules = req.MaHv.HasValue
            ? schedules.Where(s => s.MaHv == req.MaHv.Value || !s.MaHv.HasValue).ToList()
            : schedules.Where(s => !s.MaHv.HasValue).ToList();

        if (intent is "REVENUE_FORECAST" or "CHURN_RISK")
        {
            return $"🔒 Thống kê doanh thu & phân tích vận hành chỉ dành cho **Quản trị viên (Admin)**.\n" +
                   $"👉 Với tài khoản của **{myName}**, mình có thể hỗ trợ xem **thẻ & điểm thưởng**, **lịch tập hôm nay/sắp tới**, **tư vấn gia hạn gói** và **lịch tập/dinh dưỡng cá nhân**!";
        }

        if (IsScheduleQuestion(question, intent))
        {
            var matched = FilterSchedulesByQuestion(question, mySchedules, out var label);
            return BuildScheduleOfflineText($"Lịch tập của {myName} & Lớp GroupX", matched, label);
        }

        return intent switch
        {
            "MY_PROFILE" or "REWARDS_POINTS" => me == null
                ? "Không tìm thấy hồ sơ hội viên của bạn."
                : $"🏅 **Hồ sơ Hội viên & Điểm thưởng — {me.HoTen}**:\n" +
                  $"• Mã thẻ: **{me.MaThe}** • Hạng: **{me.HangThanhVien}**\n" +
                  $"• Gói hiện tại: **{me.TenGoi ?? "Chưa đăng ký"}** (HSD: {me.NgayHetHan?.ToString("dd/MM/yyyy") ?? "Chưa có"} — còn **{Math.Max(0, daysLeft)} ngày**)\n" +
                  $"• HLV phụ trách: **{me.TenHlv ?? "Tự tập linh hoạt"}** • Chuyên cần 30 ngày: **{me.SoBuoi30Ngay} buổi**\n" +
                  $"• Điểm tích lũy hiện có: **{me.DiemTichLuy:N0} pts** (giao dịch gần nhất: {pointHistory.FirstOrDefault()?.TieuDe ?? "Chưa có"}).",
            "PACKAGE_INFO" =>
                "💳 **Các gói tập hiện có tại Vertix Club (có thể đăng ký/gia hạn ngay ở mục Gói tập)**:\n" +
                string.Join("\n", packages.Select(p => $"• **{p.TenGoi}**: {p.Gia:N0} đ / {p.ThoiHanNgay} ngày ({p.SoBuoiPt} buổi HLV, +{p.DiemThuong} điểm)")) +
                (me != null ? $"\n✨ Hạng **{me.HangThanhVien}** của bạn sẽ được áp dụng ưu đãi tích điểm khi gia hạn!" : ""),
            "WORKOUT_ADVICE" => BuildWorkoutAdviceText(),
            _ =>
                $"👋 **Xin chào {myName}!** Mình là Trợ lý Cá nhân Vertix Club:\n" +
                (me != null
                    ? $"• Thẻ **{me.MaThe}** ({me.HangThanhVien}) • Gói **{me.TenGoi ?? "Chưa đăng ký"}** (còn {Math.Max(0, daysLeft)} ngày) • **{me.DiemTichLuy:N0} điểm**.\n"
                    : "") +
                $"• CLB có **{trainers.Count} HLV** và **{mySchedules.Count} lịch tập / lớp GroupX** phù hợp. Bạn cứ hỏi bất kỳ điều gì nhé!"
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
