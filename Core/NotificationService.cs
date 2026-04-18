using System.Collections.Concurrent;
using System.Windows;

namespace NexusLauncher.Core;

public class NotificationService
{
    private static readonly ConcurrentQueue<NotificationItem> _queue = new();
    private static NotificationItem? _current;

    public static event Action<NotificationItem>? NotificationShown;
    public static event Action? NotificationHidden;

    public static void Show(string message, HintType type = HintType.Info, int durationMs = 3000)
    {
        var item = new NotificationItem(message, type, durationMs);
        _queue.Enqueue(item);
        ProcessQueue();
    }

    private static async void ProcessQueue()
    {
        if (_current != null) return;
        if (!_queue.TryDequeue(out var item)) return;

        _current = item;
        NotificationShown?.Invoke(item);

        await Task.Delay(item.DurationMs);

        _current = null;
        NotificationHidden?.Invoke();

        ProcessQueue();
    }
}

public class NotificationItem
{
    public string Message { get; }
    public HintType Type { get; }
    public int DurationMs { get; }

    public NotificationItem(string message, HintType type, int durationMs)
    {
        Message = message;
        Type = type;
        DurationMs = durationMs;
    }
}
