using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Libreta.Models;
using Libreta.Services;
using DrawingColor = System.Drawing.Color;
using Brush = System.Windows.Media.Brush;
using Brushes = System.Windows.Media.Brushes;
using Border = System.Windows.Controls.Border;
using Button = System.Windows.Controls.Button;
using ButtonBase = System.Windows.Controls.Primitives.ButtonBase;
using Color = System.Windows.Media.Color;
using DataObject = System.Windows.DataObject;
using DependencyObject = System.Windows.DependencyObject;
using DispatcherPriority = System.Windows.Threading.DispatcherPriority;
using DispatcherTimer = System.Windows.Threading.DispatcherTimer;
using DragDrop = System.Windows.DragDrop;
using DragDropEffects = System.Windows.DragDropEffects;
using DragEventArgs = System.Windows.DragEventArgs;
using DrawingAttributes = System.Windows.Ink.DrawingAttributes;
using Forms = System.Windows.Forms;
using InkCanvas = System.Windows.Controls.InkCanvas;
using InkCanvasEditingMode = System.Windows.Controls.InkCanvasEditingMode;
using Key = System.Windows.Input.Key;
using Keyboard = System.Windows.Input.Keyboard;
using ModifierKeys = System.Windows.Input.ModifierKeys;
using Rect = System.Windows.Rect;
using Stroke = System.Windows.Ink.Stroke;
using StylusPoint = System.Windows.Input.StylusPoint;
using StylusPointCollection = System.Windows.Input.StylusPointCollection;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;
using MessageBox = System.Windows.MessageBox;
using MessageBoxButton = System.Windows.MessageBoxButton;
using MessageBoxImage = System.Windows.MessageBoxImage;
using MessageBoxResult = System.Windows.MessageBoxResult;
using MouseButtonEventArgs = System.Windows.Input.MouseButtonEventArgs;
using MouseButtonState = System.Windows.Input.MouseButtonState;
using MouseEventArgs = System.Windows.Input.MouseEventArgs;
using Point = System.Windows.Point;
using RectangleStylusShape = System.Windows.Ink.RectangleStylusShape;
using RoutedEventArgs = System.Windows.RoutedEventArgs;
using SelectionChangedEventArgs = System.Windows.Controls.SelectionChangedEventArgs;
using SolidColorBrush = System.Windows.Media.SolidColorBrush;
using StrokeCollection = System.Windows.Ink.StrokeCollection;
using StrokeCollectionChangedEventArgs = System.Windows.Ink.StrokeCollectionChangedEventArgs;
using StylusTip = System.Windows.Ink.StylusTip;
using SystemParameters = System.Windows.SystemParameters;
using Thickness = System.Windows.Thickness;
using TextChangedEventArgs = System.Windows.Controls.TextChangedEventArgs;
using ToggleButton = System.Windows.Controls.Primitives.ToggleButton;
using Visibility = System.Windows.Visibility;
using VisualTreeHelper = System.Windows.Media.VisualTreeHelper;
using Window = System.Windows.Window;

namespace Libreta;

public partial class MainWindow : Window
{
    private const string NotebookDragFormat = "Libreta.NotebookDocument";

    private static readonly Brush SelectedSwatchBorderBrush = new SolidColorBrush(Color.FromRgb(22, 119, 255));
    private static readonly Brush DefaultSwatchBorderBrush = Brushes.White;

    private readonly NotebookStorageService _storageService = new();
    private readonly ObservableCollection<NotebookDocument> _notebooks = [];
    private readonly ObservableCollection<NotebookFolder> _folders = [];
    private readonly ObservableCollection<NotebookDocument> _rootNotebookResults = [];
    private readonly ObservableCollection<FolderSectionViewModel> _folderSections = [];
    private readonly DispatcherTimer _autosaveTimer;
    private readonly Dictionary<string, Color> _inkColors = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Black"] = Color.FromRgb(17, 24, 39),
        ["Blue"] = Color.FromRgb(31, 111, 235),
        ["Red"] = Color.FromRgb(217, 72, 95),
        ["Green"] = Color.FromRgb(31, 157, 104),
        ["Purple"] = Color.FromRgb(124, 58, 237),
        ["Sky"] = Color.FromRgb(86, 167, 248),
        ["Gray"] = Color.FromRgb(107, 114, 128),
        ["Custom"] = Color.FromRgb(255, 154, 60)
    };

    private NotebookDocument? _currentNotebook;
    private NotebookDocument? _libraryNotebookBeingRenamed;
    private NotebookFolder? _libraryFolderBeingRenamed;
    private NotebookPage? _currentPage;
    private NotebookDocument? _dragNotebook;
    private StrokeCollection? _attachedStrokeCollection;
    private bool _isLoadingPage;
    private bool _hasPendingChanges;
    private bool _isDragOperationActive;
    private Point _dragStartPoint;
    private string _selectedColorKey = "Black";
    private WritingToolKind _selectedWritingTool = WritingToolKind.Fountain;

    public MainWindow()
    {
        InitializeComponent();

        _autosaveTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(900)
        };
        _autosaveTimer.Tick += AutosaveTimer_Tick;

        RootNotebookItemsControl.ItemsSource = _rootNotebookResults;
        FolderSectionsItemsControl.ItemsSource = _folderSections;
        PageSelectorComboBox.ItemsSource = Array.Empty<NotebookPage>();

        ConfigureInkCanvas();
        SetToolMode(WritingToolKind.Fountain);
        SetSelectedPageStyleButtons(PageStyle.Ruled);
        UpdateColorSwatches();
        UpdateCustomColorButton();
        ApplyCurrentDrawingSettings();
        ExitLibraryRenameMode();
        SetActiveView(isEditorView: false);
        UpdateNotebookCount();
    }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        LoadLibrary();
    }

    private void CreateNotebookButton_Click(object sender, RoutedEventArgs e)
    {
        var notebook = _storageService.CreateNotebook(NotebookNameTextBox.Text);
        _notebooks.Insert(0, notebook);
        NotebookNameTextBox.Text = "Nueva libreta";
        UpdateNotebookCount();
        RefreshLibraryBrowser();
        OpenNotebook(notebook);
        SetSaveStatus("Libreta creada");
    }

    private void CreateFolderButton_Click(object sender, RoutedEventArgs e)
    {
        var folder = _storageService.CreateFolder(FolderNameTextBox.Text);
        _folders.Add(folder);
        FolderNameTextBox.Text = "Nueva carpeta";
        UpdateNotebookCount();
        RefreshLibraryBrowser();
        SetSaveStatus("Carpeta creada");
    }

    private void StartRenameNotebookFromLibraryButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button button || button.Tag is not NotebookDocument notebook)
        {
            return;
        }

        _libraryFolderBeingRenamed = null;
        _libraryNotebookBeingRenamed = notebook;
        LibraryRenameLabelTextBlock.Text = $"Renombrar {notebook.Name}";
        LibraryRenameTextBox.Text = notebook.Name;
        LibraryRenamePanel.Visibility = Visibility.Visible;
        LibraryRenameTextBox.Focus();
        LibraryRenameTextBox.SelectAll();
    }

    private void StartRenameFolderFromLibraryButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button button || button.Tag is not NotebookFolder folder)
        {
            return;
        }

        _libraryNotebookBeingRenamed = null;
        _libraryFolderBeingRenamed = folder;
        LibraryRenameLabelTextBlock.Text = $"Renombrar {folder.Name}";
        LibraryRenameTextBox.Text = folder.Name;
        LibraryRenamePanel.Visibility = Visibility.Visible;
        LibraryRenameTextBox.Focus();
        LibraryRenameTextBox.SelectAll();
    }

    private void DeleteNotebookFromLibraryButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: NotebookDocument notebook })
        {
            return;
        }

        var result = MessageBox.Show(
            $"Eliminar \"{notebook.Name}\"? Esta accion no se puede deshacer.",
            "Eliminar libreta",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning,
            MessageBoxResult.No);

        if (result != MessageBoxResult.Yes)
        {
            return;
        }

        if (_libraryNotebookBeingRenamed?.Id == notebook.Id)
        {
            ExitLibraryRenameMode();
        }

        if (_currentNotebook?.Id == notebook.Id)
        {
            SaveCurrentPageImmediately();
            _currentNotebook = null;
            _currentPage = null;
            PageSelectorComboBox.SelectedItem = null;
            CloseToolPanel();
            UpdateNotebookHeader();
            SetActiveView(isEditorView: false);
        }

        _storageService.DeleteNotebook(notebook);
        _notebooks.Remove(notebook);
        UpdateNotebookCount();
        RefreshLibraryBrowser();
        SetSaveStatus("Libreta eliminada");
    }

    private void DeleteFolderFromLibraryButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: NotebookFolder folder })
        {
            return;
        }

        var result = MessageBox.Show(
            $"Eliminar la carpeta \"{folder.Name}\"? Las libretas dentro volveran a la vista principal.",
            "Eliminar carpeta",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning,
            MessageBoxResult.No);

        if (result != MessageBoxResult.Yes)
        {
            return;
        }

        if (_libraryFolderBeingRenamed?.Id == folder.Id)
        {
            ExitLibraryRenameMode();
        }

        foreach (var notebook in _notebooks.Where(item => string.Equals(item.FolderId, folder.Id, StringComparison.Ordinal)))
        {
            notebook.FolderId = null;
            notebook.UpdatedUtc = DateTime.UtcNow;
            _storageService.SaveMetadata(notebook);
        }

        _folders.Remove(folder);
        _storageService.SaveFolders(_folders);
        UpdateNotebookCount();
        RefreshLibraryBrowser();
        SetSaveStatus("Carpeta eliminada");
    }

    private void NotebookCard_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is not Border { Tag: NotebookDocument notebook } || IsClickInsideActionControl(e.OriginalSource as DependencyObject))
        {
            return;
        }

        _dragNotebook = notebook;
        _dragStartPoint = e.GetPosition(this);
    }

    private void NotebookCard_MouseMove(object sender, MouseEventArgs e)
    {
        if (sender is not Border border ||
            _dragNotebook is null ||
            e.LeftButton != MouseButtonState.Pressed ||
            IsClickInsideActionControl(e.OriginalSource as DependencyObject))
        {
            return;
        }

        var currentPosition = e.GetPosition(this);
        if (Math.Abs(currentPosition.X - _dragStartPoint.X) < SystemParameters.MinimumHorizontalDragDistance &&
            Math.Abs(currentPosition.Y - _dragStartPoint.Y) < SystemParameters.MinimumVerticalDragDistance)
        {
            return;
        }

        _isDragOperationActive = true;

        try
        {
            var data = new DataObject(NotebookDragFormat, _dragNotebook);
            DragDrop.DoDragDrop(border, data, DragDropEffects.Move);
        }
        finally
        {
            _dragNotebook = null;
            Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => _isDragOperationActive = false));
        }
    }

    private void NotebookCard_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (_isDragOperationActive)
        {
            return;
        }

        if (sender is not Border { Tag: NotebookDocument notebook } || IsClickInsideActionControl(e.OriginalSource as DependencyObject))
        {
            _dragNotebook = null;
            return;
        }

        _dragNotebook = null;
        OpenNotebook(notebook);
        e.Handled = true;
    }

    private void FolderDropTarget_DragEnter(object sender, DragEventArgs e)
    {
        UpdateNotebookDragEffect(e);
    }

    private void FolderDropTarget_DragOver(object sender, DragEventArgs e)
    {
        UpdateNotebookDragEffect(e);
        e.Handled = true;
    }

    private void FolderDropTarget_Drop(object sender, DragEventArgs e)
    {
        if (!TryGetDraggedNotebook(e, out var notebook) || sender is not Border { Tag: NotebookFolder folder })
        {
            return;
        }

        MoveNotebookToFolder(notebook, folder.Id);
        e.Handled = true;
    }

    private void RootNotebookDropZone_DragEnter(object sender, DragEventArgs e)
    {
        UpdateNotebookDragEffect(e);
    }

    private void RootNotebookDropZone_DragOver(object sender, DragEventArgs e)
    {
        UpdateNotebookDragEffect(e);
        e.Handled = true;
    }

    private void RootNotebookDropZone_Drop(object sender, DragEventArgs e)
    {
        if (!TryGetDraggedNotebook(e, out var notebook))
        {
            return;
        }

        MoveNotebookToFolder(notebook, folderId: null);
        e.Handled = true;
    }

    private void SaveLibraryRenameButton_Click(object sender, RoutedEventArgs e)
    {
        SaveLibraryItemName();
    }

    private void CancelLibraryRenameButton_Click(object sender, RoutedEventArgs e)
    {
        ExitLibraryRenameMode();
    }

    private void LibraryRenameTextBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            SaveLibraryItemName();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            ExitLibraryRenameMode();
            e.Handled = true;
        }
    }

    private void LibrarySearchTextBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        RefreshLibraryBrowser();
    }

    private void PageSelectorComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_currentNotebook is null || PageSelectorComboBox.SelectedItem is not NotebookPage page)
        {
            return;
        }

        if (ReferenceEquals(page, _currentPage))
        {
            return;
        }

        SaveCurrentPageImmediately();
        LoadPage(_currentNotebook, page);
    }

    private void AddPageButton_Click(object sender, RoutedEventArgs e)
    {
        if (_currentNotebook is null)
        {
            return;
        }

        SaveCurrentPageImmediately();

        var page = _storageService.AddPage(_currentNotebook);
        RefreshPageSelectorItems();
        PageSelectorComboBox.SelectedItem = page;
        RefreshLibraryBrowser();
        SetSaveStatus("Pagina agregada");
    }

    private void BackToLibraryButton_Click(object sender, RoutedEventArgs e)
    {
        SaveCurrentPageImmediately();
        CloseToolPanel();
        SetActiveView(isEditorView: false);
        PageSelectorComboBox.SelectedItem = null;
        _currentPage = null;
        ExitLibraryRenameMode();
        RefreshLibraryBrowser();
    }

    private void FloatingToolsButton_Click(object sender, RoutedEventArgs e)
    {
        ToolPanelBorder.Visibility = ToolPanelBorder.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
    }

    private void PencilToolButton_Click(object sender, RoutedEventArgs e)
    {
        SetToolMode(WritingToolKind.Pencil);
    }

    private void FountainToolButton_Click(object sender, RoutedEventArgs e)
    {
        SetToolMode(WritingToolKind.Fountain);
    }

    private void MarkerToolButton_Click(object sender, RoutedEventArgs e)
    {
        SetToolMode(WritingToolKind.Marker);
    }

    private void TextToolButton_Click(object sender, RoutedEventArgs e)
    {
        SetToolMode(WritingToolKind.Text);
        SetSaveStatus("Modo texto activado");
    }

    private void EraserToolButton_Click(object sender, RoutedEventArgs e)
    {
        SetToolMode(WritingToolKind.Eraser);
    }

    private void PageStyleButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not ToggleButton button || button.Tag is not string rawStyle || !Enum.TryParse<PageStyle>(rawStyle, out var pageStyle))
        {
            return;
        }

        SetSelectedPageStyleButtons(pageStyle);

        if (_isLoadingPage || _currentPage is null || _currentPage.Style == pageStyle)
        {
            return;
        }

        _currentPage.Style = pageStyle;
        PageBackgroundControl.PageStyle = pageStyle;
        ScheduleAutosave("Estilo de hoja actualizado");
    }

    private void ColorSwatchButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button button || button.Tag is not string colorKey || !_inkColors.ContainsKey(colorKey))
        {
            return;
        }

        _selectedColorKey = colorKey;
        UpdateColorSwatches();
        ApplyCurrentDrawingSettings();
    }

    private void CustomColorButton_Click(object sender, RoutedEventArgs e)
    {
        var currentColor = _inkColors["Custom"];
        using var colorDialog = new Forms.ColorDialog
        {
            AllowFullOpen = true,
            AnyColor = true,
            FullOpen = true,
            Color = DrawingColor.FromArgb(currentColor.A, currentColor.R, currentColor.G, currentColor.B)
        };

        if (colorDialog.ShowDialog() != Forms.DialogResult.OK)
        {
            return;
        }

        _inkColors["Custom"] = Color.FromArgb(colorDialog.Color.A, colorDialog.Color.R, colorDialog.Color.G, colorDialog.Color.B);
        _selectedColorKey = "Custom";
        UpdateCustomColorButton();
        UpdateColorSwatches();
        ApplyCurrentDrawingSettings();
    }

    private void ThicknessSlider_ValueChanged(object sender, System.Windows.RoutedPropertyChangedEventArgs<double> e)
    {
        ApplyCurrentDrawingSettings();
    }

    private void Window_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        SaveCurrentPageImmediately();
    }

    private void AutosaveTimer_Tick(object? sender, EventArgs e)
    {
        _autosaveTimer.Stop();
        SaveCurrentPageImmediately();
    }

    private void ConfigureInkCanvas()
    {
        DrawingSurface.EditingMode = InkCanvasEditingMode.Ink;
        DrawingSurface.Background = Brushes.Transparent;
        DrawingSurface.DefaultDrawingAttributes = new DrawingAttributes
        {
            Color = _inkColors[_selectedColorKey],
            Height = 4,
            Width = 4,
            FitToCurve = true,
            IgnorePressure = false,
            StylusTip = StylusTip.Ellipse
        };

        DrawingSurface.StrokeCollected += DrawingSurface_StrokeCollected;
        AttachStrokeCollection(DrawingSurface.Strokes);
    }

    private void LoadLibrary()
    {
        _folders.Clear();
        foreach (var folder in _storageService.LoadFolders())
        {
            _folders.Add(folder);
        }

        _notebooks.Clear();
        foreach (var notebook in _storageService.LoadAll())
        {
            _notebooks.Add(notebook);
        }

        if (_notebooks.Count == 0)
        {
            _notebooks.Add(_storageService.CreateNotebook("Mi primera libreta"));
        }

        UpdateNotebookCount();
        RefreshLibraryBrowser();
        SetSaveStatus("Listo para escribir");
    }

    private void RefreshLibraryBrowser()
    {
        var searchText = LibrarySearchTextBox?.Text?.Trim() ?? string.Empty;
        var hasSearch = !string.IsNullOrWhiteSpace(searchText);

        var rootNotebooks = _notebooks
            .Where(notebook => string.IsNullOrWhiteSpace(notebook.FolderId))
            .Where(notebook => !hasSearch || MatchesSearch(notebook.Name, searchText))
            .OrderByDescending(notebook => notebook.UpdatedUtc)
            .ThenBy(notebook => notebook.Name)
            .ToList();

        ResetCollection(_rootNotebookResults, rootNotebooks);
        RootNotebookCountTextBlock.Text = $"{rootNotebooks.Count} libreta(s)";

        _folderSections.Clear();
        foreach (var folder in _folders.OrderBy(folder => folder.Name))
        {
            var notebooksInFolder = _notebooks
                .Where(notebook => string.Equals(notebook.FolderId, folder.Id, StringComparison.Ordinal))
                .OrderByDescending(notebook => notebook.UpdatedUtc)
                .ThenBy(notebook => notebook.Name)
                .ToList();

            var folderMatches = MatchesSearch(folder.Name, searchText);
            var visibleNotebooks = hasSearch && !folderMatches
                ? notebooksInFolder.Where(notebook => MatchesSearch(notebook.Name, searchText)).ToList()
                : notebooksInFolder;

            if (hasSearch && !folderMatches && visibleNotebooks.Count == 0)
            {
                continue;
            }

            _folderSections.Add(new FolderSectionViewModel(folder, visibleNotebooks));
        }

        NoSearchResultsTextBlock.Visibility = hasSearch && _rootNotebookResults.Count == 0 && _folderSections.Count == 0
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    private void OpenNotebook(NotebookDocument notebook)
    {
        SaveCurrentPageImmediately();

        _currentNotebook = notebook;
        _currentPage = null;
        RefreshPageSelectorItems();
        PageSelectorComboBox.SelectedItem = null;
        ExitLibraryRenameMode();
        UpdateNotebookHeader();
        CloseToolPanel();
        SetActiveView(isEditorView: true);

        if (notebook.Pages.Count > 0)
        {
            PageSelectorComboBox.SelectedIndex = 0;
        }

        SetSaveStatus("Listo para escribir");
    }

    private void LoadPage(NotebookDocument notebook, NotebookPage page)
    {
        _isLoadingPage = true;
        try
        {
            _currentPage = page;
            var strokes = _storageService.LoadPageStrokes(notebook, page);
            DrawingSurface.Strokes = strokes;
            AttachStrokeCollection(strokes);

            PageBackgroundControl.PageStyle = page.Style;
            SetSelectedPageStyleButtons(page.Style);
            UpdateNotebookHeader();
            SetSaveStatus($"Editando {page.Title}");
        }
        finally
        {
            _isLoadingPage = false;
        }
    }

    private void AttachStrokeCollection(StrokeCollection strokeCollection)
    {
        if (_attachedStrokeCollection is not null)
        {
            _attachedStrokeCollection.StrokesChanged -= AttachedStrokeCollection_StrokesChanged;
        }

        _attachedStrokeCollection = strokeCollection;
        _attachedStrokeCollection.StrokesChanged += AttachedStrokeCollection_StrokesChanged;
    }

    private void DrawingSurface_StrokeCollected(object sender, System.Windows.Controls.InkCanvasStrokeCollectedEventArgs e)
    {
        if (_selectedWritingTool != WritingToolKind.Pencil)
        {
            return;
        }

        var shiftDown = Keyboard.IsKeyDown(Key.LeftShift) || Keyboard.IsKeyDown(Key.RightShift);
        var ctrlDown = Keyboard.IsKeyDown(Key.LeftCtrl) || Keyboard.IsKeyDown(Key.RightCtrl);
        var stroke = e.Stroke;

        if (shiftDown)
        {
            var newStroke = CreateStraightLineStroke(stroke);
            ReplaceStroke(stroke, newStroke);
            SetSaveStatus("Linea perfecta creada");
            return;
        }

        if (ctrlDown)
        {
            if (TryCreatePerfectShapeStroke(stroke, out var shapeStroke))
            {
                ReplaceStroke(stroke, shapeStroke);
                SetSaveStatus("Figura geometrica perfecta creada");
            }
        }
    }

    private void ReplaceStroke(Stroke oldStroke, Stroke newStroke)
    {
        DrawingSurface.Strokes.Remove(oldStroke);
        DrawingSurface.Strokes.Add(newStroke);
        AttachStrokeCollection(DrawingSurface.Strokes);
        ScheduleAutosave("Figura ajustada");
    }

    private Stroke CreateStraightLineStroke(Stroke stroke)
    {
        var points = stroke.StylusPoints;
        if (points.Count < 2)
        {
            return stroke;
        }

        var start = points.First();
        var end = points.Last();
        var linePoints = new StylusPointCollection
        {
            new StylusPoint(start.X, start.Y),
            new StylusPoint(end.X, end.Y)
        };

        var attributes = stroke.DrawingAttributes.Clone();
        var lineStroke = new Stroke(linePoints, attributes)
        {
            DrawingAttributes = attributes
        };

        return lineStroke;
    }

    private bool TryCreatePerfectShapeStroke(Stroke stroke, out Stroke perfectStroke)
    {
        perfectStroke = stroke;
        var points = stroke.StylusPoints.Select(p => new Point(p.X, p.Y)).ToList();
        if (points.Count < 6)
        {
            return false;
        }

        var start = points.First();
        var end = points.Last();
        var closed = Distance(start, end) <= 30;
        if (!closed)
        {
            return false;
        }

        var bounds = GetBounds(points);
        var width = bounds.Width;
        var height = bounds.Height;

        var attributes = stroke.DrawingAttributes.Clone();

        if (IsCircle(points, out var center, out var radius))
        {
            var circlePoints = new StylusPointCollection();
            var segments = 48;
            for (int i = 0; i <= segments; i++)
            {
                var angle = 2 * Math.PI * i / segments;
                circlePoints.Add(new StylusPoint(center.X + radius * Math.Cos(angle), center.Y + radius * Math.Sin(angle)));
            }

            perfectStroke = new Stroke(circlePoints, attributes);
            return true;
        }

        if (Math.Abs(width - height) <= Math.Max(width, height) * 0.17)
        {
            var rectPoints = new StylusPointCollection
            {
                new StylusPoint(bounds.Left, bounds.Top),
                new StylusPoint(bounds.Right, bounds.Top),
                new StylusPoint(bounds.Right, bounds.Bottom),
                new StylusPoint(bounds.Left, bounds.Bottom),
                new StylusPoint(bounds.Left, bounds.Top)
            };

            perfectStroke = new Stroke(rectPoints, attributes);
            return true;
        }

        if (TryMakeTriangle(points, out var triPoints))
        {
            var trianglePoints = new StylusPointCollection
            {
                new StylusPoint(triPoints[0].X, triPoints[0].Y),
                new StylusPoint(triPoints[1].X, triPoints[1].Y),
                new StylusPoint(triPoints[2].X, triPoints[2].Y),
                new StylusPoint(triPoints[0].X, triPoints[0].Y)
            };

            perfectStroke = new Stroke(trianglePoints, attributes);
            return true;
        }

        return false;
    }

    private bool IsCircle(IReadOnlyList<Point> points, out Point center, out double radius)
    {
        var centerLocal = new Point(points.Average(p => p.X), points.Average(p => p.Y));
        var dists = points.Select(p => Distance(p, centerLocal)).ToList();

        center = centerLocal;
        radius = dists.Average();
        var dev = dists.Max() - dists.Min();
        return dev <= radius * 0.2;
    }

    private bool TryMakeTriangle(IReadOnlyList<Point> points, out Point[] cornerPoints)
    {
        cornerPoints = Array.Empty<Point>();

        var left = points.OrderBy(p => p.X).First();
        var right = points.OrderBy(p => p.X).Last();
        var top = points.OrderBy(p => p.Y).First();

        cornerPoints = new[] { left, right, top };
        return true;
    }

    private static double Distance(Point a, Point b)
    {
        var dx = a.X - b.X;
        var dy = a.Y - b.Y;
        return Math.Sqrt(dx * dx + dy * dy);
    }

    private static Rect GetBounds(IReadOnlyList<Point> points)
    {
        if (points == null || points.Count == 0)
        {
            return Rect.Empty;
        }

        var minX = points.Min(p => p.X);
        var maxX = points.Max(p => p.X);
        var minY = points.Min(p => p.Y);
        var maxY = points.Max(p => p.Y);

        return new Rect(minX, minY, maxX - minX, maxY - minY);
    }

    private void AttachedStrokeCollection_StrokesChanged(object? sender, StrokeCollectionChangedEventArgs e)
    {
        if (_isLoadingPage)
        {
            return;
        }

        ScheduleAutosave("Guardado automatico pendiente");
    }

    private void ScheduleAutosave(string status)
    {
        if (_currentNotebook is null || _currentPage is null)
        {
            return;
        }

        _hasPendingChanges = true;
        SetSaveStatus(status);
        _autosaveTimer.Stop();
        _autosaveTimer.Start();
    }

    private void SaveCurrentPageImmediately()
    {
        if (!_hasPendingChanges || _currentNotebook is null || _currentPage is null)
        {
            return;
        }

        _autosaveTimer.Stop();
        _storageService.SavePage(_currentNotebook, _currentPage, DrawingSurface.Strokes);
        _hasPendingChanges = false;
        UpdateNotebookHeader();
        UpdateNotebookCount();
        RefreshLibraryBrowser();
        SetSaveStatus($"Guardado {DateTime.Now:HH:mm:ss}");
    }

    private void SaveLibraryItemName()
    {
        var newName = LibraryRenameTextBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(newName))
        {
            LibraryRenameTextBox.Focus();
            LibraryRenameTextBox.SelectAll();
            return;
        }

        if (_libraryNotebookBeingRenamed is not null)
        {
            _libraryNotebookBeingRenamed.Name = newName;
            _storageService.SaveMetadata(_libraryNotebookBeingRenamed);

            if (_currentNotebook?.Id == _libraryNotebookBeingRenamed.Id)
            {
                UpdateNotebookHeader();
            }
        }
        else if (_libraryFolderBeingRenamed is not null)
        {
            _libraryFolderBeingRenamed.Name = newName;
            _libraryFolderBeingRenamed.UpdatedUtc = DateTime.UtcNow;
            _storageService.SaveFolders(_folders);
        }
        else
        {
            return;
        }

        RefreshLibraryBrowser();
        ExitLibraryRenameMode();
        SetSaveStatus("Nombre actualizado");
    }

    private void ExitLibraryRenameMode()
    {
        _libraryNotebookBeingRenamed = null;
        _libraryFolderBeingRenamed = null;
        LibraryRenamePanel.Visibility = Visibility.Collapsed;
        LibraryRenameTextBox.Text = string.Empty;
        LibraryRenameLabelTextBlock.Text = "Renombrar elemento";
    }

    private void MoveNotebookToFolder(NotebookDocument notebook, string? folderId)
    {
        if (string.Equals(notebook.FolderId, folderId, StringComparison.Ordinal))
        {
            return;
        }

        notebook.FolderId = folderId;
        notebook.UpdatedUtc = DateTime.UtcNow;
        _storageService.SaveMetadata(notebook);
        RefreshLibraryBrowser();
        SetSaveStatus(folderId is null ? "Libreta movida fuera de la carpeta" : "Libreta movida a la carpeta");
    }

    private void UpdateNotebookDragEffect(DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(NotebookDragFormat) ? DragDropEffects.Move : DragDropEffects.None;
    }

    private bool TryGetDraggedNotebook(DragEventArgs e, [NotNullWhen(true)] out NotebookDocument? notebook)
    {
        if (e.Data.GetData(NotebookDragFormat) is not NotebookDocument draggedNotebook)
        {
            notebook = null;
            e.Effects = DragDropEffects.None;
            return false;
        }

        notebook = draggedNotebook;
        e.Effects = DragDropEffects.Move;
        return true;
    }

    private static bool MatchesSearch(string value, string searchText)
    {
        if (string.IsNullOrWhiteSpace(searchText))
        {
            return true;
        }

        return value.Contains(searchText, StringComparison.OrdinalIgnoreCase);
    }

    private static void ResetCollection<T>(ObservableCollection<T> collection, IEnumerable<T> items)
    {
        collection.Clear();
        foreach (var item in items)
        {
            collection.Add(item);
        }
    }

    private bool IsClickInsideActionControl(DependencyObject? dependencyObject)
    {
        while (dependencyObject is not null)
        {
            if (dependencyObject is ButtonBase)
            {
                return true;
            }

            dependencyObject = VisualTreeHelper.GetParent(dependencyObject);
        }

        return false;
    }

    private void ApplyCurrentDrawingSettings()
    {
        if (DrawingSurface is null ||
            ThicknessSlider is null ||
            ThicknessValueTextBlock is null ||
            StrokePreviewLine is null ||
            EraserSizePreviewBorder is null)
        {
            return;
        }

        var thickness = ThicknessSlider.Value <= 0 ? 4 : ThicknessSlider.Value;
        ThicknessValueTextBlock.Text = $"{Math.Round(thickness):0} px";

        var baseColor = _inkColors[_selectedColorKey];
        var appliedColor = baseColor;
        var appliedWidth = thickness;
        var appliedHeight = thickness;
        var fitToCurve = true;
        var ignorePressure = false;
        var stylusTip = StylusTip.Ellipse;

        switch (_selectedWritingTool)
        {
            case WritingToolKind.Pencil:
                appliedColor = Color.FromArgb(210, baseColor.R, baseColor.G, baseColor.B);
                appliedWidth = Math.Max(2, thickness * 0.9);
                appliedHeight = appliedWidth;
                fitToCurve = false;
                break;
            case WritingToolKind.Fountain:
                appliedColor = baseColor;
                break;
            case WritingToolKind.Marker:
                appliedColor = Color.FromArgb(170, baseColor.R, baseColor.G, baseColor.B);
                appliedWidth = Math.Max(5, thickness * 1.35);
                appliedHeight = Math.Max(4, thickness * 0.95);
                ignorePressure = true;
                stylusTip = StylusTip.Rectangle;
                break;
        }

        DrawingSurface.DefaultDrawingAttributes.Color = appliedColor;
        DrawingSurface.DefaultDrawingAttributes.Width = appliedWidth;
        DrawingSurface.DefaultDrawingAttributes.Height = appliedHeight;
        DrawingSurface.DefaultDrawingAttributes.FitToCurve = fitToCurve;
        DrawingSurface.DefaultDrawingAttributes.IgnorePressure = ignorePressure;
        DrawingSurface.DefaultDrawingAttributes.StylusTip = stylusTip;
        DrawingSurface.EraserShape = new RectangleStylusShape(thickness * 1.8, thickness * 1.8);

        StrokePreviewLine.Fill = new SolidColorBrush(appliedColor);
        StrokePreviewLine.Height = Math.Clamp(appliedHeight, 2, 18);
        StrokePreviewLine.Width = _selectedWritingTool == WritingToolKind.Marker ? 42 : 34;
        StrokePreviewLine.Visibility = _selectedWritingTool == WritingToolKind.Eraser ? Visibility.Collapsed : Visibility.Visible;

        var eraserPreviewSize = Math.Clamp(thickness * 1.8, 10, 28);
        EraserSizePreviewBorder.Width = eraserPreviewSize;
        EraserSizePreviewBorder.Height = eraserPreviewSize;
        EraserSizePreviewBorder.Visibility = _selectedWritingTool == WritingToolKind.Eraser ? Visibility.Visible : Visibility.Collapsed;
    }

    private void SetToolMode(WritingToolKind toolKind)
    {
        _selectedWritingTool = toolKind;
        PencilToolButton.IsChecked = toolKind == WritingToolKind.Pencil;
        FountainToolButton.IsChecked = toolKind == WritingToolKind.Fountain;
        MarkerToolButton.IsChecked = toolKind == WritingToolKind.Marker;
        TextToolButton.IsChecked = toolKind == WritingToolKind.Text;
        EraserToolButton.IsChecked = toolKind == WritingToolKind.Eraser;

        if (toolKind == WritingToolKind.Eraser)
        {
            DrawingSurface.EditingMode = InkCanvasEditingMode.EraseByPoint;
            DrawingSurface.Cursor = System.Windows.Input.Cursors.Arrow;
        }
        else if (toolKind == WritingToolKind.Text)
        {
            DrawingSurface.EditingMode = InkCanvasEditingMode.None;
            DrawingSurface.Cursor = System.Windows.Input.Cursors.IBeam;
        }
        else
        {
            DrawingSurface.EditingMode = InkCanvasEditingMode.Ink;
            DrawingSurface.Cursor = System.Windows.Input.Cursors.Pen;
        }

        ApplyCurrentDrawingSettings();
    }

    private void DrawingSurface_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (_selectedWritingTool != WritingToolKind.Text)
        {
            return;
        }

        var point = e.GetPosition(DrawingSurface);
        StartTextEntry(point);
        e.Handled = true;
    }

    private void StartTextEntry(Point location)
    {
        var textBox = new System.Windows.Controls.TextBox
        {
            Width = 280,
            Background = Brushes.Transparent,
            BorderBrush = Brushes.DarkGray,
            BorderThickness = new Thickness(1),
            Foreground = new SolidColorBrush(_inkColors[_selectedColorKey]),
            FontSize = 18,
            AcceptsReturn = true,
            TextWrapping = System.Windows.TextWrapping.Wrap,
            Padding = new Thickness(4),
            MinHeight = 28,
            MinWidth = 80
        };

        InkCanvas.SetLeft(textBox, location.X);
        InkCanvas.SetTop(textBox, location.Y);
        DrawingSurface.Children.Add(textBox);

        textBox.LostFocus += (_, _) => CommitTextEntry(textBox);
        textBox.KeyDown += (o, args) =>
        {
            if (args.Key == System.Windows.Input.Key.Enter && (System.Windows.Input.Keyboard.Modifiers & System.Windows.Input.ModifierKeys.Shift) == 0)
            {
                args.Handled = true;
                CommitTextEntry(textBox);
            }

            if (args.Key == System.Windows.Input.Key.Escape)
            {
                args.Handled = true;
                CancelTextEntry(textBox);
            }
        };

        textBox.Focus();
        textBox.SelectAll();
    }

    private void CommitTextEntry(System.Windows.Controls.TextBox textBox)
    {
        if (!DrawingSurface.Children.Contains(textBox))
        {
            return;
        }

        var text = textBox.Text.Trim();
        var left = InkCanvas.GetLeft(textBox);
        var top = InkCanvas.GetTop(textBox);

        DrawingSurface.Children.Remove(textBox);

        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        var textBlock = new System.Windows.Controls.TextBlock
        {
            Text = text,
            Foreground = new SolidColorBrush(_inkColors[_selectedColorKey]),
            FontSize = 18,
            TextWrapping = System.Windows.TextWrapping.Wrap,
            MaxWidth = 560
        };

        InkCanvas.SetLeft(textBlock, left);
        InkCanvas.SetTop(textBlock, top);
        DrawingSurface.Children.Add(textBlock);

        ScheduleAutosave("Texto agregado");
    }

    private void CancelTextEntry(System.Windows.Controls.TextBox textBox)
    {
        if (DrawingSurface.Children.Contains(textBox))
        {
            DrawingSurface.Children.Remove(textBox);
        }
    }

    private void SetSelectedPageStyleButtons(PageStyle pageStyle)
    {
        PlainStyleButton.IsChecked = pageStyle == PageStyle.Plain;
        RuledStyleButton.IsChecked = pageStyle == PageStyle.Ruled;
        GridStyleButton.IsChecked = pageStyle == PageStyle.Grid;
        DotsStyleButton.IsChecked = pageStyle == PageStyle.Dots;
    }

    private void UpdateColorSwatches()
    {
        foreach (var button in GetColorButtons())
        {
            var isSelected = string.Equals(button.Tag as string, _selectedColorKey, StringComparison.OrdinalIgnoreCase);
            button.BorderBrush = isSelected ? SelectedSwatchBorderBrush : DefaultSwatchBorderBrush;
            button.BorderThickness = isSelected ? new Thickness(3) : new Thickness(2);
        }
    }

    private void UpdateCustomColorButton()
    {
        if (CustomColorButton is null)
        {
            return;
        }

        CustomColorButton.Background = new SolidColorBrush(_inkColors["Custom"]);
    }

    private IEnumerable<Button> GetColorButtons()
    {
        yield return BlackColorButton;
        yield return BlueColorButton;
        yield return RedColorButton;
        yield return GreenColorButton;
        yield return PurpleColorButton;
        yield return SkyColorButton;
        yield return GrayColorButton;
        yield return CustomColorButton;
    }

    private void RefreshPageSelectorItems()
    {
        PageSelectorComboBox.ItemsSource = _currentNotebook?.Pages;
        PageSelectorComboBox.Items.Refresh();
    }

    private void UpdateNotebookHeader()
    {
        if (_currentNotebook is null)
        {
            NotebookTitleTextBlock.Text = "Libreta";
            NotebookSubtitleTextBlock.Text = "Selecciona una libreta";
            return;
        }

        NotebookTitleTextBlock.Text = _currentNotebook.Name;

        if (_currentPage is null)
        {
            NotebookSubtitleTextBlock.Text = $"{_currentNotebook.Pages.Count} pagina(s)";
            return;
        }

        var currentPageIndex = _currentNotebook.Pages.IndexOf(_currentPage) + 1;
        NotebookSubtitleTextBlock.Text = $"Pagina {currentPageIndex} de {_currentNotebook.Pages.Count}";
    }

    private void UpdateNotebookCount()
    {
        NotebookCountTextBlock.Text = $"{_notebooks.Count} libreta(s) | {_folders.Count} carpeta(s)";
    }

    private void SetActiveView(bool isEditorView)
    {
        LibraryView.Visibility = isEditorView ? Visibility.Collapsed : Visibility.Visible;
        EditorView.Visibility = isEditorView ? Visibility.Visible : Visibility.Collapsed;
    }

    private void CloseToolPanel()
    {
        ToolPanelBorder.Visibility = Visibility.Collapsed;
    }

    private void SetSaveStatus(string text)
    {
        if (SaveStatusTextBlock is not null)
        {
            SaveStatusTextBlock.Text = text;
        }
    }

    private sealed class FolderSectionViewModel
    {
        public FolderSectionViewModel(NotebookFolder folder, IEnumerable<NotebookDocument> notebooks)
        {
            Folder = folder;
            Notebooks = new ObservableCollection<NotebookDocument>(notebooks);
        }

        public NotebookFolder Folder { get; }

        public ObservableCollection<NotebookDocument> Notebooks { get; }

        public string CountLabel => $"{Notebooks.Count} libreta(s)";

        public Visibility EmptyHintVisibility => Notebooks.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private enum WritingToolKind
    {
        Pencil,
        Fountain,
        Marker,
        Text,
        Eraser
    }
}
