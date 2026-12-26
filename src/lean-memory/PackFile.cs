using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace LeanMemory
{
    /// <summary>
    /// A Unity asset bundle on disk, stored in LZ4 or plain blocks as Blueprinter's cache keeps them. Reads any part
    /// of it by unpacking only the blocks it needs, and writes a copy with some bytes changed.
    /// </summary>
    internal sealed class PackFile : IDisposable
    {
        private const int CompressionMask = 0x3F, Lz4 = 2, Lz4Hc = 3, InfoAtEnd = 0x80, PaddedInfo = 0x200;

        private struct Block
        {
            public long FileOffset, Start;
            public int Packed, Size;
            public ushort Flags;
        }

        internal sealed class Entry
        {
            public string Path;
            public long Offset, Size;
            public uint Flags;
        }

        private readonly FileStream file;
        private readonly Dictionary<int, byte[]> changed = new Dictionary<int, byte[]>();
        private byte[] intro; // the header up to and including the engine revision
        private uint version, flags;
        private byte[] dataHash;
        private Block[] blocks;
        private int loadedIndex = -1;
        private byte[] loaded;

        public Entry[] Entries { get; private set; }

        public PackFile(string path)
        {
            file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 16);
            try { ReadHeader(); }
            catch { file.Dispose(); throw; }
        }

        public void Dispose() => file.Dispose();

        private void ReadHeader()
        {
            var reader = new BigEndian(file);
            if (reader.Text() != "UnityFS") throw new InvalidDataException("not a UnityFS file");
            version = reader.UInt32();
            if (version < 7 || version > 8) throw new InvalidDataException("bundle format " + version);
            reader.Text();
            reader.Text();
            int introLength = (int)file.Position;
            if (reader.Int64() != file.Length) throw new InvalidDataException("the file is not complete");
            int packedInfo = reader.Int32(), infoSize = reader.Int32();
            flags = reader.UInt32();
            Align(file);
            long afterHeader = file.Position;

            if ((flags & InfoAtEnd) != 0) file.Position = file.Length - packedInfo;
            byte[] info = Unpack(reader.Bytes(packedInfo), infoSize, (int)(flags & CompressionMask));
            if ((flags & InfoAtEnd) != 0) file.Position = afterHeader;
            if ((flags & PaddedInfo) != 0) Align(file);
            long data = file.Position;

            file.Position = 0;
            intro = reader.Bytes(introLength);

            var table = new BigEndian(new MemoryStream(info));
            dataHash = table.Bytes(16);
            blocks = new Block[table.Int32()];
            long start = 0;
            for (int i = 0; i < blocks.Length; i++)
            {
                blocks[i] = new Block { Size = table.Int32(), Packed = table.Int32(), Flags = table.UInt16(), FileOffset = data, Start = start };
                data += blocks[i].Packed;
                start += blocks[i].Size;
            }
            Entries = new Entry[table.Int32()];
            for (int i = 0; i < Entries.Length; i++)
                Entries[i] = new Entry { Offset = table.Int64(), Size = table.Int64(), Flags = table.UInt32(), Path = table.Text() };
        }

        /// <summary>Reads unpacked bytes; the position counts from the start of the bundle's data.</summary>
        public byte[] Read(long position, int count)
        {
            var result = new byte[count];
            int done = 0;
            for (int i = BlockAt(position); done < count; i++)
            {
                byte[] block = Load(i);
                int from = (int)(position + done - blocks[i].Start), length = Math.Min(count - done, block.Length - from);
                Buffer.BlockCopy(block, from, result, done, length);
                done += length;
            }
            return result;
        }

        public void Change(long position, byte value)
        {
            int index = BlockAt(position);
            if (!changed.TryGetValue(index, out byte[] block)) changed[index] = block = (byte[])Load(index).Clone();
            block[position - blocks[index].Start] = value;
            if (loadedIndex == index) loaded = block;
        }

        /// <summary>Writes the bundle with its changes. Unchanged blocks are copied as they are.</summary>
        public void WriteTo(string path)
        {
            var packed = new Dictionary<int, byte[]>();
            var written = (Block[])blocks.Clone();
            foreach (KeyValuePair<int, byte[]> change in changed)
            {
                byte[] small = LZ4.Pack(change.Value);
                bool smaller = small.Length < change.Value.Length;
                byte[] content = smaller ? small : change.Value;
                packed[change.Key] = content;
                written[change.Key].Packed = content.Length;
                written[change.Key].Flags = (ushort)(written[change.Key].Flags & ~CompressionMask | (smaller ? Lz4 : 0));
            }

            var info = new MemoryStream();
            var table = new BigEndian(info);
            info.Write(dataHash, 0, 16);
            table.Write((uint)written.Length);
            foreach (Block block in written)
            {
                table.Write((uint)block.Size);
                table.Write((uint)block.Packed);
                table.Write(block.Flags);
            }
            table.Write((uint)Entries.Length);
            foreach (Entry entry in Entries)
            {
                table.Write((ulong)entry.Offset);
                table.Write((ulong)entry.Size);
                table.Write(entry.Flags);
                table.Write(entry.Path);
            }
            byte[] infoBytes = info.ToArray(), packedInfo = LZ4.Pack(infoBytes);

            using (var output = new FileStream(path, FileMode.Create, FileAccess.ReadWrite, FileShare.None, 1 << 20))
            {
                var writer = new BigEndian(output);
                output.Write(intro, 0, intro.Length);
                long sizeAt = output.Position;
                writer.Write(0UL);
                writer.Write((uint)packedInfo.Length);
                writer.Write((uint)infoBytes.Length);
                writer.Write(flags & ~(uint)(CompressionMask | InfoAtEnd) | Lz4);
                Pad(output);
                output.Write(packedInfo, 0, packedInfo.Length);
                if ((flags & PaddedInfo) != 0) Pad(output);

                var buffer = new byte[1 << 20];
                for (int i = 0; i < blocks.Length; i++)
                {
                    if (packed.TryGetValue(i, out byte[] content))
                    {
                        output.Write(content, 0, content.Length);
                        continue;
                    }
                    file.Position = blocks[i].FileOffset;
                    for (int left = blocks[i].Packed; left > 0;)
                    {
                        int read = file.Read(buffer, 0, Math.Min(left, buffer.Length));
                        if (read == 0) throw new EndOfStreamException();
                        output.Write(buffer, 0, read);
                        left -= read;
                    }
                }
                long length = output.Position;
                output.Position = sizeAt;
                writer.Write((ulong)length);
            }
        }

        private int BlockAt(long position)
        {
            int low = 0, high = blocks.Length - 1;
            while (low < high)
            {
                int middle = (low + high + 1) / 2;
                if (blocks[middle].Start <= position) low = middle;
                else high = middle - 1;
            }
            return low;
        }

        private byte[] Load(int index)
        {
            if (index == loadedIndex) return loaded;
            if (!changed.TryGetValue(index, out byte[] block))
            {
                file.Position = blocks[index].FileOffset;
                block = Unpack(new BigEndian(file).Bytes(blocks[index].Packed), blocks[index].Size, blocks[index].Flags & CompressionMask);
            }
            loadedIndex = index;
            return loaded = block;
        }

        private static byte[] Unpack(byte[] packed, int size, int compression)
        {
            if (compression == 0) return packed;
            if (compression == Lz4 || compression == Lz4Hc) return LZ4.Unpack(packed, size);
            throw new InvalidDataException("compression " + compression);
        }

        private static void Align(Stream stream) => stream.Position = (stream.Position + 15) & ~15L;

        private static void Pad(Stream stream)
        {
            while ((stream.Position & 15) != 0) stream.WriteByte(0);
        }
    }

    /// <summary>The bundle format's outer layer stores numbers with the highest byte first.</summary>
    internal readonly struct BigEndian
    {
        private readonly Stream stream;

        public BigEndian(Stream stream) => this.stream = stream;

        public byte[] Bytes(int count)
        {
            var bytes = new byte[count];
            for (int done = 0; done < count;)
            {
                int read = stream.Read(bytes, done, count - done);
                if (read == 0) throw new EndOfStreamException();
                done += read;
            }
            return bytes;
        }

        private ulong Number(int size) => Bytes(size).Aggregate(0UL, (value, b) => value << 8 | b);

        public ushort UInt16() => (ushort)Number(2);
        public uint UInt32() => (uint)Number(4);
        public int Int32() => (int)Number(4);
        public long Int64() => (long)Number(8);

        public string Text()
        {
            var bytes = new List<byte>();
            for (int b; (b = stream.ReadByte()) != 0; bytes.Add((byte)b))
                if (b < 0 || bytes.Count > 4096) throw new InvalidDataException("unfinished text");
            return Encoding.UTF8.GetString(bytes.ToArray());
        }

        private void Write(ulong value, int size)
        {
            for (int shift = size * 8 - 8; shift >= 0; shift -= 8) stream.WriteByte((byte)(value >> shift));
        }

        public void Write(ushort value) => Write(value, 2);
        public void Write(uint value) => Write(value, 4);
        public void Write(ulong value) => Write(value, 8);

        public void Write(string value)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(value);
            stream.Write(bytes, 0, bytes.Length);
            stream.WriteByte(0);
        }
    }

    /// <summary>The LZ4 block format.</summary>
    internal static class LZ4
    {
        private const int MinMatch = 4, LastLiterals = 5, LastMatchStart = 12, HashBits = 14;

        public static byte[] Unpack(byte[] source, int size)
        {
            var target = new byte[size];
            int from = 0, to = 0;
            while (true)
            {
                int token = source[from++];
                int literals = Length(source, ref from, token >> 4);
                Buffer.BlockCopy(source, from, target, to, literals);
                from += literals;
                to += literals;
                if (from >= source.Length) break;

                int distance = source[from] | source[from + 1] << 8;
                from += 2;
                int match = Length(source, ref from, token & 15) + MinMatch;
                if (distance == 0 || distance > to) throw new InvalidDataException("damaged LZ4 block");
                if (distance >= match) Buffer.BlockCopy(target, to - distance, target, to, match);
                else for (int i = 0; i < match; i++) target[to + i] = target[to + i - distance];
                to += match;
            }
            if (to != size) throw new InvalidDataException("damaged LZ4 block");
            return target;
        }

        private static int Length(byte[] source, ref int from, int start)
        {
            if (start < 15) return start;
            int more;
            do start += more = source[from++];
            while (more == 255);
            return start;
        }

        public static byte[] Pack(byte[] source)
        {
            var output = new MemoryStream(source.Length);
            var seen = new int[1 << HashBits]; // position + 1 of the last four bytes with this hash
            int anchor = 0;
            for (int at = 0; at <= source.Length - LastMatchStart;)
            {
                uint four = BitConverter.ToUInt32(source, at);
                int hash = (int)(four * 2654435761u >> 32 - HashBits);
                int before = seen[hash] - 1;
                seen[hash] = at + 1;
                if (before < 0 || at - before > ushort.MaxValue || BitConverter.ToUInt32(source, before) != four)
                {
                    at++;
                    continue;
                }
                int match = MinMatch;
                while (at + match < source.Length - LastLiterals && source[before + match] == source[at + match]) match++;
                Sequence(output, source, anchor, at - anchor, at - before, match);
                anchor = at += match;
            }
            Sequence(output, source, anchor, source.Length - anchor, 0, 0);
            return output.ToArray();
        }

        // A match of 0 is the end of the block, which has literals only.
        private static void Sequence(Stream output, byte[] source, int start, int literals, int distance, int match)
        {
            int extra = match == 0 ? 0 : match - MinMatch;
            output.WriteByte((byte)(Math.Min(literals, 15) << 4 | Math.Min(extra, 15)));
            More(output, literals);
            output.Write(source, start, literals);
            if (match == 0) return;
            output.WriteByte((byte)distance);
            output.WriteByte((byte)(distance >> 8));
            More(output, extra);
        }

        private static void More(Stream output, int length)
        {
            if (length < 15) return;
            for (length -= 15; length >= 255; length -= 255) output.WriteByte(255);
            output.WriteByte((byte)length);
        }
    }
}
