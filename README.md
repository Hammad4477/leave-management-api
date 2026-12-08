# Leave Management API

![CI](https://github.com/Hammad4477/leave-management-api/actions/workflows/ci.yml/badge.svg)
![.NET](https://img.shields.io/badge/.NET-10-512BD4)
![C#](https://img.shields.io/badge/C%23-13-239120)
![SQL Server](https://img.shields.io/badge/SQL%20Server-2022-CC2927)

An HR **leave management** REST API built with **ASP.NET Core 10, Entity Framework Core and SQL Server**.
Employees request annual, sick or unpaid leave; their line manager (or HR) approves or rejects it; the API
keeps everyone's balance up to date and never charges weekends or public holidays.

## Features

- **JWT authentication** with roles: `Employee`, `Manager`, `HrAdmin` (passwords hashed with ASP.NET Core Identity's `PasswordHasher`)
- **Leave workflow**: submit, approve, reject, cancel, with clear rules for who can do what
- **Working-day calculation** that skips weekends and public holidays managed by HR
- **Yearly balances** per leave type (20 annual, 10 sick, unpaid unlimited), counting approved and pending days
- **Business rules**: no overlapping requests, no going over the allowance, no approving your own leave,
  approved leave can only be cancelled before it starts, past dates only for sick leave
- **Optimistic concurrency** (EF Core concurrency token) so two managers cannot decide the same request at once
- **RFC 7807 problem details** for every error, via a central `IExceptionHandler`
- **EF Core migrations** for SQL Server, SQLite for local runs and tests
- **OpenAPI** document with an interactive **Scalar** UI, plus a `/health` endpoint with a database check
- Testable time through .NET's `TimeProvider`

## Request lifecycle

```mermaid
stateDiagram-v2
    [*] --> Pending: employee submits
    Pending --> Approved: manager or HR
    Pending --> Rejected: manager or HR
    Pending --> Cancelled: employee
    Approved --> Cancelled: employee, before start date
    Approved --> [*]
    Rejected --> [*]
    Cancelled --> [*]
```

## Project structure

```
src/LeaveManagement.Api
├── Domain/        Employee, LeaveRequest (state changes + rules), LeavePolicy, domain exceptions
├── Data/          AppDbContext, EF Core migrations, demo data seeder
├── Services/      LeaveService (workflow, balances), WorkingDayCalculator
├── Auth/          JWT issuing, claims helpers
├── Controllers/   Auth, LeaveRequests, Admin (employees, holidays)
└── Errors/        DomainExceptionHandler -> ProblemDetails
tests/LeaveManagement.Tests
├── unit tests for the working-day calculator and leave request rules
└── integration tests that run the whole API in memory (WebApplicationFactory + SQLite)
```

## Run it

### With Docker (API + SQL Server)

```bash
docker compose up --build
```

API docs: http://localhost:8080/scalar

### Locally with SQLite

```bash
dotnet run --project src/LeaveManagement.Api
```

The Development profile uses a SQLite file and seeds a demo company:

| Email | Role | Password |
|---|---|---|
| `hr@acme.local` | HrAdmin | `Passw0rd!` |
| `manager@acme.local` | Manager | `Passw0rd!` |
| `ali@acme.local` | Employee (reports to the manager) | `Passw0rd!` |
| `ayesha@acme.local` | Employee (reports to the manager) | `Passw0rd!` |

### Example

```bash
TOKEN=$(curl -s -X POST localhost:8080/api/auth/login -H "Content-Type: application/json" \
  -d '{"email":"ali@acme.local","password":"Passw0rd!"}' | jq -r .accessToken)

curl -X POST localhost:8080/api/leave-requests -H "Authorization: Bearer $TOKEN" -H "Content-Type: application/json" \
  -d '{"type":"Annual","startDate":"2027-01-04","endDate":"2027-01-08","reason":"Family trip"}'

curl "localhost:8080/api/leave-requests/balances?year=2027" -H "Authorization: Bearer $TOKEN"
```

## API

| Method | Path | Who | Description |
|---|---|---|---|
| POST | `/api/auth/login` | anyone | Get a JWT |
| GET | `/api/leave-requests/mine` | signed in | Your requests |
| GET | `/api/leave-requests/balances?year=` | signed in | Your balance per leave type |
| POST | `/api/leave-requests` | signed in | Submit a request |
| POST | `/api/leave-requests/{id}/cancel` | owner | Cancel |
| GET | `/api/leave-requests/team?status=` | manager, HR | Team requests |
| POST | `/api/leave-requests/{id}/approve` | line manager, HR | Approve |
| POST | `/api/leave-requests/{id}/reject` | line manager, HR | Reject |
| GET / POST | `/api/holidays` | all / HR | Public holidays |
| GET / POST | `/api/employees` | manager, HR / HR | Employees |

## Tests

```bash
dotnet test
```

21 xUnit tests: unit tests for the working-day calculator and the leave request state rules, and integration
tests that start the real API with `WebApplicationFactory` against an in-memory SQLite database, log in with
real JWTs and cover the full approval flow, balances, holidays, overlaps, validation and permissions.
CI (GitHub Actions) runs them with coverage and builds the Docker image.

## Tech stack

C# 13, .NET 10, ASP.NET Core Web API, Entity Framework Core 10, SQL Server 2022, SQLite, JWT Bearer auth,
OpenAPI + Scalar, xUnit, WebApplicationFactory, Docker, GitHub Actions.

## License

MIT
