using Microsoft.AspNetCore.Mvc;
using QuanLyPhongGym_API.Data;
using QuanLyPhongGym_API.Models;
using QuanLyPhongGym_API.Services;

namespace QuanLyPhongGym_API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AiMlController : ControllerBase
{
    private readonly GymDbHelper _db;
    private readonly GymMlService _ml;
    private readonly GymAiChatService _chat;

    public AiMlController(GymDbHelper db, GymMlService ml, GymAiChatService chat)
    {
        _db = db;
        _ml = ml;
        _chat = chat;
    }

    [HttpGet("predictions")]
    public async Task<ActionResult<MlDashboardSummaryDto>> GetPredictions()
    {
        var members = await _db.GetAllHoiVienAsync();
        var series = await _db.GetMonthlyRevenueSeriesAsync();
        return Ok(_ml.Analyze(members, series));
    }

    [HttpPost("retrain")]
    public async Task<ActionResult<MlDashboardSummaryDto>> Retrain()
    {
        var members = await _db.GetAllHoiVienAsync();
        var series = await _db.GetMonthlyRevenueSeriesAsync();
        _ml.RetrainAll(series);
        return Ok(_ml.Analyze(members, series));
    }

    [HttpPost("chat")]
    public async Task<ActionResult<ChatAskResponse>> Chat([FromBody] ChatAskRequest req)
        => Ok(await _chat.AskAsync(req));
}
