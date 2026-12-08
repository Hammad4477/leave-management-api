using LeaveManagement.Api.Auth;
using LeaveManagement.Api.Contracts;
using LeaveManagement.Api.Domain;
using LeaveManagement.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LeaveManagement.Api.Controllers;

[ApiController]
[Route("api/leave-requests")]
[Authorize]
public class LeaveRequestsController(LeaveService leave, TimeProvider clock) : ControllerBase
{
    /// <summary>Your own leave requests, newest first.</summary>
    [HttpGet("mine")]
    public Task<IReadOnlyList<LeaveRequestResponse>> Mine(CancellationToken ct) => leave.GetMineAsync(User.EmployeeId(), ct);

    /// <summary>Your remaining leave per type for a year (defaults to this year).</summary>
    [HttpGet("balances")]
    public Task<IReadOnlyList<LeaveBalance>> Balances([FromQuery] int? year, CancellationToken ct) =>
        leave.GetBalancesAsync(User.EmployeeId(), year ?? clock.GetLocalNow().Year, ct);

    /// <summary>Submit a leave request. Weekends and public holidays are not counted.</summary>
    [HttpPost]
    public async Task<ActionResult<LeaveRequestResponse>> Submit(CreateLeaveRequest request, CancellationToken ct)
    {
        var created = await leave.SubmitAsync(User.EmployeeId(), request, ct);
        return Created($"/api/leave-requests/{created.Id}", created);
    }

    /// <summary>Cancel your own pending request, or an approved one that has not started.</summary>
    [HttpPost("{id:int}/cancel")]
    public Task<LeaveRequestResponse> Cancel(int id, CancellationToken ct) => leave.CancelAsync(id, User.EmployeeId(), ct);

    /// <summary>Requests from your direct reports (HR sees all), optionally filtered by status.</summary>
    [HttpGet("team")]
    [Authorize(Roles = "Manager,HrAdmin")]
    public Task<IReadOnlyList<LeaveRequestResponse>> Team([FromQuery] LeaveStatus? status, CancellationToken ct) =>
        leave.GetTeamAsync(User.EmployeeId(), User.AppRole(), status, ct);

    [HttpPost("{id:int}/approve")]
    [Authorize(Roles = "Manager,HrAdmin")]
    public Task<LeaveRequestResponse> Approve(int id, DecisionRequest body, CancellationToken ct) =>
        leave.ApproveAsync(id, User.EmployeeId(), User.AppRole(), body.Note, ct);

    [HttpPost("{id:int}/reject")]
    [Authorize(Roles = "Manager,HrAdmin")]
    public Task<LeaveRequestResponse> Reject(int id, DecisionRequest body, CancellationToken ct) =>
        leave.RejectAsync(id, User.EmployeeId(), User.AppRole(), body.Note, ct);
}
