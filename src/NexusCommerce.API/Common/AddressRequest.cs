using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Api.Common;

/// <summary>
/// Address não pode ser bindado direto de JSON (construtor privado, só
/// criado via Address.Create). Este DTO existe só pra atravessar a
/// fronteira HTTP e virar Address logo no início do endpoint.
/// </summary>
public sealed record AddressRequest(
    string Street,
    string Number,
    string Neighborhood,
    string City,
    string State,
    string ZipCode)
{
    public Result<Address> ToDomain() => Address.Create(Street, Number, Neighborhood, City, State, ZipCode);
}
