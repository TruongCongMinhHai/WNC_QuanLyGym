using QuanLyPhongGym_API.Data;
using QuanLyPhongGym_API.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddHttpClient("GeminiClient", c => c.Timeout = TimeSpan.FromSeconds(25));

builder.Services.AddSingleton<GymDbHelper>();
builder.Services.AddSingleton<GymMlService>();
builder.Services.AddScoped<GymAiChatService>();

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll", policy =>
        policy.AllowAnyOrigin().AllowAnyMethod().AllowAnyHeader());
});

var app = builder.Build();

var appDataPath = Path.Combine(app.Environment.ContentRootPath, "App_Data");
Directory.CreateDirectory(appDataPath);
AppDomain.CurrentDomain.SetData("DataDirectory", appDataPath);

app.Lifetime.ApplicationStarted.Register(() =>
{
    _ = Task.Run(async () =>
    {
        try
        {
            using var scope = app.Services.CreateScope();
            var dbHelper = scope.ServiceProvider.GetRequiredService<GymDbHelper>();
            await dbHelper.EnsureDatabaseAndSeedAsync();
            var mlService = scope.ServiceProvider.GetRequiredService<GymMlService>();
            mlService.RetrainAll(await dbHelper.GetMonthlyRevenueSeriesAsync());
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[Startup Warmup Warning] {ex.Message}");
        }
    });
});

app.UseSwagger();
app.UseSwaggerUI();

app.UseCors("AllowAll");
app.UseAuthorization();
app.MapControllers();

app.Run();
