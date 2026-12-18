using Microsoft.ML;
using Microsoft.ML.Trainers;
using QuanLyPhongGym_API.Models;

namespace QuanLyPhongGym_API.Services;

/// <summary>
/// Dịch vụ Machine Learning dùng Microsoft.ML (ML.NET 6.0):
/// 1. BinaryClassification (SdcaLogisticRegression): Dự đoán nguy cơ hội viên bỏ tập.
/// 2. Regression (Sdca): Dự báo doanh thu tháng tới từ chuỗi hóa đơn SQL Server.
/// 3. MulticlassClassification (SdcaMaximumEntropy + Text Featurizer): Phân loại ý định câu hỏi ChatBoxAI.
/// </summary>
public class GymMlService
{
    private readonly MLContext _ml = new(seed: 42);
    private readonly object _sync = new();

    private PredictionEngine<MemberChurnTrainingRow, MemberChurnPredictionOutput>? _churnEngine;
    private PredictionEngine<RevenueTrainingRow, RevenuePredictionOutput>? _revenueEngine;
    private PredictionEngine<ChatIntentRow, ChatIntentPrediction>? _intentEngine;

    public DateTime LastTrainedAt { get; private set; } = DateTime.Now;

    public GymMlService()
    {
        // Lazy / background initialization để API mở cổng lắng nghe tức thì (<0.5s) khi nhấn F5
    }

    private void EnsureBaseModels()
    {
        if (_churnEngine == null || _intentEngine == null)
        {
            TrainChurnAndIntentModels();
        }
        if (_revenueEngine == null)
        {
            TrainRevenueModel(DefaultRevenueTrainingData());
        }
    }

    public void RetrainAll(List<MonthlyRevenuePoint> series)
    {
        lock (_sync)
        {
            TrainChurnAndIntentModels();
            var rows = series.Count >= 3
                ? series.Select((p, idx) => new RevenueTrainingRow
                {
                    MonthIndex = idx + 1,
                    CheckInCount = p.SoCheckIn,
                    Label = (float)(p.DoanhThu / 1_000_000m)
                }).ToList()
                : DefaultRevenueTrainingData();
            TrainRevenueModel(rows);
            LastTrainedAt = DateTime.Now;
        }
    }

    public MlDashboardSummaryDto Analyze(List<HoiVien> members, List<MonthlyRevenuePoint> series)
    {
        lock (_sync)
        {
            bool trainedNow = false;
            if (_churnEngine == null || _intentEngine == null)
            {
                TrainChurnAndIntentModels();
                trainedNow = true;
            }
            if (_revenueEngine == null)
            {
                var rows = series.Count >= 3
                    ? series.Select((p, idx) => new RevenueTrainingRow
                    {
                        MonthIndex = idx + 1,
                        CheckInCount = p.SoCheckIn,
                        Label = (float)(p.DoanhThu / 1_000_000m)
                    }).ToList()
                    : DefaultRevenueTrainingData();
                TrainRevenueModel(rows);
                trainedNow = true;
            }
            if (trainedNow)
            {
                LastTrainedAt = DateTime.Now;
            }

            var memberResults = new List<MemberChurnResultDto>(members.Count);
            foreach (var m in members)
            {
                int daysLeft = m.NgayHetHan.HasValue
                    ? (int)(m.NgayHetHan.Value.Date - DateTime.Today).TotalDays
                    : 0;

                var input = new MemberChurnTrainingRow
                {
                    CheckInsLast30Days = m.SoBuoi30Ngay,
                    DaysRemaining = Math.Max(-10, daysLeft),
                    DaysSinceLastVisit = m.SoNgayChuaTap,
                    HasPt = m.MaHlv.HasValue ? 1f : 0f,
                    MonthsActive = m.ThamNienThang
                };

                var pred = _churnEngine!.Predict(input);
                double pct = Math.Round(Math.Clamp(pred.Probability * 100.0, 2.0, 98.0), 1);

                string risk = pct >= 65.0 ? "Cao" : pct >= 35.0 ? "Trung bình" : "Thấp";
                string rec = risk switch
                {
                    "Cao" => "Gửi ưu đãi gia hạn -15% & tặng 1 buổi đánh giá InBody cùng PT.",
                    "Trung bình" => "Nhắn nhắc lịch tập tuần này + gợi ý lớp GroupX phù hợp.",
                    _ => "Hội viên tích cực — thưởng thêm điểm Loyalty & đề xuất gói dài hạn."
                };

                memberResults.Add(new MemberChurnResultDto
                {
                    MaHv = m.MaHv,
                    HoTen = m.HoTen,
                    TenGoi = m.TenGoi ?? "Chưa đăng ký",
                    SoBuoi30Ngay = m.SoBuoi30Ngay,
                    SoNgayChuaTap = m.SoNgayChuaTap,
                    NgayConLai = daysLeft,
                    ChurnProbabilityPercent = pct,
                    RiskLevel = risk,
                    Recommendation = rec
                });
            }

            memberResults = memberResults.OrderByDescending(x => x.ChurnProbabilityPercent).ToList();

            var nextIdx = Math.Max(1, series.Count + 1);
            var lastRev = series.LastOrDefault()?.DoanhThu ?? 26_600_000m;
            var recentSlice = series.TakeLast(Math.Min(3, series.Count)).ToList();
            var recentAvg = recentSlice.Count > 0 ? recentSlice.Average(s => s.DoanhThu) : lastRev;
            var avgCheckIn = recentSlice.Count > 0
                ? (float)Math.Round(recentSlice.Average(s => s.SoCheckIn))
                : 45f;

            var revPred = _revenueEngine!.Predict(new RevenueTrainingRow
            {
                MonthIndex = nextIdx,
                CheckInCount = Math.Max(20f, avgCheckIn)
            });

            decimal rawPredicted = float.IsFinite(revPred.PredictedRevenue) && revPred.PredictedRevenue > 0
                ? Math.Round((decimal)revPred.PredictedRevenue * 10m) * 100_000m
                : Math.Round(lastRev * 1.07m / 100_000m) * 100_000m;

            decimal minBound = Math.Round(Math.Min(lastRev, recentAvg) * 0.85m / 100_000m) * 100_000m;
            decimal maxBound = Math.Round(Math.Max(lastRev, recentAvg) * 1.25m / 100_000m) * 100_000m;
            decimal predictedRev = Math.Clamp(rawPredicted, minBound, maxBound);

            double growthPct = lastRev > 0
                ? Math.Round((double)((predictedRev - lastRev) / lastRev) * 100.0, 1)
                : 7.0;

            return new MlDashboardSummaryDto
            {
                ModelInfo = "ML.NET SdcaLogisticRegression (Churn) + Sdca Regression (Revenue)",
                TrainedAt = LastTrainedAt,
                HighRiskCount = memberResults.Count(x => x.RiskLevel == "Cao"),
                PredictedNextMonthRevenue = predictedRev,
                ForecastGrowthPercent = growthPct,
                MemberPredictions = memberResults
            };
        }
    }

    public string ClassifyIntent(string question)
    {
        lock (_sync)
        {
            if (string.IsNullOrWhiteSpace(question))
                return "GENERAL";
            EnsureBaseModels();
            var pred = _intentEngine!.Predict(new ChatIntentRow { Question = question.ToLowerInvariant() });
            float maxScore = pred.Score is { Length: > 0 } ? pred.Score.Max() : 0f;
            if (maxScore < 0.35f || string.IsNullOrWhiteSpace(pred.Intent))
                return "GENERAL";
            return pred.Intent;
        }
    }

    private void TrainChurnAndIntentModels()
    {
        var churnSamples = new List<MemberChurnTrainingRow>
        {
            // Tích cực -> ở lại (Label = false)
            new() { CheckInsLast30Days = 20, DaysRemaining = 80, DaysSinceLastVisit = 1, HasPt = 1, MonthsActive = 12, Label = false },
            new() { CheckInsLast30Days = 18, DaysRemaining = 120, DaysSinceLastVisit = 2, HasPt = 1, MonthsActive = 10, Label = false },
            new() { CheckInsLast30Days = 15, DaysRemaining = 45, DaysSinceLastVisit = 1, HasPt = 0, MonthsActive = 6, Label = false },
            new() { CheckInsLast30Days = 14, DaysRemaining = 60, DaysSinceLastVisit = 3, HasPt = 1, MonthsActive = 8, Label = false },
            new() { CheckInsLast30Days = 22, DaysRemaining = 200, DaysSinceLastVisit = 0, HasPt = 1, MonthsActive = 20, Label = false },
            new() { CheckInsLast30Days = 12, DaysRemaining = 25, DaysSinceLastVisit = 2, HasPt = 0, MonthsActive = 4, Label = false },
            new() { CheckInsLast30Days = 16, DaysRemaining = 90, DaysSinceLastVisit = 1, HasPt = 1, MonthsActive = 14, Label = false },
            new() { CheckInsLast30Days = 11, DaysRemaining = 35, DaysSinceLastVisit = 4, HasPt = 0, MonthsActive = 5, Label = false },
            new() { CheckInsLast30Days = 19, DaysRemaining = 150, DaysSinceLastVisit = 1, HasPt = 1, MonthsActive = 16, Label = false },
            new() { CheckInsLast30Days = 13, DaysRemaining = 40, DaysSinceLastVisit = 3, HasPt = 1, MonthsActive = 7, Label = false },
            // Nguy cơ bỏ tập (Label = true)
            new() { CheckInsLast30Days = 1, DaysRemaining = 4, DaysSinceLastVisit = 22, HasPt = 0, MonthsActive = 1, Label = true },
            new() { CheckInsLast30Days = 2, DaysRemaining = 5, DaysSinceLastVisit = 16, HasPt = 0, MonthsActive = 2, Label = true },
            new() { CheckInsLast30Days = 0, DaysRemaining = -3, DaysSinceLastVisit = 28, HasPt = 0, MonthsActive = 1, Label = true },
            new() { CheckInsLast30Days = 3, DaysRemaining = 7, DaysSinceLastVisit = 14, HasPt = 0, MonthsActive = 2, Label = true },
            new() { CheckInsLast30Days = 1, DaysRemaining = 2, DaysSinceLastVisit = 19, HasPt = 0, MonthsActive = 1, Label = true },
            new() { CheckInsLast30Days = 2, DaysRemaining = 10, DaysSinceLastVisit = 15, HasPt = 0, MonthsActive = 3, Label = true },
            new() { CheckInsLast30Days = 4, DaysRemaining = 6, DaysSinceLastVisit = 12, HasPt = 0, MonthsActive = 2, Label = true },
            new() { CheckInsLast30Days = 0, DaysRemaining = 1, DaysSinceLastVisit = 25, HasPt = 0, MonthsActive = 2, Label = true },
            new() { CheckInsLast30Days = 3, DaysRemaining = 3, DaysSinceLastVisit = 18, HasPt = 0, MonthsActive = 1, Label = true },
            new() { CheckInsLast30Days = 2, DaysRemaining = 8, DaysSinceLastVisit = 13, HasPt = 0, MonthsActive = 3, Label = true }
        };

        var churnData = _ml.Data.LoadFromEnumerable(churnSamples);
        var churnPipeline = _ml.Transforms.Concatenate("Features",
                nameof(MemberChurnTrainingRow.CheckInsLast30Days),
                nameof(MemberChurnTrainingRow.DaysRemaining),
                nameof(MemberChurnTrainingRow.DaysSinceLastVisit),
                nameof(MemberChurnTrainingRow.HasPt),
                nameof(MemberChurnTrainingRow.MonthsActive))
            .Append(_ml.Transforms.NormalizeMinMax("Features"))
            .Append(_ml.BinaryClassification.Trainers.SdcaLogisticRegression(new SdcaLogisticRegressionBinaryTrainer.Options
            {
                LabelColumnName = "Label",
                FeatureColumnName = "Features",
                MaximumNumberOfIterations = 25,
                NumberOfThreads = 1
            }));

        var churnModel = churnPipeline.Fit(churnData);
        _churnEngine = _ml.Model.CreatePredictionEngine<MemberChurnTrainingRow, MemberChurnPredictionOutput>(churnModel);

        // Intent Classification Model
        var intentSamples = new List<ChatIntentRow>
        {
            new() { Question = "ai sắp bỏ tập nguy cơ nghỉ tập churn", Intent = "CHURN_RISK" },
            new() { Question = "hội viên nào sắp hết hạn gói tập", Intent = "CHURN_RISK" },
            new() { Question = "dự đoán khách không gia hạn rủi ro cao", Intent = "CHURN_RISK" },
            new() { Question = "doanh thu tháng này và dự báo tháng sau", Intent = "REVENUE_FORECAST" },
            new() { Question = "tình hình tài chính doanh thu phòng gym", Intent = "REVENUE_FORECAST" },
            new() { Question = "tháng tới kiếm được bao nhiêu tiền", Intent = "REVENUE_FORECAST" },
            new() { Question = "các gói tập và bảng giá bao nhiêu tiền", Intent = "PACKAGE_INFO" },
            new() { Question = "gói platinum vip pt 1 tháng giá sao", Intent = "PACKAGE_INFO" },
            new() { Question = "tư vấn chọn gói tập sinh viên", Intent = "PACKAGE_INFO" },
            new() { Question = "huấn luyện viên pt và lịch tập hôm nay", Intent = "PT_SCHEDULE" },
            new() { Question = "hôm nay có buổi tập nào lịch tập hôm nay gồm những lớp nào", Intent = "PT_SCHEDULE" },
            new() { Question = "ngày mai thứ 6 thứ 7 chủ nhật có buổi tập nào không", Intent = "PT_SCHEDULE" },
            new() { Question = "lịch lớp yoga boxing ai dạy", Intent = "PT_SCHEDULE" },
            new() { Question = "điểm thưởng tích lũy đổi quà gold member", Intent = "REWARDS_POINTS" },
            new() { Question = "cách nhận điểm rewards program ưu đãi", Intent = "REWARDS_POINTS" },
            new() { Question = "lịch tập tăng cơ giảm mỡ cho người mới", Intent = "WORKOUT_ADVICE" },
            new() { Question = "chế độ ăn và tập gym bao nhiêu buổi một tuần", Intent = "WORKOUT_ADVICE" },
            new() { Question = "gợi ý giáo án tập luyện chuẩn cho học viên tăng cơ giảm mỡ", Intent = "WORKOUT_ADVICE" },
            new() { Question = "danh sách học viên tôi đang phụ trách tình trạng chuyên cần", Intent = "TRAINER_CLIENTS" },
            new() { Question = "học viên nào của tôi lâu chưa đi tập cần nhắc lịch", Intent = "TRAINER_CLIENTS" },
            new() { Question = "thông tin thẻ hội viên hạn gói và điểm thưởng của tôi hiện tại", Intent = "MY_PROFILE" },
            new() { Question = "tôi còn bao nhiêu ngày gói tập và bao nhiêu điểm tích lũy", Intent = "MY_PROFILE" },
            new() { Question = "xin chào bạn là ai có thể giúp gì cho tôi", Intent = "GENERAL" },
            new() { Question = "tổng quan tình hình phòng gym hiện tại hôm nay", Intent = "GENERAL" }
        };

        var intentData = _ml.Data.LoadFromEnumerable(intentSamples);
        var intentPipeline = _ml.Transforms.Conversion.MapValueToKey("Label", nameof(ChatIntentRow.Intent))
            .Append(_ml.Transforms.Text.TokenizeIntoWords("Tokens", nameof(ChatIntentRow.Question)))
            .Append(_ml.Transforms.Text.ProduceWordBags("Features", "Tokens", ngramLength: 2, useAllLengths: true, weighting: Microsoft.ML.Transforms.Text.NgramExtractingEstimator.WeightingCriteria.TfIdf))
            .Append(_ml.MulticlassClassification.Trainers.SdcaMaximumEntropy(new SdcaMaximumEntropyMulticlassTrainer.Options
            {
                LabelColumnName = "Label",
                FeatureColumnName = "Features",
                MaximumNumberOfIterations = 25,
                NumberOfThreads = 1
            }))
            .Append(_ml.Transforms.Conversion.MapKeyToValue("PredictedLabel"));

        var intentModel = intentPipeline.Fit(intentData);
        _intentEngine = _ml.Model.CreatePredictionEngine<ChatIntentRow, ChatIntentPrediction>(intentModel);
    }

    private void TrainRevenueModel(List<RevenueTrainingRow> rows)
    {
        var data = _ml.Data.LoadFromEnumerable(rows);
        var pipeline = _ml.Transforms.Concatenate("Features",
                nameof(RevenueTrainingRow.MonthIndex),
                nameof(RevenueTrainingRow.CheckInCount))
            .Append(_ml.Transforms.NormalizeMinMax("Features"))
            .Append(_ml.Regression.Trainers.Sdca(new SdcaRegressionTrainer.Options
            {
                LabelColumnName = "Label",
                FeatureColumnName = "Features",
                L2Regularization = 0.02f,
                L1Regularization = 0f,
                ConvergenceTolerance = 1e-4f,
                MaximumNumberOfIterations = 120,
                NumberOfThreads = 1
            }));
        var model = pipeline.Fit(data);
        _revenueEngine = _ml.Model.CreatePredictionEngine<RevenueTrainingRow, RevenuePredictionOutput>(model);
    }

    private static List<RevenueTrainingRow> DefaultRevenueTrainingData() =>
    [
        new() { MonthIndex = 1, CheckInCount = 32, Label = 15.8f },
        new() { MonthIndex = 2, CheckInCount = 38, Label = 18.5f },
        new() { MonthIndex = 3, CheckInCount = 44, Label = 21.2f },
        new() { MonthIndex = 4, CheckInCount = 42, Label = 19.8f },
        new() { MonthIndex = 5, CheckInCount = 52, Label = 23.5f },
        new() { MonthIndex = 6, CheckInCount = 58, Label = 26.6f }
    ];
}
