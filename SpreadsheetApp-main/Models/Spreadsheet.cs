using System.Numerics;
using SpreadsheetApp.Core;

namespace SpreadsheetApp.Models
{
    public class Spreadsheet
    {
        public const int MaxRows = 100;
        public const int MaxCols = 26;

        public int RowCount { get; private set; }
        public int ColCount { get; private set; }

        public Dictionary<string, Cell> Cells { get; } = new();

        public Spreadsheet(int rows, int cols)
        {
            Resize(rows, cols);
        }

        public void Resize(int rows, int cols)
        {
            RowCount = Math.Clamp(rows, 1, MaxRows);
            ColCount = Math.Clamp(cols, 1, MaxCols);

            foreach (var key in Cells.Keys.ToList())
            {
                if (!TryParseId(key, out int r, out int c) || r > RowCount || c >= ColCount)
                    Cells.Remove(key);
            }

            for (int r = 1; r <= RowCount; r++)
                for (int c = 0; c < ColCount; c++)
                {
                    string id = MakeId(c, r);
                    if (!Cells.ContainsKey(id))
                        Cells[id] = new Cell { Id = id };
                }
        }

        public static string GetColumnName(int index)
        {
            string name = string.Empty;
            while (index >= 0)
            {
                name = (char)('A' + (index % 26)) + name;
                index = (index / 26) - 1;
            }
            return name;
        }

        public static string MakeId(int col, int row) => $"{GetColumnName(col)}{row}";

        public static bool TryParseId(string id, out int row, out int col)
        {
            row = 0; col = -1;
            int i = 0;
            while (i < id.Length && char.IsAsciiLetter(id[i]))
            {
                col = (col + 1) * 26 + (char.ToUpperInvariant(id[i]) - 'A');
                i++;
            }
            if (i == 0 || i == id.Length) return false;
            return int.TryParse(id.AsSpan(i), out row) && row >= 1;
        }

        public void Recalculate()
        {
            foreach (var cell in Cells.Values)
            {
                cell.State = 0;
                cell.Error = null;
                cell.Value = BigInteger.Zero;
                cell.Ast = null;

                if (cell.IsEmpty) continue;

                try
                {
                    cell.Ast = ExpressionParser.Parse(PrepareText(cell.Raw));
                }
                catch (ExpressionException ex)
                {
                    cell.Error = "Синтаксична помилка: " + ex.FullMessage;
                }
            }

            foreach (var cell in Cells.Values)
                Compute(cell);
        }

        private static string PrepareText(string raw)
        {
            int idx = 0;
            while (idx < raw.Length && char.IsWhiteSpace(raw[idx])) idx++;
            if (idx < raw.Length && raw[idx] == '=')
                return raw.Remove(idx, 1).Insert(idx, " ");
            return raw;
        }

        private void Compute(Cell cell)
        {
            if (cell.State != 0) return;
            cell.State = 1;
            try
            {
                if (cell.Ast != null)
                    cell.Value = ExpressionEvaluator.Evaluate(cell.Ast, ResolveRef);
            }
            catch (ExpressionException ex)
            {
                cell.Error = "Помилка обчислення: " + ex.FullMessage;
                cell.Value = BigInteger.Zero;
            }
            finally
            {
                cell.State = 2;
            }
        }

        private BigInteger ResolveRef(RefNode r)
        {
            if (!Cells.TryGetValue(r.Id, out var target))
                throw new ExpressionException($"Посилання на неіснуючу клітинку {r.Id}", r.Pos);

            if (target.State == 1)
                throw new ExpressionException($"Циклічне посилання на {r.Id}", r.Pos);

            Compute(target);

            if (target.HasError)
                throw new ExpressionException($"Клітинка {r.Id} містить помилку", r.Pos);

            return target.Value;
        }
    }
}
