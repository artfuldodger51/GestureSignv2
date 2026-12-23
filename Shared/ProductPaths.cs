#nullable enable

using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace GestureSign.Shared
{
    internal static class ProductPaths
    {
        private const string ProductFolderName = "GestureSign V2";
        private const uint KfFlagNoPackageRedirection = 0x00010000;
        private const int ErrorInsufficientBuffer = 122;
        private static readonly Guid LocalAppDataFolderId = new Guid("F1B32785-6FBA-4FCF-9D55-7B8E7F157091");

        public static string ProductDataDirectory
        {
            get
            {
                var local = GetNativeKnownFolder(LocalAppDataFolderId, Environment.SpecialFolder.LocalApplicationData);
                var packageFamilyName = GetPackageFamilyName();
                return string.IsNullOrWhiteSpace(packageFamilyName)
                    ? Path.Combine(local, ProductFolderName)
                    : Path.Combine(local, "Packages", packageFamilyName, "LocalState", ProductFolderName);
            }
        }

        private static string GetNativeKnownFolder(Guid folderId, Environment.SpecialFolder fallback)
        {
            IntPtr pathPointer = IntPtr.Zero;
            try
            {
                if (SHGetKnownFolderPath(ref folderId, KfFlagNoPackageRedirection, IntPtr.Zero, out pathPointer) >= 0 &&
                    pathPointer != IntPtr.Zero)
                {
                    var path = Marshal.PtrToStringUni(pathPointer);
                    if (!string.IsNullOrWhiteSpace(path))
                        return path;
                }
            }
            catch
            {
            }
            finally
            {
                if (pathPointer != IntPtr.Zero)
                    Marshal.FreeCoTaskMem(pathPointer);
            }

            return Environment.GetFolderPath(fallback);
        }

        private static string? GetPackageFamilyName()
        {
            uint length = 0;
            if (GetCurrentPackageFamilyName(ref length, null) != ErrorInsufficientBuffer || length == 0)
                return null;

            var value = new StringBuilder((int)length);
            return GetCurrentPackageFamilyName(ref length, value) == 0 ? value.ToString() : null;
        }

        [DllImport("shell32.dll")]
        private static extern int SHGetKnownFolderPath(
            ref Guid rfid,
            uint dwFlags,
            IntPtr hToken,
            out IntPtr ppszPath);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetCurrentPackageFamilyName(
            ref uint packageFamilyNameLength,
            StringBuilder? packageFamilyName);
    }
}
