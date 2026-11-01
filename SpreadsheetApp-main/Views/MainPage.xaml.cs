using SpreadsheetApp.Models;
using SpreadsheetApp.Services;
using SpreadsheetApp.ViewModels;
using SpreadsheetApp.Views;

namespace SpreadsheetApp.Views
{
    public partial class MainPage : ContentPage
    {
        private const int CellWidth = 110;
        private const int CellHeight = 32;

        private readonly MainViewModel _vm = new();
        private readonly GoogleDriveService _drive = new();
        private readonly Dictionary<string, (Border Border, Label Label)> _cells = new();
        private string _selectedId = "A1";
        private bool _updating;

        public MainPage()
        {
            InitializeComponent();
            CloseGuard.Confirm = ConfirmCloseAsync;
            Rebuild();
        }

        private void Rebuild()
        {
            var sheet = _vm.Sheet;
            TableGrid.Children.Clear();
            TableGrid.RowDefinitions.Clear();
            TableGrid.ColumnDefinitions.Clear();
            _cells.Clear();

            TableGrid.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(40)));
            for (int c = 0; c < sheet.ColCount; c++)
                TableGrid.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(CellWidth)));
            for (int r = 0; r <= sheet.RowCount; r++)
                TableGrid.RowDefinitions.Add(new RowDefinition(new GridLength(CellHeight)));

            for (int c = 0; c < sheet.ColCount; c++)
                TableGrid.Add(HeaderLabel(Spreadsheet.GetColumnName(c)), c + 1, 0);

            for (int r = 1; r <= sheet.RowCount; r++)
            {
                TableGrid.Add(HeaderLabel(r.ToString()), 0, r);
                for (int c = 0; c < sheet.ColCount; c++)
                {
                    string id = Spreadsheet.MakeId(c, r);
                    var label = new Label
                    {
                        VerticalTextAlignment = TextAlignment.Center,
                        HorizontalTextAlignment = TextAlignment.End,
                        Padding = new Thickness(6, 0),
                        LineBreakMode = LineBreakMode.TailTruncation,
                        TextColor = Colors.Black
                    };
                    var border = new Border
                    {
                        Content = label,
                        StrokeThickness = 1,
                        Stroke = Colors.LightGray,
                        BackgroundColor = Colors.White,
                        Padding = 0
                    };
                    var tap = new TapGestureRecognizer();
                    tap.Tapped += (_, _) => SelectCell(id);
                    border.GestureRecognizers.Add(tap);

                    _cells[id] = (border, label);
                    TableGrid.Add(border, c + 1, r);
                }
            }

            if (!_cells.ContainsKey(_selectedId)) _selectedId = "A1";
            RefreshCells();
            LoadSelectionIntoFormulaBar();
            UpdateTitle();
            StatusLabel.Text = $"Таблиця {sheet.RowCount}×{sheet.ColCount}";
        }

        private static Label HeaderLabel(string text) => new()
        {
            Text = text,
            FontAttributes = FontAttributes.Bold,
            HorizontalTextAlignment = TextAlignment.Center,
            VerticalTextAlignment = TextAlignment.Center
        };

        private void RefreshCells()
        {
            foreach (var (id, parts) in _cells)
            {
                var cell = _vm.Sheet.Cells[id];
                parts.Label.Text = cell.Display;
                parts.Label.TextColor = cell.HasError ? Colors.Firebrick : Colors.Black;
                bool selected = id == _selectedId;
                parts.Border.BackgroundColor = cell.HasError ? Colors.MistyRose : Colors.White;
                parts.Border.Stroke = selected ? Colors.DodgerBlue : Colors.LightGray;
                parts.Border.StrokeThickness = selected ? 2 : 1;
            }
        }

        private void UpdateTitle()
        {
            Title = $"Електронні таблиці - {_vm.CurrentName}{(_vm.IsDirty ? " *" : "")}";
        }

        private void SelectCell(string id)
        {
            _selectedId = id;
            LoadSelectionIntoFormulaBar();
            RefreshCells();
            ShowCellStatus();
            FormulaEntry.Focus();
        }

        private void LoadSelectionIntoFormulaBar()
        {
            _updating = true;
            try
            {
                CellNameLabel.Text = _selectedId;
                FormulaEntry.Text = _vm.Sheet.Cells[_selectedId].Raw;
            }
            finally
            {
                _updating = false;
            }
        }

        private void ShowCellStatus()
        {
            var cell = _vm.Sheet.Cells[_selectedId];
            if (cell.HasError)
                StatusLabel.Text = $"{_selectedId}: {cell.Error}";
            else if (cell.IsEmpty)
                StatusLabel.Text = $"{_selectedId}: порожня клітинка";
            else
                StatusLabel.Text = $"{_selectedId} = {cell.Value}";
        }

        private void OnFormulaTextChanged(object? sender, TextChangedEventArgs e)
        {
            if (_updating) return;
            _vm.SetCellRaw(_selectedId, e.NewTextValue ?? string.Empty);  // автоматичний перерахунок
            RefreshCells();
            ShowCellStatus();
            UpdateTitle();
        }

        private void OnFormulaCompleted(object? sender, EventArgs e)
        {
            if (Spreadsheet.TryParseId(_selectedId, out int row, out int col) && row < _vm.Sheet.RowCount)
                SelectCell(Spreadsheet.MakeId(col, row + 1));
        }

        private void OnAddRowClicked(object? sender, EventArgs e) { _vm.AddRow(); Rebuild(); }
        private void OnRemoveRowClicked(object? sender, EventArgs e) { _vm.RemoveRow(); Rebuild(); }
        private void OnAddColumnClicked(object? sender, EventArgs e) { _vm.AddColumn(); Rebuild(); }
        private void OnRemoveColumnClicked(object? sender, EventArgs e) { _vm.RemoveColumn(); Rebuild(); }

        private async Task<bool> SaveLocalAsync()
        {
            string? name = await DisplayPromptAsync("Збереження", "Назва файлу:", "Зберегти", "Скасувати", initialValue: _vm.CurrentName);
            if (name == null) return false;
            try
            {
                string path = _vm.SaveLocal(name);
                StatusLabel.Text = $"Збережено: {path}";
                UpdateTitle();
                return true;
            }
            catch (Exception ex)
            {
                await DisplayAlert("Помилка", ex.Message, "OK");
                return false;
            }
        }

        private async void OnSaveLocalClicked(object? sender, EventArgs e) => await SaveLocalAsync();

        private async void OnOpenLocalClicked(object? sender, EventArgs e)
        {
            if (!await ConfirmDiscardAsync()) return;

            var files = _vm.ListLocal();
            if (files.Length == 0)
            {
                await DisplayAlert("Відкрити", "Збережених таблиць ще немає.", "OK");
                return;
            }

            string choice = await DisplayActionSheet("Оберіть файл", "Скасувати", null, files);
            if (string.IsNullOrEmpty(choice) || choice == "Скасувати") return;

            try
            {
                _vm.LoadLocal(choice);
                Rebuild();
                StatusLabel.Text = $"Відкрито: {choice}";
            }
            catch (Exception ex)
            {
                await DisplayAlert("Помилка", "Не вдалося відкрити файл: " + ex.Message, "OK");
            }
        }

        private async Task<bool> SaveDriveAsync()
        {
            string? name = await DisplayPromptAsync("Google Drive", "Назва файлу на Drive:", "Зберегти", "Скасувати", initialValue: _vm.CurrentName);
            if (name == null) return false;
            try
            {
                string safe = MainViewModel.NormalizeName(name);
                StatusLabel.Text = "Збереження на Google Drive…";
                await _drive.UploadAsync(safe, _vm.ToJson());
                _vm.MarkSaved(safe);
                StatusLabel.Text = $"Збережено на Google Drive: {safe}";
                UpdateTitle();
                return true;
            }
            catch (Exception ex)
            {
                StatusLabel.Text = "Помилка Google Drive";
                await DisplayAlert("Google Drive", ex.Message, "OK");
                return false;
            }
        }

        private async void OnSaveDriveClicked(object? sender, EventArgs e) => await SaveDriveAsync();

        private async void OnOpenDriveClicked(object? sender, EventArgs e)
        {
            if (!await ConfirmDiscardAsync()) return;
            try
            {
                StatusLabel.Text = "Отримання списку файлів Google Drive…";
                var files = await _drive.ListAsync();
                if (files.Count == 0)
                {
                    StatusLabel.Text = "На Google Drive таблиць не знайдено.";
                    await DisplayAlert("Google Drive", "Збережених таблиць не знайдено.", "OK");
                    return;
                }

                string choice = await DisplayActionSheet("Оберіть файл на Google Drive", "Скасувати", null,
                                                         files.Select(f => f.Name).ToArray());
                if (string.IsNullOrEmpty(choice) || choice == "Скасувати") { StatusLabel.Text = "Скасовано"; return; }

                var picked = files.First(f => f.Name == choice);
                string json = await _drive.DownloadAsync(picked.Id);
                _vm.LoadJson(json, picked.Name);
                Rebuild();
                StatusLabel.Text = $"Відкрито з Google Drive: {picked.Name}";
            }
            catch (Exception ex)
            {
                StatusLabel.Text = "Помилка Google Drive";
                await DisplayAlert("Google Drive", ex.Message, "OK");
            }
        }

        private const string BtnLocal = "Зберегти у файл";
        private const string BtnDrive = "Зберегти на Google Drive";
        private const string BtnDiscard = "Не зберігати";
        private const string BtnCancel = "Скасувати";

        private async Task<bool> ConfirmDiscardAsync()
        {
            if (!_vm.IsDirty) return true;

            string choice = await DisplayActionSheet(
                $"Є незбережені зміни у «{_vm.CurrentName}». Зберегти?", BtnCancel, BtnDiscard, BtnLocal, BtnDrive);

            return choice switch
            {
                BtnLocal => await SaveLocalAsync(),
                BtnDrive => await SaveDriveAsync(),
                BtnDiscard => true,
                _ => false
            };
        }

        private Task<bool> ConfirmCloseAsync() => ConfirmDiscardAsync();

        private async void OnHelpClicked(object? sender, EventArgs e)
        {
            await Navigation.PushAsync(new HelpPage());
        }
    }
}
