using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;

namespace NativeNotch.Services
{
    public static class ShellIconHelper
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct SHFILEINFO
        {
            public IntPtr hIcon;
            public int iIcon;
            public uint dwAttributes;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
            public string szDisplayName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)]
            public string szTypeName;
        }

        private const uint SHGFI_ICON = 0x000000100;
        private const uint SHGFI_LARGEICON = 0x000000000;
        private const uint SHGFI_SMALLICON = 0x000000001;
        private const uint SHGFI_USEFILEATTRIBUTES = 0x000000010;
        private const uint SHGFI_TYPENAME = 0x000000400;
        private const uint FILE_ATTRIBUTE_DIRECTORY = 0x00000010;
        private const uint FILE_ATTRIBUTE_NORMAL = 0x00000080;

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SHGetFileInfo(string pszPath, uint dwFileAttributes, ref SHFILEINFO psfi, uint cbFileInfo, uint uFlags);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool DestroyIcon(IntPtr hIcon);

        private static readonly object CacheLock = new object();
        private static readonly Dictionary<string, BitmapSource> IconCache = new Dictionary<string, BitmapSource>(StringComparer.OrdinalIgnoreCase);

        public static BitmapSource GetIcon(string path, bool large, out string typeName)
        {
            typeName = "";
            if (string.IsNullOrEmpty(path)) return null;

            bool exists = File.Exists(path) || Directory.Exists(path);
            bool isDir = Directory.Exists(path);
            string ext = isDir ? "<DIR>" : (Path.GetExtension(path) ?? "").ToLowerInvariant();
            bool uniquePerFile = ext == ".exe" || ext == ".lnk" || ext == ".ico" || ext == ".url";
            string cacheKey = (large ? "L|" : "S|") + (uniquePerFile ? path : ext);

            lock (CacheLock)
            {
                if (IconCache.ContainsKey(cacheKey))
                {
                    typeName = GuessTypeName(ext, isDir);
                    return IconCache[cacheKey];
                }
            }

            SHFILEINFO shfi = new SHFILEINFO();
            uint flags = SHGFI_ICON | SHGFI_TYPENAME | (large ? SHGFI_LARGEICON : SHGFI_SMALLICON);
            uint attrs = isDir ? FILE_ATTRIBUTE_DIRECTORY : FILE_ATTRIBUTE_NORMAL;
            if (!exists) flags |= SHGFI_USEFILEATTRIBUTES;

            BitmapSource result = null;
            try
            {
                IntPtr res = SHGetFileInfo(path, attrs, ref shfi, (uint)Marshal.SizeOf(typeof(SHFILEINFO)), flags);
                if (!string.IsNullOrEmpty(shfi.szTypeName)) typeName = shfi.szTypeName;
                if (res != IntPtr.Zero && shfi.hIcon != IntPtr.Zero)
                {
                    try
                    {
                        BitmapSource bmp = Imaging.CreateBitmapSourceFromHIcon(
                            shfi.hIcon,
                            Int32Rect.Empty,
                            BitmapSizeOptions.FromWidthAndHeight(large ? 32 : 20, large ? 32 : 20)
                        );
                        bmp.Freeze();
                        result = bmp;
                    }
                    finally
                    {
                        DestroyIcon(shfi.hIcon);
                    }
                }
            }
            catch (Exception ex)
            {
                AppLogger.Error("ShellIconHelper", ex, 60);
            }

            if (string.IsNullOrEmpty(typeName)) typeName = GuessTypeName(ext, isDir);

            if (result != null)
            {
                lock (CacheLock)
                {
                    if (IconCache.Count > 128) IconCache.Clear();
                    IconCache[cacheKey] = result;
                }
            }
            return result;
        }

        private static string GuessTypeName(string ext, bool isDir)
        {
            if (isDir) return "Folder";
            if (string.IsNullOrEmpty(ext)) return "File";
            return ext.TrimStart('.').ToUpperInvariant() + " File";
        }
    }
}
