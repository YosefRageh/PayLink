BEGIN TRANSACTION;
CREATE TABLE [PaymentRetrySchedules] (
    [Id] uniqueidentifier NOT NULL,
    [PaymentId] uniqueidentifier NOT NULL,
    [RetryCount] int NOT NULL,
    [NextRetryAtUtc] datetimeoffset NOT NULL,
    [CreatedAtUtc] datetimeoffset NOT NULL,
    [LastAttemptAtUtc] datetimeoffset NULL,
    [LastResult] nvarchar(500) NULL,
    [IsActive] bit NOT NULL,
    CONSTRAINT [PK_PaymentRetrySchedules] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_PaymentRetrySchedules_Payments_PaymentId] FOREIGN KEY ([PaymentId]) REFERENCES [Payments] ([Id]) ON DELETE NO ACTION
);

CREATE INDEX [IX_PaymentRetrySchedules_IsActive_NextRetryAtUtc] ON [PaymentRetrySchedules] ([IsActive], [NextRetryAtUtc]);

CREATE UNIQUE INDEX [IX_PaymentRetrySchedules_PaymentId] ON [PaymentRetrySchedules] ([PaymentId]);

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261217192331_AddPaymentRetrySchedules', N'10.0.16');

COMMIT;
GO
