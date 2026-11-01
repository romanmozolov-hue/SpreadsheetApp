using System.Text.Json;
using SpreadsheetApp.Models;

namespace SpreadsheetApp.ViewModels
{
    public class MainViewModel
    {
        private sealed class SheetDto
        {
            public int Rows { get; set; }
            public int Cols { get; set; }
            public Dictionary<string, string> Cells { get; set; } = new();
        }

        public Spreadsheet Sheet { get; private set; } = new Spreadsheet(6, 6);

        public bool IsDirty { get; private set; }

        public string CurrentName { get; private set; } = "table.json";

        public static string StorageDir => FileSystem.AppDataDirectory;

        public MainViewModel()
        {
            Sheet.Recalculate();
        }

        public void SetCellRaw(string id, string raw)
        {
            if (!Sheet.Cells.TryGetValue(id, out var cell) || cell.Raw == raw) return;
            cell.Raw = raw;
            Sheet.Recalculate();
            IsDirty = true;
        }

        public void AddRow() => ResizeTo(Sheet.RowCount + 1, Sheet.ColCount);
        public void RemoveRow() => ResizeTo(Sheet.RowCount - 1, Sheet.ColCount);
        public void AddColumn() => ResizeTo(Sheet.RowCount, Sheet.ColCount + 1);
        public void RemoveColumn() => ResizeTo(Sheet.RowCount, Sheet.ColCount - 1);

        private void ResizeTo(int rows, int cols)
        {
            Sheet.Resize(rows, cols);
            Sheet.Recalculate();
            IsDirty = true;
        }

        public string ToJson()
        {
            var dto = new SheetDto { Rows = Sheet.RowCount, Cols = Sheet.ColCount };
            foreach (var c in Sheet.Cells.Values)
                if (!c.IsEmpty) dto.Cells[c.Id] = c.Raw;
            return JsonSerializer.Serialize(dto, new JsonSerializerOptions { WriteIndented = true });
        }

        public void LoadJson(string json, string name)
        {
            var dto = JsonSerializer.Deserialize<SheetDto>(json)
                      ?? throw new InvalidDataException("Порожній файл");

            var sheet = new Spreadsheet(dto.Rows, dto.Cols);
            foreach (var kv in dto.Cells)
                if (sheet.Cells.TryGetValue(kv.Key, out var cell))
                    cell.Raw = kv.Value;
            sheet.Recalculate();
            Sheet = sheet;
            CurrentName = name;
            IsDirty = false;
        }

        public static string NormalizeName(string name)
        {
            string safe = string.Concat(name.Where(ch => !Path.GetInvalidFileNameChars().Contains(ch))).Trim();
            if (string.IsNullOrEmpty(safe)) safe = "table";
            if (!safe.EndsWith(".json", StringComparison.OrdinalIgnoreCase)) safe += ".json";
            return safe;
        }

        public string SaveLocal(string name)
        {
            string safe = NormalizeName(name);
            string path = Path.Combine(StorageDir, safe);
            File.WriteAllText(path, ToJson());
            CurrentName = safe;
            IsDirty = false;
            return path;
        }

        public void LoadLocal(string fileName)
        {
            LoadJson(File.ReadAllText(Path.Combine(StorageDir, fileName)), fileName);
        }

        public string[] ListLocal()
        {
            if (!Directory.Exists(StorageDir)) return Array.Empty<string>();
            return Directory.GetFiles(StorageDir, "*.json")
                            .Select(p => Path.GetFileName(p))
                            .ToArray();
        }

        public void MarkSaved(string name)
        {
            CurrentName = name;
            IsDirty = false;
        }
    }
}
