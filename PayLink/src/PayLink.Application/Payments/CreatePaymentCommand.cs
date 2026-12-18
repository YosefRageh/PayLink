namespace PayLink.Application.Payments;

public sealed record CreatePaymentCommand(
    Guid PaymentId,
    string Reference,
    string IdempotencyKey,
    Guid WalletId,
    Guid BillerServiceId,
    decimal Amount,
    decimal Fee
);