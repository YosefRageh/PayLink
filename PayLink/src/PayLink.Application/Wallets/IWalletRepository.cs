
using PayLink.Domain.Entities;

namespace PayLink.Application.Wallets;

public interface IWalletRepository
{
    Task<Wallet?> GetByIdAsync(Guid walletId);

    Task SaveChangesAsync();
}
