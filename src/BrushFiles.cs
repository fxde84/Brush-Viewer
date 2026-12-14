using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Security.Cryptography;

namespace BrushViewer
{
    public static class BrushFiles
    {
        private static readonly Dictionary<string, Func<string, BrushLibrary>> Readers =
            new Dictionary<string, Func<string, BrushLibrary>>(StringComparer.OrdinalIgnoreCase)
            {
                { ".abr", AbrReader.Read },
                { ".gbr", GimpBrushes.ReadGbr },
                { ".gih", GimpBrushes.ReadGih },
                { ".brush", ProcreateReader.Read },
                { ".brushset", ProcreateReader.Read },
                { ".sut", SutReader.Read },
                { ".kpp", KritaReader.Read },
                { ".bundle", KritaReader.Read },
                { ".png", BrushPng.Read }
            };

        internal static string Fingerprint(Stream stream, CancellationToken token = default(CancellationToken))
        {
            stream.Position = 0;
            using (var hash = new SHA256CryptoServiceProvider())
            {
                byte[] buffer = new byte[65536];
                int n;
                while ((n = stream.Read(buffer, 0, buffer.Length)) > 0)
                {
                    token.ThrowIfCancellationRequested();
                    hash.TransformBlock(buffer, 0, n, buffer, 0);
                }
                hash.TransformFinalBlock(buffer, 0, 0);
                return Convert.ToBase64String(hash.Hash);
            }
        }

        public static bool IsSupported(string path)
        {
            return !String.IsNullOrEmpty(path) && Readers.ContainsKey(Path.GetExtension(path));
        }

        public static BrushLibrary Read(string path)
        {
            return Read(path, CancellationToken.None);
        }

        internal static BrushLibrary Read(string path, CancellationToken token, IProgress<int> progress = null)
        {
            if (String.Equals(Path.GetExtension(path), ".abr", StringComparison.OrdinalIgnoreCase))
                return AbrReader.Read(path, token, progress);
            Func<string, BrushLibrary> reader;
            if (Readers.TryGetValue(Path.GetExtension(path), out reader)) return reader(path);
            // "Alle Dateien" also accepts ABR libraries without the customary suffix.
            return AbrReader.Read(path, token, progress);
        }
    }
}
