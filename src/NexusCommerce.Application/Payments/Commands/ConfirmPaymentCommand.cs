using MediatR;
using NexusCommerce.Domain.Common;

namespace NexusCommerce.Application.Payments.Commands;

public sealed record ConfirmPaymentCommand(Guid PaymentId, string TransactionId) : IRequest<Result>;
