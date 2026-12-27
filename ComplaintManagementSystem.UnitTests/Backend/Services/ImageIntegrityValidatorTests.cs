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

    private static readonly byte[] ValidWebpVp8LossyBytes =
    [
        (byte)'R', (byte)'I', (byte)'F', (byte)'F', 0x16, 0x00, 0x00, 0x00,
        (byte)'W', (byte)'E', (byte)'B', (byte)'P',
        (byte)'V', (byte)'P', (byte)'8', (byte)' ', 0x0A, 0x00, 0x00, 0x00,
        0x00, 0x00, 0x00, 0x9D, 0x01, 0x2A, 0x01, 0x00, 0x01, 0x00
    ];

    private static readonly byte[] ValidWebpVp8xBytes =
    [
        (byte)'R', (byte)'I', (byte)'F', (byte)'F', 0x20, 0x00, 0x00, 0x00,
        (byte)'W', (byte)'E', (byte)'B', (byte)'P',
        (byte)'V', (byte)'P', (byte)'8', (byte)'X', 0x0A, 0x00, 0x00, 0x00,
        0x00, 0x00, 0x00, 0x00,
        0x00, 0x00, 0x00, // width-1 = 0 -> 1
        0x00, 0x00, 0x00, // height-1 = 0 -> 1
        (byte)'I', (byte)'C', (byte)'C', (byte)'P', 0x02, 0x00, 0x00, 0x00, 0x01, 0x02
    ];

    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"cms-imgunit-{Guid.NewGuid():N}");

    public ImageIntegrityValidatorTests()
    {
        Directory.CreateDirectory(_tempDir);
    }

    [Fact]
    public void TryDetectFormat_RecognizesJpegPngAndWebp_AndRejectsOthers()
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
        Assert.False(ImageIntegrityValidator.TryDetectFormat("%PDF-1.7"u8, out _, out _));
        Assert.False(ImageIntegrityValidator.TryDetectFormat([], out _, out _));
    }

    [Fact]
    public async Task ValidateFileIntegrityAsync_ValidFormats_ReturnTrue()
    {
        Assert.True(await ValidateBytesAsync(ValidPngBytes, "image/png", "ok.png"));
        Assert.True(await ValidateBytesAsync(ValidMinimalJpegBytes, "image/jpeg", "ok.jpg"));
        Assert.True(await ValidateBytesAsync([.. ValidMinimalJpegBytes, 0x00, 0x00], "image/jpeg", "ok-pad.jpg"));
        Assert.True(await ValidateBytesAsync(ValidWebpVp8lBytes, "image/webp", "ok-vp8l.webp"));
        Assert.True(await ValidateBytesAsync(ValidWebpVp8LossyBytes, "image/webp", "ok-vp8.webp"));
        Assert.True(await ValidateBytesAsync(ValidWebpVp8xBytes, "image/webp", "ok-vp8x.webp"));
    }

    [Fact]
    public async Task ValidateFileIntegrityAsync_InvalidPngCases_ReturnFalse()
    {
        byte[] pngNoIdat =
        [
            0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A,
            0x00, 0x00, 0x00, 0x0D, 0x49, 0x48, 0x44, 0x52,
            0x00, 0x00, 0x00, 0x01, 0x00, 0x00, 0x00, 0x01, 0x08, 0x02, 0x00, 0x00, 0x00,
            0x90, 0x77, 0x53, 0xDE,
            0x00, 0x00, 0x00, 0x00, 0x49, 0x45, 0x4E, 0x44, 0xAE, 0x42, 0x60, 0x82
        ];

        byte[] badCrcPng = ValidPngBytes.ToArray();
        badCrcPng[^1] ^= 0xFF;

        byte[] trailingGarbagePng = [.. ValidPngBytes, 0xDE, 0xAD];

        byte[] zeroWidthPng = ValidPngBytes.ToArray();
        zeroWidthPng[16] = 0; zeroWidthPng[17] = 0; zeroWidthPng[18] = 0; zeroWidthPng[19] = 0;

        Assert.False(await ValidateBytesAsync(pngNoIdat, "image/png", "noidat.png"));
        Assert.False(await ValidateBytesAsync(badCrcPng, "image/png", "badcrc.png"));
        Assert.False(await ValidateBytesAsync(trailingGarbagePng, "image/png", "trailing.png"));
        Assert.False(await ValidateBytesAsync(zeroWidthPng, "image/png", "zerow.png"));
        Assert.False(await ValidateBytesAsync(ValidPngBytes[..12], "image/png", "short.png"));
    }

    [Fact]
    public async Task ValidateFileIntegrityAsync_InvalidJpegCases_ReturnFalse()
    {
        byte[] jpegNoSof =
        [
            0xFF, 0xD8,
            0xFF, 0xDA, 0x00, 0x08, 0x01, 0x01, 0x00, 0x00, 0x3F, 0x00,
            0x7F, 0x00,
            0xFF, 0xD9
        ];

        byte[] jpegShortSos =
        [
            0xFF, 0xD8,
            0xFF, 0xC0, 0x00, 0x0B, 0x08, 0x00, 0x01, 0x00, 0x01, 0x01, 0x01, 0x11, 0x00,
            0xFF, 0xDA, 0x00, 0x02, 0x12, 0x34,
            0xFF, 0xD9
        ];

        byte[] jpegNoEoi = ValidMinimalJpegBytes[..^2];

        byte[] jpegEoiBeforeSos = [0xFF, 0xD8, 0xFF, 0xC0, 0x00, 0x0B, 0x08, 0x00, 0x01, 0x00, 0x01, 0x01, 0x01, 0x11, 0x00, 0xFF, 0xD9];

        byte[] jpegZeroDim = ValidMinimalJpegBytes.ToArray();
        jpegZeroDim[7] = 0x00; jpegZeroDim[8] = 0x00;

        Assert.False(await ValidateBytesAsync(jpegNoSof, "image/jpeg", "nosof.jpg"));
        Assert.False(await ValidateBytesAsync(jpegShortSos, "image/jpeg", "badsos.jpg"));
        Assert.False(await ValidateBytesAsync(jpegNoEoi, "image/jpeg", "noeoi.jpg"));
        Assert.False(await ValidateBytesAsync(jpegEoiBeforeSos, "image/jpeg", "earlyeoi.jpg"));
        Assert.False(await ValidateBytesAsync(jpegZeroDim, "image/jpeg", "zerodim.jpg"));
    }

    [Fact]
    public async Task ValidateFileIntegrityAsync_InvalidWebpCases_ReturnFalse()
    {
        byte[] fakeWebp =
        [
            (byte)'R', (byte)'I', (byte)'F', (byte)'F', 0x10, 0x00, 0x00, 0x00,
            (byte)'W', (byte)'E', (byte)'B', (byte)'P',
            (byte)'V', (byte)'P', (byte)'8', (byte)' ', 0x04, 0x00, 0x00, 0x00,
            0x00, 0x00, 0x00, 0x00
        ];

        byte[] vp8NonKeyFrame = ValidWebpVp8LossyBytes.ToArray();
        vp8NonKeyFrame[20] = 0x01;

        byte[] vp8BadStartCode = ValidWebpVp8LossyBytes.ToArray();
        vp8BadStartCode[23] = 0x00;

        byte[] vp8xBadReserved = ValidWebpVp8xBytes.ToArray();
        vp8xBadReserved[20] = 0x80;

        byte[] vp8xNoTrailingChunk = ValidWebpVp8xBytes[..30];
        vp8xNoTrailingChunk[4] = 0x16;

        byte[] badRiffSize = ValidWebpVp8lBytes.ToArray();
        badRiffSize[4] = 0xFF;

        Assert.False(await ValidateBytesAsync(fakeWebp, "image/webp", "fake.webp"));
        Assert.False(await ValidateBytesAsync(vp8NonKeyFrame, "image/webp", "nonkey.webp"));
        Assert.False(await ValidateBytesAsync(vp8BadStartCode, "image/webp", "badstart.webp"));
        Assert.False(await ValidateBytesAsync(vp8xBadReserved, "image/webp", "badres.webp"));
        Assert.False(await ValidateBytesAsync(vp8xNoTrailingChunk, "image/webp", "notrail.webp"));
        Assert.False(await ValidateBytesAsync(badRiffSize, "image/webp", "badriff.webp"));
        Assert.False(await ValidateBytesAsync(ValidPngBytes, "image/gif", "unsupported.gif"));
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
