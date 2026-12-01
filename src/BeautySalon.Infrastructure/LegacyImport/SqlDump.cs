using System.Globalization;
using System.Text;

namespace BeautySalon.Infrastructure.LegacyImport;

/// <summary>The rows of one table in a dump: column names and values (string, decimal or null).</summary>
public sealed class DumpTable(string name, IReadOnlyList<string> columns)
{
    public string Name { get; } = name;
    public IReadOnlyList<string> Columns { get; } = columns;
    public List<object?[]> Rows { get; } = [];

    public int Index(string column)
    {
        for (var i = 0; i < Columns.Count; i++)
        {
            if (string.Equals(Columns[i], column, StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }

        throw new FormatException($"Table `{Name}` has no column `{column}`.");
    }
}

/// <summary>
/// Reads the data of a MySQL/MariaDB dump (phpMyAdmin export or <c>mysqldump</c>): only
/// <c>INSERT INTO `table` (`col`, …) VALUES (…), (…);</c> statements are used. Strings handle MySQL escapes
/// (<c>\'</c>, <c>''</c>, <c>\\</c>, <c>\n</c>…). Reading a file never runs any of its SQL (ADR 0010).
/// </summary>
public static class SqlDump
{
    public static IReadOnlyDictionary<string, DumpTable> Parse(string sql)
    {
        ArgumentNullException.ThrowIfNull(sql);
        var tables = new Dictionary<string, DumpTable>(StringComparer.OrdinalIgnoreCase);
        var reader = new Reader(sql);

        while (reader.SkipTo("INSERT INTO"))
        {
            var table = reader.Identifier();
            var columns = reader.ColumnList();
            reader.Expect("VALUES");
            if (!tables.TryGetValue(table, out var target))
            {
                target = new DumpTable(table, columns);
                tables[table] = target;
            }
            else if (!target.Columns.SequenceEqual(columns, StringComparer.OrdinalIgnoreCase))
            {
                throw new FormatException($"`{table}` is inserted with different column lists.");
            }

            do
            {
                var row = reader.Tuple();
                if (row.Length != columns.Count)
                {
                    throw new FormatException($"`{table}`: a row has {row.Length} values for {columns.Count} columns.");
                }

                target.Rows.Add(row);
            }
            while (reader.TryConsume(','));

            reader.Expect(";");
        }

        return tables;
    }

    private sealed class Reader(string text)
    {
        private int _pos;

        public bool SkipTo(string keyword)
        {
            while (_pos < text.Length)
            {
                SkipWhitespaceAndComments();
                if (_pos >= text.Length)
                {
                    return false;
                }

                if (string.Compare(text, _pos, keyword, 0, keyword.Length, StringComparison.OrdinalIgnoreCase) == 0)
                {
                    _pos += keyword.Length;
                    return true;
                }

                SkipStatement();
            }

            return false;
        }

        public string Identifier()
        {
            SkipWhitespaceAndComments();
            if (Peek() == '`')
            {
                var end = text.IndexOf('`', _pos + 1);
                if (end < 0)
                {
                    throw Error("unterminated identifier");
                }

                var name = text[(_pos + 1)..end];
                _pos = end + 1;
                return name;
            }

            var start = _pos;
            while (_pos < text.Length && (char.IsLetterOrDigit(text[_pos]) || text[_pos] is '_' or '.'))
            {
                _pos++;
            }

            return start == _pos ? throw Error("identifier expected") : text[start.._pos];
        }

        public List<string> ColumnList()
        {
            Expect("(");
            var columns = new List<string>();
            do
            {
                columns.Add(Identifier());
            }
            while (TryConsume(','));
            Expect(")");
            return columns;
        }

        public object?[] Tuple()
        {
            Expect("(");
            var values = new List<object?>();
            do
            {
                values.Add(Value());
            }
            while (TryConsume(','));
            Expect(")");
            return [.. values];
        }

        public bool TryConsume(char c)
        {
            SkipWhitespaceAndComments();
            if (Peek() != c)
            {
                return false;
            }

            _pos++;
            return true;
        }

        public void Expect(string token)
        {
            SkipWhitespaceAndComments();
            if (string.Compare(text, _pos, token, 0, token.Length, StringComparison.OrdinalIgnoreCase) != 0)
            {
                throw Error($"'{token}' expected");
            }

            _pos += token.Length;
        }

        private object? Value()
        {
            SkipWhitespaceAndComments();
            var c = Peek();
            if (c is '\'' or '"')
            {
                return QuotedString(c);
            }

            var start = _pos;
            while (_pos < text.Length && text[_pos] is not (',' or ')') && !char.IsWhiteSpace(text[_pos]))
            {
                _pos++;
            }

            var raw = text[start.._pos];
            if (raw.Equals("NULL", StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            return decimal.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var number)
                ? number
                : throw Error($"unexpected value '{raw}'");
        }

        private string QuotedString(char quote)
        {
            _pos++; // opening quote
            var sb = new StringBuilder();
            while (_pos < text.Length)
            {
                var c = text[_pos++];
                if (c == '\\' && _pos < text.Length)
                {
                    var e = text[_pos++];
                    sb.Append(e switch
                    {
                        'n' => '\n',
                        'r' => '\r',
                        't' => '\t',
                        '0' => '\0',
                        'Z' => '\x1A',
                        _ => e, // \' \" \\ and anything else: the character itself
                    });
                }
                else if (c == quote)
                {
                    if (_pos < text.Length && text[_pos] == quote)
                    {
                        sb.Append(quote); // doubled quote
                        _pos++;
                    }
                    else
                    {
                        return sb.ToString();
                    }
                }
                else
                {
                    sb.Append(c);
                }
            }

            throw Error("unterminated string");
        }

        /// <summary>Skips to after the next ';' that is not inside a string or comment.</summary>
        private void SkipStatement()
        {
            while (_pos < text.Length)
            {
                var c = text[_pos];
                if (c is '\'' or '"')
                {
                    QuotedString(c);
                }
                else if (c == '`')
                {
                    Identifier();
                }
                else if (StartsComment())
                {
                    SkipWhitespaceAndComments();
                }
                else
                {
                    _pos++;
                    if (c == ';')
                    {
                        return;
                    }
                }
            }
        }

        private bool StartsComment() =>
            (Peek() == '-' && PeekAt(1) == '-') || Peek() == '#' || (Peek() == '/' && PeekAt(1) == '*');

        private void SkipWhitespaceAndComments()
        {
            while (_pos < text.Length)
            {
                if (char.IsWhiteSpace(text[_pos]))
                {
                    _pos++;
                }
                else if ((Peek() == '-' && PeekAt(1) == '-') || Peek() == '#')
                {
                    var end = text.IndexOf('\n', _pos);
                    _pos = end < 0 ? text.Length : end + 1;
                }
                else if (Peek() == '/' && PeekAt(1) == '*')
                {
                    var end = text.IndexOf("*/", _pos + 2, StringComparison.Ordinal);
                    _pos = end < 0 ? text.Length : end + 2;
                }
                else
                {
                    return;
                }
            }
        }

        private char Peek() => _pos < text.Length ? text[_pos] : '\0';

        private char PeekAt(int offset) => _pos + offset < text.Length ? text[_pos + offset] : '\0';

        private FormatException Error(string message)
        {
            var line = 1 + text.AsSpan(0, Math.Min(_pos, text.Length)).Count('\n');
            return new FormatException($"SQL dump, line {line}: {message}.");
        }
    }
}
