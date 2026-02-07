# Payment Service

A robust, scalable payment aggregation service built with .NET 8 that integrates multiple payment providers (Stripe, Paystack, Flutterwave, Nomba) through a unified API. Support various payment methods including cards, bank transfers, mobile money, USSD, and QR codes.

## Features

- **Multi-Provider Support**: Integrate with Stripe, Paystack, Flutterwave, and Nomba
- **Multiple Payment Methods**: Card, Bank Transfer, Mobile Money, USSD, QR Code
- **Payment Operations**: Initiate, verify, and refund payments
- **Webhook Handling**: Automatic payment status updates from providers
- **Clean Architecture**: Separation of concerns with Core, Application, Infrastructure, and API layers
- **Message Queue**: RabbitMQ for asynchronous payment processing
- **Caching**: Redis for improved performance
- **Resilience**: Polly retry policies and circuit breakers
- **Logging**: Structured logging with Serilog
- **Containerized**: Docker and Docker Compose support
- **Database**: SQL Server with Entity Framework Core
- **RESTful API**: OpenAPI/Swagger documentation

## Tech Stack

- .NET 8
- ASP.NET Core Web API
- Entity Framework Core 8.0
- SQL Server
- RabbitMQ 3.13
- Redis 7
- Polly 8.2
- Serilog 3.1
- Stripe.NET 43.15
- Docker & Docker Compose

## Project Structure

```
PaymentService/
├── src/
│   ├── PaymentService.Core/           # Domain entities, enums, interfaces
│   ├── PaymentService.Application/    # Business logic, DTOs, services
│   ├── PaymentService.Infrastructure/ # Data access, external services, providers
│   ├── PaymentService.API/           # REST API controllers, Program.cs
│   └── PaymentService.Worker/        # Background payment processor
├── docker-compose.yml
├── Dockerfile
├── Dockerfile.worker
└── README.md
```

## Getting Started

### Prerequisites

- .NET 8 SDK
- SQL Server (or Docker)
- RabbitMQ (or Docker)
- Redis (or Docker)
- Payment provider API keys (Stripe, Paystack, Flutterwave, Nomba)

### Quick Start with Docker

1. **Clone the repository**
   ```bash
   cd PaymentService
   ```

2. **Update configuration**
   
   Edit `src/PaymentService.API/appsettings.json` and `src/PaymentService.Worker/appsettings.json` with your payment provider API keys:
   
   ```json
   {
     "Stripe": {
       "SecretKey": "sk_test_your_stripe_key",
       "WebhookSecret": "whsec_your_webhook_secret"
     },
     "Paystack": {
       "SecretKey": "sk_test_your_paystack_key"
     },
     "Flutterwave": {
       "SecretKey": "FLWSECK_TEST-your_flutterwave_key"
     },
     "Nomba": {
       "ApiKey": "your_nomba_key",
       "AccountId": "your_nomba_account_id"
     }
   }
   ```

3. **Start all services**
   ```bash
   docker-compose up -d
   ```

4. **Access the API**
   - API: http://localhost:5000
   - Swagger: http://localhost:5000/swagger
   - RabbitMQ Management: http://localhost:15672 (guest/guest)

### Manual Setup

1. **Install dependencies**
   ```bash
   dotnet restore
   ```

2. **Update connection strings** in `appsettings.json`

3. **Run migrations**
   ```bash
   cd src/PaymentService.API
   dotnet ef database update
   ```

4. **Start the API**
   ```bash
   dotnet run --project src/PaymentService.API
   ```

5. **Start the Worker** (in separate terminal)
   ```bash
   dotnet run --project src/PaymentService.Worker
   ```

## API Endpoints

### Payments

| Method | Endpoint | Description |
|--------|----------|-------------|
| POST | `/api/payments/initiate` | Initiate a new payment |
| GET | `/api/payments/{reference}/verify` | Verify payment status |
| POST | `/api/payments/{reference}/refund` | Refund a payment |
| GET | `/api/payments/{reference}` | Get payment details |
| GET | `/api/payments/customer/{email}` | Get customer payments |

### Webhooks

| Method | Endpoint | Description |
|--------|----------|-------------|
| POST | `/api/webhooks/stripe` | Stripe webhook endpoint |
| POST | `/api/webhooks/paystack` | Paystack webhook endpoint |
| POST | `/api/webhooks/flutterwave` | Flutterwave webhook endpoint |
| POST | `/api/webhooks/nomba` | Nomba webhook endpoint |

## Usage Examples

### Initiate Payment with Stripe

```bash
curl -X POST http://localhost:5000/api/payments/initiate \
  -H "Content-Type: application/json" \
  -d '{
    "amount": 5000,
    "currency": "USD",
    "provider": 0,
    "method": 0,
    "customerEmail": "customer@example.com",
    "customerName": "John Doe",
    "redirectUrl": "https://yoursite.com/success"
  }'
```

**Response:**
```json
{
  "reference": "PAY_20240115120530_1a2b3c4d",
  "authorizationUrl": "https://checkout.stripe.com/pay/cs_test_...",
  "status": 0,
  "amount": 5000,
  "currency": "USD",
  "provider": 0
}
```

### Initiate Payment with Paystack

```bash
curl -X POST http://localhost:5000/api/payments/initiate \
  -H "Content-Type: application/json" \
  -d '{
    "amount": 50000,
    "currency": "NGN",
    "provider": 1,
    "method": 0,
    "customerEmail": "customer@example.com",
    "customerPhone": "+2348012345678",
    "customerName": "John Doe"
  }'
```

### Verify Payment

```bash
curl http://localhost:5000/api/payments/PAY_20240115120530_1a2b3c4d/verify
```

**Response:**
```json
{
  "reference": "PAY_20240115120530_1a2b3c4d",
  "status": 2,
  "amount": 5000,
  "currency": "USD",
  "provider": 0
}
```

### Refund Payment

```bash
curl -X POST http://localhost:5000/api/payments/PAY_20240115120530_1a2b3c4d/refund \
  -H "Content-Type: application/json" \
  -d '{
    "amount": 2500,
    "reason": "Customer requested partial refund"
  }'
```

## Payment Providers

### Provider Enum Values

- `0` = Stripe (International, card payments)
- `1` = Paystack (Nigeria, Ghana, South Africa, card, bank transfer, USSD)
- `2` = Flutterwave (Pan-African, multiple payment methods)
- `3` = Nomba (Nigeria, card, bank transfer, USSD)

### Payment Method Enum Values

- `0` = Card
- `1` = BankTransfer
- `2` = MobileMoney
- `3` = USSD
- `4` = QRCode

### Payment Status Enum Values

- `0` = Pending
- `1` = Processing
- `2` = Success
- `3` = Failed
- `4` = Cancelled
- `5` = Expired
- `6` = Refunded
- `7` = PartiallyRefunded
- `8` = RequiresAction (3D Secure, etc.)
- `9` = Abandoned
- `10` = Disputed

## Webhook Configuration

Configure webhooks in your payment provider dashboards:

### Stripe
- URL: `https://your-domain.com/api/webhooks/stripe`
- Events: `checkout.session.completed`, `payment_intent.succeeded`, `charge.refunded`

### Paystack
- URL: `https://your-domain.com/api/webhooks/paystack`
- Events: `charge.success`, `charge.failed`

### Flutterwave
- URL: `https://your-domain.com/api/webhooks/flutterwave`
- Hash: Your Secret Hash
- Events: `charge.completed`

### Nomba
- URL: `https://your-domain.com/api/webhooks/nomba`
- Events: `payment.completed`

## Architecture

The service follows Clean Architecture principles:

- **Core Layer**: Domain entities, enums, and interfaces (no dependencies)
- **Application Layer**: Business logic, services, DTOs
- **Infrastructure Layer**: Data access, external services, payment providers
- **API Layer**: Controllers, middleware, configuration
- **Worker Layer**: Background job processing

## Database Schema

Key entities:
- **Payment**: Core payment records
- **PaymentAttempt**: Payment attempt history
- **Refund**: Refund records
- **Customer**: Customer information (optional)
- **SavedPaymentMethod**: Tokenized payment methods
- **WebhookLog**: Webhook event logs

## Error Handling

The service implements comprehensive error handling:

- **400 Bad Request**: Invalid input
- **404 Not Found**: Resource not found
- **500 Internal Server Error**: Server errors
- **All errors logged** with Serilog

## Monitoring & Logging

- **Structured logging** with Serilog
- **Log files**: `logs/payment-api-{date}.txt`, `logs/payment-worker-{date}.txt`
- **Health checks**: `/health` endpoint
- **RabbitMQ monitoring**: http://localhost:15672

## Security

- **Webhook signature validation** for all providers
- **HTTPS required** in production
- **API keys** stored in configuration (use Azure Key Vault, AWS Secrets Manager in production)
- **SQL injection prevention** via EF Core parameterized queries

## Testing

```bash
# Run tests
dotnet test

# Generate coverage report
dotnet test /p:CollectCoverage=true
```

## Deployment

### Deploy to Azure

1. Create Azure resources (App Service, SQL Database, Redis Cache)
2. Configure connection strings in Azure App Service
3. Deploy API and Worker as separate App Services
4. Configure webhooks with your Azure domain

### Deploy to AWS

1. Create ECS cluster or use Elastic Beanstalk
2. Set up RDS for SQL Server
3. Configure ElastiCache for Redis
4. Deploy containers from ECR

## Contributing

1. Fork the repository
2. Create feature branch (`git checkout -b feature/amazing-feature`)
3. Commit changes (`git commit -m 'Add amazing feature'`)
4. Push to branch (`git push origin feature/amazing-feature`)
5. Open Pull Request

## License

This project is licensed under the MIT License.

## Support

For issues and questions:
- Create an issue in the repository
- Check existing documentation
- Review provider-specific documentation:
  - [Stripe Docs](https://stripe.com/docs)
  - [Paystack Docs](https://paystack.com/docs)
  - [Flutterwave Docs](https://developer.flutterwave.com)
  - [Nomba Docs](https://docs.nomba.com)

## Acknowledgments

- Stripe.NET SDK
- RabbitMQ
- Polly
- Entity Framework Core
- Serilog
