# Payment Service - Implementation Guide

Comprehensive guide to understanding and extending the Payment Service architecture.

## Table of Contents

1. [Architecture Overview](#architecture-overview)
2. [Layer Responsibilities](#layer-responsibilities)
3. [Payment Flow](#payment-flow)
4. [Adding a New Payment Provider](#adding-a-new-payment-provider)
5. [Webhook Processing](#webhook-processing)
6. [Error Handling & Resilience](#error-handling--resilience)
7. [Database Design](#database-design)
8. [Message Queue Architecture](#message-queue-architecture)
9. [Caching Strategy](#caching-strategy)
10. [Testing Strategy](#testing-strategy)
11. [Production Considerations](#production-considerations)

---

## Architecture Overview

The Payment Service follows Clean Architecture principles with clear separation of concerns:

```
┌─────────────────────────────────────────────┐
│           PaymentService.API (Layer 4)      │
│   Controllers, Middleware, Startup Config   │
└─────────────────┬───────────────────────────┘
                  │
┌─────────────────▼───────────────────────────┐
│      PaymentService.Application (Layer 3)   │
│      Services, DTOs, Business Logic         │
└─────────────────┬───────────────────────────┘
                  │
┌─────────────────▼───────────────────────────┐
│    PaymentService.Infrastructure (Layer 2)  │
│  DbContext, Repositories, Payment Providers │
│     RabbitMQ, Redis, External APIs          │
└─────────────────┬───────────────────────────┘
                  │
┌─────────────────▼───────────────────────────┐
│        PaymentService.Core (Layer 1)        │
│   Entities, Enums, Interfaces (No deps)    │
└─────────────────────────────────────────────┘
```

### Dependency Rules

- **Core** → No dependencies
- **Infrastructure** → Depends on Core only
- **Application** → Depends on Core only
- **API/Worker** → Depends on all layers

---

## Layer Responsibilities

### Core Layer (`PaymentService.Core`)

**Purpose**: Domain model and contracts

**Contains**:
- Entities: `Payment`, `Refund`, `Customer`, `SavedPaymentMethod`, `WebhookLog`, `PaymentAttempt`
- Enums: `PaymentProvider`, `PaymentStatus`, `PaymentMethod`, `Currency`, `RefundStatus`
- Interfaces: `IRepository<T>`, `IUnitOfWork`, `IPaymentProvider`, `IMessageQueue`, `ICacheService`

**Rules**:
- No external dependencies
- Only pure domain logic
- No framework references

### Application Layer (`PaymentService.Application`)

**Purpose**: Business logic orchestration

**Contains**:
- Services: `PaymentService` (orchestrates payment operations)
- DTOs: `InitiatePaymentDto`, `PaymentResponseDto`, `RefundPaymentDto`
- Business rules and validation
- Use case implementations

**Rules**:
- Depends only on Core
- Framework-agnostic business logic
- No direct database or external service calls

### Infrastructure Layer (`PaymentService.Infrastructure`)

**Purpose**: External integrations and data access

**Contains**:
- Data: `PaymentDbContext`, `Repository<T>`, `UnitOfWork`
- Services: `RabbitMQService`, `RedisCacheService`
- Providers: `StripePaymentProvider`, `PaystackPaymentProvider`, `FlutterwavePaymentProvider`, `NombaPaymentProvider`

**Rules**:
- Implements Core interfaces
- Handles external dependencies (EF Core, RabbitMQ, Redis, HTTP clients)
- Provider-specific implementation details

### API Layer (`PaymentService.API`)

**Purpose**: HTTP interface

**Contains**:
- Controllers: `PaymentsController`, `WebhooksController`
- Configuration: `Program.cs`, middleware setup
- OpenAPI/Swagger documentation

### Worker Layer (`PaymentService.Worker`)

**Purpose**: Background processing

**Contains**:
- `PaymentProcessorWorker`: Processes payment queue messages
- Polling logic for pending payments
- Retry and circuit breaker policies

---

## Payment Flow

### 1. Initiate Payment

```mermaid
sequenceDiagram
    Client->>API: POST /api/payments/initiate
    API->>PaymentService: InitiatePaymentAsync(dto)
    PaymentService->>Database: Save Payment (Pending)
    PaymentService->>Provider: InitiatePaymentAsync()
    Provider->>External API: Create Payment
    External API-->>Provider: Authorization URL
    Provider-->>PaymentService: InitiatePaymentResponse
    PaymentService->>Database: Update ExternalReference
    PaymentService->>RabbitMQ: Publish payment.initiated
    RabbitMQ-->>Worker: Consume message
    PaymentService-->>API: PaymentResponseDto
    API-->>Client: 200 OK (Authorization URL)
```

### 2. Customer Completes Payment

Customer is redirected to `authorizationUrl` and completes payment on provider's hosted page.

### 3. Webhook Notification

```mermaid
sequenceDiagram
    Provider->>API: POST /api/webhooks/{provider}
    API->>Database: Log webhook
    API->>Provider Implementation: ValidateWebhookSignatureAsync()
    alt Valid Signature
        API->>Provider Implementation: ProcessWebhookAsync()
        Provider Implementation->>Provider Implementation: VerifyPaymentAsync()
        Provider Implementation->>External API: Verify Payment
        External API-->>Provider Implementation: Payment Status
        Provider Implementation-->>API: VerifyPaymentResponse
        API->>Database: Update Payment Status
        API-->>Provider: 200 OK
    else Invalid Signature
        API-->>Provider: 401 Unauthorized
    end
```

### 4. Verify Payment (Manual Check)

```mermaid
sequenceDiagram
    Client->>API: GET /api/payments/{ref}/verify
    API->>PaymentService: VerifyPaymentAsync(reference)
    PaymentService->>Database: Get Payment
    PaymentService->>Provider: VerifyPaymentAsync(reference)
    Provider->>External API: Verify Payment
    External API-->>Provider: Payment Details
    Provider-->>PaymentService: VerifyPaymentResponse
    PaymentService->>Database: Update Payment Status
    PaymentService-->>API: PaymentResponseDto
    API-->>Client: 200 OK
```

---

## Adding a New Payment Provider

### Step 1: Add Enum Value

Edit `Core/Enums/PaymentProvider.cs`:

```csharp
public enum PaymentProvider
{
    Stripe = 0,
    Paystack = 1,
    Flutterwave = 2,
    Nomba = 3,
    NewProvider = 4 // Add here
}
```

### Step 2: Implement IPaymentProvider

Create `Infrastructure/Services/Providers/NewProviderPaymentProvider.cs`:

```csharp
public class NewProviderPaymentProvider : IPaymentProvider
{
    private readonly HttpClient _httpClient;
    private readonly string _apiKey;

    public PaymentProvider ProviderName => PaymentProvider.NewProvider;

    public NewProviderPaymentProvider(
        IConfiguration configuration,
        IHttpClientFactory httpClientFactory)
    {
        _httpClient = httpClientFactory.CreateClient();
        _apiKey = configuration["NewProvider:ApiKey"];
        _httpClient.DefaultRequestHeaders.Add("Authorization", $"Bearer {_apiKey}");
    }

    public async Task<InitiatePaymentResponse> InitiatePaymentAsync(
        InitiatePaymentRequest request,
        CancellationToken cancellationToken)
    {
        // Implement provider-specific payment initiation
        // Return InitiatePaymentResponse
    }

    public async Task<VerifyPaymentResponse> VerifyPaymentAsync(
        string reference,
        CancellationToken cancellationToken)
    {
        // Implement provider-specific payment verification
    }

    public async Task<RefundPaymentResponse> RefundPaymentAsync(
        RefundPaymentRequest request,
        CancellationToken cancellationToken)
    {
        // Implement provider-specific refund
    }

    public async Task<bool> ValidateWebhookSignatureAsync(
        string payload,
        string signature,
        CancellationToken cancellationToken)
    {
        // Implement signature validation (HMAC, JWT, etc.)
    }

    public async Task<VerifyPaymentResponse> ProcessWebhookAsync(
        string payload,
        CancellationToken cancellationToken)
    {
        // Parse webhook, extract reference, verify payment
    }
}
```

### Step 3: Register Provider

Edit `API/Program.cs`:

```csharp
builder.Services.AddScoped<IPaymentProvider, NewProviderPaymentProvider>();
```

### Step 4: Add Webhook Endpoint

Edit `API/Controllers/WebhooksController.cs`:

```csharp
[HttpPost("newprovider")]
public async Task<IActionResult> NewProviderWebhook(CancellationToken cancellationToken)
{
    return await ProcessWebhook(PaymentProvider.NewProvider, cancellationToken);
}
```

### Step 5: Add Configuration

Edit `appsettings.json`:

```json
{
  "NewProvider": {
    "ApiKey": "your_api_key",
    "WebhookSecret": "your_webhook_secret"
  }
}
```

### Step 6: Test Provider

```bash
curl -X POST http://localhost:5000/api/payments/initiate \
  -H "Content-Type: application/json" \
  -d '{
    "amount": 1000,
    "currency": "USD",
    "provider": 4,
    "method": 0,
    "customerEmail": "test@example.com"
  }'
```

---

## Webhook Processing

### Signature Validation

Each provider uses different signature methods:

**Stripe**: `Stripe-Signature` header with `EventUtility.ConstructEvent()`

```csharp
var signature = Request.Headers["Stripe-Signature"];
var stripeEvent = EventUtility.ConstructEvent(payload, signature, webhookSecret);
```

**Paystack**: `x-paystack-signature` header with HMAC-SHA512

```csharp
using var hmac = new HMACSHA512(Encoding.UTF8.GetBytes(secretKey));
var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(payload));
var computedSignature = BitConverter.ToString(hash).Replace("-", "").ToLower();
return computedSignature == signature;
```

**Flutterwave**: `verif-hash` header with SHA256

```csharp
using var sha256 = SHA256.Create();
var hashBytes = sha256.ComputeHash(Encoding.UTF8.GetBytes(secretKey + payload));
var hash = BitConverter.ToString(hashBytes).Replace("-", "").ToLower();
return hash == signature;
```

**Nomba**: API key validation (no signature)

### Webhook Event Handling

All webhooks follow this flow:

1. **Log webhook**: Save to `WebhookLogs` table
2. **Validate signature**: Prevent spoofing
3. **Parse payload**: Extract payment reference
4. **Verify payment**: Call provider API to confirm
5. **Update database**: Update payment status
6. **Return 200**: Acknowledge receipt

### Idempotency

Webhooks may be sent multiple times. Ensure idempotent processing:

- Check current payment status before updating
- Use database transactions
- Log all webhook attempts

---

## Error Handling & Resilience

### Retry Policy (Polly)

```csharp
var retryPolicy = Policy
    .Handle<Exception>()
    .WaitAndRetryAsync(
        3, // Retry up to 3 times
        retryAttempt => TimeSpan.FromSeconds(Math.Pow(2, retryAttempt)), // Exponential backoff
        (exception, timeSpan, retryCount, context) =>
        {
            _logger.LogWarning(exception, "Retry {RetryCount} after {Delay}s", retryCount, timeSpan.TotalSeconds);
        });
```

### Circuit Breaker

```csharp
var circuitBreakerPolicy = Policy
    .Handle<Exception>()
    .CircuitBreakerAsync(
        5, // Open circuit after 5 consecutive failures
        TimeSpan.FromMinutes(1), // Keep circuit open for 1 minute
        (exception, duration) =>
        {
            _logger.LogError(exception, "Circuit breaker opened");
        },
        () =>
        {
            _logger.LogInformation("Circuit breaker reset");
        });
```

### Error Handling Pattern

```csharp
try
{
    await _retryPolicy.ExecuteAsync(async () =>
    {
        await _circuitBreakerPolicy.ExecuteAsync(async () =>
        {
            // Risky operation
        });
    });
}
catch (Exception ex)
{
    _logger.LogError(ex, "Operation failed");
    // Handle gracefully
}
```

---

## Database Design

### Entity Relationships

```
Customer (1) ────< (N) Payment
Payment (1) ────< (N) PaymentAttempt
Payment (1) ────< (N) Refund
Customer (1) ────< (N) SavedPaymentMethod
```

### Indexes

Critical indexes for performance:

```sql
CREATE INDEX IX_Payments_Reference ON Payments(Reference);
CREATE INDEX IX_Payments_CustomerEmail ON Payments(CustomerEmail);
CREATE INDEX IX_Payments_Status ON Payments(Status);
CREATE INDEX IX_Payments_CreatedAt ON Payments(CreatedAt);
CREATE INDEX IX_Payments_Provider ON Payments(Provider);
```

### Soft Deletes

All entities use `IsDeleted` flag:

```csharp
protected override void OnModelCreating(ModelBuilder modelBuilder)
{
    modelBuilder.Entity<Payment>().HasQueryFilter(p => !p.IsDeleted);
    modelBuilder.Entity<Refund>().HasQueryFilter(r => !r.IsDeleted);
    // etc.
}
```

---

## Message Queue Architecture

### RabbitMQ Setup

**Exchange**: `payment_exchange` (Topic)  
**Queues**:
- `payment_initiated_queue` ← `payment.initiated`
- `payment_completed_queue` ← `payment.completed`
- `payment_failed_queue` ← `payment.failed`

### Publishing Messages

```csharp
await _messageQueue.PublishAsync("payment.initiated", new
{
    PaymentId = payment.Id,
    Reference = reference,
    Provider = provider.ToString()
}, cancellationToken);
```

### Consuming Messages

```csharp
_messageQueue.Subscribe("payment_initiated_queue", "payment.initiated", async (message) =>
{
    var data = JsonSerializer.Deserialize<JsonDocument>(message);
    var paymentId = data.RootElement.GetProperty("PaymentId").GetInt32();
    
    // Process payment
});
```

---

## Caching Strategy

### Cache Keys

- `payment:{reference}`: Payment details
- `customer:{email}:payments`: Customer payment list

### TTL Strategy

- Payment details: 30 minutes
- Customer payments: 5 minutes

### Cache Invalidation

Invalidate cache on:
- Payment status change
- Refund processed
- Payment updated

```csharp
await _cacheService.RemoveAsync($"payment:{reference}");
await _cacheService.RemoveAsync($"customer:{customerEmail}:payments");
```

---

## Testing Strategy

### Unit Tests

Test business logic in isolation:

```csharp
[Fact]
public async Task InitiatePayment_ValidRequest_ReturnsSuccess()
{
    // Arrange
    var mockProvider = new Mock<IPaymentProvider>();
    var service = new PaymentService(mockProvider.Object, ...);
    
    // Act
    var result = await service.InitiatePaymentAsync(dto);
    
    // Assert
    Assert.True(result.Success);
}
```

### Integration Tests

Test with real database and services:

```csharp
public class PaymentIntegrationTests : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public async Task EndToEnd_Payment_Flow()
    {
        // Test full payment flow
    }
}
```

### Provider Tests

Use provider test environments:
- Stripe: Test mode with test cards
- Paystack: Test keys with test cards
- Flutterwave: Test environment
- Nomba: Sandbox environment

---

## Production Considerations

### Security

1. **Store secrets securely**: Use Azure Key Vault, AWS Secrets Manager
2. **HTTPS only**: Enforce TLS for all endpoints
3. **Rate limiting**: Prevent abuse
4. **Input validation**: Use FluentValidation
5. **API authentication**: Implement JWT bearer tokens

### Monitoring

1. **Application Insights**: Track requests, exceptions,dependencies
2. **Structured logging**: Use Serilog with enrichers
3. **Health checks**: Monitor dependencies
4. **Alerting**: Set up alerts for failures

### Scalability

1. **Horizontal scaling**: Run multiple API/Worker instances
2. **Database indexing**: Optimize queries
3. **Caching**: Use Redis for frequently accessed data
4. **Message queue**: RabbitMQ handles load distribution

### Disaster Recovery

1. **Database backups**: Automated daily backups
2. **Transaction logs**: Enable for point-in-time recovery
3. **Multi-region**: Deploy to multiple regions
4. **Failover**: Automatic failover for RabbitMQ and Redis

### Compliance

1. **PCI DSS**: Never store card details
2. **GDPR**: Implement data deletion APIs
3. **Audit logs**: Log all payment operations
4. **Encryption**: Encrypt sensitive data at rest

---

## Troubleshooting

### Payment Stuck in Pending

1. Check webhook logs
2. Manually verify with provider
3. Check worker is running
4. Verify RabbitMQ connection

### Webhook Not Received

1. Verify webhook URL is accessible (use ngrok for local)
2. Check provider dashboard webhook configuration
3. Review webhook logs in database
4. Verify signature validation logic

### Database Connection Issues

1. Check connection string
2. Verify SQL Server is running
3. Check firewall rules
4. Verify credentials

---

## Conclusion

The Payment Service provides a robust, scalable foundation for payment processing with multiple providers. Follow these patterns and best practices to extend and maintain the service.

For questions or issues:
- Review logs in `logs/` directory
- Check RabbitMQ management UI
- Verify provider API status pages
- Consult provider documentation
