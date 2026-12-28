using Lumina.Data.Files;
using Lumina.Extensions;
using Luna;
using Newtonsoft.Json;
using OtterTex;
using Penumbra.Import.Textures;

namespace Penumbra.Mods;

/// <summary> Mod-level sphere map slots, stored in a hidden directory that is never part of any option's redirections. </summary>
public static class ModSphereMaps
{
    public const string DirectoryName = ".spheremaps";
    public const string TableFileName = "slots.json";
    public const int    FirstSlot     = 6;
    public const int    LastSlot      = 25;

    /// <summary> Layout of the vanilla sphere_d_array.tex, mip-major with all slices of a mip stored consecutively. </summary>
    public sealed record ArrayLayout(int Width, int Height, int ArraySize, int MipCount, int[] MipOffsets, int[] SliceSizes, int FileSize);

    public static bool IsEditableSlot(int slot)
        => slot is >= FirstSlot and <= LastSlot;

    public static bool IsManagedPath(string? relativePath)
    {
        if (string.IsNullOrEmpty(relativePath))
            return false;

        foreach (var part in relativePath.Replace('\\', '/').Split('/'))
        {
            if (part.Equals(DirectoryName, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    public static DirectoryInfo GetDirectory(DirectoryInfo modPath)
        => new(Path.Combine(modPath.FullName, DirectoryName));

    public static string SlotRelativePath(int slot)
        => $"{DirectoryName}/slot_{slot:D2}.tex";

    /// <summary> Set the Hidden attribute that mod scans skip. Archives do not preserve it. </summary>
    public static void EnsureHidden(DirectoryInfo modPath)
    {
        var dir = GetDirectory(modPath);
        try
        {
            if (dir.Exists && !dir.IsHidden())
                dir.Attributes |= FileAttributes.Hidden;
        }
        catch (Exception ex)
        {
            Penumbra.Log.Warning($"Could not hide sphere map directory {dir.FullName}:\n{ex}");
        }
    }

    public static string ResolvePath(DirectoryInfo modPath, string relativePath)
        => Path.GetFullPath(Path.Combine(modPath.FullName, relativePath));

    private static bool IsInsideDirectory(DirectoryInfo modPath, string fullPath)
    {
        var dir = Path.TrimEndingDirectorySeparator(GetDirectory(modPath).FullName) + Path.DirectorySeparatorChar;
        return fullPath.StartsWith(dir, StringComparison.OrdinalIgnoreCase);
    }

    public static SortedDictionary<int, string> LoadTable(DirectoryInfo modPath)
    {
        var ret  = new SortedDictionary<int, string>();
        var file = Path.Combine(GetDirectory(modPath).FullName, TableFileName);
        if (!File.Exists(file))
            return ret;

        EnsureHidden(modPath);
        try
        {
            var table = JsonConvert.DeserializeObject<Dictionary<int, string>>(File.ReadAllText(file));
            if (table is null)
                return ret;

            foreach (var (slot, relativePath) in table)
            {
                if (!IsEditableSlot(slot) || string.IsNullOrEmpty(relativePath))
                    continue;

                var fullPath = ResolvePath(modPath, relativePath);
                if (IsInsideDirectory(modPath, fullPath) && File.Exists(fullPath))
                    ret[slot] = relativePath;
            }
        }
        catch (Exception ex)
        {
            Penumbra.Log.Warning($"Could not read sphere map table {file}:\n{ex}");
        }

        return ret;
    }

    public static void SaveTable(DirectoryInfo modPath, IReadOnlyDictionary<int, string> table)
    {
        var dir  = GetDirectory(modPath);
        var file = Path.Combine(dir.FullName, TableFileName);
        if (table.Count is 0)
        {
            if (dir.Exists)
                dir.Delete(true);
            return;
        }

        dir.Create();
        EnsureHidden(modPath);
        var tmp = file + ".tmp";
        try
        {
            File.WriteAllText(tmp, JsonConvert.SerializeObject(table, Formatting.Indented));
            File.Move(tmp, file, true);
        }
        finally
        {
            if (File.Exists(tmp))
                try
                {
                    File.Delete(tmp);
                }
                catch
                {
                    // ignored
                }
        }
    }

    /// <summary>
    ///   Allocate a vanilla-sized file and write its header. Offsets are rebuilt when the source header does not already
    ///   describe a mip-major BC1 array, which is the case for the header stored on the loaded resource handle.
    /// </summary>
    public static unsafe (byte[] File, ArrayLayout Layout)? CreateTemplate(ReadOnlySpan<byte> headerBytes)
    {
        if (headerBytes.Length < 0x50)
            return null;

        using var stream = new MemoryStream(headerBytes.ToArray());
        using var reader = new BinaryReader(stream);
        var       header = reader.ReadStructure<TexFile.TexHeader>();
        if (header.Format is not TexFile.TextureFormat.BC1 || header.ArraySize is 0 || header.MipCount is 0)
            return null;

        var mipCount = Math.Min(header.MipCount, 13);
        var slices   = new int[mipCount];
        for (var i = 0; i < mipCount; ++i)
            slices[i] = Bc1Size(Math.Max(1, header.Width >> i), Math.Max(1, header.Height >> i));

        var cursor  = (int)header.OffsetToSurface[0];
        var matches = cursor > 0;
        for (var i = 0; matches && i < mipCount; ++i)
        {
            matches = (int)header.OffsetToSurface[i] == cursor;
            cursor += slices[i] * header.ArraySize;
        }

        var pixelBytes = 0;
        for (var i = 0; i < mipCount; ++i)
            pixelBytes += slices[i] * header.ArraySize;
        var file = new byte[matches ? cursor : 0x50 + pixelBytes];
        if (matches)
        {
            headerBytes[..0x50].CopyTo(file);
        }
        else
        {
            cursor = 0x50;
            for (var i = 0; i < mipCount; ++i)
            {
                header.OffsetToSurface[i] = (uint)cursor;
                cursor += slices[i] * header.ArraySize;
            }

            for (var i = mipCount; i < 13; ++i)
                header.OffsetToSurface[i] = 0;

            using var output = new MemoryStream(file);
            using var writer = new BinaryWriter(output);
            header.Write(writer);
        }

        var layout = ReadLayout(file);
        return layout is null ? null : (file, layout);
    }

    private static int Bc1Size(int width, int height)
        => Math.Max(1, (width + 3) / 4) * Math.Max(1, (height + 3) / 4) * 8;

    public static ArrayLayout? ReadLayout(byte[] data)
    {
        if (data.Length < 0x50)
            return null;

        using var stream = new MemoryStream(data);
        using var r      = new BinaryReader(stream);
        var       header = r.ReadStructure<TexFile.TexHeader>();
        if (header.Format is not TexFile.TextureFormat.BC1 || header.ArraySize is 0 || header.MipCount is 0)
            return null;

        return ReadMips(header, data.Length, header.ArraySize);
    }

    private static unsafe ArrayLayout? ReadMips(TexFile.TexHeader header, int fileSize, int arraySize)
    {
        var mipCount = Math.Min(header.MipCount, 13);
        var offsets  = new int[mipCount];
        var sizes    = new int[mipCount];
        for (var i = 0; i < mipCount; ++i)
        {
            var start = (int)header.OffsetToSurface[i];
            var end   = i + 1 < mipCount ? (int)header.OffsetToSurface[i + 1] : fileSize;
            if (start <= 0 || end <= start || end > fileSize || (end - start) % arraySize is not 0)
                return null;

            offsets[i] = start;
            sizes[i]   = (end - start) / arraySize;
        }

        return new ArrayLayout(header.Width, header.Height, arraySize, mipCount, offsets, sizes, fileSize);
    }

    /// <summary> Convert a PNG to a single slice texture matching the vanilla slice size, mip chain and BC1 format. </summary>
    public static void ImportPng(TextureManager textures, ArrayLayout layout, string pngPath, string targetPath)
    {
        byte[] rgba;
        int    width;
        int    height;
        using (var stream = File.OpenRead(pngPath))
        {
            using var bitmap = CustomBitmap.FromStream(stream);
            (rgba, width, height) = bitmap.GetPixelData();
        }

        if (width != layout.Width || height != layout.Height)
        {
            var resized = CustomBitmap.Resize(new RgbaPixelData(width, height, rgba), (layout.Width, layout.Height));
            (rgba, width, height) = (resized.PixelData, resized.Width, resized.Height);
        }

        using var dds = TextureManager.ConvertToDds(rgba, width, height).AsDds!;
        using var compressed = textures.CreateCompressed(dds, layout.MipCount > 1, DXGIFormat.BC1UNorm, CancellationToken.None);
        if (compressed.Meta.MipLevels < layout.MipCount)
            throw new InvalidOperationException($"生成的 Mip 层数 ({compressed.Meta.MipLevels}) 少于原版 ({layout.MipCount})。");

        Directory.CreateDirectory(Path.GetDirectoryName(targetPath)!);
        var tmp = targetPath + ".tmp";
        try
        {
            TextureManager.SaveTex(tmp, compressed);
            File.Move(tmp, targetPath, true);
        }
        finally
        {
            if (File.Exists(tmp))
                try
                {
                    File.Delete(tmp);
                }
                catch
                {
                    // ignored
                }
        }
    }

    /// <summary> Copy all mips of the declared slots over a copy of the vanilla array. </summary>
    public static byte[] BuildArray(byte[] vanilla, ArrayLayout layout, DirectoryInfo modPath, IReadOnlyDictionary<int, string> table)
        => BuildArray(vanilla, layout,
            table.ToDictionary(static pair => pair.Key, pair => ResolvePath(modPath, pair.Value)));

    /// <summary> Copy all mips of the declared absolute slot files over a copy of the vanilla array. </summary>
    public static byte[] BuildArray(byte[] vanilla, ArrayLayout layout, IReadOnlyDictionary<int, string> files)
    {
        var ret = (byte[])vanilla.Clone();
        foreach (var (slot, file) in files)
        {
            if (slot < 0 || slot >= layout.ArraySize)
            {
                Penumbra.Log.Warning($"Sphere map slot {slot} is out of range (0..{layout.ArraySize - 1}), skipped.");
                continue;
            }

            var data = File.ReadAllBytes(file);
            var mips = ReadSlotMips(data, layout);
            if (mips is null)
            {
                Penumbra.Log.Warning($"Sphere map {file} does not match the vanilla slice layout, skipped.");
                continue;
            }

            for (var i = 0; i < mips.Length; ++i)
                Buffer.BlockCopy(data, mips[i], ret, layout.MipOffsets[i] + slot * layout.SliceSizes[i], layout.SliceSizes[i]);
        }

        return ret;
    }

    private static int[]? ReadSlotMips(byte[] data, ArrayLayout layout)
    {
        if (data.Length < 0x50)
            return null;

        using var stream = new MemoryStream(data);
        using var r      = new BinaryReader(stream);
        var       header = r.ReadStructure<TexFile.TexHeader>();
        if (header.Format is not TexFile.TextureFormat.BC1
         || header.Width != layout.Width
         || header.Height != layout.Height
         || header.MipCount < 1)
            return null;

        var mips = ReadMips(header, data.Length, 1);
        if (mips is null)
            return null;

        var count = Math.Min(Math.Min(header.MipCount, layout.MipCount), mips.MipOffsets.Length);
        for (var i = 0; i < count; ++i)
        {
            if (mips.SliceSizes[i] < layout.SliceSizes[i])
                return null;
        }

        if (count < 1)
            return null;

        if (count < layout.MipCount)
            Penumbra.Log.Debug($"Sphere map {header.Width}x{header.Height} has {count}/{layout.MipCount} mips; remaining levels keep vanilla.");

        return mips.MipOffsets[..count];
    }
}
