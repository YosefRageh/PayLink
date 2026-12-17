
using Microsoft.EntityFrameworkCore;
using PayLink.Application.Wallets;
using PayLink.Domain.Entities;
using PayLink.Infrastructure.Persistence;

namespace PayLink.Infrastructure.Wallets;

public sealed class EfWalletRepository : IWalletRepository
{
    private readonly PayLinkDbContext _dbContext;

    public EfWalletRepository(PayLinkDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<Wallet?> GetByIdAsync(Guid walletId)
    {
        return await _dbContext.Wallets
            .Include(wallet => wallet.Entries)
            .FirstOrDefaultAsync(wallet => wallet.Id == walletId);
    }

    public async Task SaveChangesAsync()
    {
        await _dbContext.SaveChangesAsync();
    }
}
