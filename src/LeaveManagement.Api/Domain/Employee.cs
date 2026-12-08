namespace LeaveManagement.Api.Domain;

public enum Role
{
    Employee,
    Manager,
    HrAdmin
}

public class Employee
{
    public int Id { get; set; }
    public required string FullName { get; set; }
    public required string Email { get; set; }
    public string PasswordHash { get; set; } = string.Empty;
    public required string Department { get; set; }
    public Role Role { get; set; } = Role.Employee;

    /// <summary>The employee's line manager, who approves their leave.</summary>
    public int? ManagerId { get; set; }
    public Employee? Manager { get; set; }
}
