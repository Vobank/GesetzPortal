using GesetzPortal.Ai.Consultation;
using GesetzPortal.Infrastructure.Import;

namespace GesetzPortal.Tests.Importer;

/// <summary>Расписание обновления законов (D36) и ключ API только из своей переменной (D35).</summary>
public class ScheduleTests
{
    private static readonly TimeSpan At4 = new(4, 0, 0);
    private static DateTimeOffset Berlin(int y, int m, int d, int h, int min = 0) => new(y, m, d, h, min, 0, TimeSpan.FromHours(1));

    [Theory]
    [InlineData(2026, 11, 4, 10, 2026, 11, 9)]    // среда → понедельник
    [InlineData(2026, 11, 9, 3, 2026, 11, 9)]     // понедельник до 04:00 → сегодня
    [InlineData(2026, 11, 9, 4, 2026, 11, 16)]    // понедельник ровно в 04:00 → через неделю
    [InlineData(2026, 11, 8, 23, 2026, 11, 9)]    // воскресенье вечер → завтра
    public void Weekly_runs_on_monday_at_four(int y, int m, int d, int h, int ny, int nm, int nd) =>
        Assert.Equal(Berlin(ny, nm, nd, 4), UpdateSchedule.NextRun(Berlin(y, m, d, h), ImportSchedule.Weekly, DayOfWeek.Monday, At4));

    [Fact]
    public void Daily_runs_next_four_oclock()
    {
        Assert.Equal(Berlin(2026, 11, 5, 4), UpdateSchedule.NextRun(Berlin(2026, 11, 4, 10), ImportSchedule.Daily, DayOfWeek.Monday, At4));
        Assert.Equal(Berlin(2026, 11, 4, 4), UpdateSchedule.NextRun(Berlin(2026, 11, 4, 2), ImportSchedule.Daily, DayOfWeek.Monday, At4));
    }

    [Fact]
    public void Missed_update_runs_at_start_after_more_than_the_interval()
    {
        var now = Berlin(2026, 11, 20, 9);
        Assert.True(UpdateSchedule.IsOverdue(null, now, ImportSchedule.Weekly));                       // обновлений не было
        Assert.True(UpdateSchedule.IsOverdue(now.AddDays(-8), now, ImportSchedule.Weekly));            // компьютер был выключен
        Assert.False(UpdateSchedule.IsOverdue(now.AddDays(-6), now, ImportSchedule.Weekly));
        Assert.True(UpdateSchedule.IsOverdue(now.AddHours(-30), now, ImportSchedule.Daily));
    }

    [Fact]
    public void Api_key_is_read_only_from_own_variable()
    {
        var own = Environment.GetEnvironmentVariable(AnthropicApiKey.Variable);
        try
        {
            Environment.SetEnvironmentVariable(AnthropicApiKey.Variable, null);
            Assert.Null(AnthropicApiKey.Read());   // ANTHROPIC_API_KEY (если задан) не читается
            var error = Assert.Throws<InvalidOperationException>(AnthropicApiKey.Require);
            Assert.Contains(AnthropicApiKey.Variable, error.Message);
            Environment.SetEnvironmentVariable(AnthropicApiKey.Variable, " test-key ");
            Assert.Equal("test-key", AnthropicApiKey.Read());
        }
        finally { Environment.SetEnvironmentVariable(AnthropicApiKey.Variable, own); }
    }
}
