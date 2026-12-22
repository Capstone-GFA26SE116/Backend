namespace METANOIA.Domain.Entities;

public sealed class ScheduleReviewMemory
{
    public Guid UserId { get; set; }
    public Guid Version { get; set; }
    public bool Enabled { get; set; }
    public string Votes { get; set; } = "[]";
}
