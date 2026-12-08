using LeaveManagement.Api.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace LeaveManagement.Api.Data;

/// <summary>Creates a small demo company the first time the app starts (only when Seed:DemoData is true).</summary>
public static class DemoDataSeeder
{
    public const string DemoPassword = "Passw0rd!";

    public static async Task SeedAsync(AppDbContext db, IPasswordHasher<Employee> hasher)
    {
        if (await db.Employees.AnyAsync())
        {
            return;
        }

        Employee Create(string name, string email, string dept, Role role, Employee? manager = null)
        {
            var e = new Employee { FullName = name, Email = email, Department = dept, Role = role, Manager = manager };
            e.PasswordHash = hasher.HashPassword(e, DemoPassword);
            return e;
        }

        var hr = Create("Sana Malik", "hr@acme.local", "People", Role.HrAdmin);
        var manager = Create("Bilal Qureshi", "manager@acme.local", "Engineering", Role.Manager);
        var ali = Create("Ali Raza", "ali@acme.local", "Engineering", Role.Employee, manager);
        var ayesha = Create("Ayesha Khan", "ayesha@acme.local", "Engineering", Role.Employee, manager);
        db.Employees.AddRange(hr, manager, ali, ayesha);

        db.PublicHolidays.AddRange(
            new PublicHoliday { Date = new DateOnly(2026, 12, 25), Name = "Quaid-e-Azam Day" },
            new PublicHoliday { Date = new DateOnly(2027, 2, 5), Name = "Kashmir Solidarity Day" },
            new PublicHoliday { Date = new DateOnly(2027, 3, 23), Name = "Pakistan Day" },
            new PublicHoliday { Date = new DateOnly(2027, 5, 1), Name = "Labour Day" },
            new PublicHoliday { Date = new DateOnly(2027, 8, 14), Name = "Independence Day" });

        await db.SaveChangesAsync();
    }
}
