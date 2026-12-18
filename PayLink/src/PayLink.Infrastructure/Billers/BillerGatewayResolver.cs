using Microsoft.EntityFrameworkCore;
using PayLink.Application.Payments;
using PayLink.Domain.Constants;
using PayLink.Infrastructure.Persistence;

namespace PayLink.Infrastructure.Billers;

public sealed class BillerGatewayResolver : IBillerGatewayResolver
{
    private readonly IReadOnlyDictionary<Guid, IBillerGateway> _gateways;
    private readonly IReadOnlyDictionary<string, IBillerGateway> _providerGateways;
    private readonly PayLinkDbContext? _db;

    // Kept for unit tests and consumers that resolve only the four built-in IDs.
    public BillerGatewayResolver(
        ElectroCoRestGateway electroCo,
        AquaCoSoapGateway aquaCo,
        TopUpNetAsyncGateway topUpNet,
        NetCoGateway netCo)
        : this(electroCo, aquaCo, topUpNet, netCo, null)
    {
    }

    public BillerGatewayResolver(
        ElectroCoRestGateway electroCo,
        AquaCoSoapGateway aquaCo,
        TopUpNetAsyncGateway topUpNet,
        NetCoGateway netCo,
        PayLinkDbContext? db)
    {
        _gateways = new Dictionary<Guid, IBillerGateway>
        {
            [BillerServiceIds.ElectroCo] = electroCo,
            [BillerServiceIds.AquaCo] = aquaCo,
            [BillerServiceIds.TopUpNet] = topUpNet,
            [BillerServiceIds.NetCo] = netCo
        };

        _providerGateways = new Dictionary<string, IBillerGateway>(StringComparer.OrdinalIgnoreCase)
        {
            ["ElectroCo"] = electroCo,
            ["AquaCo"] = aquaCo,
            ["TopUpNet"] = topUpNet,
            ["NetCo"] = netCo
        };
        _db = db;
    }

    public IBillerGateway Resolve(Guid billerServiceId)
    {
        if (_gateways.TryGetValue(billerServiceId, out var gateway))
            return gateway;

        // Additional services registered under an existing provider reuse that provider's adapter.
        var service = _db?.BillerServices.AsNoTracking()
            .SingleOrDefault(item => item.Id == billerServiceId);

        if (service is not null &&
            _providerGateways.TryGetValue(service.ProviderName, out gateway))
        {
            return gateway;
        }

        throw new InvalidOperationException(
            $"No gateway is registered for biller service ID {billerServiceId}. Add an adapter and register its provider before enabling payments for a new provider.");
    }
}
