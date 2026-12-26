// The slow parts of install.ps1 and publish.ps1, on several cores at once.
// Compiled by common.ps1, so it has to stay within C# 5 for Windows PowerShell.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

public sealed class PackArchive
{
    public string Id;
    public string Path;
    public string[] Files;
}

public static class PackFiles
{
    // GitHub refuses release files of 2 GiB.
    private const long MaxArchive = 2L << 30;

    private static int done;

    /// <summary>How many files or archives the running task has finished.</summary>
    public static int Done { get { return done; } }

    /// <summary>Lines for the window, written while a task runs.</summary>
    public static readonly ConcurrentQueue<string> Messages = new ConcurrentQueue<string>();

    /// <summary>Compares files below root with their SHA-256. Returns what is missing or different, in list order.</summary>
    public static Task<string[]> Check(string root, string[] paths, string[] hashes)
    {
        done = 0;
        return Task.Run(() =>
        {
            var problems = new string[paths.Length];
            Parallel.For(0, paths.Length, i =>
            {
                string full = System.IO.Path.Combine(root, paths[i]);
                if (!File.Exists(full)) problems[i] = "missing: " + paths[i];
                else if (Hash(full) != hashes[i]) problems[i] = "different: " + paths[i];
                Interlocked.Increment(ref done);
            });
            return problems.Where(problem => problem != null).ToArray();
        });
    }

    /// <summary>
    /// Packs the archives and hands each to the program with the arguments, where {0} stands for the archive. Without
    /// a program the archives stay where they are. Stops at the first failure; what was handed over by then counts.
    /// </summary>
    public static Task Pack(string root, PackArchive[] archives, string program, string arguments, int atOnce)
    {
        done = 0;
        return Task.Run(() =>
        {
            var options = new ParallelOptions { MaxDegreeOfParallelism = atOnce };
            var oneByOne = Partitioner.Create(archives, EnumerablePartitionerOptions.NoBuffering);
            Parallel.ForEach(oneByOne, options, (archive, state) =>
            {
                Write(root, archive);
                if (state.ShouldExitCurrentIteration) return;
                long size = new FileInfo(archive.Path).Length;
                if (size >= MaxArchive)
                    throw new InvalidOperationException(archive.Id + " is over GitHub's limit of 2 GB per file. Split the component in pack.json.");
                if (!string.IsNullOrEmpty(program))
                {
                    Run(program, string.Format(arguments, "\"" + archive.Path + "\""));
                    File.Delete(archive.Path);
                }
                int number = Interlocked.Increment(ref done);
                Messages.Enqueue(string.Format("[{0}/{1}] {2} ({3:N0} MB)", number, archives.Length, archive.Id, size / 1e6));
            });
        });
    }

    private static string Hash(string path)
    {
        using (var sha = SHA256.Create())
        using (var stream = File.OpenRead(path))
            return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
    }

    private static void Write(string root, PackArchive archive)
    {
        File.Delete(archive.Path);
        using (var zip = ZipFile.Open(archive.Path, ZipArchiveMode.Create))
            foreach (string file in archive.Files)
                // Most of the pack is compressed already, so more effort hardly makes it smaller.
                zip.CreateEntryFromFile(System.IO.Path.Combine(root, file), file, CompressionLevel.Fastest);
    }

    private static void Run(string program, string arguments)
    {
        var start = new ProcessStartInfo(program, arguments)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardError = true,
        };
        using (var process = Process.Start(start))
        {
            string error = process.StandardError.ReadToEnd();
            process.WaitForExit();
            if (process.ExitCode != 0) throw new InvalidOperationException("Upload failed: " + error.Trim());
        }
    }
}
