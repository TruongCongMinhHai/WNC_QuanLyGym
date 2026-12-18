using Microsoft.ML.Data;

namespace QuanLyPhongGym_API.Models;

// ==================== ML.NET CHURN PREDICTION ====================

public class MemberChurnTrainingRow
{
    public float CheckInsLast30Days { get; set; }
    public float DaysRemaining { get; set; }
    public float DaysSinceLastVisit { get; set; }
    public float HasPt { get; set; }
    public float MonthsActive { get; set; }
    public bool Label { get; set; }
}

public class MemberChurnPredictionOutput
{
    [ColumnName("PredictedLabel")]
    public bool WillChurn { get; set; }
    public float Probability { get; set; }
    public float Score { get; set; }
}

public class MemberChurnResultDto
{
    public int MaHv { get; set; }
    public string HoTen { get; set; } = string.Empty;
    public string TenGoi { get; set; } = string.Empty;
    public int SoBuoi30Ngay { get; set; }
    public int SoNgayChuaTap { get; set; }
    public int NgayConLai { get; set; }
    public double ChurnProbabilityPercent { get; set; }
    public string RiskLevel { get; set; } = "Thấp";
    public string Recommendation { get; set; } = string.Empty;
}

// ==================== ML.NET REVENUE FORECASTING ====================

public class RevenueTrainingRow
{
    public float MonthIndex { get; set; }
    public float CheckInCount { get; set; }
    public float Label { get; set; }
}

public class RevenuePredictionOutput
{
    [ColumnName("Score")]
    public float PredictedRevenue { get; set; }
}

// ==================== ML.NET CHATBOT INTENT ====================

public class ChatIntentRow
{
    public string Question { get; set; } = string.Empty;
    public string Intent { get; set; } = string.Empty;
}

public class ChatIntentPrediction
{
    [ColumnName("PredictedLabel")]
    public string Intent { get; set; } = string.Empty;
    public float[] Score { get; set; } = Array.Empty<float>();
}

public class MlDashboardSummaryDto
{
    public string ModelInfo { get; set; } = string.Empty;
    public DateTime TrainedAt { get; set; }
    public int HighRiskCount { get; set; }
    public decimal PredictedNextMonthRevenue { get; set; }
    public double ForecastGrowthPercent { get; set; }
    public List<MemberChurnResultDto> MemberPredictions { get; set; } = new();
}

// ==================== AI CHATBOT DTO ====================

public class ChatHistoryItem
{
    public string Role { get; set; } = "user";
    public string Text { get; set; } = string.Empty;
}

public class ChatAskRequest
{
    public string Message { get; set; } = string.Empty;
    public string? GeminiApiKey { get; set; }
    public string UserRole { get; set; } = "Admin";
    public string? UserName { get; set; }
    public int? MaHv { get; set; }
    public int? MaHlv { get; set; }
    public List<ChatHistoryItem> History { get; set; } = new();
}

public class ChatAskResponse
{
    public string Reply { get; set; } = string.Empty;
    public string EngineUsed { get; set; } = "ML.NET Offline AI";
    public string DetectedIntent { get; set; } = string.Empty;
    public DateTime Timestamp { get; set; } = DateTime.Now;
}
