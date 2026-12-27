using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace FastStart
{
    /// <summary>
    /// The Poeing pack keeps its three planes as 115 MB of numbers inside its DLL, and reads them one by one: about 28
    /// million calls through the file's stream, about 1.5 s of every start. This reader takes them straight from the DLL,
    /// which is in memory already. It gives the same numbers.
    /// </summary>
    internal static class ModelReader
    {
        /// <summary>Called when all plugins have loaded, which is before the planes are built.</summary>
        public static void Install()
        {
            Type model = AccessTools.TypeByName("PoeingPack.Model");
            if (model == null) return; // not installed
            ConstructorInfo load = AccessTools.GetDeclaredConstructors(model, false).Single(c => c.GetParameters().Length == 3);
            new Harmony("tanged123.faststart.modelreader").Patch(load, transpiler: Patcher.Method(typeof(ModelReader), nameof(UseDirectReader)));
        }

        private static IEnumerable<CodeInstruction> UseDirectReader(IEnumerable<CodeInstruction> code)
        {
            ConstructorInfo usual = AccessTools.Constructor(typeof(BinaryReader), new[] { typeof(Stream) });
            foreach (CodeInstruction instruction in code)
            {
                if (instruction.opcode == OpCodes.Newobj && Equals(instruction.operand, usual))
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = AccessTools.Method(typeof(ModelReader), nameof(Open));
                }
                yield return instruction;
            }
        }

        /// <summary>A reader for this stream: the direct one if its data is in memory outside of C#, as a DLL's files are.</summary>
        public static BinaryReader Open(Stream stream) =>
            stream is UnmanagedMemoryStream memory ? new DirectReader(new DirectStream(memory)) : new BinaryReader(stream);

        /// <summary>Reads the two kinds of number that models consist of directly, and leaves everything else to BinaryReader.</summary>
        private sealed unsafe class DirectReader : BinaryReader
        {
            private readonly DirectStream stream;

            public DirectReader(DirectStream stream) : base(stream) => this.stream = stream;

            public override float ReadSingle() => *(float*)stream.Take(4);

            public override int ReadInt32() => *(int*)stream.Take(4);
        }

        /// <summary>The same data as a stream, for BinaryReader's other methods, so that both always stand at the same place.</summary>
        private sealed unsafe class DirectStream : Stream
        {
            private readonly UnmanagedMemoryStream source; // keeps the data in memory
            private readonly byte* end;
            private byte* at;

            public DirectStream(UnmanagedMemoryStream source)
            {
                this.source = source;
                at = source.PositionPointer;
                end = at + (source.Length - source.Position);
            }

            public byte* Take(int count)
            {
                byte* here = at;
                if (end - here < count) throw new EndOfStreamException();
                at = here + count;
                return here;
            }

            public override int Read(byte[] buffer, int offset, int count)
            {
                if (count > end - at) count = (int)(end - at);
                new ReadOnlySpan<byte>(at, count).CopyTo(new Span<byte>(buffer, offset, count));
                at += count;
                return count;
            }

            public override long Position
            {
                get => source.Length - (end - at);
                set => at = value >= 0 && value <= source.Length ? end - (source.Length - value) : throw new ArgumentOutOfRangeException(nameof(value));
            }

            public override long Seek(long offset, SeekOrigin origin) =>
                Position = offset + (origin == SeekOrigin.Begin ? 0 : origin == SeekOrigin.Current ? Position : Length);

            public override bool CanRead => true;
            public override bool CanSeek => true;
            public override bool CanWrite => false;
            public override long Length => source.Length;
            public override void Flush() { }
            public override void SetLength(long value) => throw new NotSupportedException();
            public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

            protected override void Dispose(bool disposing)
            {
                if (disposing) source.Dispose();
                base.Dispose(disposing);
            }
        }
    }
}
