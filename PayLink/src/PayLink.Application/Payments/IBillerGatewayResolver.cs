namespace PayLink.Application.Payments;

public interface IBillerGatewayResolver
{
    IBillerGateway Resolve(Guid billerServiceId);
}
