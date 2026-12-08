using LeaveManagement.Api.Domain;

namespace LeaveManagement.Tests;

public class LeaveRequestTests
{
    private static LeaveRequest Pending(DateOnly start) => new()
    {
        EmployeeId = 1, Type = LeaveType.Annual, StartDate = start, EndDate = start.AddDays(2), WorkingDays = 3
    };

    [Fact]
    public void ApproveRecordsDecision()
    {
        var request = Pending(new(2027, 1, 4));
        var now = DateTimeOffset.Parse("2026-12-08T10:00:00Z");

        request.Approve(9, "Enjoy", now);

        Assert.Equal(LeaveStatus.Approved, request.Status);
        Assert.Equal(9, request.DecidedById);
        Assert.Equal(now, request.DecidedAt);
    }

    [Fact]
    public void CannotDecideTwice()
    {
        var request = Pending(new(2027, 1, 4));
        request.Reject(9, null, DateTimeOffset.UtcNow);

        Assert.Throws<ConflictException>(() => request.Approve(9, null, DateTimeOffset.UtcNow));
    }

    [Fact]
    public void ApprovedLeaveCanBeCancelledOnlyBeforeItStarts()
    {
        var request = Pending(new(2027, 1, 4));
        request.Approve(9, null, DateTimeOffset.UtcNow);

        Assert.Throws<ConflictException>(() => request.Cancel(today: new(2027, 1, 4)));
        request.Cancel(today: new(2027, 1, 3));
        Assert.Equal(LeaveStatus.Cancelled, request.Status);
    }

    [Theory]
    [InlineData(2027, 1, 1, 2027, 1, 4, true)]   // touches first day
    [InlineData(2027, 1, 6, 2027, 1, 9, true)]   // touches last day
    [InlineData(2027, 1, 7, 2027, 1, 9, false)]  // after
    [InlineData(2026, 12, 28, 2027, 1, 3, false)] // before
    public void OverlapDetection(int y1, int m1, int d1, int y2, int m2, int d2, bool expected)
    {
        var request = Pending(new(2027, 1, 4)); // 4-6 Jan
        Assert.Equal(expected, request.Overlaps(new(y1, m1, d1), new(y2, m2, d2)));
    }
}
