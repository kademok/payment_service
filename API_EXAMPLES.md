# Payment Service API Examples

Complete examples for integrating with the Payment Service API.

## Table of Contents

1. [Authentication](#authentication)
2. [Stripe Payments](#stripe-payments)
3. [Paystack Payments](#paystack-payments)
4. [Flutterwave Payments](#flutterwave-payments)
5. [Nomba Payments](#nomba-payments)
6. [Refunds](#refunds)
7. [Webhooks](#webhooks)
8. [Error Handling](#error-handling)

## Base URL

```
http://localhost:5000/api
```

## Authentication

Currently, the API does not require authentication. In production, implement JWT bearer tokens or API keys.

---

## Stripe Payments

### 1. Initiate Stripe Payment

```bash
curl -X POST http://localhost:5000/api/payments/initiate \
  -H "Content-Type: application/json" \
  -d '{
    "amount": 5000,
    "currency": "USD",
    "provider": 0,
    "method": 0,
    "customerEmail": "john@example.com",
    "customerName": "John Doe",
    "redirectUrl": "https://yoursite.com/payment/success",
    "metadata": {
      "orderId": "ORD12345",
      "productName": "Premium Subscription"
    }
  }'
```

**Response:**
```json
{
  "reference": "PAY_20240115120530_a1b2c3d4",
  "authorizationUrl": "https://checkout.stripe.com/pay/cs_test_a1b2c3d4...",
  "status": 0,
  "amount": 5000,
  "currency": "USD",
  "provider": 0
}
```

### 2. Verify Stripe Payment

```bash
curl http://localhost:5000/api/payments/PAY_20240115120530_a1b2c3d4/verify
```

**Response:**
```json
{
  "reference": "PAY_20240115120530_a1b2c3d4",
  "status": 2,
  "amount": 5000,
  "currency": "USD",
  "provider": 0
}
```

---

## Paystack Payments

### 1. Initiate Paystack Card Payment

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
    "customerName": "Chidi Okeke",
    "redirectUrl": "https://yoursite.com/payment/success"
  }'
```

**Response:**
```json
{
  "reference": "PAY_20240115120645_b2c3d4e5",
  "authorizationUrl": "https://checkout.paystack.com/xyz123",
  "status": 0,
  "amount": 50000,
  "currency": "NGN",
  "provider": 1
}
```

### 2. Initiate Paystack Bank Transfer

```bash
curl -X POST http://localhost:5000/api/payments/initiate \
  -H "Content-Type: application/json" \
  -d '{
    "amount": 75000,
    "currency": "NGN",
    "provider": 1,
    "method": 1,
    "customerEmail": "customer@example.com",
    "customerPhone": "+2348012345678",
    "customerName": "Chidi Okeke"
  }'
```

### 3. Verify Paystack Payment

```bash
curl http://localhost:5000/api/payments/PAY_20 240115120645_b2c3d4e5/verify
```

---

## Flutterwave Payments

### 1. Initiate Flutterwave Payment

```bash
curl -X POST http://localhost:5000/api/payments/initiate \
  -H "Content-Type: application/json" \
  -d '{
    "amount": 25000,
    "currency": "KES",
    "provider": 2,
    "method": 2,
    "customerEmail": "customer@example.com",
    "customerPhone": "+254712345678",
    "customerName": "Jane Mwangi",
    "redirectUrl": "https://yoursite.com/payment/success",
    "metadata": {
      "orderId": "ORD67890"
    }
  }'
```

**Response:**
```json
{
  "reference": "PAY_20240115120730_c3d4e5f6",
  "authorizationUrl": "https://checkout.flutterwave.com/payment/xyz789",
  "status": 0,
  "amount": 25000,
  "currency": "KES",
  "provider": 2
}
```

### 2. Verify Flutterwave Payment

```bash
curl http://localhost:5000/api/payments/PAY_20240115120730_c3d4e5f6/verify
```

---

## Nomba Payments

### 1. Initiate Nomba Payment

```bash
curl -X POST http://localhost:5000/api/payments/initiate \
  -H "Content-Type: application/json" \
  -d '{
    "amount": 100000,
    "currency": "NGN",
    "provider": 3,
    "method": 0,
    "customerEmail": "customer@example.com",
    "callbackUrl": "https://yoursite.com/payment/callback"
  }'
```

**Response:**
```json
{
  "reference": "PAY_20240115120815_d4e5f6g7",
  "authorizationUrl": "https://nomba.com/checkout/abc456",
  "status": 0,
  "amount": 100000,
  "currency": "NGN",
  "provider": 3
}
```

### 2. Verify Nomba Payment

```bash
curl http://localhost:5000/api/payments/PAY_20240115120815_d4e5f6g7/verify
```

---

## Refunds

### 1. Full Refund

```bash
curl -X POST http://localhost:5000/api/payments/PAY_20240115120530_a1b2c3d4/refund \
  -H "Content-Type: application/json" \
  -d '{
    "reason": "Customer requested cancellation"
  }'
```

**Response:**
```json
{
  "reference": "PAY_20240115120530_a1b2c3d4",
  "status": 6,
  "amount": 5000,
  "currency": "USD",
  "provider": 0
}
```

### 2. Partial Refund

```bash
curl -X POST http://localhost:5000/api/payments/PAY_20240115120530_a1b2c3d4/refund \
  -H "Content-Type: application/json" \
  -d '{
    "amount": 2500,
    "reason": "Partial cancellation - one item returned"
  }'
```

**Response:**
```json
{
  "reference": "PAY_20240115120530_a1b2c3d4",
  "status": 7,
  "amount": 5000,
  "currency": "USD",
  "provider": 0
}
```

---

## Get Payment Information

### 1. Get Payment by Reference

```bash
curl http://localhost:5000/api/payments/PAY_20240115120530_a1b2c3d4
```

**Response:**
```json
{
  "id": 1,
  "reference": "PAY_20240115120530_a1b2c3d4",
  "amount": 5000,
  "currency": "USD",
  "provider": 0,
  "method": 0,
  "status": 2,
  "customerEmail": "john@example.com",
  "customerName": "John Doe",
  "cardLast4": "4242",
  "cardBrand": "visa",
  "createdAt": "2024-01-15T12:05:30Z",
  "paidAt": "2024-01-15T12:06:15Z"
}
```

### 2. Get Customer Payments

```bash
curl http://localhost:5000/api/payments/customer/john@example.com
```

**Response:**
```json
[
  {
    "id": 1,
    "reference": "PAY_20240115120530_a1b2c3d4",
    "amount": 5000,
    "currency": "USD",
    "status": 2,
    "createdAt": "2024-01-15T12:05:30Z"
  },
  {
    "id": 2,
    "reference": "PAY_20240114103020_x9y8z7w6",
    "amount": 3000,
    "currency": "USD",
    "status": 2,
    "createdAt": "2024-01-14T10:30:20Z"
  }
]
```

---

## Webhooks

### Stripe Webhook

**Endpoint:** `POST /api/webhooks/stripe`

**Headers:**
```
Stripe-Signature: t=1492774577,v1=5257a869e7ecebeda32affa62cdca3fa51cad7e77a0e56ff536d0ce8e108d8bd
```

**Payload:**
```json
{
  "type": "checkout.session.completed",
  "data": {
    "object": {
      "id": "cs_test_abc123",
      "payment_status": "paid",
      "amount_total": 5000,
      "currency": "usd"
    }
  }
}
```

### Paystack Webhook

**Endpoint:** `POST /api/webhooks/paystack`

**Headers:**
```
x-paystack-signature: 5a8dd994d9d2e3a7d9f1c5e8b9c0d3f4a5b6c7d8e9f0a1b2c3d4e5f6
```

**Payload:**
```json
{
  "event": "charge.success",
  "data": {
    "reference": "PAY_20240115120645_b2c3d4e5",
    "amount": 5000000,
    "currency": "NGN",
    "status": "success"
  }
}
```

### Flutterwave Webhook

**Endpoint:** `POST /api/webhooks/flutterwave`

**Headers:**
```
verif-hash: your_secret_hash
```

**Payload:**
```json
{
  "event": "charge.completed",
  "data": {
    "tx_ref": "PAY_20240115120730_c3d4e5f6",
    "amount": 25000,
    "currency": "KES",
    "status": "successful"
  }
}
```

### Nomba Webhook

**Endpoint:** `POST /api/webhooks/nomba`

**Payload:**
```json
{
  "event": "payment.completed",
  "data": {
    "reference": "PAY_20240115120815_d4e5f6g7",
    "amount": 100000,
    "currency": "NGN",
    "status": "completed"
  }
}
```

---

## Error Handling

### Error Response Format

```json
{
  "error": "Error message description"
}
```

### Common HTTP Status Codes

- `200 OK`: Request succeeded
- `400 Bad Request`: Invalid request parameters
- `404 Not Found`: Resource not found
- `500 Internal Server Error`: Server error

### Example Error Responses

**400 Bad Request:**
```json
{
  "error": "Payment provider Stripe not configured"
}
```

**404 Not Found:**
```json
{
  "error": "Payment PAY_INVALID_REF not found"
}
```

**500 Internal Server Error:**
```json
{
  "error": "Payment initiation failed"
}
```

---

## C# SDK Example

```csharp
using System.Net.Http.Json;

public class PaymentClient
{
    private readonly HttpClient _httpClient;

    public PaymentClient(string baseUrl)
    {
        _httpClient = new HttpClient { BaseAddress = new Uri(baseUrl) };
    }

    public async Task<PaymentResponse> InitiatePaymentAsync(InitiatePaymentDto dto)
    {
        var response = await _httpClient.PostAsJsonAsync("/api/payments/initiate", dto);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<PaymentResponse>();
    }

    public async Task<PaymentResponse> VerifyPaymentAsync(string reference)
    {
        var response = await _httpClient.GetAsync($"/api/payments/{reference}/verify");
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<PaymentResponse>();
    }

    public async Task<PaymentResponse> RefundPaymentAsync(string reference, RefundDto dto)
    {
        var response = await _httpClient.PostAsJsonAsync($"/api/payments/{reference}/refund", dto);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<PaymentResponse>();
    }
}

// Usage
var client = new PaymentClient("http://localhost:5000");

var payment = await client.InitiatePaymentAsync(new InitiatePaymentDto
{
    Amount = 5000,
    Currency = "USD",
    Provider = PaymentProvider.Stripe,
    Method = PaymentMethod.Card,
    CustomerEmail = "customer@example.com",
    CustomerName = "John Doe"
});

Console.WriteLine($"Payment URL: {payment.AuthorizationUrl}");
Console.WriteLine($"Reference: {payment.Reference}");
```

---

## JavaScript/TypeScript Example

```typescript
class PaymentClient {
  constructor(private baseUrl: string) {}

  async initiatePayment(dto: InitiatePaymentDto): Promise<PaymentResponse> {
    const response = await fetch(`${this.baseUrl}/api/payments/initiate`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(dto)
    });
    
    if (!response.ok) throw new Error('Payment initiation failed');
    return response.json();
  }

  async verifyPayment(reference: string): Promise<PaymentResponse> {
    const response = await fetch(`${this.baseUrl}/api/payments/${reference}/verify`);
    
    if (!response.ok) throw new Error('Payment verification failed');
    return response.json();
  }

  async refundPayment(reference: string, dto: RefundDto): Promise<PaymentResponse> {
    const response = await fetch(`${this.baseUrl}/api/payments/${reference}/refund`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(dto)
    });
    
    if (!response.ok) throw new Error('Refund failed');
    return response.json();
  }
}

// Usage
const client = new PaymentClient('http://localhost:5000');

const payment = await client.initiatePayment({
  amount: 5000,
  currency: 'USD',
  provider: 0, // Stripe
  method: 0, // Card
  customerEmail: 'customer@example.com',
  customerName: 'John Doe',
  redirectUrl: 'https://yoursite.com/success'
});

console.log('Payment URL:', payment.authorizationUrl);
console.log('Reference:', payment.reference);

// Redirect user to authorization URL
window.location.href = payment.authorizationUrl;
```

---

## Testing Webhooks Locally

Use [ngrok](https://ngrok.com/) to expose your local server:

```bash
ngrok http 5000
```

Then configure your webhook URLs in payment provider dashboards:
```
https://your-ngrok-url.ngrok.io/api/webhooks/stripe
https://your-ngrok-url.ngrok.io/api/webhooks/paystack
https://your-ngrok-url.ngrok.io/api/webhooks/flutterwave
https://your-ngrok-url.ngrok.io/api/webhooks/nomba
```
