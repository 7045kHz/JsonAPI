using JsonAPI.Repositories;
using JsonAPI.Services;
using Microsoft.OpenApi;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services.AddControllers();
// Learn more about configuring Swagger/OpenAPI at https://aka.ms/aspnetcore/swashbuckle
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "JsonAPI",
        Version = "v1"
    });
});

// Register repository that reads connection string from DATA_CONNECTION or configuration
builder.Services.AddScoped<IActivityRepository, ActivityRepository>();
builder.Services.AddSingleton<IResponseDeliveryTracker, SqlResponseDeliveryTracker>();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger(options =>
    {
        options.RouteTemplate = "swagger/{documentName}/swagger.json";
    });

    app.UseSwaggerUI(options =>
    {
        // Relative endpoint works behind IIS virtual directories/reverse proxies.
        options.SwaggerEndpoint("v1/swagger.json", "JsonAPI v1");
        options.RoutePrefix = "swagger";
    });
}

app.UseHttpsRedirection();

app.UseAuthorization();

app.MapControllers();

app.Run();
