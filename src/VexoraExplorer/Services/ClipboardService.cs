using System.Collections.Specialized;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;

namespace VexoraExplorer.Services;

/// <summary>Dateiliste in der Windows-Zwischenablage (kompatibel mit dem Windows Explorer).</summary>
public static class ClipboardService
{
    private const string PreferredDropEffect = "Preferred DropEffect";
    private const int DropEffectCopy = 1;
    private const int DropEffectMove = 2;

    public static bool TrySetFiles(IEnumerable<string> paths, bool cut, out string error)
    {
        error = string.Empty;
        try
        {
            var collection = new StringCollection();
            foreach (var path in paths) collection.Add(path);
            if (collection.Count == 0)
            {
                error = "Es sind keine Elemente ausgewählt.";
                return false;
            }

            var data = new DataObject();
            data.SetFileDropList(collection);
            var effectBytes = BitConverter.GetBytes(cut ? DropEffectMove : DropEffectCopy);
            data.SetData(PreferredDropEffect, new MemoryStream(effectBytes));
            Clipboard.SetDataObject(data, true);
            return true;
        }
        catch (Exception ex) when (ex is COMException or ExternalException or InvalidOperationException)
        {
            error = "Die Zwischenablage konnte nicht geändert werden: " + ex.Message;
            return false;
        }
    }

    public static (List<string> Paths, bool Cut) GetFiles()
    {
        try
        {
            var data = Clipboard.GetDataObject();
            if (data is null) return ([], false);
            if (!data.GetDataPresent(DataFormats.FileDrop)) return ([], false);
            var files = Clipboard.GetFileDropList();
            if (files is null || files.Count == 0) return ([], false);

            var cut = false;
            if (data.GetDataPresent(PreferredDropEffect) && data.GetData(PreferredDropEffect) is Stream stream)
            {
                using (stream)
                {
                    var buffer = new byte[4];
                    if (stream.Read(buffer, 0, 4) == 4)
                    {
                        var effect = BitConverter.ToInt32(buffer, 0);
                        cut = (effect & DropEffectMove) != 0;
                    }
                }
            }

            var paths = files.Cast<string?>().Where(p => !string.IsNullOrWhiteSpace(p)).Select(p => p!).ToList();
            return (paths, cut);
        }
        catch (Exception ex) when (ex is COMException or ExternalException or InvalidOperationException)
        {
            return ([], false);
        }
    }
}
