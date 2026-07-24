using MediatR;
using NexusCommerce.Domain.Common;

namespace NexusCommerce.Application.Payments.Commands;

public sealed record InitiatePaymentCommand(Guid OrderId) : IRequest<Result<Guid>>;
