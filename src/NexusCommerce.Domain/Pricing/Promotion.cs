using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.Enums;
using NexusCommerce.Domain.Events;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Domain.Pricing;

/// <summary>
/// Representa uma regra de precificação/campanha promocional (cupom de desconto).
/// KISS: PricingRule e Promotion, na visão estratégica, descrevem o mesmo conceito tático
/// nesta fase do projeto (uma regra de desconto aplicável a um pedido) — modelados como um
/// único Aggregate Root para evitar duas classes com responsabilidade idêntica. Se o roadmap
/// exigir regras de precificação sem cupom (ex: preço dinâmico por demanda), separar em
/// PricingRule (motor de preço) vs Promotion (cupom) nesse momento.
/// </summary>
public sealed class Promotion : AggregateRoot<PromotionId>
{
    private const int MinCodeLength = 3;
    private const int MaxCodeLength = 30;

    public string Code { get; private set; } = string.Empty;
    public DiscountType Type { get; private set; }
    public Percentage? PercentageValue { get; private set; }
    public Money? FixedAmountValue { get; private set; }
    public Money? MinimumOrderAmount { get; private set; }
    public DateTime ValidFrom { get; private set; }
    public DateTime ValidUntil { get; private set; }
    public int? UsageLimit { get; private set; }
    public int UsageCount { get; private set; }
    public bool IsActive { get; private set; }

    private Promotion() { }

    private Promotion(
        PromotionId id,
        string code,
        DiscountType type,
        Percentage? percentageValue,
        Money? fixedAmountValue,
        Money? minimumOrderAmount,
        DateTime validFrom,
        DateTime validUntil,
        int? usageLimit) : base(id)
    {
        Code = code;
        Type = type;
        PercentageValue = percentageValue;
        FixedAmountValue = fixedAmountValue;
        MinimumOrderAmount = minimumOrderAmount;
        ValidFrom = validFrom;
        ValidUntil = validUntil;
        UsageLimit = usageLimit;
        UsageCount = 0;
        IsActive = true;
    }

    public static Result<Promotion> CreatePercentageDiscount(
        string code,
        Percentage percentage,
        DateTime validFrom,
        DateTime validUntil,
        Money? minimumOrderAmount = null,
        int? usageLimit = null)
    {
        var codeValidation = ValidateAndNormalizeCode(code);
        if (codeValidation.IsFailure)
            return Result.Failure<Promotion>(codeValidation.Error);

        var commonValidation = ValidateCommonRules(validFrom, validUntil, usageLimit);
        if (commonValidation.IsFailure)
            return Result.Failure<Promotion>(commonValidation.Error);

        var promotion = new Promotion(
            PromotionId.New(), codeValidation.Value, DiscountType.Percentage,
            percentage, null, minimumOrderAmount, validFrom, validUntil, usageLimit);

        promotion.AddDomainEvent(new PromotionCreatedEvent(promotion.Id, promotion.Code));
        return Result.Success(promotion);
    }

    public static Result<Promotion> CreateFixedAmountDiscount(
        string code,
        Money fixedAmount,
        DateTime validFrom,
        DateTime validUntil,
        Money? minimumOrderAmount = null,
        int? usageLimit = null)
    {
        var codeValidation = ValidateAndNormalizeCode(code);
        if (codeValidation.IsFailure)
            return Result.Failure<Promotion>(codeValidation.Error);

        if (!fixedAmount.IsPositive())
            return Result.Failure<Promotion>("Fixed discount amount must be greater than zero.");

        var commonValidation = ValidateCommonRules(validFrom, validUntil, usageLimit);
        if (commonValidation.IsFailure)
            return Result.Failure<Promotion>(commonValidation.Error);

        var promotion = new Promotion(
            PromotionId.New(), codeValidation.Value, DiscountType.FixedAmount,
            null, fixedAmount, minimumOrderAmount, validFrom, validUntil, usageLimit);

        promotion.AddDomainEvent(new PromotionCreatedEvent(promotion.Id, promotion.Code));
        return Result.Success(promotion);
    }

    private static Result<string> ValidateAndNormalizeCode(string code)
    {
        if (string.IsNullOrWhiteSpace(code))
            return Result.Failure<string>("Promotion code is required.");

        var normalized = code.Trim().ToUpperInvariant();

        if (normalized.Length is < MinCodeLength or > MaxCodeLength)
            return Result.Failure<string>($"Promotion code must be between {MinCodeLength} and {MaxCodeLength} characters.");

        return Result.Success(normalized);
    }

    private static Result ValidateCommonRules(DateTime validFrom, DateTime validUntil, int? usageLimit)
    {
        if (validUntil <= validFrom)
            return Result.Failure("ValidUntil must be after ValidFrom.");

        if (usageLimit is <= 0)
            return Result.Failure("UsageLimit must be greater than zero when provided.");

        return Result.Success();
    }

    public bool IsValidAt(DateTime moment)
    {
        if (!IsActive) return false;
        if (moment < ValidFrom || moment > ValidUntil) return false;
        if (UsageLimit.HasValue && UsageCount >= UsageLimit.Value) return false;

        return true;
    }

    /// <summary>
    /// Calcula o total do pedido com o desconto aplicado. Retorna Result porque elegibilidade
    /// (validade, moeda compatível, valor mínimo) é regra de negócio, não erro técnico.
    /// </summary>
    public Result<Money> ApplyDiscount(Money orderTotal, DateTime moment)
    {
        if (!IsValidAt(moment))
            return Result.Failure<Money>("Promotion is not valid or has expired at the given moment.");

        if (MinimumOrderAmount is not null)
        {
            if (MinimumOrderAmount.Currency != orderTotal.Currency)
                return Result.Failure<Money>("Promotion minimum amount currency does not match the order currency.");

            if (orderTotal < MinimumOrderAmount)
                return Result.Failure<Money>("Order total does not meet the minimum amount required for this promotion.");
        }

        return Type switch
        {
            DiscountType.Percentage => ApplyPercentageDiscount(orderTotal),
            DiscountType.FixedAmount => ApplyFixedAmountDiscount(orderTotal),
            _ => Result.Failure<Money>("Unknown discount type.")
        };
    }

    private Result<Money> ApplyPercentageDiscount(Money orderTotal)
    {
        var discountAmount = PercentageValue!.ApplyTo(orderTotal);
        return Money.Subtract(orderTotal, discountAmount);
    }

    private Result<Money> ApplyFixedAmountDiscount(Money orderTotal)
    {
        if (FixedAmountValue!.Currency != orderTotal.Currency)
            return Result.Failure<Money>("Promotion discount currency does not match the order currency.");

        // Desconto fixo maior que o total não é erro — o total simplesmente zera (cap em zero),
        // nunca fica negativo.
        if (FixedAmountValue.Amount >= orderTotal.Amount)
            return Result.Success(MoneyFactory.Create(0m, orderTotal.Currency).Value);

        return Money.Subtract(orderTotal, FixedAmountValue);
    }

    public Result RegisterUsage()
    {
        if (!IsActive)
            return Result.Failure("Cannot register usage for an inactive promotion.");

        if (UsageLimit.HasValue && UsageCount >= UsageLimit.Value)
            return Result.Failure("Promotion usage limit has been reached.");

        UsageCount++;
        AddDomainEvent(new PromotionRedeemedEvent(Id, Code));
        return Result.Success();
    }

    public Result Activate()
    {
        if (IsActive)
            return Result.Failure("Promotion is already active.");

        IsActive = true;
        AddDomainEvent(new PromotionActivatedEvent(Id));
        return Result.Success();
    }

    public Result Deactivate()
    {
        if (!IsActive)
            return Result.Failure("Promotion is already inactive.");

        IsActive = false;
        AddDomainEvent(new PromotionDeactivatedEvent(Id));
        return Result.Success();
    }
}
