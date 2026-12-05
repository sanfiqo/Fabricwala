namespace TextileConnect.Domain.Workspaces;

public sealed class ProjectNote
{
    public long Id { get; set; }
    public long BusinessId { get; set; }
    public required string AuthorUserId { get; set; }
    public required string Title { get; set; }
    public required string Body { get; set; }
    public ProjectNoteKind Kind { get; set; }
    public int Version { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}

public enum ProjectNoteKind { Design = 1, Measurement = 2, Collection = 3 }
