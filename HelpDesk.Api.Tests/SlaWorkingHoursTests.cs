using Xunit;
using HelpDesk.Api.Features.Tickets;

namespace HelpDesk.Api.Tests;

public class SlaWorkingHoursTests
{
    // Пятница 11 декабря 2026 года
    private static readonly DateTimeOffset Friday = new(2026, 12, 11, 0, 0, 0, TimeSpan.Zero);

    private static DateTimeOffset At(int dayOffset, int hour, int minute = 0) =>
        Friday.AddDays(dayOffset).AddHours(hour).AddMinutes(minute);

    private static SlaPolicy Office() => SlaPolicy.Default with
    {
        Hours = new WorkingHours(true, "UTC", [1, 2, 3, 4, 5], 9 * 60, 18 * 60)
    };

    private static SlaClock Clock() => SlaClock.For(Office().Hours);

    [Fact]
    public void Time_carries_over_the_weekend()
    {
        // Пятница 16:00 + 4 часа: два часа до конца пятницы и два в понедельник с 9:00
        var due = Clock().Add(At(0, 16), TimeSpan.FromHours(4));

        Assert.Equal(At(3, 11), due);
    }

    [Fact]
    public void Ticket_created_on_weekend_starts_counting_on_monday()
    {
        var due = Clock().Add(At(1, 10), TimeSpan.FromHours(1));

        Assert.Equal(At(3, 10), due);
    }

    [Fact]
    public void Ticket_created_before_opening_starts_at_opening()
    {
        var due = Clock().Add(At(0, 6), TimeSpan.FromHours(2));

        Assert.Equal(At(0, 11), due);
    }

    [Fact]
    public void Only_working_time_is_counted_between_moments()
    {
        var elapsed = Clock().Between(At(0, 17), At(3, 10));

        Assert.Equal(TimeSpan.FromHours(2), elapsed);
    }

    [Fact]
    public void Disabled_working_hours_count_calendar_time()
    {
        var policy = SlaPolicy.Default;

        var sla = Sla.Evaluate(TicketStatus.Open, TicketPriority.Normal, At(0, 17), null, null, At(0, 18), policy);

        Assert.Equal(At(1, 1), sla.FirstResponseDueAt);
    }

    [Fact]
    public void Sla_states_follow_working_time()
    {
        var created = At(0, 17);
        var policy = Office();

        SlaStatus Evaluate(DateTimeOffset now) =>
            Sla.Evaluate(TicketStatus.Open, TicketPriority.Normal, created, null, null, now, policy);

        // Обычный приоритет: 8 часов на ответ. Пятница 17:00 → час в пятницу и 7 часов в понедельник, срок в 16:00.
        Assert.Equal(At(3, 16), Evaluate(At(1, 12)).FirstResponseDueAt);
        Assert.Equal(SlaState.OnTrack, Evaluate(At(1, 12)).FirstResponse);
        Assert.Equal(SlaState.AtRisk, Evaluate(At(3, 15)).FirstResponse);
        Assert.Equal(SlaState.Breached, Evaluate(At(3, 16, 1)).FirstResponse);
    }

    [Fact]
    public void Unknown_time_zone_falls_back_to_utc()
    {
        var hours = new WorkingHours(true, "Mars/Olympus_Mons", [1, 2, 3, 4, 5], 9 * 60, 18 * 60);

        var due = SlaClock.For(hours).Add(At(0, 16), TimeSpan.FromHours(4));

        Assert.Equal(At(3, 11), due);
    }

    [Fact]
    public void Pause_over_the_weekend_resumes_in_working_time()
    {
        var created = At(0, 10);
        // Ожидание клиента с пятницы 12:00 до понедельника 9:00: до паузы потрачено 2 из 8 часов
        var pause = new SlaPause(At(0, 12), At(3, 9));

        var sla = Sla.Evaluate(TicketStatus.InProgress, TicketPriority.Normal, created, null, null, At(3, 10),
            Office(), [pause]);

        Assert.Equal(At(3, 15), sla.FirstResponseDueAt);
    }
}
