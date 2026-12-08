using System.ComponentModel.DataAnnotations;
using LeaveManagement.Api.Domain;

namespace LeaveManagement.Api.Contracts;

public record LoginRequest([Required, EmailAddress] string Email, [Required] string Password);

public record LoginResponse(string AccessToken, DateTimeOffset ExpiresAt, string FullName, string Role);

public record CreateLeaveRequest(
    [Required] LeaveType Type,
    [Required] DateOnly StartDate,
    [Required] DateOnly EndDate,
    [MaxLength(500)] string? Reason);

public record DecisionRequest([MaxLength(500)] string? Note);

public record LeaveRequestResponse(
    int Id,
    int EmployeeId,
    string EmployeeName,
    LeaveType Type,
    DateOnly StartDate,
    DateOnly EndDate,
    int WorkingDays,
    string? Reason,
    LeaveStatus Status,
    string? DecisionNote,
    DateTimeOffset CreatedAt,
    DateTimeOffset? DecidedAt)
{
    public static LeaveRequestResponse From(LeaveRequest r) => new(
        r.Id, r.EmployeeId, r.Employee.FullName, r.Type, r.StartDate, r.EndDate, r.WorkingDays,
        r.Reason, r.Status, r.DecisionNote, r.CreatedAt, r.DecidedAt);
}

/// <param name="Allowance">Days per year, or null when unlimited.</param>
/// <param name="Remaining">Allowance minus approved and pending days, or null when unlimited.</param>
public record LeaveBalance(LeaveType Type, int? Allowance, int Approved, int Pending, int? Remaining);

public record CreateEmployeeRequest(
    [Required, MaxLength(100)] string FullName,
    [Required, EmailAddress] string Email,
    [Required, MinLength(8)] string Password,
    [Required, MaxLength(60)] string Department,
    Role Role,
    int? ManagerId);

public record EmployeeResponse(int Id, string FullName, string Email, string Department, Role Role, int? ManagerId)
{
    public static EmployeeResponse From(Employee e) => new(e.Id, e.FullName, e.Email, e.Department, e.Role, e.ManagerId);
}

public record HolidayRequest([Required] DateOnly Date, [Required, MaxLength(100)] string Name);

public record HolidayResponse(int Id, DateOnly Date, string Name)
{
    public static HolidayResponse From(PublicHoliday h) => new(h.Id, h.Date, h.Name);
}
