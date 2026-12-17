using PayLink.API.Workers;
using Microsoft.EntityFrameworkCore;
using PayLink.Application.Common;
using PayLink.Application.Notifications;
using PayLink.Application.Payments;
using PayLink.Application.Wallets;
using PayLink.Infrastructure.Billers;
using PayLink.Infrastructure.Notifications;
using PayLink.Infrastructure.Payments;
using PayLink.Infrastructure.Persistence;
using PayLink.Infrastructure.Wallets;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString(
    "DefaultConnection");

if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException(
        "The database connection string 'DefaultConnection' is not configured.");
}

builder.Services.AddDbContext<PayLinkDbContext>(options =>
    options.UseSqlServer(connectionString));

builder.Services.AddScoped<IPaymentRepository, EfPaymentRepository>();
builder.Services.AddScoped<IPaymentRetryScheduleRepository, EfPaymentRetryScheduleRepository>();
builder.Services.AddScoped<IOutboxMessageRepository, EfOutboxMessageRepository>();
builder.Services.AddScoped<IPaymentNotificationOutbox, PaymentNotificationOutbox>();
builder.Services.AddScoped<OutboxDispatcher>();
builder.Services.AddScoped<PaymentRetryProcessor>();
builder.Services.AddScoped<PaymentCreationService>();
builder.Services.AddScoped<PaymentFeeCalculator>(_ =>
{
    var feeConfiguration = builder.Configuration
        .GetSection("Fees")
        .Get<FeeConfiguration>() ?? new FeeConfiguration();

    return new PaymentFeeCalculator(feeConfiguration);
});
builder.Services.AddScoped<PaymentProcessingService>();
builder.Services.AddSingleton<BillerRetryPolicy>();
builder.Services.AddScoped<TopUpNetCallbackService>();
builder.Services.AddScoped<NetCoSettlementExportService>();
builder.Services.AddScoped<NetCoSettlementReconciliationService>();
builder.Services.AddScoped<IWalletRepository, EfWalletRepository>();

builder.Services.AddScoped<
    IPaymentNotificationService,
    LoggingPaymentNotificationService>();

builder.Services.AddScoped<ElectroCoRestGateway>();
builder.Services.AddScoped<AquaCoSoapGateway>();
builder.Services.AddScoped<TopUpNetAsyncGateway>();
builder.Services.AddScoped<NetCoGateway>();

builder.Services.AddScoped<
    IBillerGatewayResolver,
    BillerGatewayResolver>();

builder.Services.AddControllers();
builder.Services.AddOpenApi();

builder.Services.AddHostedService<PaymentRetryBackgroundService>();
builder.Services.AddHostedService<OutboxBackgroundService>();
var app = builder.Build();

if (builder.Configuration.GetValue<bool>("Database:ApplyMigrations"))
{
    await using var migrationScope = app.Services.CreateAsyncScope();
    var migrationDb = migrationScope.ServiceProvider.GetRequiredService<PayLinkDbContext>();
    await migrationDb.Database.MigrateAsync();
}


app.MapGet("/health", async (PayLinkDbContext dbContext, CancellationToken cancellationToken) =>
{
    try
    {
        var canConnect = await dbContext.Database.CanConnectAsync(cancellationToken);
        return canConnect
            ? Results.Ok(new { status = "Healthy" })
            : Results.Problem("Database connection is unavailable.", statusCode: StatusCodes.Status503ServiceUnavailable);
    }
    catch (Exception)
    {
        return Results.Problem("Database connection is unavailable.", statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});
app.MapOpenApi();
app.UseHttpsRedirection();
app.UseAuthorization();
app.MapControllers();

app.Run();
