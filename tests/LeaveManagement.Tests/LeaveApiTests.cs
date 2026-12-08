using System.Net;
using System.Net.Http.Json;
using LeaveManagement.Api.Contracts;
using LeaveManagement.Api.Domain;

namespace LeaveManagement.Tests;

/// <summary>End-to-end tests over HTTP. Each test gets a fresh database.</summary>
public class LeaveApiTests : IAsyncLifetime
{
    private ApiFactory _factory = null!;

    public Task InitializeAsync()
    {
        _factory = new ApiFactory();
        return Task.CompletedTask;
    }

    public async Task DisposeAsync() => await _factory.DisposeAsync();

    private static async Task<LeaveRequestResponse> Submit(HttpClient client, LeaveType type, DateOnly start, DateOnly end,
        HttpStatusCode expected = HttpStatusCode.Created)
    {
        var response = await client.PostAsJsonAsync("/api/leave-requests", new CreateLeaveRequest(type, start, end, "Family trip"), Json.Options);
        Assert.Equal(expected, response.StatusCode);
        return expected == HttpStatusCode.Created
            ? (await response.Content.ReadFromJsonAsync<LeaveRequestResponse>(Json.Options))!
            : null!;
    }

    [Fact]
    public async Task EmployeeRequestsAndManagerApproves()
    {
        var ali = await _factory.LoginAsync("ali@acme.local");
        var manager = await _factory.LoginAsync("manager@acme.local");

        // Mon 4 Jan - Fri 8 Jan 2027 = 5 working days
        var request = await Submit(ali, LeaveType.Annual, new(2027, 1, 4), new(2027, 1, 8));
        Assert.Equal(5, request.WorkingDays);
        Assert.Equal(LeaveStatus.Pending, request.Status);

        var pending = await manager.GetFromJsonAsync<List<LeaveRequestResponse>>("/api/leave-requests/team?status=Pending", Json.Options);
        Assert.Contains(pending!, r => r.Id == request.Id);

        var approved = await manager.PostAsJsonAsync($"/api/leave-requests/{request.Id}/approve", new DecisionRequest("Approved, enjoy"));
        Assert.Equal(HttpStatusCode.OK, approved.StatusCode);

        var balances = await ali.GetFromJsonAsync<List<LeaveBalance>>("/api/leave-requests/balances?year=2027", Json.Options);
        var annual = balances!.Single(b => b.Type == LeaveType.Annual);
        Assert.Equal(5, annual.Approved);
        Assert.Equal(15, annual.Remaining);
    }

    [Fact]
    public async Task PublicHolidaysAndWeekendsAreNotCharged()
    {
        var ali = await _factory.LoginAsync("ali@acme.local");

        // Mon 21 Dec - Sun 27 Dec 2026, Fri 25 Dec is a seeded holiday
        var request = await Submit(ali, LeaveType.Annual, new(2026, 12, 21), new(2026, 12, 27));
        Assert.Equal(4, request.WorkingDays);
    }

    [Fact]
    public async Task OverlappingRequestIsRejected()
    {
        var ali = await _factory.LoginAsync("ali@acme.local");
        await Submit(ali, LeaveType.Annual, new(2027, 1, 4), new(2027, 1, 8));

        await Submit(ali, LeaveType.Sick, new(2027, 1, 8), new(2027, 1, 11), HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task CannotExceedAllowance()
    {
        var ayesha = await _factory.LoginAsync("ayesha@acme.local");
        // 1-26 Feb 2027 has 19 working days (5 Feb is a holiday), so 3 more would exceed 20
        var first = await Submit(ayesha, LeaveType.Annual, new(2027, 2, 1), new(2027, 2, 26));
        Assert.Equal(19, first.WorkingDays);

        await Submit(ayesha, LeaveType.Annual, new(2027, 3, 1), new(2027, 3, 3), HttpStatusCode.Conflict);
        // Unpaid leave has no limit
        await Submit(ayesha, LeaveType.Unpaid, new(2027, 3, 1), new(2027, 3, 3));
    }

    [Fact]
    public async Task ValidationRules()
    {
        var ali = await _factory.LoginAsync("ali@acme.local");

        await Submit(ali, LeaveType.Annual, new(2027, 1, 8), new(2027, 1, 4), HttpStatusCode.BadRequest);   // end before start
        await Submit(ali, LeaveType.Annual, new(2026, 12, 1), new(2026, 12, 2), HttpStatusCode.BadRequest); // past annual leave
        await Submit(ali, LeaveType.Annual, new(2027, 1, 9), new(2027, 1, 10), HttpStatusCode.BadRequest);  // weekend only
        await Submit(ali, LeaveType.Annual, new(2026, 12, 30), new(2027, 1, 2), HttpStatusCode.BadRequest); // spans years
        await Submit(ali, LeaveType.Sick, new(2026, 12, 1), new(2026, 12, 2));                               // past sick leave is fine
    }

    [Fact]
    public async Task OnlyTheLineManagerOrHrCanDecide()
    {
        var ali = await _factory.LoginAsync("ali@acme.local");
        var ayesha = await _factory.LoginAsync("ayesha@acme.local");
        var hr = await _factory.LoginAsync("hr@acme.local");
        var request = await Submit(ali, LeaveType.Annual, new(2027, 1, 4), new(2027, 1, 5));

        // A colleague is not a manager at all
        var colleague = await ayesha.PostAsJsonAsync($"/api/leave-requests/{request.Id}/approve", new DecisionRequest(null));
        Assert.Equal(HttpStatusCode.Forbidden, colleague.StatusCode);

        // HR can decide for anyone
        var rejected = await hr.PostAsJsonAsync($"/api/leave-requests/{request.Id}/reject", new DecisionRequest("Release week"));
        Assert.Equal(HttpStatusCode.OK, rejected.StatusCode);

        // Already decided
        var manager = await _factory.LoginAsync("manager@acme.local");
        var again = await manager.PostAsJsonAsync($"/api/leave-requests/{request.Id}/approve", new DecisionRequest(null));
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
    }

    [Fact]
    public async Task ManagerCannotApproveOwnRequest()
    {
        var manager = await _factory.LoginAsync("manager@acme.local");
        var hr = await _factory.LoginAsync("hr@acme.local");
        var own = await Submit(manager, LeaveType.Annual, new(2027, 1, 4), new(2027, 1, 5));

        var response = await manager.PostAsJsonAsync($"/api/leave-requests/{own.Id}/approve", new DecisionRequest(null));
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);

        var byHr = await hr.PostAsJsonAsync($"/api/leave-requests/{own.Id}/approve", new DecisionRequest(null));
        Assert.Equal(HttpStatusCode.OK, byHr.StatusCode);
    }

    [Fact]
    public async Task EmployeeCanCancelOwnRequestOnly()
    {
        var ali = await _factory.LoginAsync("ali@acme.local");
        var ayesha = await _factory.LoginAsync("ayesha@acme.local");
        var request = await Submit(ali, LeaveType.Annual, new(2027, 1, 4), new(2027, 1, 5));

        Assert.Equal(HttpStatusCode.NotFound, (await ayesha.PostAsync($"/api/leave-requests/{request.Id}/cancel", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await ali.PostAsync($"/api/leave-requests/{request.Id}/cancel", null)).StatusCode);

        var mine = await ali.GetFromJsonAsync<List<LeaveRequestResponse>>("/api/leave-requests/mine", Json.Options);
        Assert.Equal(LeaveStatus.Cancelled, mine!.Single().Status);
    }

    [Fact]
    public async Task SecurityChecks()
    {
        var anonymous = _factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/leave-requests/mine")).StatusCode);

        var badLogin = await anonymous.PostAsJsonAsync("/api/auth/login", new LoginRequest("ali@acme.local", "wrong-password"));
        Assert.Equal(HttpStatusCode.Unauthorized, badLogin.StatusCode);

        var ali = await _factory.LoginAsync("ali@acme.local");
        Assert.Equal(HttpStatusCode.Forbidden, (await ali.GetAsync("/api/leave-requests/team")).StatusCode);
        var addHoliday = await ali.PostAsJsonAsync("/api/holidays", new HolidayRequest(new(2027, 6, 1), "Made up"));
        Assert.Equal(HttpStatusCode.Forbidden, addHoliday.StatusCode);
    }

    [Fact]
    public async Task HrManagesEmployeesAndHolidays()
    {
        var hr = await _factory.LoginAsync("hr@acme.local");

        var created = await hr.PostAsJsonAsync("/api/employees",
            new CreateEmployeeRequest("Omar Shaikh", "omar@acme.local", "Passw0rd!", "Finance", Role.Employee, null), Json.Options);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var duplicate = await hr.PostAsJsonAsync("/api/employees",
            new CreateEmployeeRequest("Omar Again", "OMAR@acme.local", "Passw0rd!", "Finance", Role.Employee, null), Json.Options);
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);

        var holiday = await hr.PostAsJsonAsync("/api/holidays", new HolidayRequest(new(2027, 1, 6), "Company day"));
        Assert.Equal(HttpStatusCode.Created, holiday.StatusCode);

        // New holiday is now excluded from leave calculations
        var omar = await _factory.LoginAsync("omar@acme.local");
        var request = await Submit(omar, LeaveType.Annual, new(2027, 1, 4), new(2027, 1, 8));
        Assert.Equal(4, request.WorkingDays);

        var holidays = await omar.GetFromJsonAsync<List<HolidayResponse>>("/api/holidays?year=2027", Json.Options);
        Assert.Contains(holidays!, h => h.Name == "Company day");
    }
}
