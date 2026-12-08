namespace LeaveManagement.Api.Domain;

/// <summary>Yearly allowance per leave type. Unpaid leave has no limit.</summary>
public static class LeavePolicy
{
    public static int? YearlyAllowance(LeaveType type) => type switch
    {
        LeaveType.Annual => 20,
        LeaveType.Sick => 10,
        LeaveType.Unpaid => null,
        _ => throw new ArgumentOutOfRangeException(nameof(type))
    };
}
