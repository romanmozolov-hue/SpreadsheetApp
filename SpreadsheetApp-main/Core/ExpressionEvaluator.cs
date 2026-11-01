using System.Numerics;
using System.Text;

namespace SpreadsheetApp.Core
{
    /// <summary>Помилка розбору/обчислення з позицією у вхідному рядку (-1, якщо позиція невідома).</summary>
    public sealed class ExpressionException : Exception
    {
        public int Position { get; }

        public ExpressionException(string message, int position = -1) : base(message)
        {
            Position = position;
        }

        public string FullMessage => Position >= 0 ? $"{Message} (позиція {Position + 1})" : Message;
    }

    // ---------- Синтаксичне дерево ----------
    public abstract record Node;
    public sealed record NumberNode(BigInteger Value) : Node;
    public sealed record RefNode(string Id, int Pos) : Node;
    public sealed record UnaryNode(char Op, Node Operand) : Node;
    public sealed record BinaryNode(string Op, Node Left, Node Right, int Pos) : Node;

    internal enum TokenKind { Number, Ref, Plus, Minus, Mul, Slash, Div, Mod, Pow, LParen, RParen, End }

    internal readonly record struct Token(TokenKind Kind, string Text, int Pos);

    /// <summary>
    /// Етап 1: синтаксичний аналіз (лексер + рекурсивний спуск).
    /// Граматика (БНФ):
    ///   expr   ::= term { ("+" | "-") term }
    ///   term   ::= unary { ("*" | "/" | "div" | "mod") unary }
    ///   unary  ::= ("+" | "-") unary | power
    ///   power  ::= primary [ "^" unary ]
    ///   primary::= number | cellRef | "(" expr ")"
    ///   cellRef::= letter {letter} digit {digit}
    /// </summary>
    public static class ExpressionParser
    {
        public static Node Parse(string text)
        {
            var parser = new Parser(Tokenize(text));
            return parser.ParseAll();
        }

        private static List<Token> Tokenize(string s)
        {
            var tokens = new List<Token>();
            int i = 0;
            while (i < s.Length)
            {
                char ch = s[i];
                if (char.IsWhiteSpace(ch)) { i++; continue; }

                if (char.IsAsciiDigit(ch))
                {
                    int start = i;
                    while (i < s.Length && char.IsAsciiDigit(s[i])) i++;
                    if (i < s.Length && char.IsLetter(s[i]))
                        throw new ExpressionException($"Некоректне число «{s.Substring(start, i - start + 1)}»", start);
                    tokens.Add(new Token(TokenKind.Number, s.Substring(start, i - start), start));
                    continue;
                }

                if (char.IsAsciiLetter(ch))
                {
                    int start = i;
                    while (i < s.Length && char.IsAsciiLetter(s[i])) i++;
                    int digitsStart = i;
                    while (i < s.Length && char.IsAsciiDigit(s[i])) i++;
                    if (i < s.Length && (char.IsLetter(s[i]) || s[i] == '_'))
                        throw new ExpressionException($"Некоректне ім'я «{s.Substring(start, i - start + 1)}»", start);

                    string word = s.Substring(start, i - start);
                    if (i == digitsStart) // лише літери
                    {
                        string lower = word.ToLowerInvariant();
                        if (lower == "div") tokens.Add(new Token(TokenKind.Div, word, start));
                        else if (lower == "mod") tokens.Add(new Token(TokenKind.Mod, word, start));
                        else throw new ExpressionException($"Невідомий ідентифікатор «{word}»", start);
                    }
                    else
                    {
                        tokens.Add(new Token(TokenKind.Ref, word.ToUpperInvariant(), start));
                    }
                    continue;
                }

                TokenKind? kind = ch switch
                {
                    '+' => TokenKind.Plus,
                    '-' => TokenKind.Minus,
                    '*' => TokenKind.Mul,
                    '/' => TokenKind.Slash,
                    '^' => TokenKind.Pow,
                    '(' => TokenKind.LParen,
                    ')' => TokenKind.RParen,
                    _ => null
                };
                if (kind == null)
                    throw new ExpressionException($"Недопустимий символ «{ch}»", i);
                tokens.Add(new Token(kind.Value, ch.ToString(), i));
                i++;
            }
            tokens.Add(new Token(TokenKind.End, "", s.Length));
            return tokens;
        }

        private sealed class Parser
        {
            private readonly List<Token> _t;
            private int _p;

            public Parser(List<Token> tokens) { _t = tokens; }

            private Token Cur => _t[_p];

            public Node ParseAll()
            {
                var node = ParseExpr();
                if (Cur.Kind == TokenKind.RParen)
                    throw new ExpressionException("Зайва закриваюча дужка", Cur.Pos);
                if (Cur.Kind != TokenKind.End)
                    throw new ExpressionException($"Очікувався оператор, знайдено «{Cur.Text}»", Cur.Pos);
                return node;
            }

            private Node ParseExpr()
            {
                var left = ParseTerm();
                while (Cur.Kind is TokenKind.Plus or TokenKind.Minus)
                {
                    var op = Cur; _p++;
                    var right = ParseTerm();
                    left = new BinaryNode(op.Text, left, right, op.Pos);
                }
                return left;
            }

            private Node ParseTerm()
            {
                var left = ParseUnary();
                while (Cur.Kind is TokenKind.Mul or TokenKind.Slash or TokenKind.Div or TokenKind.Mod)
                {
                    var op = Cur; _p++;
                    var right = ParseUnary();
                    left = new BinaryNode(op.Text.ToLowerInvariant(), left, right, op.Pos);
                }
                return left;
            }

            private Node ParseUnary()
            {
                if (Cur.Kind is TokenKind.Plus or TokenKind.Minus)
                {
                    char op = Cur.Text[0]; _p++;
                    return new UnaryNode(op, ParseUnary());
                }
                return ParsePower();
            }

            private Node ParsePower()
            {
                var left = ParsePrimary();
                if (Cur.Kind == TokenKind.Pow)
                {
                    var op = Cur; _p++;
                    var right = ParseUnary(); // правоасоціативність
                    return new BinaryNode("^", left, right, op.Pos);
                }
                return left;
            }

            private Node ParsePrimary()
            {
                var tok = Cur;
                switch (tok.Kind)
                {
                    case TokenKind.Number:
                        _p++;
                        return new NumberNode(BigInteger.Parse(tok.Text));
                    case TokenKind.Ref:
                        _p++;
                        return new RefNode(tok.Text, tok.Pos);
                    case TokenKind.LParen:
                        _p++;
                        var inner = ParseExpr();
                        if (Cur.Kind != TokenKind.RParen)
                            throw new ExpressionException("Не закрито дужку", tok.Pos);
                        _p++;
                        return inner;
                    case TokenKind.End:
                        throw new ExpressionException("Очікувався операнд, але вираз закінчився", tok.Pos);
                    default:
                        throw new ExpressionException($"Очікувався операнд (число, клітинка або «(»), знайдено «{tok.Text}»", tok.Pos);
                }
            }
        }
    }

    /// <summary>Етап 2: обчислення значення за синтаксичним деревом (цілі числа довільної довжини).</summary>
    public static class ExpressionEvaluator
    {
        private const int MaxExponent = 100_000;

        public static BigInteger Evaluate(Node node, Func<RefNode, BigInteger> resolveRef)
        {
            switch (node)
            {
                case NumberNode n:
                    return n.Value;
                case RefNode r:
                    return resolveRef(r);
                case UnaryNode u:
                    var v = Evaluate(u.Operand, resolveRef);
                    return u.Op == '-' ? -v : v;
                case BinaryNode b:
                    var a = Evaluate(b.Left, resolveRef);
                    var c = Evaluate(b.Right, resolveRef);
                    switch (b.Op)
                    {
                        case "+": return a + c;
                        case "-": return a - c;
                        case "*": return a * c;
                        case "/":
                        case "div":
                            if (c.IsZero) throw new ExpressionException("Ділення на нуль", b.Pos);
                            return BigInteger.Divide(a, c);
                        case "mod":
                            if (c.IsZero) throw new ExpressionException("Ділення на нуль (mod)", b.Pos);
                            return BigInteger.Remainder(a, c);
                        case "^":
                            if (c.Sign < 0) throw new ExpressionException("Від'ємний степінь не підтримується для цілих чисел", b.Pos);
                            if (c > MaxExponent) throw new ExpressionException("Занадто великий показник степеня", b.Pos);
                            return BigInteger.Pow(a, (int)c);
                        default:
                            throw new ExpressionException($"Невідома операція «{b.Op}»", b.Pos);
                    }
                default:
                    throw new ExpressionException("Невідомий вузол виразу");
            }
        }
    }
}
