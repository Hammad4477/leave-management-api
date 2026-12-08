using LeaveManagement.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace LeaveManagement.Api.Services;

/// <summary>Counts Monday-to-Friday days in a range, skipping public holidays.</summary>
public class WorkingDayCalculator(AppDbContext db)
{
    public async Task<int> CountAsync(DateOnly start, DateOnly end, CancellationToken ct = default)
    {
        var holidays = await db.PublicHolidays
            .Where(h => h.Date >= start && h.Date <= end)
            .Select(h => h.Date)
            .ToListAsync(ct);
        return Count(start, end, holidays.ToHashSet());
    }

    public static int Count(DateOnly start, DateOnly end, IReadOnlySet<DateOnly> holidays)
    {
        var days = 0;
        for (var day = start; day <= end; day = day.AddDays(1))
        {
            var weekend = day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;
            if (!weekend && !holidays.Contains(day))
            {
                days++;
            }
        }
        return days;
    }
}
