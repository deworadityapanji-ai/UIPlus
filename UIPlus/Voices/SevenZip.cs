using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace UIPlus.Voices;

/// <summary>
/// Reads a .7z archive held in memory. The voice packs are published in that format, and neither the game
/// nor .NET can open it. Covers what 7-Zip writes for plain files: LZMA, LZMA2, stored and Delta-filtered
/// data; anything else is refused. The format is documented in the public domain 7-Zip source (7zFormat.txt).
/// </summary>
internal static class SevenZip
{
    private const long MaxUnpacked = 512L * 1024 * 1024;

    private sealed class Coder { internal ulong Id; internal byte[] Props = Array.Empty<byte>(); }

    private sealed class Folder
    {
        internal readonly List<Coder> Coders = new();   // in the order they unpack
        internal long[] Sizes;                           // unpacked size after each coder, same order
        internal int Files = 1;
        internal bool FilterFirst;                       // how the archive lists them
        internal long Size => Sizes[Sizes.Length - 1];
    }

    private sealed class Streams
    {
        internal long PackPosition;
        internal long[] PackSizes = Array.Empty<long>();
        internal readonly List<Folder> Folders = new();
        internal readonly List<long> FileSizes = new();
    }

    /// <summary>Every file in the archive with its contents; folders are left out.</summary>
    internal static List<(string Path, byte[] Data)> Read(byte[] archive)
    {
        byte[] signature = { 0x37, 0x7A, 0xBC, 0xAF, 0x27, 0x1C };
        for (int i = 0; i < signature.Length; i++)
            if (archive.Length < 32 || archive[i] != signature[i]) throw new InvalidDataException("not a .7z file");
        long at = 32 + BitConverter.ToInt64(archive, 12), length = BitConverter.ToInt64(archive, 20);
        if (at < 32 || length <= 0 || length > int.MaxValue || at + length > archive.Length) throw new InvalidDataException("the .7z file is cut short");
        var header = new Reader(archive, (int)at, (int)(at + length));

        int kind = header.Byte();
        while (kind == 0x17)   // the header itself is packed
        {
            Streams packed = ReadStreams(header);
            byte[] unpacked = Unpack(archive, packed, 0, 32 + packed.PackPosition);
            header = new Reader(unpacked, 0, unpacked.Length);
            kind = header.Byte();
        }
        if (kind != 0x01) throw new InvalidDataException("unknown .7z header");
        return ReadFiles(archive, header);
    }

    private static List<(string, byte[])> ReadFiles(byte[] archive, Reader header)
    {
        var result = new List<(string, byte[])>();
        Streams streams = new();
        int id = header.Byte();
        if (id == 0x02) throw new NotSupportedException("this .7z has archive properties");
        if (id == 0x04) { streams = ReadStreams(header); id = header.Byte(); }
        if (id != 0x05) return result;

        int count = header.Int();
        var names = new string[count];
        bool[] empty = new bool[count];
        while ((id = header.Byte()) != 0)
        {
            int end = header.Int() + header.At;
            if (id == 0x0E) empty = header.Bits(count);
            else if (id == 0x11)
            {
                if (header.Byte() != 0) throw new NotSupportedException("external names");
                for (int i = 0; i < count; i++) names[i] = header.Name();
            }
            header.At = end;
        }

        int file = 0, size = 0;
        long pack = 32 + streams.PackPosition;
        for (int f = 0; f < streams.Folders.Count; f++)
        {
            byte[] data = Unpack(archive, streams, f, pack);
            pack += streams.PackSizes[f];
            int from = 0;
            for (int n = 0; n < streams.Folders[f].Files; n++, file++)
            {
                while (file < count && empty[file]) file++;
                if (file >= count) throw new InvalidDataException("more data than files");
                var bytes = new byte[streams.FileSizes[size++]];
                Array.Copy(data, from, bytes, 0, bytes.Length);
                from += bytes.Length;
                result.Add((names[file] ?? "", bytes));
            }
        }
        return result;
    }

    private static Streams ReadStreams(Reader r)
    {
        var s = new Streams();
        int id;
        bool sized = false;
        while ((id = r.Byte()) != 0)
        {
            if (id == 0x06)
            {
                s.PackPosition = r.Number();
                int count = r.Int();
                while ((id = r.Byte()) != 0)
                {
                    if (id == 0x09) { s.PackSizes = new long[count]; for (int i = 0; i < count; i++) s.PackSizes[i] = r.Number(); }
                    else if (id == 0x0A) r.SkipDigests(count);
                    else throw new InvalidDataException("unknown pack property");
                }
            }
            else if (id == 0x07)
            {
                if (r.Byte() != 0x0B) throw new InvalidDataException("no folders");
                int count = r.Int();
                if (r.Byte() != 0) throw new NotSupportedException("external folders");
                for (int i = 0; i < count; i++) s.Folders.Add(ReadFolder(r));
                if (r.Byte() != 0x0C) throw new InvalidDataException("no sizes");
                foreach (Folder folder in s.Folders)
                {
                    folder.Sizes = new long[folder.Coders.Count];
                    for (int i = 0; i < folder.Sizes.Length; i++) folder.Sizes[i] = r.Number();
                    if (folder.FilterFirst) Array.Reverse(folder.Sizes);
                }
                while ((id = r.Byte()) != 0)
                    if (id == 0x0A) r.SkipDigests(count);
                    else throw new InvalidDataException("unknown folder property");
            }
            else if (id == 0x08) { ReadFileSizes(r, s); sized = true; }
            else throw new InvalidDataException("unknown stream property");
        }
        if (!sized) foreach (Folder folder in s.Folders) s.FileSizes.Add(folder.Size);
        if (s.PackSizes.Length != s.Folders.Count) throw new NotSupportedException("split folders");
        return s;
    }

    private static Folder ReadFolder(Reader r)
    {
        var folder = new Folder();
        int coders = r.Int();
        for (int i = 0; i < coders; i++)
        {
            int flags = r.Byte();
            if ((flags & 0x90) != 0) throw new NotSupportedException("this kind of .7z compression");
            var coder = new Coder();
            for (int n = flags & 0x0F; n > 0; n--) coder.Id = coder.Id << 8 | (uint)r.Byte();
            if ((flags & 0x20) != 0) coder.Props = r.Bytes(r.Int());
            folder.Coders.Add(coder);
        }
        // Compression and at most one filter, listed either way round: each link says whose output is whose input.
        if (coders is < 1 or > 2) throw new NotSupportedException("this many .7z filters");
        if (coders == 2)
        {
            int into = r.Int(), from = r.Int();
            if (into + from != 1) throw new InvalidDataException("bad .7z filters");
            folder.FilterFirst = into == 0;
            if (folder.FilterFirst) folder.Coders.Reverse();
        }
        return folder;
    }

    private static void ReadFileSizes(Reader r, Streams s)
    {
        int id = r.Byte();
        if (id == 0x0D)
        {
            foreach (Folder folder in s.Folders) folder.Files = r.Int();
            id = r.Byte();
        }
        foreach (Folder folder in s.Folders)
        {
            long left = folder.Size;
            for (int i = 0; i < folder.Files - 1; i++)
            {
                if (id != 0x09) throw new InvalidDataException("no file sizes");
                long size = r.Number();
                left -= size;
                if (left < 0) throw new InvalidDataException("bad file sizes");
                s.FileSizes.Add(size);
            }
            if (folder.Files > 0) s.FileSizes.Add(left);
        }
        if (id == 0x09) id = r.Byte();
        // Checksums come last and are not used: a pack's own checksum is verified before it gets here.
        if (id == 0x0A)
        {
            int count = 0;
            foreach (Folder folder in s.Folders) count += folder.Files;
            r.SkipDigests(count);
            id = r.Byte();
        }
        if (id != 0) throw new InvalidDataException("unknown file property");
    }

    private static byte[] Unpack(byte[] archive, Streams streams, int index, long at)
    {
        Folder folder = streams.Folders[index];
        long length = streams.PackSizes[index];
        if (at < 0 || length < 0 || at + length > archive.Length || folder.Size < 0 || folder.Size > MaxUnpacked)
            throw new InvalidDataException("bad .7z sizes");
        byte[] data = null;
        for (int i = 0; i < folder.Coders.Count; i++)
        {
            Coder coder = folder.Coders[i];
            if (i > 0)
            {
                if (coder.Id != 0x03) throw new NotSupportedException($"the .7z filter {coder.Id:X}");
                int distance = coder.Props.Length > 0 ? coder.Props[0] + 1 : 1;
                for (int n = distance; n < data.Length; n++) data[n] += data[n - distance];
                continue;
            }
            data = new byte[folder.Sizes[i]];
            switch (coder.Id)
            {
                case 0x00: Array.Copy(archive, at, data, 0, data.Length); break;
                case 0x030101: new Lzma(archive, (int)at, (int)(at + length), data).DecodeLzma(coder.Props[0]); break;
                case 0x21: new Lzma(archive, (int)at, (int)(at + length), data).DecodeLzma2(); break;
                default: throw new NotSupportedException($"the .7z compression {coder.Id:X}");
            }
        }
        return data;
    }

    // The header's numbers, flags and names.
    private sealed class Reader
    {
        private readonly byte[] _data;
        private readonly int _end;
        internal int At;

        internal Reader(byte[] data, int from, int end) { _data = data; At = from; _end = end; }

        internal int Byte() => At >= 0 && At < _end ? _data[At++] : throw new InvalidDataException("the .7z header is cut short");

        internal long Number()
        {
            int first = Byte(), mask = 0x80;
            ulong value = 0;
            for (int i = 0; i < 8; i++, mask >>= 1)
            {
                if ((first & mask) == 0) return (long)(value | (ulong)(first & (mask - 1)) << (8 * i));
                value |= (ulong)Byte() << (8 * i);
            }
            return (long)value;
        }

        internal int Int()
        {
            long value = Number();
            return value >= 0 && value <= int.MaxValue / 2 ? (int)value : throw new InvalidDataException("bad .7z number");
        }

        internal byte[] Bytes(int count)
        {
            if (count > _end - At) throw new InvalidDataException("the .7z header is cut short");
            var bytes = new byte[count];
            Array.Copy(_data, At, bytes, 0, count);
            At += count;
            return bytes;
        }

        internal bool[] Bits(int count)
        {
            if (count > (_end - At) * 8L) throw new InvalidDataException("the .7z header is cut short");
            var bits = new bool[count];
            for (int i = 0, value = 0; i < count; i++)
            {
                if (i % 8 == 0) value = Byte();
                bits[i] = (value & 0x80 >> i % 8) != 0;
            }
            return bits;
        }

        internal void SkipDigests(int count)
        {
            int defined = count;
            if (Byte() == 0) { defined = 0; foreach (bool bit in Bits(count)) if (bit) defined++; }
            At += defined * 4;
        }

        internal string Name()
        {
            var name = new StringBuilder();
            for (;;)
            {
                char c = (char)(Byte() | Byte() << 8);
                if (c == 0) return name.ToString();
                name.Append(c);
            }
        }
    }

    // LZMA and LZMA2. The whole output is one array, which doubles as the dictionary.
    private sealed class Lzma
    {
        private readonly byte[] _in, _out;
        private readonly int _end;
        private int _at, _written, _lc, _lp, _pb, _state;
        private uint _range, _code;
        private int _rep0, _rep1, _rep2, _rep3;
        private ushort[] _literal;
        private readonly ushort[] _match = new ushort[192], _rep = new ushort[12], _repG0 = new ushort[12],
            _repG1 = new ushort[12], _repG2 = new ushort[12], _rep0Long = new ushort[192],
            _slot = new ushort[256], _special = new ushort[128], _align = new ushort[16];
        private readonly ushort[] _length = new ushort[514], _repLength = new ushort[514];

        internal Lzma(byte[] input, int from, int end, byte[] output) { _in = input; _at = from; _end = end; _out = output; }

        internal void DecodeLzma(int props)
        {
            SetProps(props);
            ResetState();
            StartRange();
            Decode(_out.Length);
        }

        internal void DecodeLzma2()
        {
            while (true)
            {
                int control = Next();
                if (control == 0) break;
                if (control < 0x80)
                {
                    if (control > 2) throw new InvalidDataException("bad LZMA2 data");
                    int size = (Next() << 8 | Next()) + 1;
                    if (size > _end - _at || size > _out.Length - _written) throw new InvalidDataException("bad LZMA2 data");
                    Array.Copy(_in, _at, _out, _written, size);
                    _at += size;
                    _written += size;
                    continue;
                }
                int unpacked = ((control & 0x1F) << 16 | Next() << 8 | Next()) + 1;
                int packed = (Next() << 8 | Next()) + 1;
                int reset = control >> 5 & 3;
                if (reset >= 2) SetProps(Next());
                if (reset >= 1) ResetState();
                int next = _at + packed;
                StartRange();
                if (unpacked > _out.Length - _written) throw new InvalidDataException("bad LZMA2 data");
                Decode(_written + unpacked);
                _at = next;
            }
            if (_written != _out.Length) throw new InvalidDataException("the .7z data is cut short");
        }

        private int Next() => _at < _end ? _in[_at++] : throw new InvalidDataException("the .7z data is cut short");

        private void SetProps(int props)
        {
            if (props >= 225) throw new InvalidDataException("bad LZMA settings");
            _lc = props % 9;
            _lp = props / 9 % 5;
            _pb = props / 45;
            _literal = new ushort[0x300 << (_lc + _lp)];
        }

        private void ResetState()
        {
            if (_literal == null) throw new InvalidDataException("bad LZMA2 data");
            foreach (ushort[] table in new[] { _literal, _match, _rep, _repG0, _repG1, _repG2, _rep0Long, _slot, _special, _align, _length, _repLength })
                for (int i = 0; i < table.Length; i++) table[i] = 1024;
            _state = _rep0 = _rep1 = _rep2 = _rep3 = 0;
        }

        private void StartRange()
        {
            Next();
            _range = uint.MaxValue;
            _code = 0;
            for (int i = 0; i < 4; i++) _code = _code << 8 | (uint)Next();
        }

        private int Bit(ushort[] table, int index)
        {
            uint bound = (_range >> 11) * table[index];
            int bit;
            if (_code < bound)
            {
                _range = bound;
                table[index] += (ushort)(2048 - table[index] >> 5);
                bit = 0;
            }
            else
            {
                _range -= bound;
                _code -= bound;
                table[index] -= (ushort)(table[index] >> 5);
                bit = 1;
            }
            if (_range < 1u << 24) { _range <<= 8; _code = _code << 8 | (uint)Next(); }
            return bit;
        }

        private int Direct(int count)
        {
            int value = 0;
            for (; count > 0; count--)
            {
                _range >>= 1;
                int bit = _code >= _range ? 1 : 0;
                if (bit == 1) _code -= _range;
                value = value << 1 | bit;
                if (_range < 1u << 24) { _range <<= 8; _code = _code << 8 | (uint)Next(); }
            }
            return value;
        }

        private int Tree(ushort[] table, int from, int bits)
        {
            int node = 1;
            for (int i = 0; i < bits; i++) node = node << 1 | Bit(table, from + node);
            return node - (1 << bits);
        }

        private int ReverseTree(ushort[] table, int from, int bits)
        {
            int node = 1, value = 0;
            for (int i = 0; i < bits; i++)
            {
                int bit = Bit(table, from + node);
                node = node << 1 | bit;
                value |= bit << i;
            }
            return value;
        }

        // 0: choice, 1: second choice, 2..: low, then middle (8 per position), then high.
        private int Length(ushort[] table, int position)
        {
            if (Bit(table, 0) == 0) return 2 + Tree(table, 2 + position * 8, 3);
            if (Bit(table, 1) == 0) return 10 + Tree(table, 130 + position * 8, 3);
            return 18 + Tree(table, 258, 8);
        }

        private void Decode(int until)
        {
            while (_written < until)
            {
                int position = _written & (1 << _pb) - 1;
                if (Bit(_match, _state * 16 + position) == 0) { Literal(); continue; }
                int length;
                if (Bit(_rep, _state) == 0)
                {
                    _rep3 = _rep2;
                    _rep2 = _rep1;
                    _rep1 = _rep0;
                    length = Length(_length, position);
                    _state = _state < 7 ? 7 : 10;
                    _rep0 = Distance(length);
                }
                else
                {
                    if (Bit(_repG0, _state) == 0)
                    {
                        if (Bit(_rep0Long, _state * 16 + position) == 0)
                        {
                            _state = _state < 7 ? 9 : 11;
                            Copy(1, until);
                            continue;
                        }
                    }
                    else
                    {
                        int distance;
                        if (Bit(_repG1, _state) == 0) distance = _rep1;
                        else
                        {
                            if (Bit(_repG2, _state) == 0) distance = _rep2;
                            else { distance = _rep3; _rep3 = _rep2; }
                            _rep2 = _rep1;
                        }
                        _rep1 = _rep0;
                        _rep0 = distance;
                    }
                    length = Length(_repLength, position);
                    _state = _state < 7 ? 8 : 11;
                }
                Copy(length, until);
            }
        }

        private void Literal()
        {
            int previous = _written > 0 ? _out[_written - 1] : 0;
            int from = 0x300 * (((_written & (1 << _lp) - 1) << _lc) + (previous >> 8 - _lc));
            int symbol = 1;
            if (_state >= 7)
            {
                if (_rep0 < 0 || _rep0 >= _written) throw new InvalidDataException("bad LZMA data");
                int match = _out[_written - _rep0 - 1];
                do
                {
                    int matchBit = match >> 7 & 1;
                    match <<= 1;
                    int bit = Bit(_literal, from + ((1 + matchBit) << 8) + symbol);
                    symbol = symbol << 1 | bit;
                    if (matchBit != bit) break;
                }
                while (symbol < 0x100);
            }
            while (symbol < 0x100) symbol = symbol << 1 | Bit(_literal, from + symbol);
            _out[_written++] = (byte)symbol;
            _state = _state < 4 ? 0 : _state < 10 ? _state - 3 : _state - 6;
        }

        private int Distance(int length)
        {
            int slot = Tree(_slot, Math.Min(length - 2, 3) * 64, 6);
            if (slot < 4) return slot;
            int bits = (slot >> 1) - 1;
            int distance = (2 | slot & 1) << bits;
            if (slot < 14) return distance + ReverseTree(_special, distance - slot, bits);
            return distance + (Direct(bits - 4) << 4) + ReverseTree(_align, 0, 4);
        }

        private void Copy(int length, int until)
        {
            if (_rep0 < 0 || _rep0 >= _written || length > until - _written) throw new InvalidDataException("bad LZMA data");
            for (int from = _written - _rep0 - 1; length > 0; length--) _out[_written++] = _out[from++];
        }
    }
}
