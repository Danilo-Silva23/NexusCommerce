using MediatR;
using NexusCommerce.Domain.Common;

namespace NexusCommerce.Application.Payments.Commands;

public sealed record FailPaymentCommand(Guid PaymentId, string FailureReason) : IRequest<Result>;
