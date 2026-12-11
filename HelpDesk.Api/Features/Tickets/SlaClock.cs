namespace HelpDesk.Api.Features.Tickets;

/// <summary>Часы SLA: как отсчитывается время от создания тикета до срока.</summary>
public abstract class SlaClock
{
    public static SlaClock For(WorkingHours hours) => hours.Enabled ? new WorkingClock(hours) : CalendarClock.Instance;

    /// <summary>Момент, когда истечёт <paramref name="span"/> учитываемого времени, если считать от <paramref name="start"/>.</summary>
    public abstract DateTimeOffset Add(DateTimeOffset start, TimeSpan span);

    /// <summary>Сколько учитываемого времени прошло между двумя моментами (0, если порядок обратный).</summary>
    public abstract TimeSpan Between(DateTimeOffset from, DateTimeOffset to);
}

/// <summary>Круглосуточно, без выходных.</summary>
internal sealed class CalendarClock : SlaClock
{
    public static readonly CalendarClock Instance = new();

    public override DateTimeOffset Add(DateTimeOffset start, TimeSpan span) => start + span;

    public override TimeSpan Between(DateTimeOffset from, DateTimeOffset to) =>
        to > from ? to - from : TimeSpan.Zero;
}

/// <summary>
/// Считает только время внутри рабочих окон по местному времени организации.
/// Переходы на летнее время учитываются приближённо: границы окон берутся по настенным часам.
/// </summary>
internal sealed class WorkingClock : SlaClock
{
    // Страховка от бесконечного цикла при вырожденных настройках (например, один день в неделю).
    private const int MaxDays = 3660;

    private readonly TimeZoneInfo _zone;
    private readonly HashSet<int> _days;
    private readonly int _start;
    private readonly int _end;

    public WorkingClock(WorkingHours hours)
    {
        _zone = TryFindZone(hours.TimeZone, out var zone) ? zone : TimeZoneInfo.Utc;
        _days = [.. hours.Days];
        _start = hours.StartMinute;
        _end = hours.EndMinute;
    }

    public static bool TryFindZone(string id, out TimeZoneInfo zone)
    {
        try
        {
            zone = TimeZoneInfo.FindSystemTimeZoneById(id);
            return true;
        }
        catch (Exception e) when (e is TimeZoneNotFoundException or InvalidTimeZoneException)
        {
            zone = TimeZoneInfo.Utc;
            return false;
        }
    }

    private bool IsWorkingDay(DateTime day) => _days.Contains(((int)day.DayOfWeek + 6) % 7 + 1);

    private DateTime ToLocal(DateTimeOffset t) => TimeZoneInfo.ConvertTime(t, _zone).DateTime;

    private DateTimeOffset ToInstant(DateTime local)
    {
        if (_zone.IsInvalidTime(local)) local = local.AddHours(1);
        return new DateTimeOffset(local, _zone.GetUtcOffset(local));
    }

    public override DateTimeOffset Add(DateTimeOffset start, TimeSpan span)
    {
        if (span <= TimeSpan.Zero) return start;

        var cursor = ToLocal(start);
        var left = span;

        for (var i = 0; i < MaxDays; i++)
        {
            var day = cursor.Date;
            if (IsWorkingDay(day))
            {
                var open = day.AddMinutes(_start);
                var close = day.AddMinutes(_end);
                var from = cursor > open ? cursor : open;

                if (from < close)
                {
                    var room = close - from;
                    if (left <= room) return ToInstant(from + left);
                    left -= room;
                }
            }

            cursor = day.AddDays(1);
        }

        return start + span;
    }

    public override TimeSpan Between(DateTimeOffset from, DateTimeOffset to)
    {
        if (to <= from) return TimeSpan.Zero;

        var a = ToLocal(from);
        var b = ToLocal(to);
        var total = TimeSpan.Zero;

        var day = a.Date;
        for (var i = 0; i < MaxDays && day <= b.Date; i++, day = day.AddDays(1))
        {
            if (!IsWorkingDay(day)) continue;

            var open = day.AddMinutes(_start);
            var close = day.AddMinutes(_end);
            var s = a > open ? a : open;
            var e = b < close ? b : close;
            if (e > s) total += e - s;
        }

        return total;
    }
}
