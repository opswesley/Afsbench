using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace AfsBench.Windows.Games;

/// <summary>Ícone em pixels BGRA (pré-multiplicados), de cima para baixo.</summary>
public sealed record IconPixels(int Width, int Height, byte[] Bgra);

/// <summary>
/// Imagem do jogo na Biblioteca, só do que já está no PC (nada é baixado): a capa que a Steam guarda no cache dela
/// (appcache\librarycache) ou o ícone do .exe no tamanho grande do Windows (256 px).
/// </summary>
public static partial class GameArt
{
    private const long MaxCoverBytes = 8 * 1024 * 1024;

    /// <summary>Pasta da Steam (registro do usuário).</summary>
    public static string? SteamDir()
    {
        try
        {
            using var k = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam");
            return k?.GetValue("SteamPath") is string p && Directory.Exists(p) ? Path.GetFullPath(p) : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException or ArgumentException) { return null; }
    }

    /// <summary>Capa vertical (600x900) ou o cabeçalho do jogo da Steam; null se não é da Steam ou a Steam não guardou.</summary>
    public static string? SteamCover(string? launchUri, string? steamDir)
    {
        if (steamDir is null || launchUri is null || SteamId().Match(launchUri) is not { Success: true } m)
            return null;
        var id = m.Groups[1].Value;
        var cache = Path.Combine(steamDir, "appcache", "librarycache");
        // Jeito novo (pasta por jogo) e o antigo (arquivos com o id no nome).
        string[] candidates =
        [
            Path.Combine(cache, id, "library_600x900.jpg"),
            Path.Combine(cache, id + "_library_600x900.jpg"),
            Path.Combine(cache, id, "header.jpg"),
            Path.Combine(cache, id + "_header.jpg"),
        ];
        var found = candidates.FirstOrDefault(Usable);
        if (found is not null)
            return found;
        // Steam mais nova: a capa fica numa subpasta com nome de hash (library_capsule = vertical, 300x450).
        try
        {
            var dir = Path.Combine(cache, id);
            if (!Directory.Exists(dir))
                return null;
            var files = Directory.EnumerateFiles(dir, "*.jpg", new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 1 }).ToList();
            return new[] { "library_600x900.jpg", "library_capsule.jpg", "header.jpg", "library_header.jpg" }
                .SelectMany(n => files.Where(f => Path.GetFileName(f).Equals(n, StringComparison.OrdinalIgnoreCase)))
                .FirstOrDefault(Usable);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
    }

    /// <summary>Se a capa é vertical (600x900) e não o cabeçalho deitado.</summary>
    public static bool IsPortrait(string coverPath) => Path.GetFileName(coverPath).Contains("600x900", StringComparison.OrdinalIgnoreCase);

    private static bool Usable(string path)
    {
        try { return new FileInfo(path) is { Exists: true, Length: > 0 and < MaxCoverBytes }; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return false; }
    }

    /// <summary>
    /// Ícone do arquivo (.exe, atalho ou item do shell:AppsFolder) no tamanho pedido, pelo Windows. Quando o .exe só
    /// tem ícone pequeno, o próprio Windows amplia. Null se não deu.
    /// </summary>
    public static IconPixels? Icon(string path, int size = 256)
    {
        if (string.IsNullOrWhiteSpace(path) || size is < 16 or > 512)
            return null;
        // .exe: o ícone de dentro dele. (O caminho do shell desenha os ícones pequenos dentro de uma moldura.)
        if (path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && File.Exists(path) && FromExe(path, size) is { } fromExe)
            return fromExe;
        var iid = typeof(IShellItemImageFactory).GUID;
        if (SHCreateItemFromParsingName(path, 0, ref iid, out var factory) != 0 || factory is null)
            return null;
        nint hbmp = 0;
        try
        {
            // SIIGBF_ICONONLY (4) | SIIGBF_BIGGERSIZEOK (1): o ícone, nunca a miniatura do conteúdo.
            if (factory.GetImage(new NativeSize(size, size), 0x4 | 0x1, out hbmp) != 0 || hbmp == 0)
                return null;
            return Pixels(hbmp);
        }
        finally
        {
            if (hbmp != 0)
                DeleteObject(hbmp);
            Marshal.ReleaseComObject(factory);
        }
    }

    /// <summary>Primeiro ícone do .exe no tamanho pedido (o Windows amplia a partir do maior que o arquivo tem).</summary>
    private static IconPixels? FromExe(string exe, int size)
    {
        var icons = new nint[1];
        if (PrivateExtractIconsW(exe, 0, size, size, icons, out _, 1, 0) == 0 || icons[0] == 0)
            return null;
        nint dc = 0, dib = 0, old = 0;
        try
        {
            var info = new BitmapInfoHeader { biSize = Marshal.SizeOf<BitmapInfoHeader>(), biWidth = size, biHeight = -size, biPlanes = 1, biBitCount = 32 };
            dc = CreateCompatibleDC(0);
            dib = CreateDIBSection(dc, ref info, 0, out var bits, 0, 0);
            if (dc == 0 || dib == 0)
                return null;
            old = SelectObject(dc, dib);
            if (!DrawIconEx(dc, 0, 0, icons[0], size, size, 0, 0, 0x3)) // DI_NORMAL
                return null;
            var bytes = new byte[size * size * 4];
            Marshal.Copy(bits, bytes, 0, bytes.Length);
            if (bytes.Where((_, i) => i % 4 == 3).All(a => a == 0))
                for (var i = 3; i < bytes.Length; i += 4)
                    bytes[i] = 255;
            return Trim(new IconPixels(size, size, bytes));
        }
        finally
        {
            if (old != 0) SelectObject(dc, old);
            if (dib != 0) DeleteObject(dib);
            if (dc != 0) DeleteDC(dc);
            DestroyIcon(icons[0]);
        }
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern uint PrivateExtractIconsW(string file, int index, int cx, int cy, [Out] nint[] icons, out uint ids, uint count, uint flags);

    [DllImport("user32.dll")]
    private static extern bool DrawIconEx(nint hdc, int x, int y, nint icon, int cx, int cy, uint step, nint brush, uint flags);

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(nint icon);

    [DllImport("gdi32.dll")]
    private static extern nint CreateCompatibleDC(nint hdc);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteDC(nint hdc);

    [DllImport("gdi32.dll")]
    private static extern nint SelectObject(nint hdc, nint obj);

    [DllImport("gdi32.dll")]
    private static extern nint CreateDIBSection(nint hdc, ref BitmapInfoHeader bmi, uint usage, out nint bits, nint section, uint offset);

    private static IconPixels? Pixels(nint hbmp)
    {
        if (GetObjectW(hbmp, Marshal.SizeOf<Bitmap>(), out var bm) == 0 || bm.bmWidth <= 0 || bm.bmHeight == 0 || bm.bmWidth > 1024)
            return null;
        int w = bm.bmWidth, h = Math.Abs(bm.bmHeight);
        var info = new BitmapInfoHeader { biSize = Marshal.SizeOf<BitmapInfoHeader>(), biWidth = w, biHeight = -h, biPlanes = 1, biBitCount = 32 };
        var bytes = new byte[w * h * 4];
        var dc = GetDC(0);
        try
        {
            if (GetDIBits(dc, hbmp, 0, (uint)h, bytes, ref info, 0) == 0)
                return null;
        }
        finally { ReleaseDC(0, dc); }
        // Ícone sem canal alfa (todo 0): trata como opaco para não sumir.
        if (bytes.Where((_, i) => i % 4 == 3).All(a => a == 0))
            for (var i = 3; i < bytes.Length; i += 4)
                bytes[i] = 255;
        return Trim(new IconPixels(w, h, bytes));
    }

    /// <summary>
    /// Corta a borda transparente: quando o .exe só tem ícone pequeno, o Windows devolve ele no meio de um quadro de
    /// 256 px vazio. Cortado, a tela amplia o desenho até o tamanho do cartão (com suavização).
    /// </summary>
    public static IconPixels Trim(IconPixels px)
    {
        int minX = px.Width, minY = px.Height, maxX = -1, maxY = -1;
        for (var y = 0; y < px.Height; y++)
            for (var x = 0; x < px.Width; x++)
                if (px.Bgra[(y * px.Width + x) * 4 + 3] > 8)
                {
                    minX = Math.Min(minX, x); maxX = Math.Max(maxX, x);
                    minY = Math.Min(minY, y); maxY = Math.Max(maxY, y);
                }
        if (maxX < 0)
            return px;
        // Quadrado, para o desenho não esticar.
        var side = Math.Max(maxX - minX, maxY - minY) + 1;
        if (side >= px.Width * 0.9)
            return px;
        int cx = (minX + maxX) / 2, cy = (minY + maxY) / 2;
        int x0 = Math.Clamp(cx - side / 2, 0, px.Width - side), y0 = Math.Clamp(cy - side / 2, 0, px.Height - side);
        var outBytes = new byte[side * side * 4];
        for (var y = 0; y < side; y++)
            Array.Copy(px.Bgra, ((y0 + y) * px.Width + x0) * 4, outBytes, y * side * 4, side * 4);
        return new IconPixels(side, side, outBytes);
    }

    [GeneratedRegex(@"^steam://rungameid/(\d+)$")]
    private static partial Regex SteamId();

    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct NativeSize(int Cx, int Cy);

    [StructLayout(LayoutKind.Sequential)]
    private struct Bitmap
    {
        public int bmType, bmWidth, bmHeight, bmWidthBytes;
        public ushort bmPlanes, bmBitsPixel;
        public nint bmBits;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapInfoHeader
    {
        public int biSize, biWidth, biHeight;
        public ushort biPlanes, biBitCount;
        public int biCompression, biSizeImage, biXPelsPerMeter, biYPelsPerMeter, biClrUsed, biClrImportant;
    }

    [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellItemImageFactory
    {
        [PreserveSig] int GetImage(NativeSize size, int flags, out nint phbm);
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = true)]
    private static extern int SHCreateItemFromParsingName(string path, nint pbc, ref Guid riid,
        [MarshalAs(UnmanagedType.Interface)] out IShellItemImageFactory? item);

    [DllImport("gdi32.dll")]
    private static extern int GetObjectW(nint h, int c, out Bitmap pv);

    [DllImport("gdi32.dll")]
    private static extern int GetDIBits(nint hdc, nint hbm, uint start, uint lines, [Out] byte[] bits, ref BitmapInfoHeader bmi, uint usage);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(nint h);

    [DllImport("user32.dll")]
    private static extern nint GetDC(nint hwnd);

    [DllImport("user32.dll")]
    private static extern int ReleaseDC(nint hwnd, nint dc);
}
