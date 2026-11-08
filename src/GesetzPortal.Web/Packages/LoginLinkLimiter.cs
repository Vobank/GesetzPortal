using System.Collections.Concurrent;

namespace GesetzPortal.Web.Packages;

/// <summary>
/// Пределы рассылки ссылок для входа сверх «5 в час на адрес» (проверка безопасности 08.11.2026): не больше
/// <see cref="PerClientPerHour"/> с одного подключения (IPv4 или сеть IPv6 /64) и <see cref="GlobalPerHour"/> на весь сайт в
/// час — иначе через форму можно рассылать письма на тысячи чужих адресов. Только счётчики в памяти, адреса не пишутся.
/// Отказ не виден снаружи: страница отвечает так же, как при отправке (по ответу нельзя узнать, есть ли аккаунт).
/// </summary>
public sealed class LoginLinkLimiter(TimeProvider time)
{
    public const int PerClientPerHour = 10;
    public const int GlobalPerHour = 200;
    private static readonly TimeSpan Window = TimeSpan.FromHours(1);

    private readonly ConcurrentDictionary<string, Queue<DateTimeOffset>> _byClient = new();
    private readonly Queue<DateTimeOffset> _all = new();
    private readonly object _lock = new();

    public bool TryAcquire(string client)
    {
        var now = time.GetUtcNow();
        lock (_lock)
        {
            Trim(_all, now);
            var mine = _byClient.GetOrAdd(client, _ => new Queue<DateTimeOffset>());
            Trim(mine, now);
            if (_all.Count >= GlobalPerHour || mine.Count >= PerClientPerHour) return false;
            _all.Enqueue(now);
            mine.Enqueue(now);
            // Старые отметки и пустые очереди не копятся
            foreach (var (key, queue) in _byClient)
            {
                if (key == client) continue;
                Trim(queue, now);
                if (queue.Count == 0) _byClient.TryRemove(key, out _);
            }
            return true;
        }
    }

    private static void Trim(Queue<DateTimeOffset> queue, DateTimeOffset now)
    {
        while (queue.Count > 0 && now - queue.Peek() >= Window) queue.Dequeue();
    }
}
