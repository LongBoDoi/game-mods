using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace LevelBrowser
{
    /// <summary>
    /// Reads, straight from a level set's info bundle file, which picture each level uses as its
    /// screenshot: scene name → the bundle path of that picture. With DIYLevel FastInit the levels
    /// in the menu are stand-ins without pictures, and loading a real level info would also load
    /// its recipes and music. This reads only the bytes it needs, so the picture alone can be
    /// loaded later. No Unity here, so tests can run it on any bundle.
    /// Handles UnityFS bundles (Unity 2017) stored raw or with LZ4; LZMA ones give no pictures.
    /// </summary>
    internal static class BundleIndex
    {
        internal static Dictionary<string, string> ScreenshotPaths(string bundleFile)
        {
            var result = new Dictionary<string, string>();
            using (var file = new FileStream(bundleFile, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                var data = new BlockData(file);
                long start, size;
                if (!data.SerializedFile(out start, out size)) return result;
                ReadLevels(new Reader(data, start, size), result);
            }
            return result;
        }

        private static void ReadLevels(Reader file, Dictionary<string, string> result)
        {
            // SerializedFile header: big-endian, then metadata in the file's own byte order.
            file.BigEndian = true;
            file.Pos = 8;
            uint version = file.U32();
            long dataOffset = file.U32();
            if (version < 14 || version > 17) throw new FormatException("serialized file version " + version);
            file.BigEndian = file.U8() != 0;
            file.Pos += 3;
            file.CString();
            file.I32();
            bool typeTree = file.U8() != 0;
            int typeCount = file.I32();
            var classes = new int[typeCount];
            for (int i = 0; i < typeCount; i++)
            {
                int classId = file.I32();
                classes[i] = classId;
                file.Pos += 1 + 2;                          // stripped flag, script type index
                if (classId == 114 || classId < 0) file.Pos += 16;   // script hash
                file.Pos += 16;                             // type hash
                if (typeTree)
                {
                    int nodes = file.I32(), strings = file.I32();
                    file.Pos += nodes * 24L + strings;
                }
            }
            int objectCount = file.I32();
            var behaviours = new List<long[]>();
            long[] bundleObject = null;
            for (int i = 0; i < objectCount; i++)
            {
                file.Align();
                long pathId = file.I64();
                long byteStart = file.U32(), byteSize = file.U32();
                int type = file.I32();
                int classId = type >= 0 && type < classes.Length ? classes[type] : type;
                var entry = new[] { pathId, dataOffset + byteStart, byteSize };
                if (classId == 114) behaviours.Add(entry);
                else if (classId == 142) bundleObject = entry;
            }
            if (bundleObject == null) return;

            var pathById = new Dictionary<long, string>();
            file.Pos = bundleObject[1];
            file.AlignedString();                           // m_Name
            int preload = file.Count(12);                   // m_PreloadTable
            file.Pos += preload * 12L;
            int containers = file.Count(24);
            for (int i = 0; i < containers; i++)
            {
                string path = file.AlignedString();
                file.Pos += 8;                              // preload index and size
                int fileId = file.I32();
                long pathId = file.I64();
                if (fileId == 0 && !pathById.ContainsKey(pathId)) pathById[pathId] = path;
            }

            foreach (long[] behaviour in behaviours)
            {
                // LevelInfoSO: MonoBehaviour fields, then levelName, levelNameZH, screenshot, sceneName.
                try
                {
                    file.Pos = behaviour[1];
                    file.Pos += 12 + 4 + 12;                // m_GameObject, m_Enabled, m_Script
                    file.AlignedString();
                    file.AlignedString();
                    file.AlignedString();
                    int fileId = file.I32();
                    long screenshot = file.I64();
                    string scene = file.AlignedString();
                    if (file.Pos > behaviour[1] + behaviour[2] || scene.Length == 0) continue;
                    string path;
                    if (fileId == 0 && screenshot != 0 && pathById.TryGetValue(screenshot, out path)) result[scene] = path;
                }
                catch (FormatException) { }
                catch (EndOfStreamException) { }
            }
        }

        /// <summary>Little reader over a window of <see cref="BlockData"/>.</summary>
        private sealed class Reader
        {
            private readonly BlockData data;
            private readonly long start, size;
            private readonly byte[] buffer = new byte[8];
            internal long Pos;
            internal bool BigEndian;

            internal Reader(BlockData data, long start, long size) { this.data = data; this.start = start; this.size = size; }

            private byte[] Take(int count)
            {
                if (count < 0 || Pos + count > size) throw new EndOfStreamException();
                byte[] into = count <= buffer.Length ? buffer : new byte[count];
                data.Read(start + Pos, into, count);
                Pos += count;
                return into;
            }

            private ulong Number(int count)
            {
                byte[] b = Take(count);
                ulong value = 0;
                for (int i = 0; i < count; i++) value |= (ulong)b[BigEndian ? count - 1 - i : i] << (8 * i);
                return value;
            }

            internal byte U8() { return Take(1)[0]; }
            internal uint U32() { return (uint)Number(4); }
            internal int I32() { return (int)Number(4); }
            internal long I64() { return (long)Number(8); }
            internal void Align() { Pos = (Pos + 3) & ~3L; }

            /// <summary>An array length, checked against what is left so a wrong guess fails fast.</summary>
            internal int Count(int minItemSize)
            {
                int count = I32();
                if (count < 0 || (long)count * minItemSize > size - Pos) throw new FormatException("bad count");
                return count;
            }

            internal string AlignedString()
            {
                int length = Count(1);
                if (length > 4096) throw new FormatException("long string");
                string text = Encoding.UTF8.GetString(Take(length), 0, length);
                Align();
                return text;
            }

            internal string CString()
            {
                var bytes = new List<byte>();
                for (byte b; (b = U8()) != 0 && bytes.Count < 256;) bytes.Add(b);
                return Encoding.UTF8.GetString(bytes.ToArray());
            }
        }

        /// <summary>The uncompressed contents of a UnityFS bundle, decompressing only the blocks read.</summary>
        private sealed class BlockData
        {
            private readonly Stream file;
            private readonly List<long[]> blocks = new List<long[]>();   // offset, size, file offset, stored size, compression
            private readonly List<KeyValuePair<long, long>> nodes = new List<KeyValuePair<long, long>>();
            private int cachedBlock = -1;
            private byte[] cached;

            internal BlockData(Stream file)
            {
                this.file = file;
                var head = new BinaryReader(file);
                if (ReadCString(head) != "UnityFS") throw new FormatException("not a UnityFS bundle");
                BE32(head);
                ReadCString(head);
                ReadCString(head);
                BE64(head);
                int storedInfo = (int)BE32(head), infoSize = (int)BE32(head);
                uint flags = BE32(head);
                long infoAt = (flags & 0x80) != 0 ? file.Length - storedInfo : file.Position;
                long dataAt = (flags & 0x80) != 0 ? file.Position : file.Position + storedInfo;
                file.Position = infoAt;
                byte[] info = Unpack(head.ReadBytes(storedInfo), infoSize, (int)(flags & 0x3F));
                var reader = new BinaryReader(new MemoryStream(info));
                reader.ReadBytes(16);
                int blockCount = (int)BE32(reader);
                long offset = 0, stored = dataAt;
                for (int i = 0; i < blockCount; i++)
                {
                    long size = BE32(reader), packed = BE32(reader);
                    int blockFlags = BE16(reader);
                    blocks.Add(new[] { offset, size, stored, packed, blockFlags & 0x3F });
                    offset += size;
                    stored += packed;
                }
                int nodeCount = (int)BE32(reader);
                for (int i = 0; i < nodeCount; i++)
                {
                    long at = BE64(reader), size = BE64(reader);
                    uint nodeFlags = BE32(reader);
                    string name = ReadCString(reader);
                    if ((nodeFlags & 4) != 0 || !name.EndsWith(".resS", StringComparison.Ordinal) && !name.EndsWith(".resource", StringComparison.Ordinal))
                    {
                        nodes.Add(new KeyValuePair<long, long>(at, size));
                    }
                }
            }

            internal bool SerializedFile(out long start, out long size)
            {
                start = size = 0;
                if (nodes.Count == 0) return false;
                start = nodes[0].Key;
                size = nodes[0].Value;
                return true;
            }

            internal void Read(long at, byte[] into, int count)
            {
                int done = 0;
                while (done < count)
                {
                    int index = BlockAt(at + done);
                    long[] block = blocks[index];
                    int from = (int)(at + done - block[0]);
                    int take = (int)Math.Min(count - done, block[1] - from);
                    if (block[4] == 0)
                    {
                        file.Position = block[2] + from;
                        if (ReadFully(file, into, done, take) != take) throw new EndOfStreamException();
                    }
                    else
                    {
                        if (cachedBlock != index)
                        {
                            file.Position = block[2];
                            var packed = new byte[block[3]];
                            if (ReadFully(file, packed, 0, packed.Length) != packed.Length) throw new EndOfStreamException();
                            cached = Unpack(packed, (int)block[1], (int)block[4]);
                            cachedBlock = index;
                        }
                        Buffer.BlockCopy(cached, from, into, done, take);
                    }
                    done += take;
                }
            }

            private int BlockAt(long at)
            {
                int low = 0, high = blocks.Count - 1;
                while (low <= high)
                {
                    int mid = (low + high) / 2;
                    if (at < blocks[mid][0]) high = mid - 1;
                    else if (at >= blocks[mid][0] + blocks[mid][1]) low = mid + 1;
                    else return mid;
                }
                throw new EndOfStreamException();
            }

            private static int ReadFully(Stream stream, byte[] into, int offset, int count)
            {
                int total = 0;
                for (int n; total < count && (n = stream.Read(into, offset + total, count - total)) > 0;) total += n;
                return total;
            }

            private static byte[] Unpack(byte[] packed, int size, int compression)
            {
                if (compression == 0) return packed;
                if (compression == 2 || compression == 3) return Lz4(packed, size);
                throw new FormatException("unsupported compression " + compression);
            }

            /// <summary>LZ4 block format, as Unity writes chunks.</summary>
            internal static byte[] Lz4(byte[] src, int size)
            {
                var dst = new byte[size];
                int s = 0, d = 0;
                while (s < src.Length)
                {
                    int token = src[s++];
                    int literals = token >> 4;
                    if (literals == 15) for (int b = 255; b == 255 && s < src.Length;) literals += b = src[s++];
                    if (s + literals > src.Length || d + literals > size) throw new FormatException("lz4 literals");
                    Buffer.BlockCopy(src, s, dst, d, literals);
                    s += literals;
                    d += literals;
                    if (s >= src.Length) break;
                    int back = src[s] | src[s + 1] << 8;
                    s += 2;
                    int match = (token & 15) + 4;
                    if ((token & 15) == 15) for (int b = 255; b == 255 && s < src.Length;) match += b = src[s++];
                    if (back == 0 || back > d || d + match > size) throw new FormatException("lz4 match");
                    for (int i = 0; i < match; i++, d++) dst[d] = dst[d - back];
                }
                if (d != size) throw new FormatException("lz4 size");
                return dst;
            }

            private static string ReadCString(BinaryReader reader)
            {
                var bytes = new List<byte>();
                for (byte b; (b = reader.ReadByte()) != 0 && bytes.Count < 1024;) bytes.Add(b);
                return Encoding.UTF8.GetString(bytes.ToArray());
            }

            private static uint BE32(BinaryReader r) { byte[] b = r.ReadBytes(4); if (b.Length < 4) throw new EndOfStreamException(); return (uint)(b[0] << 24 | b[1] << 16 | b[2] << 8 | b[3]); }
            private static int BE16(BinaryReader r) { byte[] b = r.ReadBytes(2); if (b.Length < 2) throw new EndOfStreamException(); return b[0] << 8 | b[1]; }
            private static long BE64(BinaryReader r) { return (long)BE32(r) << 32 | BE32(r); }
        }
    }
}
