using MediatR;
using NexusCommerce.Domain.Common;

namespace NexusCommerce.Application.Pricing.Commands;

public sealed record DeactivatePromotionCommand(Guid PromotionId) : IRequest<Result>;
