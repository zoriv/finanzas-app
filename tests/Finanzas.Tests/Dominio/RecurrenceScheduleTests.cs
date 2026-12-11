using Finanzas.Domain;

namespace Finanzas.Tests;

/// <summary>Cálculo de fechas de las series recurrentes.</summary>
public class RecurrenceScheduleTests
{
    private static RecurringTransaction Series(DateOnly start, RecurrenceFrequency freq, DateOnly? end = null, bool active = true) =>
        new() { StartDate = start, NextDate = start, Frequency = freq, EndDate = end, Active = active, Amount = 10, Description = "x" };

    [Theory]
    [InlineData(RecurrenceFrequency.Semanal, "2026-01-01", "2026-01-08")]
    [InlineData(RecurrenceFrequency.Quincenal, "2026-01-01", "2026-01-15")]
    [InlineData(RecurrenceFrequency.Mensual, "2026-01-15", "2026-02-15")]
    [InlineData(RecurrenceFrequency.Trimestral, "2026-01-15", "2026-04-15")]
    [InlineData(RecurrenceFrequency.Anual, "2026-03-10", "2027-03-10")]
    public void Next_advances_by_the_frequency(RecurrenceFrequency freq, string from, string expected) =>
        Assert.Equal(DateOnly.Parse(expected), RecurrenceSchedule.Next(DateOnly.Parse(from), freq, DateOnly.Parse(from).Day));

    [Fact]
    public void Monthly_series_on_day_31_uses_the_last_day_of_short_months_and_returns_to_31()
    {
        // Ene 31 → Feb 28 → Mar 31: el día ancla (31) se recuerda aunque febrero no lo tenga.
        var s = Series(new DateOnly(2026, 1, 31), RecurrenceFrequency.Mensual);
        Assert.Equal(
            [new DateOnly(2026, 1, 31), new DateOnly(2026, 2, 28), new DateOnly(2026, 3, 31), new DateOnly(2026, 4, 30)],
            RecurrenceSchedule.Upcoming(s, 4));
    }

    [Fact]
    public void Leap_year_february_29_is_kept_in_leap_years()
    {
        var s = Series(new DateOnly(2028, 1, 31), RecurrenceFrequency.Mensual);
        Assert.Equal(new DateOnly(2028, 2, 29), RecurrenceSchedule.Upcoming(s, 2)[1]);
    }

    [Fact]
    public void DueDates_includes_every_pending_date_up_to_and_including_today()
    {
        var s = Series(new DateOnly(2026, 1, 5), RecurrenceFrequency.Mensual);
        var due = RecurrenceSchedule.DueDates(s, new DateOnly(2026, 4, 5));
        Assert.Equal(4, due.Count); // 5 ene, 5 feb, 5 mar, 5 abr
        Assert.Equal(new DateOnly(2026, 4, 5), due[^1]);
    }

    [Fact]
    public void DueDates_stops_at_the_end_date()
    {
        var s = Series(new DateOnly(2026, 1, 1), RecurrenceFrequency.Semanal, end: new DateOnly(2026, 1, 20));
        Assert.Equal(3, RecurrenceSchedule.DueDates(s, new DateOnly(2026, 12, 31)).Count); // 1, 8 y 15 de enero
    }

    [Fact]
    public void DueDates_is_empty_for_paused_series_or_future_start()
    {
        Assert.Empty(RecurrenceSchedule.DueDates(Series(new DateOnly(2026, 1, 1), RecurrenceFrequency.Mensual, active: false), new DateOnly(2026, 6, 1)));
        Assert.Empty(RecurrenceSchedule.DueDates(Series(new DateOnly(2027, 1, 1), RecurrenceFrequency.Mensual), new DateOnly(2026, 6, 1)));
    }

    [Fact]
    public void DueDates_is_capped_to_avoid_runaway_generation()
    {
        // Una serie semanal desde el año 2000 generaría más de 1.300 movimientos de golpe.
        var s = Series(new DateOnly(2000, 1, 1), RecurrenceFrequency.Semanal);
        Assert.Equal(RecurrenceSchedule.MaxOccurrencesPerRun, RecurrenceSchedule.DueDates(s, new DateOnly(2026, 1, 1)).Count);
    }

    [Fact]
    public void Upcoming_respects_the_end_date()
    {
        var s = Series(new DateOnly(2026, 1, 1), RecurrenceFrequency.Mensual, end: new DateOnly(2026, 2, 15));
        Assert.Equal(2, RecurrenceSchedule.Upcoming(s, 10).Count);
    }
}
