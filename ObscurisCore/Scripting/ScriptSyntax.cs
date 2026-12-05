using System.Text;
using System.Globalization;

using ObscurisCore.Scripting.Internal;
using ObscurisCore.Scripting.Internal.Statements;
using ObscurisCore.Scripting.Internal.Expressions;

namespace ObscurisCore.Scripting;

/// <summary>
/// Parses Obscuris script source into a script syntax model.
/// </summary>
public static class ScriptParser
{
    /// <summary>
    /// Represents a text token and identifies its kind.
    /// </summary>
    /// <param name="Text">The text of the token.</param>
    /// <param name="Kind">The kind of the token.</param>
    public sealed record Token(string Text, TokenKind Kind);

    /// <summary>
    /// Specifies the kind of lexical token produced by the scripting parser.
    /// </summary>
    public enum TokenKind 
    {
        /// <summary>
        /// Gets or sets the identifier.
        /// </summary>
        Identifier, 

        /// <summary>
        /// Represents the number associated with the member.
        /// </summary>
        Number, 

        /// <summary>
        /// Represents a string value.
        /// </summary>
        String, 

        /// <summary>
        /// 
        /// </summary>
        Symbol 
    }

    public static ScriptInfo Parse(string source)
    {
        if (source == null)
            throw new ArgumentNullException(nameof(source));

        var lines = source
            .Replace("\r\n", "\n")
            .Replace('\r', '\n')
            .Split('\n')
            .Select((text, index) => (Tokens: Tokenize(text, index + 1), Number: index + 1))
            .Where(x => x.Tokens.Count > 0)
            .ToList();

        if (lines.Count == 0 || !IsWord(lines[0].Tokens, 0, "script") || lines[0].Tokens.Count != 2 || lines[0].Tokens[1].Kind != TokenKind.Identifier)
            throw Error(lines.Count == 0 ? 1 : lines[0].Number, "The first statement must be 'script <name>'.");

        var program = new ScriptInfo { Name = lines[0].Tokens[1].Text };
        var index = 1;

        while (index < lines.Count)
        {
            var (tokens, line) = lines[index];

            if (IsWord(tokens, 0, "property"))
            {
                if (tokens.Count < 4 || tokens[1].Kind != TokenKind.Identifier || tokens[2].Text != "=")
                    throw Error(line, "Expected 'property <name> = <literal>'.");

                var valueTokens = tokens.Skip(3).ToList();
                var value = ParseLiteral(valueTokens, line);

                if (program.Properties.ContainsKey(tokens[1].Text))
                    throw Error(line, $"Property '{tokens[1].Text}' is declared more than once.");

                program.Properties.Add(tokens[1].Text, value);

                index++;
                continue;
            }

            if (IsWord(tokens, 0, "function"))
            {
                var function = ParseFunction(lines, ref index);

                if (program.Functions.ContainsKey(function.Name))
                    throw Error(line, $"Function '{function.Name}' is declared more than once.");

                program.Functions.Add(function.Name, function);
                continue;
            }

            throw Error(line, "Only property declarations and functions are allowed at script scope.");
        }

        return program;
    }

    private static ScriptFunction ParseFunction(List<(List<Token> Tokens, int Number)> lines, ref int index)
    {
        var (header, line) = lines[index++];

        if (header.Count < 4 || header[1].Kind != TokenKind.Identifier || header[2].Text != "(")
            throw Error(line, "Expected 'function <name>(parameter, ...)'.");

        var cursor = 3;
        var parameters = new List<string>();

        if (cursor < header.Count && header[cursor].Text != ")")
        {
            while (true)
            {
                if (cursor >= header.Count || header[cursor].Kind != TokenKind.Identifier)
                    throw Error(line, "Expected a parameter name.");

                if (parameters.Contains(header[cursor].Text, StringComparer.OrdinalIgnoreCase))
                    throw Error(line, $"Parameter '{header[cursor].Text}' is declared more than once.");

                parameters.Add(header[cursor++].Text);

                if (cursor < header.Count && header[cursor].Text == ",") 
                {
                    cursor++; 
                    continue; 
                }

                break;
            }
        }
        if (cursor >= header.Count || header[cursor++].Text != ")" || cursor != header.Count)
            throw Error(line, "Unexpected tokens in function declaration.");

        var body = ParseBlock(lines, ref index, out var endKind);

        if (endKind != "end")
            throw Error(line, $"Function '{header[1].Text}' is missing 'end'.");

        index++;
        return new ScriptFunction { Name = header[1].Text, Parameters = parameters.ToArray(), Body = body };
    }

    private static IReadOnlyList<ScriptStatement> ParseBlock(List<(List<Token> Tokens, int Number)> lines, ref int index, out string? stop)
    {
        var statements = new List<ScriptStatement>();

        while (index < lines.Count)
        {
            var (tokens, line) = lines[index];

            if (IsWord(tokens, 0, "end") || IsWord(tokens, 0, "else"))
            {
                if (tokens.Count != 1)
                    throw Error(line, $"Unexpected tokens after '{tokens[0].Text}'.");

                stop = tokens[0].Text;
                return statements;
            }

            if (IsWord(tokens, 0, "if"))
            {
                var condition = ParseExpression(tokens.Skip(1).ToList(), line);

                index++;

                var whenTrue = ParseBlock(lines, ref index, out var branchStop);

                IReadOnlyList<ScriptStatement> whenFalse = Array.Empty<ScriptStatement>();

                if (branchStop == "else")
                {
                    index++;
                    whenFalse = ParseBlock(lines, ref index, out branchStop);
                }

                if (branchStop != "end") 
                    throw Error(line, "If block is missing 'end'.");

                index++;

                statements.Add(new IfStatement(condition, whenTrue, whenFalse));
                continue;
            }

            if (IsWord(tokens, 0, "while"))
            {
                var condition = ParseExpression(tokens.Skip(1).ToList(), line);

                index++;

                var body = ParseBlock(lines, ref index, out var blockStop);

                if (blockStop != "end") 
                    throw Error(line, "While block is missing 'end'.");

                index++;

                statements.Add(new WhileStatement(condition, body));
                continue;
            }

            if (IsWord(tokens, 0, "for"))
            {
                if (tokens.Count < 4 || tokens[1].Kind != TokenKind.Identifier || !IsWord(tokens, 2, "in"))
                    throw Error(line, "Expected 'for <name> in <collection>'.");

                var collection = ParseExpression(tokens.Skip(3).ToList(), line);
                index++;

                var body = ParseBlock(lines, ref index, out var blockStop);

                if (blockStop != "end")
                    throw Error(line, "For block is missing 'end'.");

                index++;
                statements.Add(new ForStatement(tokens[1].Text, collection, body));
                continue;
            }

            statements.Add(ParseStatement(tokens, line));
            index++;
        }

        stop = null;
        return statements;
    }

    private static ScriptStatement ParseStatement(List<Token> tokens, int line)
    {
        if (IsWord(tokens, 0, "let"))
        {
            if (tokens.Count < 4 || tokens[1].Kind != TokenKind.Identifier || tokens[2].Text != "=")
                throw Error(line, "Expected 'let <name> = <expression>'.");

            return new LetStatement(tokens[1].Text, ParseExpression(tokens.Skip(3).ToList(), line));
        }

        if (IsWord(tokens, 0, "set"))
        {
            var equals = tokens.FindIndex(1, x => x.Text == "=");

            if (equals < 2 || equals == tokens.Count - 1)
                throw Error(line, "Expected 'set <target> = <expression>'.");

            var target = ParsePath(tokens.Skip(1).Take(equals - 1).ToList(), line);
            return new SetStatement(target, ParseExpression(tokens.Skip(equals + 1).ToList(), line));
        }

        if (IsWord(tokens, 0, "call"))
        {
            var arrow = tokens.FindIndex(1, x => x.Text == "->");
            var callEnd = arrow < 0 ? tokens.Count : arrow;

            if (callEnd < 5 || tokens[callEnd - 1].Text != ")")
                throw Error(line, "Expected 'call target.function(arguments)'.");

            var open = tokens.FindIndex(1, callEnd - 1, x => x.Text == "(");

            if (open < 2)
                throw Error(line, "Expected a function name followed by arguments.");

            var target = ParsePath(tokens.Skip(1).Take(open - 1).ToList(), line);
            var arguments = ParseArguments(tokens.Skip(open + 1).Take(callEnd - open - 2).ToList(), line);

            string? output = null;

            if (arrow >= 0)
            {
                if (arrow + 1 >= tokens.Count) 
                    throw Error(line, "Expected an output name after '->'.");

                output = ParsePath(tokens.Skip(arrow + 1).ToList(), line);
            }

            return new CallStatement(target, arguments, output);
        }

        if (IsWord(tokens, 0, "return"))
            return new ReturnStatement(tokens.Count == 1 ? null : ParseExpression(tokens.Skip(1).ToList(), line));

        throw Error(line, $"Unknown statement '{tokens[0].Text}'.");
    }

    private static ScriptExpression ParseExpression(List<Token> tokens, int line)
    {
        if (tokens.Count == 0)
            throw Error(line, "Expected an expression.");

        var parser = new ExpressionParser(tokens, line);
        var expression = parser.Parse(0);

        if (!parser.AtEnd) 
            throw Error(line, $"Unexpected token '{parser.Current}'.");

        return expression;
    }

    private static List<ScriptExpression> ParseArguments(List<Token> tokens, int line)
    {
        if (tokens.Count > 0 && tokens[tokens.Count - 1].Text == ",")
            throw Error(line, "Empty function argument.");

        var result = new List<ScriptExpression>();

        var start = 0;
        var depth = 0;

        for (var i = 0; i <= tokens.Count; i++)
        {
            if (i < tokens.Count && tokens[i].Text == "(")
                depth++;

            if (i < tokens.Count && tokens[i].Text == ")") 
                depth--;

            if (i == tokens.Count || (tokens[i].Text == "," && depth == 0))
            {
                if (i > start) 
                    result.Add(ParseExpression(tokens.Skip(start).Take(i - start).ToList(), line));
                else if (i != tokens.Count || result.Count > 0) 
                    throw Error(line, "Empty function argument.");

                start = i + 1;
            }
        }

        return result;
    }

    private static object? ParseLiteral(List<Token> tokens, int line)
    {
        if (tokens.Count != 1) 
            throw Error(line, "Property defaults must be a single string, number, boolean, or null literal.");

        var token = tokens[0];

        if (token.Kind == TokenKind.String)
            return token.Text;

        if (token.Kind == TokenKind.Number && double.TryParse(token.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number)) 
            return number;

        if (IsWord(tokens, 0, "true")) 
            return true;

        if (IsWord(tokens, 0, "false")) 
            return false;

        if (IsWord(tokens, 0, "null"))
            return null;

        throw Error(line, "Property defaults must be a string, number, boolean, or null literal.");
    }

    private static string ParsePath(List<Token> tokens, int line)
    {
        if (tokens.Count == 0 || tokens.Count % 2 == 0)
            throw Error(line, "Expected a dotted name.");

        for (var i = 0; i < tokens.Count; i++)
        {
            if (i % 2 == 0 && tokens[i].Kind != TokenKind.Identifier || i % 2 == 1 && tokens[i].Text != ".")
            {
                throw Error(line, "Expected a dotted name.");
            }
        }

        return string.Concat(tokens.Select(x => x.Text));
    }

    private static ScriptExpression ParseStringExpression(string value, int line)
    {
        var parts = new List<ScriptExpression>();
        var literalStart = 0;

        for (var index = 0; index < value.Length; index++)
        {
            if (value[index] != '$' || index + 1 >= value.Length || value[index + 1] != '{')
                continue;

            if (index > literalStart)
                parts.Add(new LiteralExpression(value.Substring(literalStart, index - literalStart)));

            var expressionStart = index + 2;
            var expressionEnd = value.IndexOf('}', expressionStart);
            if (expressionEnd < 0)
                throw Error(line, "String interpolation is missing a closing '}'.");

            var expressionText = value.Substring(expressionStart, expressionEnd - expressionStart);
            var expressionTokens = Tokenize(expressionText, line);
            if (expressionTokens.Count == 0)
                throw Error(line, "String interpolation requires a variable or property expression.");

            parts.Add(ParseExpression(expressionTokens, line));
            index = expressionEnd;
            literalStart = expressionEnd + 1;
        }

        if (parts.Count == 0)
            return new LiteralExpression(value);

        if (literalStart < value.Length)
            parts.Add(new LiteralExpression(value.Substring(literalStart)));

        return new InterpolatedStringExpression(parts);
    }

    private static List<Token> Tokenize(string line, int lineNumber)
    {
        var tokens = new List<Token>();

        for (var i = 0; i < line.Length;)
        {
            if (char.IsWhiteSpace(line[i])) 
            { 
                i++; 
                continue; 
            }

            if (line[i] == '#') 
                break;

            if (char.IsLetter(line[i]) || line[i] == '_')
            {
                var start = i++;

                while (i < line.Length && (char.IsLetterOrDigit(line[i]) || line[i] == '_'))
                    i++;

                tokens.Add(new Token(line.Substring(start, i - start), TokenKind.Identifier));
                continue;
            }

            if (char.IsDigit(line[i]))
            {
                var start = i++;

                while (i < line.Length && (char.IsDigit(line[i]) || line[i] == '.'))
                    i++;

                tokens.Add(new Token(line.Substring(start, i - start), TokenKind.Number));
                continue;
            }

            if (line[i] == '"' || line[i] == '\'')
            {
                var quote = line[i++];
                var value = new StringBuilder();
                var closed = false;

                while (i < line.Length)
                {
                    var ch = line[i++];

                    if (ch == quote) 
                    {
                        closed = true;
                        break;
                    }

                    if (ch == '\\' && i < line.Length)
                    {
                        var escaped = line[i++];

                        value.Append(escaped switch 
                        {
                            'n' => '\n',
                            'r' => '\r', 
                            't' => '\t',
                            '\\' => '\\',
                            '\'' => '\'',
                            '"' => '"', 
                            _ => escaped 
                        });
                    }
                    else
                    {
                        value.Append(ch);
                    }
                }

                if (!closed) 
                    throw Error(lineNumber, "Unterminated string literal.");

                tokens.Add(new Token(value.ToString(), TokenKind.String));
                continue;
            }

            var symbol = i + 1 < line.Length ? line.Substring(i, 2) : string.Empty;

            if (symbol is "==" or "!=" or "<=" or ">=" or "&&" or "||" or "->")
            {
                tokens.Add(new Token(symbol, TokenKind.Symbol));

                i += 2;
                continue;
            }

            if ("+-*/%()!,<>.=,".Contains(line[i]))
            {
                tokens.Add(new Token(line[i++].ToString(), TokenKind.Symbol));
                continue;
            }

            throw Error(lineNumber, $"Unexpected character '{line[i]}'.");
        }

        return tokens;
    }

    private static bool IsWord(List<Token> tokens, int index, string value) =>
        index < tokens.Count
        && tokens[index].Kind == TokenKind.Identifier 
        && string.Equals(tokens[index].Text, value, StringComparison.OrdinalIgnoreCase);

    private static Exception Error(int line, string message) => new($"Line {line}: {message}");

    /// <summary>
    /// Parses tokens into script expressions while honoring operator precedence.
    /// </summary>
    /// <param name="tokens">The tokens to parse.</param>
    /// <param name="line">The source line used for parse errors.</param>
    public class ExpressionParser(List<Token> tokens, int line)
    {
        private int index;

        /// <summary>
        /// Gets a value indicating whether the current position is at the end of the token collection.
        /// </summary>
        public bool AtEnd => index >= tokens.Count;

        /// <summary>
        /// Gets the text of the token at the current position.
        /// </summary>
        public string Current => AtEnd ? string.Empty : tokens[index].Text;

        /// <summary>
        /// Parses a script expression using the specified minimum operator precedence.
        /// </summary>
        /// <remarks>Operators with precedence lower than the minimum precedence are left
        /// unconsumed.</remarks>
        /// <param name="minimumPrecedence">The minimum precedence at which operators are included in the expression.</param>
        /// <returns>The parsed script expression.</returns>
        public ScriptExpression Parse(int minimumPrecedence)
        {
            var left = ParseUnary();

            while (!AtEnd)
            {
                var precedence = Precedence(Current);

                if (precedence < minimumPrecedence) 
                    break;

                var operation = tokens[index++].Text;
                var right = Parse(precedence + 1);

                left = new BinaryExpression(operation, left, right);
            }

            return left;
        }

        private ScriptExpression ParseUnary()
        {
            if (!AtEnd && (Current == "!" || Current == "-" || IsWord(tokens, index, "not")))
            {
                var operation = tokens[index++].Text;
                return new UnaryExpression(operation, ParseUnary());
            }

            return ParsePrimary();
        }

        private ScriptExpression ParsePrimary()
        {
            if (AtEnd)
                throw Error(line, "Expected an expression value.");

            var token = tokens[index++];

            if (token.Text == "(")
            {
                var expression = Parse(0);

                if (AtEnd || tokens[index++].Text != ")")
                    throw Error(line, "Expected ')'.");

                return expression;
            }

            if (token.Kind == TokenKind.String)
                return ParseStringExpression(token.Text, line);

            if (token.Kind == TokenKind.Number)
            {
                if (!double.TryParse(token.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number))
                    throw Error(line, $"Invalid number '{token.Text}'.");

                return new LiteralExpression(number);
            }

            if (token.Kind != TokenKind.Identifier) 
                throw Error(line, $"Unexpected token '{token.Text}'.");

            if (string.Equals(token.Text, "true", StringComparison.OrdinalIgnoreCase))
                return new LiteralExpression(true);

            if (string.Equals(token.Text, "false", StringComparison.OrdinalIgnoreCase))
                return new LiteralExpression(false);

            if (string.Equals(token.Text, "null", StringComparison.OrdinalIgnoreCase)) 
                return new LiteralExpression(null);

            if (index + 1 < tokens.Count && tokens[index].Text == "." && tokens[index + 1].Kind == TokenKind.Identifier)
            {
                index++;
                return new PathExpression(token.Text, tokens[index++].Text);
            }

            return new NameExpression(token.Text);
        }

        private static int Precedence(string operation) => operation.ToLowerInvariant() switch
        {
            "or" or "||" => 1,
            "and" or "&&" => 2,
            "==" or "!=" or "<" or ">" or "<=" or ">=" => 3,
            "+" or "-" => 4,
            "*" or "/" or "%" => 5,
            _ => -1
        };
    }
}
