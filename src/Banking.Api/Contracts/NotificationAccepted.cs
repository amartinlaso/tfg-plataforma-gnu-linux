namespace Banking.Api.Contracts;

/// <summary>Retorna l’identificador del missatge confirmat pel broker.</summary>
public sealed record NotificationAccepted(Guid MessageId);
