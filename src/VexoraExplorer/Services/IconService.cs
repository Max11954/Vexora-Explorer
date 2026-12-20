using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace VexoraExplorer.Services;

/// <summary>Lädt Dateisymbole über die Windows-Shell. Symbole werden nach Dateiendung zwischengespeichert.</summary>
public static class IconService
{
    private static readonly ConcurrentDictionary<(string Key, bool Large), ImageSource?> Cache = new();
    private static readonly HashSet<string> PathSpecificExtensions = new(StringComparer.OrdinalIgnoreCase) { ".exe", ".lnk", ".ico", ".url", ".msi", ".scr" };

    public static Task<ImageSource?> GetIconAsync(string path, bool large, CancellationToken cancellationToken = default)
    {
        var extension = Path.GetExtension(path);
        var key = PathSpecificExtensions.Contains(extension) ? path : extension.ToLowerInvariant();
        if (Cache.TryGetValue((key, large), out var cached)) return Task.FromResult(cached);

        return Task.Run(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            var icon = LoadIcon(path, extension, large);
            if (Cache.Count < 2048) Cache.TryAdd((key, large), icon);
            return icon;
        }, cancellationToken);
    }

    private static ImageSource? LoadIcon(string path, string extension, bool large)
    {
        try
        {
            if (large)
            {
                var indexInfo = new SHFILEINFO();
                var flags = SHGFI_SYSICONINDEX;
                var target = path;
                if (!PathSpecificExtensions.Contains(extension))
                {
                    target = "vexora" + extension;
                    flags |= SHGFI_USEFILEATTRIBUTES;
                }
                var result = SHGetFileInfo(target, FILE_ATTRIBUTE_NORMAL, ref indexInfo, (uint)Marshal.SizeOf<SHFILEINFO>(), flags);
                if (result != IntPtr.Zero)
                {
                    var iid = typeof(IImageList).GUID;
                    if (SHGetImageList(SHIL_JUMBO, ref iid, out var imageList) == 0 && imageList is not null)
                    {
                        try
                        {
                            if (imageList.GetIcon(indexInfo.iIcon, ILD_TRANSPARENT, out var hIcon) == 0 && hIcon != IntPtr.Zero)
                            {
                                try
                                {
                                    var source = Imaging.CreateBitmapSourceFromHIcon(hIcon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                                    source.Freeze();
                                    return source;
                                }
                                finally
                                {
                                    DestroyIcon(hIcon);
                                }
                            }
                        }
                        finally
                        {
                            Marshal.ReleaseComObject(imageList);
                        }
                    }
                }
            }

            var info = new SHFILEINFO();
            var fallbackFlags = SHGFI_ICON | SHGFI_USEFILEATTRIBUTES | (large ? SHGFI_LARGEICON : SHGFI_SMALLICON);
            var fallbackTarget = "vexora" + extension;
            var handle = SHGetFileInfo(fallbackTarget, FILE_ATTRIBUTE_NORMAL, ref info, (uint)Marshal.SizeOf<SHFILEINFO>(), fallbackFlags);
            if (handle == IntPtr.Zero || info.hIcon == IntPtr.Zero) return null;
            try
            {
                var source = Imaging.CreateBitmapSourceFromHIcon(info.hIcon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                source.Freeze();
                return source;
            }
            finally
            {
                DestroyIcon(info.hIcon);
            }
        }
        catch (Exception ex) when (ex is COMException or ExternalException or ArgumentException or InvalidOperationException or DllNotFoundException or EntryPointNotFoundException)
        {
            return null;
        }
    }

    private const uint SHGFI_ICON = 0x000000100;
    private const uint SHGFI_LARGEICON = 0x000000000;
    private const uint SHGFI_SMALLICON = 0x000000001;
    private const uint SHGFI_USEFILEATTRIBUTES = 0x000000010;
    private const uint SHGFI_SYSICONINDEX = 0x000004000;
    private const uint FILE_ATTRIBUTE_NORMAL = 0x00000080;
    private const int SHIL_JUMBO = 0x4;
    private const int ILD_TRANSPARENT = 0x00000001;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct SHFILEINFO
    {
        public IntPtr hIcon;
        public int iIcon;
        public uint dwAttributes;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string szDisplayName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] public string szTypeName;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr SHGetFileInfo(string pszPath, uint dwFileAttributes, ref SHFILEINFO psfi, uint cbFileInfo, uint uFlags);

    [DllImport("shell32.dll")]
    private static extern int SHGetImageList(int iImageList, ref Guid riid, [MarshalAs(UnmanagedType.Interface)] out IImageList? ppv);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyIcon(IntPtr hIcon);

    [ComImport]
    [Guid("46EB5926-582E-4017-9FDF-E8998DAA0950")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IImageList
    {
        [PreserveSig] int Add(IntPtr hbmImage, IntPtr hbmMask, out int pi);
        [PreserveSig] int ReplaceIcon(int i, IntPtr hicon, out int pi);
        [PreserveSig] int SetOverlayImage(int iImage, int iOverlay);
        [PreserveSig] int Replace(int i, IntPtr hbmImage, IntPtr hbmMask);
        [PreserveSig] int AddMasked(IntPtr hbmImage, int crMask, out int pi);
        [PreserveSig] int Draw(IntPtr pimldp);
        [PreserveSig] int Remove(int i);
        [PreserveSig] int GetIcon(int i, int flags, out IntPtr picon);
        [PreserveSig] int GetImageInfo(int i, out IntPtr pii);
        [PreserveSig] int Copy(int iDst, int iSrc, int uFlags);
        [PreserveSig] int Merge(int i1, int i2, int dx, int dy, int iID);
        [PreserveSig] int Clone(out IntPtr ppv);
        [PreserveSig] int GetImageRect(int i, out IntPtr prc);
        [PreserveSig] int GetIconSize(out int cx, out int cy);
        [PreserveSig] int SetIconSize(int cx, int cy);
        [PreserveSig] int Attach(IntPtr hbmImage, int crMask, out int pi);
        [PreserveSig] int Detach(int i, out IntPtr phbmImage, out int pcrMask);
    }
}
