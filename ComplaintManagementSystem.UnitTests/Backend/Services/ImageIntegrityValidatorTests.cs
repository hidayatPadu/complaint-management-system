using ComplaintManagementSystem.Backend.Services;
using Xunit;

namespace ComplaintManagementSystem.UnitTests.Backend.Services;

public sealed class ImageIntegrityValidatorTests : IDisposable
{
    private static readonly byte[] ValidPngBytes = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==");

    private static readonly byte[] ValidMinimalJpegBytes =
    [
        0xFF, 0xD8,
        0xFF, 0xC0, 0x00, 0x0B, 0x08, 0x00, 0x01, 0x00, 0x01, 0x01, 0x01, 0x11, 0x00,
        0xFF, 0xDA, 0x00, 0x08, 0x01, 0x01, 0x00, 0x00, 0x3F, 0x00,
        0x7F, 0x00,
        0xFF, 0xD9
    ];

    private static readonly byte[] ValidWebpVp8lBytes =
    [
        (byte)'R', (byte)'I', (byte)'F', (byte)'F', 0x12, 0x00, 0x00, 0x00,
        (byte)'W', (byte)'E', (byte)'B', (byte)'P',
        (byte)'V', (byte)'P', (byte)'8', (byte)'L', 0x06, 0x00, 0x00, 0x00,
        0x2F, 0x00, 0x00, 0x00, 0x00, 0x00
    ];

    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"cms-imgunit-{Guid.NewGuid():N}");

    public ImageIntegrityValidatorTests()
    {
        Directory.CreateDirectory(_tempDir);
    }

    [Fact]
    public void TryDetectFormat_RecognizesJpegPngAndWebp()
    {
        Assert.True(ImageIntegrityValidator.TryDetectFormat(ValidMinimalJpegBytes, out string jpegType, out string jpegExt));
        Assert.Equal("image/jpeg", jpegType);
        Assert.Equal(".jpg", jpegExt);

        Assert.True(ImageIntegrityValidator.TryDetectFormat(ValidPngBytes, out string pngType, out string pngExt));
        Assert.Equal("image/png", pngType);
        Assert.Equal(".png", pngExt);

        Assert.True(ImageIntegrityValidator.TryDetectFormat(ValidWebpVp8lBytes, out string webpType, out string webpExt));
        Assert.Equal("image/webp", webpType);
        Assert.Equal(".webp", webpExt);

        Assert.False(ImageIntegrityValidator.TryDetectFormat("GIF89a"u8, out _, out _));
    }

    [Fact]
    public async Task ValidateFileIntegrityAsync_ValidFormats_ReturnTrue()
    {
        Assert.True(await ValidateBytesAsync(ValidPngBytes, "image/png", "ok.png"));
        Assert.True(await ValidateBytesAsync(ValidMinimalJpegBytes, "image/jpeg", "ok.jpg"));
        Assert.True(await ValidateBytesAsync([.. ValidMinimalJpegBytes, 0x00, 0x00], "image/jpeg", "ok-pad.jpg"));
        Assert.True(await ValidateBytesAsync(ValidWebpVp8lBytes, "image/webp", "ok.webp"));
    }

    [Fact]
    public async Task ValidateFileIntegrityAsync_CorruptOrIncompleteFormats_ReturnFalse()
    {
        byte[] pngNoIdat =
        [
            0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A,
            0x00, 0x00, 0x00, 0x0D, 0x49, 0x48, 0x44, 0x52,
            0x00, 0x00, 0x00, 0x01, 0x00, 0x00, 0x00, 0x01, 0x08, 0x02, 0x00, 0x00, 0x00,
            0x90, 0x77, 0x53, 0xDE,
            0x00, 0x00, 0x00, 0x00, 0x49, 0x45, 0x4E, 0x44, 0xAE, 0x42, 0x60, 0x82
        ];

        byte[] jpegShortSos =
        [
            0xFF, 0xD8,
            0xFF, 0xC0, 0x00, 0x0B, 0x08, 0x00, 0x01, 0x00, 0x01, 0x01, 0x01, 0x11, 0x00,
            0xFF, 0xDA, 0x00, 0x02, 0x12, 0x34,
            0xFF, 0xD9
        ];

        byte[] jpegNoEoi = ValidMinimalJpegBytes[..^2];

        byte[] fakeWebp =
        [
            (byte)'R', (byte)'I', (byte)'F', (byte)'F', 0x10, 0x00, 0x00, 0x00,
            (byte)'W', (byte)'E', (byte)'B', (byte)'P',
            (byte)'V', (byte)'P', (byte)'8', (byte)' ', 0x04, 0x00, 0x00, 0x00,
            0x00, 0x00, 0x00, 0x00
        ];

        Assert.False(await ValidateBytesAsync(pngNoIdat, "image/png", "noidat.png"));
        Assert.False(await ValidateBytesAsync(jpegShortSos, "image/jpeg", "badsos.jpg"));
        Assert.False(await ValidateBytesAsync(jpegNoEoi, "image/jpeg", "noeoi.jpg"));
        Assert.False(await ValidateBytesAsync(fakeWebp, "image/webp", "fake.webp"));
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }

    private async Task<bool> ValidateBytesAsync(byte[] bytes, string contentType, string fileName)
    {
        string path = Path.Combine(_tempDir, fileName);
        await File.WriteAllBytesAsync(path, bytes);
        return await ImageIntegrityValidator.ValidateFileIntegrityAsync(path, contentType, CancellationToken.None);
    }
}

