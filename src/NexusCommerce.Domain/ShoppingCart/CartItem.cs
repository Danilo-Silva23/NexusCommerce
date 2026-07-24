using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Domain.ShoppingCart;

public sealed class CartItem : Entity<Guid>
{
    public ProductId ProductId { get; private set; } = null!;
    public string ProductName { get; private set; } = string.Empty;

    /// <summary>
    /// Snapshot do preço no momento em que o item entrou no carrinho — apenas para
    /// exibição/estimativa. O preço final e definitivo é recalculado pelo contexto
    /// Pricing no checkout (ver Order.AddItem, que recebe o preço já resolvido).
    /// </summary>
    public Money UnitPrice { get; private set; } = null!;
    public Quantity Quantity { get; private set; } = null!;

    public Money Subtotal => UnitPrice * Quantity.Value;

    private CartItem() { }

    private CartItem(ProductId productId, string productName, Money unitPrice, Quantity quantity)
        : base(Guid.NewGuid())
    {
        ProductId = productId;
        ProductName = productName;
        UnitPrice = unitPrice;
        Quantity = quantity;
    }

    internal static Result<CartItem> Create(ProductId productId, string productName, Money unitPrice, Quantity quantity)
    {
        if (string.IsNullOrWhiteSpace(productName))
            return Result.Failure<CartItem>("Product name is required.");

        if (productName.Length > 200)
            return Result.Failure<CartItem>("Product name exceeds maximum length of 200 characters.");

        return Result.Success(new CartItem(productId, productName, unitPrice, quantity));
    }

    internal Result IncreaseQuantity(Quantity amount)
    {
        var newQuantityResult = Quantity.Add(amount);
        if (newQuantityResult.IsFailure)
            return Result.Failure(newQuantityResult.Error);

        Quantity = newQuantityResult.Value;
        return Result.Success();
    }

    /// <summary>
    /// Ao contrário de OrderItem (que só acumula), o carrinho permite o usuário digitar
    /// uma quantidade absoluta nova (ex: alterar de 3 para 1 unidade na tela do carrinho).
    /// </summary>
    internal void SetQuantity(Quantity quantity) => Quantity = quantity;

    internal void RefreshPriceSnapshot(Money currentUnitPrice) => UnitPrice = currentUnitPrice;
}
