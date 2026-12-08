namespace LeaveManagement.Api.Domain;

public class PublicHoliday
{
    public int Id { get; set; }
    public DateOnly Date { get; set; }
    public required string Name { get; set; }
}
