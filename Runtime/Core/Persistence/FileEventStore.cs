using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Merso.One
{
    /// <summary>
    /// Pending events in {directory}/pending.jsonl. Each Save rewrites the file through a temporary file.
    /// IO errors are reported once; the SDK then keeps working in memory.
    /// </summary>
    public sealed class FileEventStore : IEventStore
    {
        public const string FileName = "pending.jsonl";
        public const int DefaultMaxBytes = 5 * 1024 * 1024;

        static readonly Encoding Utf8 = new UTF8Encoding(false);

        readonly int maxBytes;
        bool warnedIo;

        public FileEventStore(string directory, int maxBytes = DefaultMaxBytes)
        {
            Directory = directory;
            FilePath = Path.Combine(directory, FileName);
            this.maxBytes = maxBytes;
        }

        public string Directory { get; }

        public string FilePath { get; }

        string TempPath => FilePath + ".tmp";

        public IReadOnlyList<PendingTrack> Load()
        {
            try
            {
                // A crash between deleting the old file and moving the new one leaves only the temporary file.
                var path = File.Exists(FilePath) ? FilePath : File.Exists(TempPath) ? TempPath : null;
                if (path == null)
                {
                    return Array.Empty<PendingTrack>();
                }

                var tracks = PendingTrackJson.ReadLines(File.ReadAllText(path, Utf8), out var skipped);
                if (skipped > 0)
                {
                    MersoTelemetry.Log(
                        MersoLogLevel.Warning,
                        "Merso: discarding " + skipped + " unreadable lines from " + FileName + ".");
                }

                return tracks;
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                WarnIo(exception);
                return Array.Empty<PendingTrack>();
            }
        }

        public void Save(IReadOnlyList<PendingTrack> tracks)
        {
            try
            {
                if (tracks.Count == 0)
                {
                    DeleteIfExists(FilePath);
                    DeleteIfExists(TempPath);
                    return;
                }

                var text = PendingTrackJson.WriteLines(tracks, maxBytes, out var dropped);
                if (dropped > 0)
                {
                    MersoTelemetry.Log(
                        MersoLogLevel.Warning,
                        "Merso: " + FileName + " is over " + maxBytes / 1024 + " KB. Discarding " + dropped + " oldest events from disk.");
                }

                System.IO.Directory.CreateDirectory(Directory);
                File.WriteAllText(TempPath, text, Utf8);
                DeleteIfExists(FilePath);
                File.Move(TempPath, FilePath);
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                WarnIo(exception);
            }
        }

        static void DeleteIfExists(string path)
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }

        void WarnIo(Exception exception)
        {
            if (warnedIo)
            {
                return;
            }

            warnedIo = true;
            MersoTelemetry.Log(
                MersoLogLevel.Warning,
                "Merso: cannot use " + FilePath + " (" + exception.Message + "). Events stay in memory only.");
        }
    }
}
