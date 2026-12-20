namespace VexoraExplorer.Services;

/// <summary>Ereignisse zwischen Diensten und Oberfläche (z. B. für sichere Fehlermeldungen).</summary>
public static class AppEvents
{
    public static event Action<string, string>? UserMessageRequested;
    public static event Action<Exception>? UnhandledException;

    public static void RaiseUserMessage(string title, string message)
        => UserMessageRequested?.Invoke(title, message);

    public static void RaiseUnhandled(Exception exception)
        => UnhandledException?.Invoke(exception);
}
