using MediatR;
using NexusCommerce.Domain.Common;

namespace NexusCommerce.Application.Pricing.Commands;

public sealed record ActivatePromotionCommand(Guid PromotionId) : IRequest<Result>;
