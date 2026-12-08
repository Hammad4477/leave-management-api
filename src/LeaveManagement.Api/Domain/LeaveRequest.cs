namespace LeaveManagement.Api.Domain;

public enum LeaveType
{
    Annual,
    Sick,
    Unpaid
}

public enum LeaveStatus
{
    Pending,
    Approved,
    Rejected,
    Cancelled
}

public class LeaveRequest
{
    public int Id { get; set; }
    public int EmployeeId { get; set; }
    public Employee Employee { get; set; } = null!;
    public LeaveType Type { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }

    /// <summary>Working days the request uses (weekends and public holidays excluded).</summary>
    public int WorkingDays { get; set; }

    public string? Reason { get; set; }
    public LeaveStatus Status { get; private set; } = LeaveStatus.Pending;
    public int? DecidedById { get; private set; }
    public string? DecisionNote { get; private set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? DecidedAt { get; private set; }

    /// <summary>Concurrency token: two managers acting at once cannot both win.</summary>
    public Guid Version { get; set; } = Guid.NewGuid();

    public bool Overlaps(DateOnly start, DateOnly end) => StartDate <= end && start <= EndDate;

    public bool IsActive => Status is LeaveStatus.Pending or LeaveStatus.Approved;

    public void Approve(int managerId, string? note, DateTimeOffset now) => Decide(LeaveStatus.Approved, managerId, note, now);

    public void Reject(int managerId, string? note, DateTimeOffset now) => Decide(LeaveStatus.Rejected, managerId, note, now);

    /// <summary>Pending requests can always be cancelled; approved ones only before they start.</summary>
    public void Cancel(DateOnly today)
    {
        var allowed = Status == LeaveStatus.Pending || (Status == LeaveStatus.Approved && StartDate > today);
        if (!allowed)
        {
            throw new ConflictException($"A {Status.ToString().ToLowerInvariant()} request that has started cannot be cancelled.");
        }
        Status = LeaveStatus.Cancelled;
        Version = Guid.NewGuid();
    }

    private void Decide(LeaveStatus outcome, int managerId, string? note, DateTimeOffset now)
    {
        if (Status != LeaveStatus.Pending)
        {
            throw new ConflictException($"Only pending requests can be decided. This one is {Status}.");
        }
        Status = outcome;
        DecidedById = managerId;
        DecisionNote = note;
        DecidedAt = now;
        Version = Guid.NewGuid();
    }
}
