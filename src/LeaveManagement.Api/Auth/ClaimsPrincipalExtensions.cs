using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using LeaveManagement.Api.Domain;

namespace LeaveManagement.Api.Auth;

public static class ClaimsPrincipalExtensions
{
    public static int EmployeeId(this ClaimsPrincipal user) =>
        int.Parse(user.FindFirstValue(JwtRegisteredClaimNames.Sub) ?? user.FindFirstValue(ClaimTypes.NameIdentifier)!);

    public static Role AppRole(this ClaimsPrincipal user) => Enum.Parse<Role>(user.FindFirstValue(ClaimTypes.Role)!);
}
