using ApiSalonyar.Models;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.FileProviders;
using ApiSalonyar.Controllers.Sms;

var builder = WebApplication.CreateBuilder(args);

// ✅ فقط یک بار AddControllers
builder.Services.AddControllers()
    .ConfigureApiBehaviorOptions(options =>
    {
        options.SuppressModelStateInvalidFilter = true;
    })
    .AddJsonOptions(opt => {
        opt.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
        opt.JsonSerializerOptions.ReferenceHandler = ReferenceHandler.IgnoreCycles;
    });

// ✅ Background Service
builder.Services.AddHostedService<ApiSalonyar.Services.NotificationBackgroundService>();

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// ✅ انتخاب شعبه بر اساس هدر X-Branch-Id (پیش‌فرض: شعبه ۱)
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ApiSalonyar.Services.BranchContext>();
builder.Services.AddDbContext<ClinicDbContext>((sp, options) =>
{
    var branch = sp.GetRequiredService<ApiSalonyar.Services.BranchContext>();
    options.UseSqlServer(branch.ConnectionString);
});

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowReact", policy =>
        policy.AllowAnyOrigin()
              .AllowAnyHeader()
              .AllowAnyMethod());
});

builder.Services.AddHttpClient();
builder.Services.AddScoped<ISmsService, SmsService>();
builder.Services.AddHostedService<SmsBackgroundService>();


// این رو اضافه کن:
builder.Services.AddResponseCompression(options => {
    options.EnableForHttps = true;
});
var app = builder.Build();
// این رو اضافه کن — باید اول از همه باشه
app.UseResponseCompression();
/*app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new Microsoft.Extensions.FileProviders.PhysicalFileProvider("D:\\ClinicUploads"),
    RequestPath = "/uploads"
});*//*
app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new Microsoft.Extensions.FileProviders.PhysicalFileProvider(
        "C:\\wwwroot\\heseno\\api.rayanakshop.ir\\wwwroot\\uploads"),
    RequestPath = "/uploads"
});
*/

var uploadPath = builder.Configuration["UploadPath"] ?? "D:\\ClinicUploads";

app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new Microsoft.Extensions.FileProviders.PhysicalFileProvider(uploadPath),
    RequestPath = "/uploads"
});
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors("AllowReact");
app.UseHttpsRedirection();
app.UseAuthorization();
app.MapControllers();
app.Run();