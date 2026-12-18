BEGIN TRANSACTION;
CREATE TABLE [OutboxMessages] (
    [Id] uniqueidentifier NOT NULL,
    [EventType] nvarchar(150) NOT NULL,
    [Payload] nvarchar(max) NOT NULL,
    [CreatedAtUtc] datetimeoffset NOT NULL,
    [NextAttemptAtUtc] datetimeoffset NOT NULL,
    [AttemptCount] int NOT NULL,
    [ProcessedAtUtc] datetimeoffset NULL,
    [DeadLetteredAtUtc] datetimeoffset NULL,
    [LastError] nvarchar(500) NULL,
    CONSTRAINT [PK_OutboxMessages] PRIMARY KEY ([Id])
);

CREATE INDEX [IX_OutboxMessages_ProcessedAtUtc_DeadLetteredAtUtc_NextAttemptAtUtc] ON [OutboxMessages] ([ProcessedAtUtc], [DeadLetteredAtUtc], [NextAttemptAtUtc]);

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261217205406_AddOutboxMessages', N'10.0.16');

COMMIT;
GO
