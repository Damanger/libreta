namespace Libreta.Models;

public sealed class NotebookDocument
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    public string Name { get; set; } = "Nueva libreta";

    public string? FolderId { get; set; }

    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedUtc { get; set; } = DateTime.UtcNow;

    public List<NotebookPage> Pages { get; set; } = [];
}
