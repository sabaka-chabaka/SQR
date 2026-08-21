using SkiaSharp;

namespace SQR;

// ReSharper disable once InconsistentNaming
public class SQRDecoder
{
    /// <summary>
    /// Decodes binary data from SQR image bytes.
    /// </summary>
    /// <param name="imageBytes">Bytes of the SQR image (e.g. PNG)</param>
    /// <returns>Decoded data bytes</returns>
    public byte[] Decode(byte[] imageBytes)
    {
        ArgumentNullException.ThrowIfNull(imageBytes);

        using var bitmap = SKBitmap.Decode(imageBytes);
        if (bitmap == null)
        {
            throw new ArgumentException("Failed to decode image from the provided bytes.", nameof(imageBytes));
        }

        return Decode(bitmap);
    }

    /// <summary>
    /// Decodes binary data from an SQR image stream.
    /// </summary>
    /// <param name="stream">Stream of the SQR image</param>
    /// <returns>Decoded data bytes</returns>
    public byte[] Decode(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);

        using var bitmap = SKBitmap.Decode(stream);
        if (bitmap == null)
        {
            throw new ArgumentException("Failed to decode image from the provided stream.", nameof(stream));
        }

        return Decode(bitmap);
    }

    /// <summary>
    /// Decodes binary data from an SKBitmap of an SQR image.
    /// </summary>
    /// <param name="bitmap">Bitmap of the SQR image</param>
    /// <returns>Decoded data bytes</returns>
    public byte[] Decode(SKBitmap bitmap)
    {
        ArgumentNullException.ThrowIfNull(bitmap);

        var gridSize = DetectGridSize(bitmap);

        var cellWidth = (double)bitmap.Width / gridSize;
        var cellHeight = (double)bitmap.Height / gridSize;

        var matrix = new bool[gridSize, gridSize];
        for (var r = 0; r < gridSize; r++)
        {
            var y = (int)((r + 0.5) * cellHeight);
            for (var c = 0; c < gridSize; c++)
            {
                var x = (int)((c + 0.5) * cellWidth);
                matrix[r, c] = IsBlack(bitmap.GetPixel(x, y));
            }
        }

        var length = 0;
        for (var i = 0; i < 32; i++)
        {
            if (matrix[1, i + 1])
            {
                length |= 1 << (31 - i);
            }
        }

        if (length < 0)
        {
            throw new FormatException("Invalid payload length.");
        }

        var totalBits = length * 8;
        var dataBits = new List<bool>(totalBits);

        for (var row = 2; row < gridSize; row++)
        {
            for (var col = 1; col < gridSize; col++)
            {
                if (row >= gridSize - 2 && col >= gridSize - 2) continue;

                if (dataBits.Count < totalBits)
                {
                    dataBits.Add(matrix[row, col]);
                }
            }
        }

        if (dataBits.Count < totalBits)
        {
            throw new InvalidOperationException("Image does not contain enough data cells for the specified length.");
        }

        var result = new byte[length];
        for (var b = 0; b < length; b++)
        {
            byte val = 0;
            for (var bit = 0; bit < 8; bit++)
            {
                if (dataBits[b * 8 + bit])
                {
                    val |= (byte)(1 << (7 - bit));
                }
            }
            result[b] = val;
        }

        return result;
    }

    private static int DetectGridSize(SKBitmap bitmap)
    {
        var width = bitmap.Width;
        var height = bitmap.Height;

        var sampleX = width - 1;
        var blackRun = 0;
        while (blackRun < height && IsBlack(bitmap.GetPixel(sampleX, blackRun)))
        {
            blackRun++;
        }

        if (blackRun > 0)
        {
            var candidateGridSize = (int)Math.Round((double)height / blackRun);
            if (candidateGridSize >= 33 && IsValidGrid(bitmap, candidateGridSize))
            {
                return candidateGridSize;
            }
        }

        for (var candidateGridSize = 33; candidateGridSize <= Math.Min(width, height); candidateGridSize++)
        {
            if (IsValidGrid(bitmap, candidateGridSize))
            {
                return candidateGridSize;
            }
        }

        throw new FormatException("Invalid or unsupported SQR image format.");
    }

    private static bool IsValidGrid(SKBitmap bitmap, int gridSize)
    {
        var cellWidth = (double)bitmap.Width / gridSize;
        var cellHeight = (double)bitmap.Height / gridSize;

        // Verify top row L-marker (all cells black)
        for (var c = 0; c < gridSize; c++)
        {
            if (!IsBlack(bitmap.GetPixel((int)((c + 0.5) * cellWidth), (int)(0.5 * cellHeight))))
            {
                return false;
            }
        }

        // Verify left column L-marker (all cells black)
        for (var r = 0; r < gridSize; r++)
        {
            if (!IsBlack(bitmap.GetPixel((int)(0.5 * cellWidth), (int)((r + 0.5) * cellHeight))))
            {
                return false;
            }
        }

        // Verify bottom-right 2x2 corner marker (all 4 cells black)
        if (!IsBlack(bitmap.GetPixel((int)((gridSize - 1 + 0.5) * cellWidth), (int)((gridSize - 1 + 0.5) * cellHeight))) ||
            !IsBlack(bitmap.GetPixel((int)((gridSize - 2 + 0.5) * cellWidth), (int)((gridSize - 1 + 0.5) * cellHeight))) ||
            !IsBlack(bitmap.GetPixel((int)((gridSize - 1 + 0.5) * cellWidth), (int)((gridSize - 2 + 0.5) * cellHeight))) ||
            !IsBlack(bitmap.GetPixel((int)((gridSize - 2 + 0.5) * cellWidth), (int)((gridSize - 2 + 0.5) * cellHeight))))
        {
            return false;
        }

        // Verify row 1 padding after 32-bit metadata (cols 33..gridSize-1 must be white)
        for (var c = 33; c < gridSize; c++)
        {
            if (IsBlack(bitmap.GetPixel((int)((c + 0.5) * cellWidth), (int)((1 + 0.5) * cellHeight))))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsBlack(SKColor color)
    {
        return color.Alpha > 128 && (color.Red + color.Green + color.Blue) / 3 < 128;
    }
}