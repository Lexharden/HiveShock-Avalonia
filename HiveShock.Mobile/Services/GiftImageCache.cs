using Avalonia.Media.Imaging;
using HiveShock.Configuration;

namespace HiveShock.Mobile.Services;

/// <summary>
/// Imágenes de regalos (carpeta <c>gifts-images</c> de los datos de la app) ya decodificadas y reducidas a
/// miniatura: en una lista de cientos no se carga la imagen original de cada uno.
/// </summary>
public static class GiftImageCache
{
    private const int ThumbWidth = 96;
    private static readonly Dictionary<string, Bitmap?> Cache = new(StringComparer.OrdinalIgnoreCase);

    public static Bitmap? For(string? id, string? name, IEnumerable<string>? also = null)
    {
        string? path;
        try
        {
            path = GiftImages.ResolvePathForNames(id, [name, .. also ?? []]);
        }
        catch (Exception)
        {
            return null;
        }

        return Load(path);
    }

    public static Bitmap? Load(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }

        lock (Cache)
        {
            if (Cache.TryGetValue(path, out var hit))
            {
                return hit;
            }

            Bitmap? bitmap = null;
            try
            {
                if (File.Exists(path))
                {
                    using var stream = File.OpenRead(path);
                    bitmap = Bitmap.DecodeToWidth(stream, ThumbWidth);
                }
            }
            catch (Exception)
            {
                bitmap = null;
            }

            Cache[path] = bitmap;
            return bitmap;
        }
    }
}
