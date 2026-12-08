using LeaveManagement.Api.Contracts;
using LeaveManagement.Api.Data;
using LeaveManagement.Api.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LeaveManagement.Api.Controllers;

[ApiController]
[Route("api")]
[Authorize]
public class AdminController(AppDbContext db, IPasswordHasher<Employee> hasher) : ControllerBase
{
    [HttpGet("holidays")]
    public async Task<IEnumerable<HolidayResponse>> Holidays([FromQuery] int? year, CancellationToken ct) =>
        (await db.PublicHolidays.Where(h => year == null || h.Date.Year == year).OrderBy(h => h.Date).ToListAsync(ct))
        .Select(HolidayResponse.From);

    [HttpPost("holidays")]
    [Authorize(Roles = "HrAdmin")]
    public async Task<ActionResult<HolidayResponse>> AddHoliday(HolidayRequest request, CancellationToken ct)
    {
        if (await db.PublicHolidays.AnyAsync(h => h.Date == request.Date, ct))
        {
            throw new ConflictException($"{request.Date} is already a public holiday.");
        }
        var holiday = new PublicHoliday { Date = request.Date, Name = request.Name };
        db.PublicHolidays.Add(holiday);
        await db.SaveChangesAsync(ct);
        return Created($"/api/holidays/{holiday.Id}", HolidayResponse.From(holiday));
    }

    [HttpGet("employees")]
    [Authorize(Roles = "Manager,HrAdmin")]
    public async Task<IEnumerable<EmployeeResponse>> Employees(CancellationToken ct) =>
        (await db.Employees.OrderBy(e => e.FullName).ToListAsync(ct)).Select(EmployeeResponse.From);

    [HttpPost("employees")]
    [Authorize(Roles = "HrAdmin")]
    public async Task<ActionResult<EmployeeResponse>> AddEmployee(CreateEmployeeRequest request, CancellationToken ct)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        if (await db.Employees.AnyAsync(e => e.Email == email, ct))
        {
            throw new ConflictException("An employee with this email already exists.");
        }
        if (request.ManagerId is { } managerId && !await db.Employees.AnyAsync(e => e.Id == managerId, ct))
        {
            throw new ValidationException($"Manager {managerId} does not exist.");
        }
        var employee = new Employee
        {
            FullName = request.FullName, Email = email, Department = request.Department,
            Role = request.Role, ManagerId = request.ManagerId
        };
        employee.PasswordHash = hasher.HashPassword(employee, request.Password);
        db.Employees.Add(employee);
        await db.SaveChangesAsync(ct);
        return Created($"/api/employees/{employee.Id}", EmployeeResponse.From(employee));
    }
}
