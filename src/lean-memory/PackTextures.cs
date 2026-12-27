using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace LeanMemory
{
    /// <summary>
    /// Marks textures in a bundle as "stream mipmap levels", the box a mod's author can tick in Unity. Only those
    /// that Unity can work out the needed sharpness of: they are shown by ordinary models, and by nothing else.
    /// Whole songs that would be unpacked into memory are marked to stay compressed there, and be unpacked as they play.
    /// </summary>
    internal static class PackTextures
    {
        private const int Material = 21, Texture2D = 28, MeshRenderer = 23, SkinnedMeshRenderer = 137, MonoBehaviour = 114, AssetBundle = 142, AudioClip = 83;
        // Large, and they never point at a texture or material: GameObject, Transform, Mesh, Shader, AnimationClip.
        private static readonly HashSet<int> Ignored = new HashSet<int> { 1, 4, 43, 48, 74, AudioClip, AssetBundle };
        private const int SmallestSide = 512;
        private const int UnpackWhole = 0, KeepCompressed = 1, Vorbis = 1; // Unity's numbers for a sound's load type and format
        private const float ShortestSong = 60; // seconds; anything shorter may be an effect, which must start at once

        internal struct Result
        {
            public int Textures, Songs;
            public long Bytes, SongBytes;
        }

        /// <summary>
        /// Writes a marked copy of a bundle. Writes nothing if there is nothing to mark.
        /// Textures with a second copy for scripts are left alone.
        /// </summary>
        public static Result Mark(string source, string target)
        {
            var result = new Result();
            using (var pack = new PackFile(source))
            {
                foreach (PackFile.Entry entry in pack.Entries)
                    if ((entry.Flags & 4) != 0) MarkIn(new AssetTable(pack, entry), ref result); // 4: holds objects
                if (result.Textures + result.Songs > 0) pack.WriteTo(target);
            }
            return result;
        }

        private static void MarkIn(AssetTable assets, ref Result result)
        {
            var textures = new Dictionary<long, TextureFields>();
            var materials = new HashSet<long>();
            foreach (AssetTable.Item item in assets.Items)
            {
                if (item.Type.ClassId == Material) materials.Add(item.Id);
                if (item.Type.ClassId == AudioClip) MarkSong(assets, item, ref result);
                if (item.Type.ClassId != Texture2D) continue;
                TextureFields texture = TextureFields.Read(assets.Read(item, 512), item.Type.Fields);
                if (texture.StreamAt > 0 && !texture.Streamed && !texture.Readable && texture.Mips > 1
                    && Math.Min(texture.Width, texture.Height) >= SmallestSide
                    && item.Size < texture.Bytes) // its picture is in a file of its own, which Unity can read in parts
                {
                    texture.StreamAt += item.Offset;
                    textures[item.Id] = texture;
                }
            }
            if (textures.Count == 0) return;

            var refused = new HashSet<long>();                      // textures and materials something else shows
            var onModels = new HashSet<long>();                     // materials that a model wears
            var paint = new HashSet<long>();                        // textures of the game's paint schemes, which aircraft wear
            var wornBy = new List<KeyValuePair<long, long>>();      // texture, material
            foreach (AssetTable.Item item in assets.Items)
            {
                int kind = item.Type.ClassId;
                if (kind == Texture2D || Ignored.Contains(kind)) continue;
                byte[] data = assets.Read(item, item.Size);
                for (int at = 0; at + 12 <= data.Length; at += 4)
                {
                    // A reference within the file: 0, then the object's 64-bit id.
                    if (BitConverter.ToInt32(data, at) != 0) continue;
                    long id = BitConverter.ToInt64(data, at + 4);
                    if (materials.Contains(id))
                    {
                        if (kind == MeshRenderer || kind == SkinnedMeshRenderer) onModels.Add(id);
                        else if (kind != MonoBehaviour) refused.Add(id); // scripts swap materials on models
                    }
                    else if (textures.ContainsKey(id))
                    {
                        if (kind == Material) wornBy.Add(new KeyValuePair<long, long>(id, item.Id));
                        else if (item.Type.IsPaintScheme) paint.Add(id);
                        else refused.Add(id);
                    }
                }
            }

            ILookup<long, long> materialsOf = wornBy.ToLookup(pair => pair.Key, pair => pair.Value);
            foreach (KeyValuePair<long, TextureFields> entry in textures)
            {
                if (refused.Contains(entry.Key) || materialsOf[entry.Key].Any(refused.Contains)) continue;
                if (!paint.Contains(entry.Key) && !materialsOf[entry.Key].Any(onModels.Contains)) continue;
                TextureFields texture = entry.Value;
                assets.Pack.Change(texture.StreamAt, 1);
                result.Textures++;
                result.Bytes += texture.Bytes;
            }
        }

        private static void MarkSong(AssetTable assets, AssetTable.Item item, ref Result result)
        {
            byte[] data = assets.Read(item, item.Size);
            Dictionary<string, int> places = AssetTable.Places(data, item.Type.Fields, "m_Length");
            if (!places.TryGetValue("m_LoadType", out int loadType) || !places.TryGetValue("m_Length", out int length)
                || !places.TryGetValue("m_Channels", out int channels) || !places.TryGetValue("m_Frequency", out int frequency)
                || item.Type.Fields.Last().Name != "m_CompressionFormat") return; // another Unity version
            float seconds = BitConverter.ToSingle(data, length);
            if (BitConverter.ToInt32(data, loadType) != UnpackWhole || seconds < ShortestSong || BitConverter.ToInt32(data, data.Length - 4) != Vorbis) return;
            assets.Pack.Change(item.Offset + loadType, KeepCompressed);
            result.Songs++;
            result.SongBytes += (long)(seconds * BitConverter.ToInt32(data, frequency)) * BitConverter.ToInt32(data, channels) * 2;
        }

        /// <summary>The few fields needed from a texture, which stand before its picture.</summary>
        private struct TextureFields
        {
            public long StreamAt;
            public bool Streamed, Readable;
            public int Width, Height, Mips;
            public uint Bytes;

            /// <summary>StreamAt is 0 if this Unity version has no such field.</summary>
            public static TextureFields Read(byte[] data, List<AssetTable.Field> fields)
            {
                var texture = new TextureFields();
                Dictionary<string, int> places = AssetTable.Places(data, fields, "m_StreamingMipmaps");
                if (!places.TryGetValue("m_StreamingMipmaps", out int streamAt)) return texture;
                texture.StreamAt = streamAt;
                texture.Streamed = data[streamAt] != 0;
                texture.Width = BitConverter.ToInt32(data, places["m_Width"]);
                texture.Height = BitConverter.ToInt32(data, places["m_Height"]);
                texture.Bytes = BitConverter.ToUInt32(data, places["m_CompleteImageSize"]);
                texture.Mips = BitConverter.ToInt32(data, places["m_MipCount"]);
                texture.Readable = data[places["m_IsReadable"]] != 0;
                return texture;
            }
        }
    }

    /// <summary>The list of objects in a bundle's asset file, and where each one is.</summary>
    internal sealed class AssetTable
    {
        // Names that Unity keeps in a list of its own instead of the file. Only these matter here.
        private const uint SharedName = 0x80000000, StringType = 840, TextureName = 866;
        private const int AlignAfter = 0x4000, Unversioned = 22;

        internal struct Field
        {
            public string Name;
            public int Size;
            public bool IsText, Aligned;
        }

        internal sealed class Kind
        {
            public int ClassId;
            public List<Field> Fields; // the outermost ones
            public bool IsPaintScheme; // the game's LiveryData, whose picture goes on an aircraft
        }

        internal struct Item
        {
            public long Id, Offset; // from the start of the bundle's data
            public int Size;
            public Kind Type;
        }

        public readonly PackFile Pack;
        public readonly List<Item> Items = new List<Item>();

        public AssetTable(PackFile pack, PackFile.Entry entry)
        {
            Pack = pack;
            var header = new BigEndian(new MemoryStream(pack.Read(entry.Offset, 48)));
            header.Bytes(8);
            uint version = header.UInt32();
            if (version != Unversioned) throw new InvalidDataException("asset format " + version);
            header.UInt32();
            bool bigEndian = header.Bytes(4)[0] != 0;
            if (bigEndian) throw new InvalidDataException("not made for a PC");
            int metadataSize = header.Int32();
            header.Int64();
            long dataOffset = header.Int64();

            var reader = new BinaryReader(new MemoryStream(pack.Read(entry.Offset + 48, metadataSize)));
            while (reader.ReadByte() != 0) { } // Unity version
            reader.ReadInt32();                // platform
            if (!reader.ReadBoolean()) throw new InvalidDataException("no field names");
            var kinds = new Kind[reader.ReadInt32()];
            for (int i = 0; i < kinds.Length; i++) kinds[i] = ReadKind(reader);

            int count = reader.ReadInt32();
            for (int i = 0; i < count; i++)
            {
                // Aligned within the file, whose header of 48 bytes is a multiple of 4.
                reader.BaseStream.Position = (reader.BaseStream.Position + 3) & ~3L;
                Items.Add(new Item
                {
                    Id = reader.ReadInt64(),
                    Offset = entry.Offset + dataOffset + reader.ReadInt64(),
                    Size = reader.ReadInt32(),
                    Type = kinds[reader.ReadInt32()]
                });
            }
        }

        public byte[] Read(Item item, int most) => Pack.Read(item.Offset, Math.Min(most, item.Size));

        /// <summary>Where an object's fields start in its data, up to and including the one named last.</summary>
        public static Dictionary<string, int> Places(byte[] data, List<Field> fields, string last)
        {
            var places = new Dictionary<string, int>();
            int at = 0;
            foreach (Field field in fields)
            {
                places[field.Name] = at;
                if (field.Name == last) break;
                at += field.IsText ? 4 + BitConverter.ToInt32(data, at) : field.Size;
                if (field.IsText || field.Aligned) at = (at + 3) & ~3;
            }
            return places;
        }

        private static Kind ReadKind(BinaryReader reader)
        {
            var kind = new Kind { ClassId = reader.ReadInt32(), Fields = new List<Field>() };
            reader.ReadBoolean();
            reader.ReadInt16();
            if (kind.ClassId == 114) reader.ReadBytes(16); // the script's hash
            reader.ReadBytes(16);

            const int nodeSize = 32;
            int nodes = reader.ReadInt32(), textSize = reader.ReadInt32();
            byte[] table = reader.ReadBytes(nodes * nodeSize), text = reader.ReadBytes(textSize);
            for (int at = 0; at < table.Length; at += nodeSize)
            {
                if (table[at + 2] != 1) continue; // depth
                uint name = BitConverter.ToUInt32(table, at + 8);
                kind.Fields.Add(new Field
                {
                    Name = name == (SharedName | TextureName) ? "Texture" : (name & SharedName) != 0 ? "" : TextAt(text, (int)name),
                    IsText = BitConverter.ToUInt32(table, at + 4) == (SharedName | StringType),
                    Size = BitConverter.ToInt32(table, at + 12),
                    Aligned = (BitConverter.ToInt32(table, at + 20) & AlignAfter) != 0
                });
            }
            reader.ReadBytes(reader.ReadInt32() * 4); // the types this one depends on
            kind.IsPaintScheme = kind.ClassId == 114
                && new[] { "Texture", "Glossiness", "Colors" }.All(field => kind.Fields.Any(f => f.Name == field));
            return kind;
        }

        private static string TextAt(byte[] text, int start) => Encoding.UTF8.GetString(text, start, Array.IndexOf(text, (byte)0, start) - start);
    }
}
