using MediatR;
using NexusCommerce.Application.Payments.DTOs;
using NexusCommerce.Domain.Common;

namespace NexusCommerce.Application.Payments.Queries;

public sealed record GetPaymentByOrderIdQuery(Guid OrderId) : IRequest<Result<PaymentDto>>;
