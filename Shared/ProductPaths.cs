#nullable enable

using System;
using System.IO;

namespace GestureSign.Shared
{
    internal static class ProductPaths
    {
        public static string ProductDataDirectory => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GestureSign V2");
    }
}
