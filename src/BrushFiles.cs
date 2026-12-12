using System;
using System.Collections.Generic;
using System.IO;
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

        internal static string Fingerprint(Stream stream)
        {
            stream.Position = 0;
            using (var hash = SHA256.Create()) return Convert.ToBase64String(hash.ComputeHash(stream));
        }

        public static bool IsSupported(string path)
        {
            return !String.IsNullOrEmpty(path) && Readers.ContainsKey(Path.GetExtension(path));
        }

        public static BrushLibrary Read(string path)
        {
            Func<string, BrushLibrary> reader;
            if (Readers.TryGetValue(Path.GetExtension(path), out reader)) return reader(path);
            // "Alle Dateien" also accepts ABR libraries without the customary suffix.
            return AbrReader.Read(path);
        }
    }
}
