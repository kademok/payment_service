-- Payment Service Database Schema
-- Generated for SQL Server

-- Main Payment table
CREATE TABLE Payments (
    Id INT PRIMARY KEY IDENTITY(1,1),
    Reference NVARCHAR(100) NOT NULL UNIQUE,
    ExternalReference NVARCHAR(255),
    Amount DECIMAL(18,2) NOT NULL,
    Currency NVARCHAR(10) NOT NULL,
    Provider INT NOT NULL, -- 0=Stripe, 1=Paystack, 2=Flutterwave, 3=Nomba
    Method INT NOT NULL, -- 0=Card, 1=BankTransfer, 2=MobileMoney, 3=USSD, 4=QRCode
    Status INT NOT NULL DEFAULT 0, -- 0=Pending, 1=Processing, 2=Success, 3=Failed, etc.
    
    CustomerEmail NVARCHAR(255) NOT NULL,
    CustomerPhone NVARCHAR(20),
    CustomerName NVARCHAR(255),
    
    AuthorizationUrl NVARCHAR(1000),
    CardLast4 NVARCHAR(4),
    CardBrand NVARCHAR(50),
    
    Metadata NVARCHAR(MAX), -- JSON
    
    CreatedAt DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
    UpdatedAt DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
    PaidAt DATETIME2,
    
    IsDeleted BIT NOT NULL DEFAULT 0,
    
    INDEX IX_Payments_Reference (Reference),
    INDEX IX_Payments_CustomerEmail (CustomerEmail),
    INDEX IX_Payments_Status (Status),
    INDEX IX_Payments_Provider (Provider),
    INDEX IX_Payments_CreatedAt (CreatedAt)
);

-- Payment Attempts table (for retry tracking)
CREATE TABLE PaymentAttempts (
    Id INT PRIMARY KEY IDENTITY(1,1),
    PaymentId INT NOT NULL,
    AttemptNumber INT NOT NULL,
    Status INT NOT NULL,
    ErrorMessage NVARCHAR(MAX),
    CreatedAt DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
    
    FOREIGN KEY (PaymentId) REFERENCES Payments(Id) ON DELETE CASCADE,
    INDEX IX_PaymentAttempts_PaymentId (PaymentId)
);

-- Refunds table
CREATE TABLE Refunds (
    Id INT PRIMARY KEY IDENTITY(1,1),
    PaymentId INT NOT NULL,
    Amount DECIMAL(18,2) NOT NULL,
    Status INT NOT NULL, -- 0=Pending, 1=Processing, 2=Success, 3=Failed
    Reason NVARCHAR(500),
    CreatedAt DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
    ProcessedAt DATETIME2,
    
    IsDeleted BIT NOT NULL DEFAULT 0,
    
    FOREIGN KEY (PaymentId) REFERENCES Payments(Id) ON DELETE CASCADE,
    INDEX IX_Refunds_PaymentId (PaymentId),
    INDEX IX_Refunds_Status (Status)
);

-- Customers table (optional, for saving customer data)
CREATE TABLE Customers (
    Id INT PRIMARY KEY IDENTITY(1,1),
    Email NVARCHAR(255) NOT NULL UNIQUE,
    Phone NVARCHAR(20),
    Name NVARCHAR(255),
    CreatedAt DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
    UpdatedAt DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
    
    IsDeleted BIT NOT NULL DEFAULT 0,
    
    INDEX IX_Customers_Email (Email)
);

-- Saved Payment Methods table (for card tokenization)
CREATE TABLE SavedPaymentMethods (
    Id INT PRIMARY KEY IDENTITY(1,1),
    CustomerId INT NOT NULL,
    Provider INT NOT NULL,
    ExternalId NVARCHAR(255) NOT NULL,
    Type NVARCHAR(50) NOT NULL, -- card, bank_account, etc.
    Last4 NVARCHAR(4),
    Brand NVARCHAR(50),
    ExpiryMonth INT,
    ExpiryYear INT,
    IsDefault BIT NOT NULL DEFAULT 0,
    CreatedAt DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
    
    IsDeleted BIT NOT NULL DEFAULT 0,
    
    FOREIGN KEY (CustomerId) REFERENCES Customers(Id) ON DELETE CASCADE,
    INDEX IX_SavedPaymentMethods_CustomerId (CustomerId),
    INDEX IX_SavedPaymentMethods_Provider (Provider)
);

-- Webhook Logs table
CREATE TABLE WebhookLogs (
    Id INT PRIMARY KEY IDENTITY(1,1),
    Provider INT NOT NULL,
    Payload NVARCHAR(MAX) NOT NULL,
    Signature NVARCHAR(500),
    IpAddress NVARCHAR(50),
    ProcessedSuccessfully BIT NOT NULL DEFAULT 0,
    ErrorMessage NVARCHAR(MAX),
    CreatedAt DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
    
    INDEX IX_WebhookLogs_Provider (Provider),
    INDEX IX_WebhookLogs_CreatedAt (CreatedAt),
    INDEX IX_WebhookLogs_ProcessedSuccessfully (ProcessedSuccessfully)
);

-- Payment Enums Reference

-- PaymentProvider
-- 0 = Stripe
-- 1 = Paystack
-- 2 = Flutterwave
-- 3 = Nomba

-- PaymentMethod
-- 0 = Card
-- 1 = BankTransfer
-- 2 = MobileMoney
-- 3 = USSD
-- 4 = QRCode

-- PaymentStatus
-- 0 = Pending
-- 1 = Processing
-- 2 = Success
-- 3 = Failed
-- 4 = Cancelled
-- 5 = Expired
-- 6 = Refunded
-- 7 = PartiallyRefunded
-- 8 = RequiresAction
-- 9 = Abandoned
-- 10 = Disputed

-- RefundStatus
-- 0 = Pending
-- 1 = Processing
-- 2 = Success
-- 3 = Failed

-- Sample Queries

-- Get all successful payments
-- SELECT * FROM Payments WHERE Status = 2 AND IsDeleted = 0;

-- Get customer payment history
-- SELECT * FROM Payments WHERE CustomerEmail = 'customer@example.com' AND IsDeleted = 0 ORDER BY CreatedAt DESC;

-- Get payments by provider
-- SELECT * FROM Payments WHERE Provider = 0 AND IsDeleted = 0; -- Stripe

-- Get pending payments
-- SELECT * FROM Payments WHERE Status = 0 AND IsDeleted = 0;

-- Get payment with refunds
-- SELECT p.*, r.* FROM Payments p
-- LEFT JOIN Refunds r ON r.PaymentId = p.Id
-- WHERE p.Reference = 'PAY_20240115120530_a1b2c3d4';

-- Get failed webhook logs
-- SELECT * FROM WebhookLogs WHERE ProcessedSuccessfully = 0 ORDER BY CreatedAt DESC;

-- Payment statistics
-- SELECT 
--     Provider,
--     Status,
--     COUNT(*) as Count,
--     SUM(Amount) as TotalAmount,
--     AVG(Amount) as AvgAmount
-- FROM Payments
-- WHERE IsDeleted = 0
-- GROUP BY Provider, Status;
