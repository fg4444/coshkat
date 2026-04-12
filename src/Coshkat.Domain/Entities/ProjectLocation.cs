namespace Coshkat.Domain.Entities;

public class ProjectLocation
{
    public int ProjectId { get; set; }
    public Project? Project { get; set; }

    public int LocationId { get; set; }
    public Location? Location { get; set; }
}
