using LeaveManagement.Api.Services;

namespace LeaveManagement.Tests;

public class WorkingDayCalculatorTests
{
    private static readonly HashSet<DateOnly> NoHolidays = [];

    [Fact]
    public void FullWeekCountsFiveDays()
    {
        // Mon 7 Dec 2026 to Sun 13 Dec 2026
        Assert.Equal(5, WorkingDayCalculator.Count(new(2026, 12, 7), new(2026, 12, 13), NoHolidays));
    }

    [Fact]
    public void WeekendOnlyIsZero()
    {
        Assert.Equal(0, WorkingDayCalculator.Count(new(2026, 12, 12), new(2026, 12, 13), NoHolidays));
    }

    [Fact]
    public void HolidaysAreSkipped()
    {
        var holidays = new HashSet<DateOnly> { new(2026, 12, 25) };
        // Mon 21 to Fri 25 Dec, with Friday a holiday
        Assert.Equal(4, WorkingDayCalculator.Count(new(2026, 12, 21), new(2026, 12, 25), holidays));
    }

    [Fact]
    public void SingleWeekdayIsOne()
    {
        Assert.Equal(1, WorkingDayCalculator.Count(new(2026, 12, 9), new(2026, 12, 9), NoHolidays));
    }
}
