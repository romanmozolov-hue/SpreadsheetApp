using System.Numerics;
using SpreadsheetApp.Core;

namespace SpreadsheetApp.Models
{
    public class Cell
    {
        public string Id { get; set; } = string.Empty;

        public string Raw { get; set; } = string.Empty;

        public BigInteger Value { get; set; } = BigInteger.Zero;

        public string? Error { get; set; }

        public bool HasError => Error != null;
        public bool IsEmpty => string.IsNullOrWhiteSpace(Raw);

        public string Display => HasError ? "#ПОМИЛКА" : (IsEmpty ? string.Empty : Value.ToString());

        internal Node? Ast { get; set; }
        internal int State { get; set; }
    }
}
