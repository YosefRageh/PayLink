using PayLink.Application.Payments;
using PayLink.Domain.Constants;

namespace PayLink.Infrastructure.Billers;

public sealed class BillerGatewayResolver : IBillerGatewayResolver
{
    private readonly IReadOnlyDictionary<Guid, IBillerGateway> _gateways;

    public BillerGatewayResolver(
        ElectroCoRestGateway electroCo,
        AquaCoSoapGateway aquaCo,
        TopUpNetAsyncGateway topUpNet,
        NetCoGateway netCo)
    {
        _gateways = new Dictionary<Guid, IBillerGateway>
        {
            [BillerServiceIds.ElectroCo] = electroCo,
            [BillerServiceIds.AquaCo] = aquaCo,
            [BillerServiceIds.TopUpNet] = topUpNet,
            [BillerServiceIds.NetCo] = netCo
        };
    }

    public IBillerGateway Resolve(Guid billerServiceId)
    {
        if (!_gateways.TryGetValue(billerServiceId, out var gateway))
        {
            throw new InvalidOperationException(
                $"No gateway is registered for biller service ID {billerServiceId}.");
        }

        return gateway;
    }
}
