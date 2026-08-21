using SkiaSharp;

namespace SQR;

// ReSharper disable once InconsistentNaming
public class SQRGenerator
{
    /// <summary>
    /// Generates an SQR image from binary data.
    /// </summary>
    /// <param name="bytes">Any data that converted to bytes</param>
    /// <returns>Bytes of image</returns>
    public byte[] Generate(byte[] bytes)
    {
        ArgumentNullException.ThrowIfNull(bytes);

        var gridSize = CalculateRequiredGridSize(bytes.Length);

        var matrix = new bool[gridSize, gridSize];

        for (var i = 0; i < gridSize; i++)
        {
            matrix[0, i] = true;
            matrix[i, 0] = true;
        }

        matrix[gridSize - 1, gridSize - 1] = true;
        matrix[gridSize - 1, gridSize - 2] = true;
        matrix[gridSize - 2, gridSize - 1] = true;
        matrix[gridSize - 2, gridSize - 2] = true;

        for (var i = 0; i < 32; i++)
        {
            matrix[1, i + 1] = ((bytes.Length >> (31 - i)) & 1) == 1;
        }

        var dataBits = new List<bool>();
        foreach (var b in bytes)
        {
            for (var i = 7; i >= 0; i--) dataBits.Add(((b >> i) & 1) == 1);
        }

        var bitIdx = 0;
        for (var row = 2; row < gridSize; row++)
        {
            for (var col = 1; col < gridSize; col++)
            {
                if (row >= gridSize - 2 && col >= gridSize - 2) continue;

                if (bitIdx >= dataBits.Count) continue;
                matrix[row, col] = dataBits[bitIdx];
                bitIdx++;
            }
        }

        return RenderToPng(matrix, pixelSize: 15);
    }

    private static int CalculateRequiredGridSize(int bytesCount)
    {
        long requiredBits = (long)bytesCount * 8;

        int size = 33;

        while (true)
        {
            long availableBits = (long)(size - 2) * (size - 1) - 4;

            if (availableBits >= requiredBits)
            {
                return size;
            }

            size++;
        }
    }

    private static byte[] RenderToPng(bool[,] matrix, int pixelSize)
    {
        var size = matrix.GetLength(0);
        var imgSize = size * pixelSize;
        using var bitmap = new SKBitmap(imgSize, imgSize);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.White);
        using var paint = new SKPaint();
        paint.Color = SKColors.Black;
        paint.Style = SKPaintStyle.Fill;

        for (var r = 0; r < size; r++)
        {
            for (var c = 0; c < size; c++)
            {
                if (matrix[r, c]) canvas.DrawRect(c * pixelSize, r * pixelSize, pixelSize, pixelSize, paint);
            }
        }

        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        using var stream = new MemoryStream();
        data.SaveTo(stream);
        return stream.ToArray();
    }
}