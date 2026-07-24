namespace NexusCommerce.Application.Payments.DTOs;

public sealed record PaymentDto(
    Guid Id,
    Guid OrderId,
    decimal Amount,
    string Currency,
    string Status,
    string? TransactionId,
    string? FailureReason,
    DateTime InitiatedAt,
    DateTime? ResolvedAt
);
