// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System;
using System.IO;
using System.Text;

namespace TinyCsvParser.Internals;

/// <summary>
/// Reads lines the same way as <see cref="TextReader.ReadLine"/>, and also tells which line break ended them.
/// </summary>
internal sealed class LineReader
{
    private readonly TextReader _reader;
    private readonly StringBuilder _partialLine = new();
    private readonly char[] _buffer;
    private int _position;
    private int _length;

    public LineReader(TextReader reader, int bufferSize = 4096)
    {
        _reader = reader;
        _buffer = new char[bufferSize];
    }

    /// <summary>
    /// Reads the next line without its line break. The line break is empty, if the input ends without one.
    /// </summary>
    public string? ReadLine(out string lineBreak)
    {
        lineBreak = string.Empty;

        if (!TryFillBuffer())
        {
            return null;
        }

        _partialLine.Clear();

        do
        {
            ReadOnlySpan<char> remaining = _buffer.AsSpan(_position, _length - _position);
            int index = remaining.IndexOfAny('\r', '\n');

            if (index < 0)
            {
                _partialLine.Append(remaining);
                _position = _length;
                continue;
            }

            ReadOnlySpan<char> end = remaining[..index];
            string line = _partialLine.Length == 0 ? end.ToString() : _partialLine.Append(end).ToString();

            _position += index + 1;
            lineBreak = remaining[index] == '\n' ? "\n" : "\r";

            // The line feed of a CRLF can be the first character of the next buffer.
            if (lineBreak == "\r" && TryFillBuffer() && _buffer[_position] == '\n')
            {
                _position++;
                lineBreak = "\r\n";
            }

            return line;
        }
        while (TryFillBuffer());

        return _partialLine.ToString();
    }

    private bool TryFillBuffer()
    {
        if (_position == _length)
        {
            _position = 0;
            _length = _reader.Read(_buffer, 0, _buffer.Length);
        }

        return _length > 0;
    }
}
