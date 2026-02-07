# Payment Service - Quick Start Guide

Get the Payment Service up and running in 10 minutes.

## Prerequisites

- Docker Desktop (recommended) OR
- .NET 8 SDK + SQL Server + RabbitMQ + Redis

## Option 1: Docker (Recommended)

### Step 1: Update Configuration

Edit `src/PaymentService.API/appsettings.json`:

```json
{
  "Stripe": {
    "SecretKey": "sk_test_YOUR_KEY",
    "WebhookSecret": "whsec_YOUR_SECRET"
  },
  "Paystack": {
    "SecretKey": "sk_test_YOUR_KEY"
  },
  "Flutterwave": {
    "SecretKey": "FLWSECK_TEST-YOUR_KEY"
  },
  "Nomba": {
    "ApiKey": "YOUR_KEY",
    "AccountId": "YOUR_ACCOUNT_ID"
  }
}
```

**Copy the same keys** to `src/PaymentService.Worker/appsettings.json`.

### Step 2: Start Services

```bash
cd PaymentService
docker-compose up -d
```

This starts:
- SQL Server (port 1433)
- RabbitMQ (ports 5672, 15672)
- Redis (port 6379)
- Payment API (port 5000)
- Payment Worker

### Step 3: Verify Services

```bash
# Check containers
docker-compose ps

# Check API health
curl http://localhost:5000/health

# Access Swagger
# Open http://localhost:5000/swagger in browser

# Check RabbitMQ Management
# Open http://localhost:15672 (guest/guest)
```

### Step 4: Test Payment

```bash
curl -X POST http://localhost:5000/api/payments/initiate \
  -H "Content-Type: application/json" \
  -d '{
    "amount": 5000,
    "currency": "USD",
    "provider": 0,
    "method": 0,
    "customerEmail": "test@example.com",
    "customerName": "Test User"
  }'
```

### Step 5: View Logs

```bash
# API logs
docker logs -f payment-api

# Worker logs
docker logs -f payment-worker

# Or view files
cat src/PaymentService.API/logs/payment-api-*.txt
cat src/PaymentService.Worker/logs/payment-worker-*.txt
```

---

## Option 2: Manual Setup

### Step 1: Install Dependencies

**SQL Server:**
```bash
# Windows: Download from Microsoft
# macOS: docker run -e "ACCEPT_EULA=Y" -e "SA_PASSWORD=YourStrong@Passw0rd" -p 1433:1433 -d mcr.microsoft.com/mssql/server:2022-latest
# Linux: Via package manager or Docker
```

**RabbitMQ:**
```bash
# Windows: Download installer
# macOS: brew install rabbitmq
# Linux: apt-get install rabbitmq-server
# Or: docker run -d -p 5672:5672 -p 15672:15672 rabbitmq:3-management
```

**Redis:**
```bash
# Windows: Download from GitHub releases
# macOS: brew install redis
# Linux: apt-get install redis-server
# Or: docker run -d -p 6379:6379 redis:7-alpine
```

### Step 2: Update Connection Strings

Edit `src/PaymentService.API/appsettings.json` and `src/PaymentService.Worker/appsettings.json`:

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=localhost,1433;Database=PaymentServiceDb;User Id=sa;Password=YOUR_PASSWORD;TrustServerCertificate=True;",
    "Redis": "localhost:6379"
  },
  "RabbitMQ": {
    "Host": "localhost",
    "Port": "5672",
    "Username": "guest",
    "Password": "guest"
  }
}
```

### Step 3: Run Database Migration

```bash
cd src/PaymentService.API
dotnet ef migrations add InitialCreate
dotnet ef database update
```

### Step 4: Start Services

**Terminal 1 - API:**
```bash
cd src/PaymentService.API
dotnet run
```

**Terminal 2 - Worker:**
```bash
cd src/PaymentService.Worker
dotnet run
```

### Step 5: Test

```bash
curl http://localhost:5000/health
curl http://localhost:5000/swagger/index.html
```

---

## Test Payment Flows

### 1. Stripe Test Card

```bash
curl -X POST http://localhost:5000/api/payments/initiate \
  -H "Content-Type: application/json" \
  -d '{
    "amount": 5000,
    "currency": "USD",
    "provider": 0,
    "method": 0,
    "customerEmail": "test@example.com",
    "customerName": "Test User",
    "redirectUrl": "http://localhost:3000/success"
  }'
```

Use Stripe test card: `4242 4242 4242 4242`, any future expiry, any CVC.

### 2. Paystack Test Card

```bash
curl -X POST http://localhost:5000/api/payments/initiate \
  -H "Content-Type: application/json" \
  -d '{
    "amount": 50000,
    "currency": "NGN",
    "provider": 1,
    "method": 0,
    "customerEmail": "test@example.com",
    "customerPhone": "+2348012345678"
  }'
```

Use Paystack test card: `5060 6666 6666 6666 6666`, expiry `12/24`, CVV `123`, PIN `1234`, OTP `123456`.

### 3. Verify Payment

```bash
curl http://localhost:5000/api/payments/{REFERENCE}/verify
```

Replace `{REFERENCE}` with the reference from step 1 or 2.

---

## Configure Webhooks (Optional)

For local testing, use [ngrok](https://ngrok.com/):

```bash
# Terminal 3
ngrok http 5000
```

Copy the HTTPS URL (e.g., `https://abc123.ngrok.io`) and configure in provider dashboards:

- **Stripe**: https://dashboard.stripe.com/webhooks
- **Paystack**: https://dashboard.paystack.com/#/settings/developer
- **Flutterwave**: https://dashboard.flutterwave.com/settings/webhooks
- **Nomba**: Contact Nomba support

Webhook URLs:
```
https://abc123.ngrok.io/api/webhooks/stripe
https://abc123.ngrok.io/api/webhooks/paystack
https://abc123.ngrok.io/api/webhooks/flutterwave
https://abc123.ngrok.io/api/webhooks/nomba
```

---

## Troubleshooting

### Database Connection Failed

**Error:** `A network-related or instance-specific error occurred`

**Solution:**
1. Verify SQL Server is running
2. Check connection string Password
3. Enable TCP/IP in SQL Server Configuration Manager
4. Ensure port 1433 is not blocked by firewall

### RabbitMQ Connection Failed

**Error:** `RabbitMQ.Client.Exceptions.BrokerUnreachableException`

**Solution:**
1. Verify RabbitMQ is running: `rabbitmqctl status`
2. Check RabbitMQ management console: http://localhost:15672
3. Verify credentials in appsettings.json

### Redis Connection Failed

**Error:** `StackExchange.Redis.RedisConnectionException`

**Solution:**
1. Verify Redis is running: `redis-cli ping` (should return PONG)
2. Check Redis connection string in appsettings.json
3. Linux/Mac: `sudo systemctl start redis`

### Payment Provider Error

**Error:** `Payment provider Stripe not configured`

**Solution:**
1. Verify API keys in appsettings.json
2. Ensure keys match provider format:
   - Stripe: `sk_test_...` or `sk_live_...`
   - Paystack: `sk_test_...` or `sk_live_...`
   - Flutterwave: `FLWSECK_TEST-...` or `FLWSECK-...`
   - Nomba: Check with Nomba support

### Webhook Signature Validation Failed

**Error:** `Invalid webhook signature`

**Solution:**
1. Verify webhook secret in appsettings.json
2. Check provider documentation for signature header name
3. Use ngrok HTTPS URL (not HTTP) for webhooks
4. Test with provider's webhook testing tool

---

## Next Steps

1. **Read Full Documentation**: Check [README.md](README.md)
2. **API Examples**: See [API_EXAMPLES.md](API_EXAMPLES.md)
3. **Production Deployment**: Configure HTTPS, environment variables, monitoring
4. **Add Authentication**: Implement JWT or API key authentication
5. **Rate Limiting**: Add rate limiting middleware
6. **Monitoring**: Set up Application Insights or similar

---

## Getting Help

- Check logs: `logs/payment-api-*.txt` and `logs/payment-worker-*.txt`
- Review provider documentation
- Check RabbitMQ queue status: http://localhost:15672
- Verify database records: Connect to SQL Server and query Payment table

---

## Clean Up

### Docker

```bash
docker-compose down
docker-compose down -v  # Also remove volumes
```

### Manual

```bash
# Stop services (Ctrl+C in terminals)

# Drop database
sqlcmd -S localhost -U sa -P "YourStrong@Passw0rd" -Q "DROP DATABASE PaymentServiceDb"
```

---

## Summary

You now have a fully functional payment aggregation service with:

✅ Multi-provider support (Stripe, Paystack, Flutterwave, Nomba)  
✅ Payment initiation, verification, and refunds  
✅ Webhook handling for real-time updates  
✅ Background worker for async processing  
✅ Resilience patterns (retry, circuit breaker)  
✅ Structured logging  
✅ RESTful API with Swagger documentation  

Start integrating payments into your application! 🚀
