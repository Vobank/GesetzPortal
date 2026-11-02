using System.Collections.Concurrent;

namespace GesetzPortal.Web.Consultation;

/// <summary>
/// Не больше <see cref="QuestionPageOptions.MaxQuestions"/> вопросов с одного адреса за скользящее окно
/// (решение D9: злоупотребления и стоимость). В памяти процесса: после перезапуска счёт начинается заново.
/// Адреса не сохраняются дольше окна и никуда не пишутся.
/// </summary>
public sealed class QuestionRateLimiter(QuestionPageOptions options, TimeProvider time)
{
    private readonly ConcurrentDictionary<string, Queue<DateTimeOffset>> _byClient = new();

    /// <summary>Можно ли задать вопрос сейчас; если да — вопрос засчитывается.</summary>
    public bool TryAcquire(string client)
    {
        var now = time.GetUtcNow();
        var queue = _byClient.GetOrAdd(client, _ => new Queue<DateTimeOffset>());
        lock (queue)
        {
            while (queue.Count > 0 && now - queue.Peek() >= options.Window) queue.Dequeue();
            if (queue.Count >= options.MaxQuestions) return false;
            queue.Enqueue(now);
        }
        // Очистка старых адресов, чтобы словарь не рос
        if (_byClient.Count > 10_000)
            foreach (var (key, q) in _byClient)
                lock (q) if (q.Count == 0 || now - q.Peek() >= options.Window) _byClient.TryRemove(key, out _);
        return true;
    }
}
