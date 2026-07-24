using MediatR;
using NexusCommerce.Application.Payments.DTOs;
using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.Payments;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Application.Payments.Queries;

public sealed class GetPaymentByOrderIdQueryHandler : IRequestHandler<GetPaymentByOrderIdQuery, Result<PaymentDto>>
{
    private readonly IPaymentRepository _paymentRepository;

    public GetPaymentByOrderIdQueryHandler(IPaymentRepository paymentRepository)
    {
        _paymentRepository = paymentRepository;
    }

    public async Task<Result<PaymentDto>> Handle(GetPaymentByOrderIdQuery request, CancellationToken cancellationToken)
    {
        var orderIdResult = OrderId.Create(request.OrderId);
        if (orderIdResult.IsFailure)
            return Result.Failure<PaymentDto>(orderIdResult.Error);

        var payment = await _paymentRepository.GetByOrderIdAsync(orderIdResult.Value, cancellationToken);
        if (payment is null)
            return Result.Failure<PaymentDto>("Payment not found for this order.");

        var dto = new PaymentDto(
            payment.Id,
            payment.OrderId.Value,
            payment.Amount.Amount,
            payment.Amount.Currency,
            payment.Status.ToString(),
            payment.TransactionId,
            payment.FailureReason,
            payment.InitiatedAt,
            payment.ResolvedAt);

        return Result.Success(dto);
    }
}
