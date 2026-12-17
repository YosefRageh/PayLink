using PayLink.Domain.Entities;

namespace PayLink.Application.Payments;

public interface IBillerGateway
{
    Task<BillerResult> SendAsync(
        Payment payment,
        CancellationToken cancellationToken = default);
}