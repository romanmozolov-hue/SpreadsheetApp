using System.Numerics;
using SpreadsheetApp.Core;

namespace SpreadsheetApp.Tests;

public class ExpressionEvaluatorTests
{
    private static BigInteger Eval(string expr, Dictionary<string, BigInteger>? refs = null)
    {
        var ast = ExpressionParser.Parse(expr);
        return ExpressionEvaluator.Evaluate(ast, r =>
        {
            if (refs != null && refs.TryGetValue(r.Id, out var val))
                return val;
            throw new ExpressionException($"Unknown cell {r.Id}", r.Pos);
        });
    }

    [Theory]
    [InlineData("42", "42")]
    [InlineData("2 + 3 * 4", "14")]
    [InlineData("(2 + 3) * 4", "20")]
    [InlineData("17 div 5", "3")]
    [InlineData("17 / 5", "3")]
    [InlineData("17 mod 5", "2")]
    [InlineData("-5 + +3", "-2")]
    [InlineData("2 ^ 3 ^ 2", "512")]
    [InlineData("100000000000000000000 + 23", "100000000000000000023")]
    public void Evaluate_ValidExpressions_ReturnsExpected(string expr, string expected)
    {
        Assert.Equal(BigInteger.Parse(expected), Eval(expr));
    }

    [Fact]
    public void Evaluate_CellReferences_ResolvesCaseInsensitive()
    {
        var refs = new Dictionary<string, BigInteger> { ["A1"] = 10, ["AA10"] = 25 };
        Assert.Equal(new BigInteger(45), Eval("a1 * 2 + aa10", refs));
    }

    [Theory]
    [InlineData("10 / 0")]
    [InlineData("10 div 0")]
    [InlineData("10 mod 0")]
    [InlineData("2 ^ -3")]
    public void Evaluate_MathErrors_ThrowsExpressionException(string expr)
    {
        Assert.Throws<ExpressionException>(() => Eval(expr));
    }

    [Theory]
    [InlineData("2 + * 3")]
    [InlineData("(2 + 3")]
    [InlineData("2 + 3)")]
    [InlineData("12abc")]
    [InlineData("unknown(1)")]
    [InlineData("2 @ 3")]
    [InlineData("")]
    public void Parse_SyntaxErrors_ThrowsExpressionException(string expr)
    {
        Assert.Throws<ExpressionException>(() => ExpressionParser.Parse(expr));
    }
}