using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows.Ink;
using Libreta.Models;

namespace Libreta.Services;

public sealed class NotebookStorageService
{
    private const string MetadataFileName = "metadata.json";
    private const string LibraryStateFileName = "library.json";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters =
        {
            new JsonStringEnumConverter()
        }
    };

    private readonly string _basePath;

    public NotebookStorageService()
    {
        _basePath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Libreta");
    }

    public string BasePath => _basePath;

    public IReadOnlyList<NotebookDocument> LoadAll()
    {
        Directory.CreateDirectory(_basePath);

        var notebooks = new List<NotebookDocument>();
        foreach (var directory in Directory.GetDirectories(_basePath))
        {
            var metadataPath = Path.Combine(directory, MetadataFileName);
            if (!File.Exists(metadataPath))
            {
                continue;
            }

            try
            {
                var json = File.ReadAllText(metadataPath);
                var notebook = JsonSerializer.Deserialize<NotebookDocument>(json, JsonOptions);
                if (notebook is null)
                {
                    continue;
                }

                EnsureNotebookConsistency(notebook);
                notebooks.Add(notebook);
            }
            catch
            {
            }
        }

        return notebooks
            .OrderByDescending(item => item.UpdatedUtc)
            .ThenBy(item => item.Name)
            .ToList();
    }

    public IReadOnlyList<NotebookFolder> LoadFolders()
    {
        Directory.CreateDirectory(_basePath);

        var libraryStatePath = Path.Combine(_basePath, LibraryStateFileName);
        if (!File.Exists(libraryStatePath))
        {
            return [];
        }

        try
        {
            var json = File.ReadAllText(libraryStatePath);
            var libraryState = JsonSerializer.Deserialize<LibraryState>(json, JsonOptions);
            if (libraryState is null)
            {
                return [];
            }

            return libraryState.Folders
                .Where(folder => !string.IsNullOrWhiteSpace(folder.Id))
                .OrderBy(folder => folder.Name)
                .ToList();
        }
        catch
        {
            return [];
        }
    }

    public NotebookDocument CreateNotebook(string? preferredName)
    {
        var notebook = new NotebookDocument
        {
            Name = string.IsNullOrWhiteSpace(preferredName) ? "Nueva libreta" : preferredName.Trim(),
            Pages = [CreatePage(1)]
        };

        SaveMetadata(notebook);
        SavePage(notebook, notebook.Pages[0], new StrokeCollection());
        return notebook;
    }

    public NotebookFolder CreateFolder(string? preferredName)
    {
        var folders = LoadFolders().ToList();
        var folder = new NotebookFolder
        {
            Name = string.IsNullOrWhiteSpace(preferredName) ? "Nueva carpeta" : preferredName.Trim()
        };

        folders.Add(folder);
        SaveFolders(folders);
        return folder;
    }

    public NotebookPage AddPage(NotebookDocument notebook)
    {
        var page = CreatePage(notebook.Pages.Count + 1);
        notebook.Pages.Add(page);
        notebook.UpdatedUtc = DateTime.UtcNow;
        SaveMetadata(notebook);
        SavePage(notebook, page, new StrokeCollection());
        return page;
    }

    public StrokeCollection LoadPageStrokes(NotebookDocument notebook, NotebookPage page)
    {
        var strokePath = GetPageStrokePath(notebook, page);
        if (!File.Exists(strokePath))
        {
            return new StrokeCollection();
        }

        using var stream = File.OpenRead(strokePath);
        if (stream.Length == 0)
        {
            return new StrokeCollection();
        }

        return new StrokeCollection(stream);
    }

    public void SavePage(NotebookDocument notebook, NotebookPage page, StrokeCollection strokes)
    {
        Directory.CreateDirectory(GetNotebookDirectory(notebook));

        var strokePath = GetPageStrokePath(notebook, page);
        using (var stream = File.Create(strokePath))
        {
            strokes.Save(stream);
        }

        notebook.UpdatedUtc = DateTime.UtcNow;
        SaveMetadata(notebook);
    }

    public void SaveMetadata(NotebookDocument notebook)
    {
        Directory.CreateDirectory(GetNotebookDirectory(notebook));
        EnsureNotebookConsistency(notebook);

        var metadataPath = Path.Combine(GetNotebookDirectory(notebook), MetadataFileName);
        var json = JsonSerializer.Serialize(notebook, JsonOptions);
        File.WriteAllText(metadataPath, json);
    }

    public void SaveFolders(IEnumerable<NotebookFolder> folders)
    {
        Directory.CreateDirectory(_basePath);

        var orderedFolders = folders
            .Where(folder => !string.IsNullOrWhiteSpace(folder.Id))
            .Select(folder =>
            {
                folder.Name = string.IsNullOrWhiteSpace(folder.Name) ? "Nueva carpeta" : folder.Name.Trim();
                return folder;
            })
            .OrderBy(folder => folder.Name)
            .ToList();

        var libraryState = new LibraryState
        {
            Folders = orderedFolders
        };

        var json = JsonSerializer.Serialize(libraryState, JsonOptions);
        File.WriteAllText(Path.Combine(_basePath, LibraryStateFileName), json);
    }

    public void DeleteNotebook(NotebookDocument notebook)
    {
        var notebookDirectory = GetNotebookDirectory(notebook);
        if (!Directory.Exists(notebookDirectory))
        {
            return;
        }

        Directory.Delete(notebookDirectory, recursive: true);
    }

    private NotebookPage CreatePage(int number)
    {
        return new NotebookPage
        {
            Title = $"Pagina {number}",
            Style = PageStyle.Ruled,
            StrokeFileName = $"page-{number:000}.isf"
        };
    }

    private void EnsureNotebookConsistency(NotebookDocument notebook)
    {
        if (notebook.Pages.Count == 0)
        {
            notebook.Pages.Add(CreatePage(1));
        }

        for (var index = 0; index < notebook.Pages.Count; index++)
        {
            var page = notebook.Pages[index];
            if (string.IsNullOrWhiteSpace(page.Title))
            {
                page.Title = $"Pagina {index + 1}";
            }

            if (string.IsNullOrWhiteSpace(page.StrokeFileName))
            {
                page.StrokeFileName = $"page-{index + 1:000}.isf";
            }
        }
    }

    private string GetNotebookDirectory(NotebookDocument notebook)
    {
        return Path.Combine(_basePath, notebook.Id);
    }

    private string GetPageStrokePath(NotebookDocument notebook, NotebookPage page)
    {
        return Path.Combine(GetNotebookDirectory(notebook), page.StrokeFileName);
    }

    private sealed class LibraryState
    {
        public List<NotebookFolder> Folders { get; set; } = [];
    }
}
