namespace Libreta.Models;

public sealed class NotebookPage
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    public string Title { get; set; } = "Pagina 1";

    public PageStyle Style { get; set; } = PageStyle.Ruled;

    public string StrokeFileName { get; set; } = string.Empty;
}
