namespace MmsShared
{
    public class Mpeg2DownsamplingCompression
    {
        // 4:2:0 Downsampling for HSV. 
        // V (Value) is kept at full resolution (like Y).
        // H (Hue) and S (Saturation) are downsampled 2x2.
        public static byte[] Compress(byte[] input, int width, int height, out byte[] metaData)
        {
            metaData = Array.Empty<byte>();

            if (input == null || input.Length == 0 || width == 0 || height == 0 || input.Length != width * height * 3)
            {
                return Array.Empty<byte>(); // Not supported or invalid
            }

            int halfWidth = (width + 1) / 2;
            int halfHeight = (height + 1) / 2;

            int vSize = width * height;
            int hSize = halfWidth * halfHeight;
            int sSize = halfWidth * halfHeight;

            byte[] output = new byte[vSize + hSize + sSize];

            for (int y = 0; y < height; y += 2)
            {
                for (int x = 0; x < width; x += 2)
                {
                    int sumH = 0, sumS = 0;
                    int count = 0;

                    for (int dy = 0; dy < 2; dy++)
                    {
                        for (int dx = 0; dx < 2; dx++)
                        {
                            int ny = y + dy;
                            int nx = x + dx;

                            if (nx < width && ny < height)
                            {
                                int pixelIndex = (ny * width + nx) * 3;
                                sumH += input[pixelIndex];     // H is at offset 0
                                sumS += input[pixelIndex + 1]; // S is at offset 1
                                count++;

                                // Write V (full resolution)
                                output[ny * width + nx] = input[pixelIndex + 2]; // V is at offset 2
                            }
                        }
                    }

                    int downX = x / 2;
                    int downY = y / 2;
                    int downIndex = downY * halfWidth + downX;

                    output[vSize + downIndex] = (byte)(sumH / count);
                    output[vSize + hSize + downIndex] = (byte)(sumS / count);
                }
            }

            return output;
        }

        public static byte[] Decompress(byte[] input, int width, int height)
        {
            if (input == null || input.Length == 0 || width == 0 || height == 0)
                return Array.Empty<byte>();

            int halfWidth = (width + 1) / 2;
            int halfHeight = (height + 1) / 2;

            int vSize = width * height;
            int hSize = halfWidth * halfHeight;
            int sSize = halfWidth * halfHeight;

            if (input.Length != vSize + hSize + sSize)
            {
                // Return original if sizes don't match, might not be downsampled or invalid
                return input;
            }

            byte[] output = new byte[width * height * 3];

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int pixelIndex = (y * width + x) * 3;
                    
                    int downX = x / 2;
                    int downY = y / 2;
                    int downIndex = downY * halfWidth + downX;

                    output[pixelIndex] = input[vSize + downIndex]; // H
                    output[pixelIndex + 1] = input[vSize + hSize + downIndex]; // S
                    output[pixelIndex + 2] = input[y * width + x]; // V
                }
            }

            return output;
        }
    }
}
