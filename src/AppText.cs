using System;
using System.Collections.Generic;
using System.Globalization;

namespace BrushViewer
{
    internal static partial class AppText
    {
        internal static bool English { get; set; }

        internal static string Get(string key, params object[] arguments)
        {
            string value = Catalog[key][English ? 1 : 0];
            return arguments.Length == 0 ? value : String.Format(CultureInfo.CurrentCulture, value, arguments);
        }

        internal static IEnumerable<string> Keys { get { return Catalog.Keys; } }

        internal static string TipCount(int count)
        {
            return Get(count == 1 ? "OneTip" : "TipCount", count);
        }
    }
}
