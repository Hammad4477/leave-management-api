using LeaveManagement.Api.Contracts;
using LeaveManagement.Api.Data;
using LeaveManagement.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace LeaveManagement.Api.Services;

public class LeaveService(AppDbContext db, WorkingDayCalculator workingDays, TimeProvider clock, ILogger<LeaveService> log)
{
    private DateOnly Today => DateOnly.FromDateTime(clock.GetLocalNow().Date);

    public async Task<LeaveRequestResponse> SubmitAsync(int employeeId, CreateLeaveRequest request, CancellationToken ct = default)
    {
        if (request.EndDate < request.StartDate)
        {
            throw new ValidationException("End date must be on or after the start date.");
        }
        if (request.StartDate.Year != request.EndDate.Year)
        {
            throw new ValidationException("A request cannot span two calendar years. Split it into two requests.");
        }
        if (request.Type != LeaveType.Sick && request.StartDate < Today)
        {
            throw new ValidationException("Only sick leave can be recorded for past dates.");
        }

        var days = await workingDays.CountAsync(request.StartDate, request.EndDate, ct);
        if (days == 0)
        {
            throw new ValidationException("The selected dates contain no working days.");
        }

        var overlapping = await db.LeaveRequests.AnyAsync(r =>
            r.EmployeeId == employeeId
            && (r.Status == LeaveStatus.Pending || r.Status == LeaveStatus.Approved)
            && r.StartDate <= request.EndDate && request.StartDate <= r.EndDate, ct);
        if (overlapping)
        {
            throw new ConflictException("You already have a pending or approved request for some of these dates.");
        }

        var balance = (await GetBalancesAsync(employeeId, request.StartDate.Year, ct)).Single(b => b.Type == request.Type);
        if (balance.Remaining is { } remaining && days > remaining)
        {
            throw new ConflictException($"Not enough {request.Type} leave: {days} day(s) requested, {remaining} remaining.");
        }

        var leave = new LeaveRequest
        {
            EmployeeId = employeeId,
            Type = request.Type,
            StartDate = request.StartDate,
            EndDate = request.EndDate,
            WorkingDays = days,
            Reason = request.Reason,
            CreatedAt = clock.GetUtcNow()
        };
        db.LeaveRequests.Add(leave);
        await db.SaveChangesAsync(ct);
        log.LogInformation("Employee {EmployeeId} requested {Days} day(s) of {Type} leave", employeeId, days, request.Type);

        await db.Entry(leave).Reference(l => l.Employee).LoadAsync(ct);
        return LeaveRequestResponse.From(leave);
    }

    public async Task<IReadOnlyList<LeaveBalance>> GetBalancesAsync(int employeeId, int year, CancellationToken ct = default)
    {
        var used = await db.LeaveRequests
            .Where(r => r.EmployeeId == employeeId && r.StartDate.Year == year
                        && (r.Status == LeaveStatus.Pending || r.Status == LeaveStatus.Approved))
            .GroupBy(r => new { r.Type, r.Status })
            .Select(g => new { g.Key.Type, g.Key.Status, Days = g.Sum(r => r.WorkingDays) })
            .ToListAsync(ct);

        return Enum.GetValues<LeaveType>().Select(type =>
        {
            var approved = used.Where(u => u.Type == type && u.Status == LeaveStatus.Approved).Sum(u => u.Days);
            var pending = used.Where(u => u.Type == type && u.Status == LeaveStatus.Pending).Sum(u => u.Days);
            var allowance = LeavePolicy.YearlyAllowance(type);
            return new LeaveBalance(type, allowance, approved, pending, allowance - approved - pending);
        }).ToList();
    }

    public async Task<IReadOnlyList<LeaveRequestResponse>> GetMineAsync(int employeeId, CancellationToken ct = default) =>
        await db.LeaveRequests.Include(r => r.Employee)
            .Where(r => r.EmployeeId == employeeId)
            .OrderByDescending(r => r.StartDate)
            .Select(r => LeaveRequestResponse.From(r))
            .ToListAsync(ct);

    /// <summary>Requests from the manager's direct reports (HR sees everyone).</summary>
    public async Task<IReadOnlyList<LeaveRequestResponse>> GetTeamAsync(int managerId, Role role, LeaveStatus? status, CancellationToken ct = default)
    {
        var query = db.LeaveRequests.Include(r => r.Employee).AsQueryable();
        if (role != Role.HrAdmin)
        {
            query = query.Where(r => r.Employee.ManagerId == managerId);
        }
        if (status is not null)
        {
            query = query.Where(r => r.Status == status);
        }
        return await query.OrderBy(r => r.StartDate).Select(r => LeaveRequestResponse.From(r)).ToListAsync(ct);
    }

    public Task<LeaveRequestResponse> ApproveAsync(int id, int actorId, Role role, string? note, CancellationToken ct = default) =>
        DecideAsync(id, actorId, role, ct, r => r.Approve(actorId, note, clock.GetUtcNow()));

    public Task<LeaveRequestResponse> RejectAsync(int id, int actorId, Role role, string? note, CancellationToken ct = default) =>
        DecideAsync(id, actorId, role, ct, r => r.Reject(actorId, note, clock.GetUtcNow()));

    public async Task<LeaveRequestResponse> CancelAsync(int id, int employeeId, CancellationToken ct = default)
    {
        var request = await LoadAsync(id, ct);
        if (request.EmployeeId != employeeId)
        {
            throw new NotFoundException($"Leave request {id} was not found.");
        }
        request.Cancel(Today);
        await SaveAsync(ct);
        return LeaveRequestResponse.From(request);
    }

    private async Task<LeaveRequestResponse> DecideAsync(int id, int actorId, Role role, CancellationToken ct, Action<LeaveRequest> decide)
    {
        var request = await LoadAsync(id, ct);
        if (request.EmployeeId == actorId)
        {
            throw new ForbiddenException("You cannot decide on your own leave request.");
        }
        var isLineManager = request.Employee.ManagerId == actorId;
        if (!isLineManager && role != Role.HrAdmin)
        {
            throw new ForbiddenException("Only the employee's manager or HR can decide on this request.");
        }
        decide(request);
        await SaveAsync(ct);
        log.LogInformation("Leave request {Id} {Status} by {ActorId}", id, request.Status, actorId);
        return LeaveRequestResponse.From(request);
    }

    private async Task<LeaveRequest> LoadAsync(int id, CancellationToken ct) =>
        await db.LeaveRequests.Include(r => r.Employee).FirstOrDefaultAsync(r => r.Id == id, ct)
        ?? throw new NotFoundException($"Leave request {id} was not found.");

    private async Task SaveAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConflictException("This request was changed by someone else. Reload and try again.");
        }
    }
}
