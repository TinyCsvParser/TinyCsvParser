using System;
using System.Buffers;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipelines;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using TinyCsvParser.Core;
using TinyCsvParser.Internals;
using TinyCsvParser.Models;

namespace TinyCsvParser;

public class CsvParser<TEntity> where TEntity : class, new()
{
    private readonly CsvOptions _options;
    private readonly ICsvMapping<TEntity> _mapping;
    private readonly Encoding _encoding;
    private readonly Encoding _byteEncoding;
    private readonly byte[] _delimiter;

    private enum ParseState { Normal, InQuotedField, AfterQuote }

    public CsvParser(CsvOptions options, ICsvMapping<TEntity> mapping)
    {
        _options = options;
        _mapping = mapping;
        _encoding = options.Encoding ?? Encoding.UTF8;

        // The asynchronous reader looks for delimiters, quotes and line breaks in the raw bytes. In
        // UTF-16 they take two bytes, and in Shift-JIS or GBK their byte can also be the second half
        // of another character. Such input is converted to UTF-8 first, see "ReadAsync()".
        _byteEncoding = _encoding.IsSingleByte || _encoding is UTF8Encoding ? _encoding : Encoding.UTF8;
        _delimiter = _byteEncoding.GetBytes([options.Delimiter]);
    }

    public IEnumerable<CsvMappingResult<TEntity>> ReadFromFile(string filePath)
    {
        using FileStream stream = new(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);

        foreach (CsvMappingResult<TEntity> result in Read(stream))
        {
            yield return result;
        }
    }

    public async IAsyncEnumerable<CsvMappingResult<TEntity>> ReadFromFileAsync(string filePath, [EnumeratorCancellation] CancellationToken ct = default)
    {
        await using FileStream stream = new(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);

        await foreach (CsvMappingResult<TEntity> result in ReadAsync(stream, ct).ConfigureAwait(false))
        {
            yield return result;
        }
    }

    public IEnumerable<CsvMappingResult<TEntity>> ReadFromString(string csvContent)
    {
        using MemoryStream stream = new(_encoding.GetBytes(csvContent));

        foreach (CsvMappingResult<TEntity> result in Read(stream))
        {
            yield return result;
        }
    }

    public async IAsyncEnumerable<CsvMappingResult<TEntity>> ReadFromStringAsync(string csvContent, [EnumeratorCancellation] CancellationToken ct = default)
    {
        await using MemoryStream stream = new(_encoding.GetBytes(csvContent));

        await foreach (CsvMappingResult<TEntity> result in ReadAsync(stream, ct).ConfigureAwait(false))
        {
            yield return result;
        }
    }

    public async IAsyncEnumerable<CsvMappingResult<TEntity>> ReadAsync(Stream stream, [EnumeratorCancellation] CancellationToken ct = default)
    {
        if (_byteEncoding != _encoding)
        {
            stream = Encoding.CreateTranscodingStream(stream, _encoding, _byteEncoding);
        }

        PipeReader reader = PipeReader.Create(stream);

        CsvFieldRange[] rangeBuffer = ArrayPool<CsvFieldRange>.Shared.Rent(256);

        char[] charBuffer = ArrayPool<char>.Shared.Rent(4096);

        int recordIndex = 0;
        int lineNumber = 1;
        bool isInitialized = false;

        CsvHeaderResolution? headerResolution = null;

        try
        {
            await SkipByteOrderMarkAsync(reader, ct).ConfigureAwait(false);

            while (true)
            {
                ReadResult result = await reader.ReadAsync(ct).ConfigureAwait(false);

                ReadOnlySequence<byte> buffer = result.Buffer;

                while (TryReadLogicalRecord(ref buffer, result.IsCompleted, out ReadOnlySequence<byte> lineSequence, out int linesInRecord, out bool isMalformed))
                {
                    int charCount = DecodeToBuffer(lineSequence, ref charBuffer);

                    if (isMalformed)
                    {
                        yield return new CsvMappingResult<TEntity>(
                            new CsvMappingError(recordIndex++, lineNumber, 0, "Unclosed quote at end of file"),
                            recordIndex - 1, lineNumber);
                        lineNumber += linesInRecord;
                        continue;
                    }

                    if (InvokeProcessLine(charBuffer, charCount, ref rangeBuffer, ref recordIndex, ref lineNumber, linesInRecord, ref isInitialized, ref headerResolution, out CsvMappingResult<TEntity> mappingResult))
                    {
                        yield return mappingResult;
                    }
                }

                reader.AdvanceTo(buffer.Start, buffer.End);

                if (result.IsCompleted)
                {
                    break;
                }
            }
        }
        finally
        {
            await reader.CompleteAsync().ConfigureAwait(false);

            ArrayPool<char>.Shared.Return(charBuffer);
            ArrayPool<CsvFieldRange>.Shared.Return(rangeBuffer);
        }
    }

    public IEnumerable<CsvMappingResult<TEntity>> Read(Stream stream)
    {
        using StreamReader streamReader = new(stream, _encoding, true);
        LineReader reader = new(streamReader);

        CsvFieldRange[] rangeBuffer = ArrayPool<CsvFieldRange>.Shared.Rent(256);

        int recordIndex = 0, lineNumber = 1;
        bool isInitialized = false;

        CsvHeaderResolution? headerResolution = null;

        StringBuilder sb = new();

        try
        {
            while (true)
            {
                (string? rawLine, int linesConsumed, bool isMalformed) = ReadLogicalRecordSync(reader, sb);
                if (rawLine == null && linesConsumed == 0)
                {
                    break;
                }

                if (isMalformed)
                {
                    yield return new CsvMappingResult<TEntity>(
                        new CsvMappingError(recordIndex++, lineNumber, 0, "Unclosed quote at end of file"),
                        recordIndex - 1, lineNumber);
                    lineNumber += linesConsumed;
                    continue;
                }

                if (InvokeProcessLine(rawLine!, ref rangeBuffer, ref recordIndex, ref lineNumber, linesConsumed, ref isInitialized, ref headerResolution, out CsvMappingResult<TEntity> res))
                {
                    yield return res;
                }
            }
        }
        finally
        {
            ArrayPool<CsvFieldRange>.Shared.Return(rangeBuffer);
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private bool InvokeProcessLine(char[] buffer, int length, ref CsvFieldRange[] rangeBuffer, ref int recordIdx, ref int lineNo, int consumed, ref bool initialized, ref CsvHeaderResolution? headerResolution, out CsvMappingResult<TEntity> result)
    {
        return ProcessLine(new ReadOnlySpan<char>(buffer, 0, length), ref rangeBuffer, ref recordIdx, ref lineNo, consumed, ref initialized, ref headerResolution, out result);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private bool InvokeProcessLine(string line, ref CsvFieldRange[] rangeBuffer, ref int recordIdx, ref int lineNo, int consumed, ref bool initialized, ref CsvHeaderResolution? headerResolution, out CsvMappingResult<TEntity> result)
    {
        return ProcessLine(line.AsSpan(), ref rangeBuffer, ref recordIdx, ref lineNo, consumed, ref initialized, ref headerResolution, out result);
    }

    private bool ProcessLine(ReadOnlySpan<char> lineSpan, ref CsvFieldRange[] rangeBuffer, ref int recordIdx, ref int lineNo, int consumed, ref bool initialized, ref CsvHeaderResolution? headerResolution, out CsvMappingResult<TEntity> result)
    {
        result = default;

        // A blank line is not a record. Without the delimiter check, a row of empty fields in a
        // tab-separated file would look like one.
        if (SpanExtensions.IsWhiteSpace(lineSpan) && !lineSpan.Contains(_options.Delimiter))
        {
            lineNo += consumed;
            return false;
        }

        if (IsComment(lineSpan))
        {
            result = new CsvMappingResult<TEntity>(lineSpan.ToString(), -1, lineNo);
            lineNo += consumed;
            return true;
        }

        if (!initialized)
        {
            initialized = true;

            if (_mapping is IHeaderBinder { NeedsHeaderResolution: true } binder)
            {
                int count = SplitLine(lineSpan, rangeBuffer, recordIdx, lineNo, out bool headerOverflow, out CsvMappingError? headerError);

                while (headerOverflow)
                {
                    int newSize = rangeBuffer.Length * 2;
                    ArrayPool<CsvFieldRange>.Shared.Return(rangeBuffer);
                    rangeBuffer = ArrayPool<CsvFieldRange>.Shared.Rent(newSize);
                    count = SplitLine(lineSpan, rangeBuffer, recordIdx, lineNo, out headerOverflow, out headerError);
                }

                if (headerError is { } malformedHeader)
                {
                    result = new CsvMappingResult<TEntity>(malformedHeader, recordIdx++, lineNo);
                    lineNo += consumed;
                    return true;
                }

                CsvRow headerRow = new(lineSpan, rangeBuffer.AsSpan(0, count), _options, recordIdx, lineNo);

                headerResolution = binder.BindHeaders(ref headerRow);
                lineNo += consumed;
                return false;
            }

            if (_options.SkipHeader)
            {
                lineNo += consumed;
                return false;
            }
        }

        int countSplit = SplitLine(lineSpan, rangeBuffer, recordIdx, lineNo, out bool overflow, out CsvMappingError? splitError);

        while (overflow)
        {
            int newSize = rangeBuffer.Length * 2;
            ArrayPool<CsvFieldRange>.Shared.Return(rangeBuffer);
            rangeBuffer = ArrayPool<CsvFieldRange>.Shared.Rent(newSize);
            countSplit = SplitLine(lineSpan, rangeBuffer, recordIdx, lineNo, out overflow, out splitError);
        }

        if (splitError is { } malformedRow)
        {
            result = new CsvMappingResult<TEntity>(malformedRow, recordIdx++, lineNo);
            lineNo += consumed;
            return true;
        }

        CsvRow row = new(lineSpan, rangeBuffer.AsSpan(0, countSplit), _options, recordIdx++, lineNo);

        try
        {
            result = _mapping.Map(ref row, headerResolution);
            lineNo += consumed;
            return true;
        }
        catch (Exception ex)
        {
            result = new CsvMappingResult<TEntity>(new CsvMappingError(recordIdx - 1, lineNo, -1, ex.Message), recordIdx - 1, lineNo);
            lineNo += consumed;
            return true;
        }
    }

    private (string? Content, int NewLines, bool IsMalformed) ReadLogicalRecordSync(LineReader reader, StringBuilder sb)
    {
        sb.Clear();
        int lines = 0;
        bool inQuotes = false;

        while (reader.ReadLine(out string lineBreak) is { } line)
        {
            lines++;

            // A comment ends with its line, whatever quotes it contains.
            if (lines == 1 && IsComment(line))
            {
                return (line, lines, false);
            }

            sb.Append(line);

            // Only a quote at the start of a field opens a quoted field, see "SplitLine()".
            bool isFieldStart = lines == 1;

            for (int i = 0; i < line.Length; i++)
            {
                if (inQuotes && IsEscapeSequence(line, i))
                {
                    i++;
                }
                else if (line[i] == _options.QuoteChar && (inQuotes || isFieldStart))
                {
                    inQuotes = !inQuotes;
                }

                isFieldStart = !inQuotes && line[i] == _options.Delimiter;
            }

            if (!inQuotes)
            {
                return (sb.ToString(), lines, false);
            }

            sb.Append(lineBreak);
        }

        return sb.Length > 0 ? (sb.ToString(), lines, inQuotes) : (null, 0, false);
    }

    private static async ValueTask SkipByteOrderMarkAsync(PipeReader reader, CancellationToken ct)
    {
        ReadResult result = await reader.ReadAtLeastAsync(Encoding.UTF8.Preamble.Length, ct).ConfigureAwait(false);

        SequenceReader<byte> start = new(result.Buffer);
        start.IsNext(Encoding.UTF8.Preamble, advancePast: true);

        reader.AdvanceTo(start.Position);
    }

    private bool TryReadLogicalRecord(ref ReadOnlySequence<byte> buffer, bool isCompleted, out ReadOnlySequence<byte> lineSequence, out int linesConsumed, out bool isMalformed)
    {
        lineSequence = default;
        linesConsumed = 0;
        isMalformed = false;

        SequenceReader<byte> reader = new(buffer);
        bool inQuotes = false;
        bool isComment = IsComment(buffer);
        bool isFieldStart = !isComment;
        byte quote = (byte)_options.QuoteChar;
        byte escape = (byte)_options.EscapeChar;
        byte delimiter = _delimiter[0];
        byte lf = (byte)'\n';
        byte cr = (byte)'\r';

        while (!reader.End)
        {
            if (reader.TryRead(out byte b))
            {
                if (inQuotes && b == escape && (reader.IsNext(quote, advancePast: true) || reader.IsNext(escape, advancePast: true)))
                {
                    continue;
                }

                // Only a quote at the start of a field opens a quoted field, see "SplitLine()".
                if (b == quote && (inQuotes || isFieldStart))
                {
                    inQuotes = !inQuotes;
                }

                isFieldStart = b == delimiter && !inQuotes && !isComment && (_delimiter.Length == 1 || reader.IsNext(_delimiter.AsSpan(1), advancePast: true));

                if (b == lf)
                {
                    linesConsumed++;

                    if (!inQuotes)
                    {
                        // The record ends in front of the line terminator, the same way
                        // "LineReader.ReadLine()" drops it for the synchronous reader.
                        lineSequence = buffer.Slice(0, reader.Consumed - 1);
                        buffer = buffer.Slice(reader.Position);
                        return true;
                    }
                }
                else if (b == cr)
                {
                    if (!inQuotes)
                    {
                        // The line feed of a CRLF can be the first byte of the next buffer.
                        if (reader.End && !isCompleted)
                        {
                            return false;
                        }

                        linesConsumed++;
                        long terminatorLength = reader.IsNext(lf, advancePast: true) ? 2 : 1;

                        lineSequence = buffer.Slice(0, reader.Consumed - terminatorLength);
                        buffer = buffer.Slice(reader.Position);
                        return true;
                    }

                    linesConsumed++;
                    reader.IsNext(lf, advancePast: true);
                }
            }
        }

        if (!isCompleted || buffer.IsEmpty)
        {
            return false;
        }

        // The last record has no line terminator.
        linesConsumed++;
        isMalformed = inQuotes;
        lineSequence = buffer;
        buffer = buffer.Slice(buffer.End);
        return true;
    }

    private int DecodeToBuffer(ReadOnlySequence<byte> sequence, ref char[] buffer)
    {
        int byteCount = (int)sequence.Length;
        int maxCharCount = _byteEncoding.GetMaxCharCount(byteCount);

        if (buffer.Length < maxCharCount)
        {
            ArrayPool<char>.Shared.Return(buffer);
            buffer = ArrayPool<char>.Shared.Rent(maxCharCount);
        }

        return _byteEncoding.GetChars(sequence, buffer);
    }

    private int SplitLine(ReadOnlySpan<char> line, Span<CsvFieldRange> ranges, int recordIndex, int lineNumber, out bool overflow, out CsvMappingError? error)
    {
        int rangeCount = 0, fieldStart = 0;
        ParseState state = ParseState.Normal;
        bool needsUnescape = false;
        overflow = false;
        error = null;

        for (int i = 0; i < line.Length; i++)
        {
            char c = line[i];
            if (rangeCount >= ranges.Length) { overflow = true; return rangeCount; }

            switch (state)
            {
                case ParseState.Normal:
                    if (c == _options.QuoteChar)
                    {
                        if (i != fieldStart)
                        {
                            error = new CsvMappingError(recordIndex, lineNumber, rangeCount, $"Unexpected quote character at position {i + 1}. Quotes must enclose the whole field.");
                            return rangeCount;
                        }

                        state = ParseState.InQuotedField;
                    }
                    else if (c == _options.Delimiter)
                    {
                        ranges[rangeCount++] = new CsvFieldRange(fieldStart, i - fieldStart, false, false);
                        fieldStart = i + 1;
                    }
                    break;
                case ParseState.InQuotedField:
                    if (IsEscapeSequence(line, i))
                    {
                        i++;
                        needsUnescape |= line[i] == _options.QuoteChar;
                    }
                    else if (c == _options.QuoteChar)
                    {
                        state = ParseState.AfterQuote;
                    }

                    break;
                case ParseState.AfterQuote:
                    if (c == _options.Delimiter)
                    {
                        ranges[rangeCount++] = new CsvFieldRange(fieldStart, i - fieldStart, true, needsUnescape);
                        fieldStart = i + 1;
                        state = ParseState.Normal;
                        needsUnescape = false;
                    }
                    else
                    {
                        error = new CsvMappingError(recordIndex, lineNumber, rangeCount, $"Unexpected character '{c}' after closing quote at position {i + 1}.");
                        return rangeCount;
                    }
                    break;
            }
        }
        if (rangeCount < ranges.Length)
        {
            ranges[rangeCount++] = new CsvFieldRange(fieldStart, line.Length - fieldStart, state != ParseState.Normal, needsUnescape);
        }
        else
        {
            overflow = true;
        }

        return rangeCount;
    }

    private bool IsEscapeSequence(ReadOnlySpan<char> line, int i)
    {
        return line[i] == _options.EscapeChar && i + 1 < line.Length && (line[i + 1] == _options.QuoteChar || line[i + 1] == _options.EscapeChar);
    }

    private bool IsComment(ReadOnlySpan<char> span)
    {
        if (!_options.CommentCharacter.HasValue)
        {
            return false;
        }

        ReadOnlySpan<char> trimmed = span.TrimStart();

        return !trimmed.IsEmpty && trimmed[0] == _options.CommentCharacter.Value;
    }

    private bool IsComment(ReadOnlySequence<byte> record)
    {
        if (!_options.CommentCharacter.HasValue)
        {
            return false;
        }

        SequenceReader<byte> reader = new(record);
        reader.AdvancePastAny((byte)' ', (byte)'\t');

        return reader.IsNext((byte)_options.CommentCharacter.Value);
    }
}