using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Threading;

namespace BrushViewer
{
    [DataContract]
    internal sealed class CatalogBrush
    {
        [DataMember] public string Name { get; set; }
        [DataMember] public bool Favorite { get; set; }
        [DataMember] public string Tags { get; set; }
        [DataMember] internal string Identity;
        [DataMember] internal int Index;
        [DataMember(EmitDefaultValue = false)] internal string MaskIdentity;
        internal bool IsAbrPreset { get { return Identity.StartsWith("abr/", StringComparison.Ordinal); } }
        internal IEnumerable<CatalogBrush> Choices()
        {
            if (Index >= 0) return Enumerable.Empty<CatalogBrush>();
            var targets = Source.Brushes.Where(x => x.Available && x.IsAbrPreset);
            var sameMask = targets.Where(x => x.MaskIdentity == (MaskIdentity ?? Identity));
            return sameMask.Any() ? sameMask : targets;
        }

        public string Choice { get { return (Index + 1) + " · " + Name; } }
        internal CatalogSource Source;
        public string FileName { get { return Path.GetFileName(Source.Path); } }
        public string PathLabel { get { return Source.Path; } }
        public string Status
        {
            get
            {
                if (Source.Error != null) return Source.Error;
                if (Source.Missing) return AppText.Get("CatalogMissing");
                if (Index < 0) return AppText.Get(Source.AbrIndexVersion > 0 ? "AbrPending" : "CatalogRetired");
                if (Source.PreviousPath != null)
                    return (Source.Changed ? AppText.Get("CatalogChanged") + " · " : "") + AppText.Get("CatalogMoved", Source.PreviousPath);
                return Source.Changed ? AppText.Get("CatalogChanged") : "";
            }
        }
        public bool Available { get { return Index >= 0 && !Source.Missing && Source.Error == null; } }
        public string Star { get { return Favorite ? "★" : ""; } }

        internal bool Matches(string query, bool favorites)
        {
            if (favorites && !Favorite) return false;
            return Name.IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0 ||
                FileName.IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0 ||
                Tags.IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0;
        }
    }

    [DataContract]
    internal sealed class CatalogSource
    {
        [DataMember] internal string Path, Fingerprint, PreviousPath;
        [DataMember] internal long Length, Modified;
        [DataMember] internal List<CatalogBrush> Brushes = new List<CatalogBrush>();
        [DataMember] internal bool Changed, Missing;
        internal string Error;
        private bool incompleteAbr;
        [DataMember(EmitDefaultValue = false)] internal int AbrIndexVersion;
        internal bool NeedsReindex
        {
            get { return AbrIndexVersion == 0 && String.Equals(System.IO.Path.GetExtension(Path), ".abr", StringComparison.OrdinalIgnoreCase); }
        }

        internal static string PresetIdentity(ProcreateBrush preset)
        {
            return "pc/" + (preset.Prefix.Length == 0 ? preset.Name : preset.Prefix);
        }

        internal static string TipIdentity(BrushTip tip)
        {
            using (var hash = SHA256.Create())
                return tip.Width + "x" + tip.Height + "/" + tip.Spacing + "/" +
                    Convert.ToBase64String(hash.ComputeHash(tip.Bgra ?? tip.Alpha));
        }

        internal static CatalogSource Read(string path, FileStream input)
        {
            return ReadSource(path, input, CancellationToken.None);
        }

        internal static CatalogSource ReadSource(string path, FileStream input, CancellationToken token)
        {
            var library = BrushFiles.Read(path, token);
            var presets = library as PresetLibrary;
            var first = presets == null ? null : presets.Cards.FirstOrDefault();
            var source = new CatalogSource
            {
                Path = path, Length = input.Length, Modified = File.GetLastWriteTimeUtc(path).Ticks,
                AbrIndexVersion = library is AbrLibrary ? 1 : 0,
                incompleteAbr = library is AbrLibrary && library.Warnings.Count != 0,
                Fingerprint = first == null ? BrushFiles.Fingerprint(input, token) : first.Fingerprint
            };
            if (first == null)
            {
                foreach (var tip in library.Brushes)
                {
                    token.ThrowIfCancellationRequested();
                    source.Add(tip.Name, TipIdentity(tip));
                }
            }
            else
            {
                var masks = new Dictionary<BrushTip, string>();
                foreach (var brush in presets.Cards)
                {
                    token.ThrowIfCancellationRequested();
                    var item = source.Add(brush.Name, brush.Identity);
                    if (!item.IsAbrPreset) continue;
                    var tip = brush.Links.First().Tip;
                    if (tip == null) continue;
                    string id;
                    if (!masks.TryGetValue(tip, out id))
                    {
                        id = TipIdentity(tip);
                        masks.Add(tip, id);
                    }
                    item.MaskIdentity = id;
                }
            }
            if (source.Brushes.Count == 0) throw new InvalidDataException(AppText.Get("NoReadableTips"));
            return source;
        }

        private CatalogBrush Add(string name, string identity)
        {
            Brushes.Add(new CatalogBrush { Source = this, Name = name, Index = Brushes.Count, Identity = identity, Tags = "" });
            return Brushes[Brushes.Count - 1];
        }

        internal void Restore(CatalogSource previous)
        {
            if (previous == null) return;
            Changed = previous.Changed || previous.Fingerprint != Fingerprint;
            PreviousPath = String.Equals(previous.Path, Path, StringComparison.OrdinalIgnoreCase) ? previous.PreviousPath : previous.Path;
            var originals = previous.Brushes.ToLookup(b => b.Identity);
            var matches = Brushes.ToLookup(b => b.Identity);
            var masks = Brushes.Where(b => b.MaskIdentity != null).ToLookup(b => b.MaskIdentity);
            bool sameIndex = previous.AbrIndexVersion == AbrIndexVersion && previous.Fingerprint == Fingerprint;
            var assigned = new HashSet<CatalogBrush>();
            foreach (var old in previous.Brushes.Where(b => b.Favorite || b.Tags.Length > 0))
            {
                // An unchanged archive keeps its order, including repeated identical presets.
                CatalogBrush current = null;
                if (sameIndex && old.Index >= 0 && old.Index < Brushes.Count && Brushes[old.Index].Index >= 0 &&
                    Brushes[old.Index].Identity == old.Identity)
                    current = Brushes[old.Index];
                else if (previous.NeedsReindex && old.Index >= 0 && !old.IsAbrPreset && masks.Contains(old.Identity))
                {
                    // The old displayed name was merely the first preset using the sample.
                    // Even a matching name is insufficient evidence in a one-to-many migration.
                    var targets = masks[old.Identity];
                    if (!incompleteAbr && originals[old.Identity].Count() == 1 && targets.Count() == 1)
                        current = targets.First();
                }
                else
                {
                    var prior = originals[old.Identity];
                    var candidates = matches[old.Identity];
                    // Infer a rename only when this identity was unique on both sides.
                    if (old.Index >= 0 && prior.Count() == 1 && candidates.Count() == 1)
                        current = candidates.First();
                    else if (!old.IsAbrPreset && prior.Count(b => b.Name == old.Name) == 1)
                    {
                        var named = candidates.Where(b => b.Name == old.Name).Take(2).ToArray();
                        if (named.Length == 1) current = named[0];
                    }
                }
                if (current == null || !assigned.Add(current))
                {
                    Brushes.Add(new CatalogBrush { Source = this, Name = old.Name, Index = -1,
                        Identity = old.Identity, MaskIdentity = old.MaskIdentity, Favorite = old.Favorite, Tags = old.Tags });
                    continue;
                }
                current.Favorite = old.Favorite;
                current.Tags = old.Tags;
            }
        }
    }

    [DataContract]
    internal sealed class BrushCatalog
    {
        [DataMember(IsRequired = true)] internal List<string> Folders = new List<string>();
        [DataMember(IsRequired = true)] internal List<CatalogSource> Sources = new List<CatalogSource>();

        // Old files lack this flag. Back up the entire pre-migration snapshot once,
        // even if some of its sources are offline during the first refresh.
        [DataMember(EmitDefaultValue = false)] private bool AbrBackupCreated;
        private bool backupNeeded;

        internal void Assign(CatalogBrush old, CatalogBrush target, string file)
        {
            var rows = old.Source.Brushes;
            int index = rows.IndexOf(old);
            if (index < 0 || old.Index >= 0 || target == null || !target.Available ||
                !old.Choices().Contains(target)) throw new InvalidOperationException();
            bool favorite = target.Favorite;
            string tags = target.Tags;
            target.Favorite |= old.Favorite;
            target.Tags = String.Join(", ", (target.Tags + "," + old.Tags).Split(',').Select(t => t.Trim())
                .Where(t => t.Length > 0).Distinct(StringComparer.CurrentCultureIgnoreCase));
            rows.RemoveAt(index);
            try { Save(file); }
            catch
            {
                rows.Insert(index, old);
                target.Favorite = favorite;
                target.Tags = tags;
                throw;
            }
        }

        private static DataContractJsonSerializer Serializer()
        {
            return new DataContractJsonSerializer(typeof(BrushCatalog),
                new DataContractJsonSerializerSettings { MaxItemsInObjectGraph = Int32.MaxValue });
        }

        internal static BrushCatalog Read(string file)
        {
            if (!File.Exists(file)) return new BrushCatalog();
            using (var input = File.OpenRead(file))
            {
                var catalog = (BrushCatalog)Serializer().ReadObject(input);
                foreach (var source in catalog.Sources)
                    foreach (var brush in source.Brushes) brush.Source = source;
                catalog.backupNeeded = !catalog.AbrBackupCreated && catalog.Sources.Any(s => s.NeedsReindex);
                return catalog;
            }
        }

        internal void Save(string file)
        {
            if (backupNeeded && File.Exists(file))
            {
                string backup = file + ".pre-abr.bak";
                if (File.Exists(backup)) backup = file + ".pre-abr-" + Guid.NewGuid().ToString("N") + ".bak";
                File.Copy(file, backup, false);
                AbrBackupCreated = true;
                backupNeeded = false;
            }
            BrushImages.SaveOutput(file, true, stream => Serializer().WriteObject(stream, this));
        }

        private static IEnumerable<string> Scan(string root, List<string> errors, CancellationToken token)
        {
            var pending = new Stack<string>();
            pending.Push(root);
            while (pending.Count > 0)
            {
                token.ThrowIfCancellationRequested();
                string folder = pending.Pop();
                string[] files;
                try
                {
                    files = Directory.GetFiles(folder);
                    foreach (var subfolder in new DirectoryInfo(folder).GetDirectories())
                        if ((subfolder.Attributes & FileAttributes.ReparsePoint) == 0) pending.Push(subfolder.FullName);
                }
                catch (Exception ex)
                {
                    if (!(ex is IOException || ex is UnauthorizedAccessException)) throw;
                    errors.Add(folder + " · " + ex.Message);
                    continue;
                }
                foreach (string file in files)
                    if (BrushFiles.IsSupported(file)) yield return file;
            }
        }

        internal bool Refresh(bool verify, List<string> errors, CancellationToken token)
        {
            var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string folder in Folders) paths.UnionWith(Scan(folder, errors, token));
            var previous = Sources.ToDictionary(s => s.Path, StringComparer.OrdinalIgnoreCase);
            var missing = Sources.Where(s => !paths.Contains(s.Path)).ToList();
            var added = new List<CatalogSource>();
            var next = new List<CatalogSource>();
            bool changed = missing.Any(s => !s.Missing);
            foreach (string path in paths.OrderBy(p => p, StringComparer.OrdinalIgnoreCase))
            {
                token.ThrowIfCancellationRequested();
                CatalogSource old;
                previous.TryGetValue(path, out old);
                try
                {
                    var file = new FileInfo(path);
                    if (old != null && !old.NeedsReindex && !old.Missing && old.Error == null && old.Length == file.Length &&
                        old.Modified == file.LastWriteTimeUtc.Ticks && (!verify || SameContent(path, old)))
                    {
                        next.Add(old);
                        continue;
                    }
                    changed = true;
                    using (var input = File.OpenRead(path))
                    {
                        var source = CatalogSource.ReadSource(path, input, token);
                        if (old == null) added.Add(source);
                        else source.Restore(old);
                        next.Add(source);
                    }
                }
                catch (Exception ex)
                {
                    if (ex is OutOfMemoryException || ex is OperationCanceledException) throw;
                    errors.Add(path + " · " + ex.Message);
                    if (old == null) continue;
                    changed = true;
                    old.Error = ex.Message;
                    old.Missing = true;
                    next.Add(old);
                }
            }

            // Only reconnect a unique move. Never guess which of several copies owns the tags.
            var lost = missing.ToLookup(s => s.Fingerprint);
            var found = added.ToLookup(s => s.Fingerprint);
            foreach (var old in missing)
            {
                var candidates = found[old.Fingerprint];
                if (lost[old.Fingerprint].Count() == 1 && candidates.Count() == 1)
                    candidates.First().Restore(old);
                else
                {
                    old.Missing = true;
                    old.Error = null;
                    next.Add(old);
                }
            }
            token.ThrowIfCancellationRequested();
            Sources = next;
            return changed;
        }

        private static bool SameContent(string path, CatalogSource old)
        {
            using (var stream = File.OpenRead(path))
                return BrushFiles.Fingerprint(stream) == old.Fingerprint;
        }

        internal void RemoveFolder(string folder)
        {
            Folders.Remove(folder);
            Sources.RemoveAll(source => !Folders.Any(root => source.Path.StartsWith(
                root.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)));
        }
    }
}
