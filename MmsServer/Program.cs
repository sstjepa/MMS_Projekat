using MmsServer.Services;

var builder = WebApplication.CreateBuilder(args);

MmsShared.FileLogger.LogFilePath = Path.Combine(builder.Environment.ContentRootPath, "log.txt");

builder.Services.AddControllers();
builder.Services.AddOpenApi();
builder.Services.AddSwaggerGen();

builder.Services.Configure<Microsoft.AspNetCore.Http.Features.FormOptions>(options =>
{
    options.MultipartBodyLengthLimit = 20L * 1024 * 1024;
});

builder.Services.AddSingleton<ImageSessionManager>();
builder.Services.AddSingleton<ApiLogStore>();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

app.MapControllers();

app.Run();