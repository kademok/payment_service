using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PaymentService.Core.Entities;
using PaymentService.Core.Enums;
using PaymentService.Core.Interfaces;
using PaymentService.Infrastructure.Data;
using PaymentService.Infrastructure.Repositories;
using PaymentService.Infrastructure.Services;
using PaymentService.Infrastructure.Services.Providers;
using Polly;
using Polly.CircuitBreaker;
using Polly.Retry;
using Serilog;
using System.Text.Json;

// Configure Serilog
Log.Logger = new LoggerConfiguration()
    .WriteTo.Console()
    .WriteTo.File("logs/payment-worker-.txt", rollingInterval: RollingInterval.Day)
    .CreateLogger();

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddSerilog();

// Database
builder.Services.AddDbContext<PaymentDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

// Redis Cache
builder.Services.AddStackExchangeRedisCache(options =>
{
    options.Configuration = builder.Configuration.GetConnectionString("Redis");
    options.InstanceName = "PaymentService_";
});

// Infrastructure Services
builder.Services.AddHttpClient();
builder.Services.AddScoped(typeof(IRepository<>), typeof(Repository<>));
builder.Services.AddScoped<IUnitOfWork, UnitOfWork>();
builder.Services.AddSingleton<IMessageQueue, RabbitMQService>();
builder.Services.AddSingleton<ICacheService, RedisCacheService>();

// Payment Providers
builder.Services.AddScoped<IPaymentProvider, StripePaymentProvider>();
builder.Services.AddScoped<IPaymentProvider, PaystackPaymentProvider>();
builder.Services.AddScoped<IPaymentProvider, FlutterwavePaymentProvider>();
builder.Services.AddScoped<IPaymentProvider, NombaPaymentProvider>();

// Worker
builder.Services.AddHostedService<PaymentProcessorWorker>();

var host = builder.Build();

// Auto migration
using (var scope = host.Services.CreateScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<PaymentDbContext>();
    dbContext.Database.Migrate();
}

host.Run();

public class PaymentProcessorWorker : BackgroundService
{
    private readonly ILogger<PaymentProcessorWorker> _logger;
    private readonly IServiceProvider _serviceProvider;
    private readonly IMessageQueue _messageQueue;
    private readonly AsyncRetryPolicy _retryPolicy;
    private readonly AsyncCircuitBreakerPolicy _circuitBreakerPolicy;

    public PaymentProcessorWorker(
        ILogger<PaymentProcessorWorker> logger,
        IServiceProvider serviceProvider,
        IMessageQueue messageQueue)
    {
        _logger = logger;
        _serviceProvider = serviceProvider;
        _messageQueue = messageQueue;

        _retryPolicy = Policy
            .Handle<Exception>()
            .WaitAndRetryAsync(
                3,
                retryAttempt => TimeSpan.FromSeconds(Math.Pow(2, retryAttempt)),
                (exception, timeSpan, retryCount, context) =>
                {
                    _logger.LogWarning(
                        exception,
                        "Retry {RetryCount} after {Delay}s",
                        retryCount,
                        timeSpan.TotalSeconds);
                });

        _circuitBreakerPolicy = Policy
            .Handle<Exception>()
            .CircuitBreakerAsync(
                5,
                TimeSpan.FromMinutes(1),
                (exception, duration) =>
                {
                    _logger.LogError(exception, "Circuit breaker opened for {Duration}s", duration.TotalSeconds);
                },
                () =>
                {
                    _logger.LogInformation("Circuit breaker reset");
                });
    }

    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _messageQueue.Subscribe("payment_initiated_queue", "payment.initiated", async (message) =>
        {
            await ProcessPaymentInitiatedAsync(message, stoppingToken);
        });

        _logger.LogInformation("Payment Worker started at: {time}", DateTimeOffset.Now);
        return Task.CompletedTask;
    }

    private async Task ProcessPaymentInitiatedAsync(string message, CancellationToken cancellationToken)
    {
        try
        {
            var data = JsonSerializer.Deserialize<JsonDocument>(message);
            var paymentId = data?.RootElement.GetProperty("PaymentId").GetInt32() ?? 0;
            var reference = data?.RootElement.GetProperty("Reference").GetString() ?? "";

            _logger.LogInformation("Processing payment: {Reference}", reference);

            await _retryPolicy.ExecuteAsync(async () =>
            {
                await _circuitBreakerPolicy.ExecuteAsync(async () =>
                {
                    using var scope = _serviceProvider.CreateScope();
                    var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
                    var providers = scope.ServiceProvider.GetRequiredService<IEnumerable<IPaymentProvider>>();

                    var payment = await unitOfWork.Repository<Payment>()
                        .FirstOrDefaultAsync(p => p.Id == paymentId, cancellationToken);

                    if (payment == null)
                    {
                        _logger.LogWarning("Payment {PaymentId} not found", paymentId);
                        return;
                    }

                    // Poll for status updates (useful for async payment methods like bank transfers)
                    if (payment.Status == Core.Enums.PaymentStatus.Pending)
                    {
                        var provider = providers.FirstOrDefault(p => p.ProviderName == payment.Provider);
                        if (provider != null)
                        {
                            var verifyResponse = await provider.VerifyPaymentAsync(reference, cancellationToken);
                            
                            if (verifyResponse.Status != payment.Status)
                            {
                                payment.Status = verifyResponse.Status;
                                payment.PaidAt = verifyResponse.Status == Core.Enums.PaymentStatus.Success 
                                    ? DateTime.UtcNow 
                                    : null;
                                payment.CardLast4 = verifyResponse.CardLast4;
                                payment.CardBrand = verifyResponse.CardBrand;
                                payment.UpdatedAt = DateTime.UtcNow;

                                await unitOfWork.CommitAsync(cancellationToken);

                                _logger.LogInformation(
                                    "Payment {Reference} status updated to {Status}",
                                    reference,
                                    payment.Status);
                            }
                        }
                    }
                });
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Payment processing failed: {Message}", message);
        }
    }

    public override Task StopAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("Payment Worker stopping at: {time}", DateTimeOffset.Now);
        return base.StopAsync(cancellationToken);
    }
}
