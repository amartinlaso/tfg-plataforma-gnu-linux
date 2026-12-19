namespace Banking.Application;

/// <summary>Indica una dependència no disponible o una publicació no confirmada.</summary>
public sealed class DependencyUnavailableException(string message, Exception? inner = null)
    : Exception(message, inner);
