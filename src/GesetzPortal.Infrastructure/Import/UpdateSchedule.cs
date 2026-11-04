namespace GesetzPortal.Infrastructure.Import;

/// <summary>Расписание обновления законов (решение владельца 04.11.2026, D36).</summary>
public enum ImportSchedule
{
    Daily,
    Weekly,
}

/// <summary>Когда обновлять: ближайший запуск и «просрочено ли» (компьютер был выключен). Без базы — чистые вычисления.</summary>
public static class UpdateSchedule
{
    /// <summary>Интервал расписания: день или неделя.</summary>
    public static TimeSpan Interval(ImportSchedule schedule) => schedule == ImportSchedule.Weekly ? TimeSpan.FromDays(7) : TimeSpan.FromDays(1);

    /// <summary>Обновление просрочено: его не было или с прошлого прошло больше интервала.</summary>
    public static bool IsOverdue(DateTimeOffset? lastUpdate, DateTimeOffset now, ImportSchedule schedule) =>
        lastUpdate is not { } last || now - last > Interval(schedule);

    /// <summary>Ближайший запуск по Берлину: сегодня/завтра в <paramref name="at"/> или ближайший день недели.</summary>
    public static DateTimeOffset NextRun(DateTimeOffset nowBerlin, ImportSchedule schedule, DayOfWeek weeklyOn, TimeSpan at)
    {
        var next = new DateTimeOffset(nowBerlin.Date + at, nowBerlin.Offset);
        if (schedule == ImportSchedule.Weekly)
        {
            var days = ((int)weeklyOn - (int)nowBerlin.DayOfWeek + 7) % 7;
            next = next.AddDays(days);
            if (next <= nowBerlin) next = next.AddDays(7);
        }
        else if (next <= nowBerlin) next = next.AddDays(1);
        return next;
    }
}
