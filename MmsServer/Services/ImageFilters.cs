// Moguće je koristiti ugrađeni System.Drawing.Common samo za Bitmap konverziju kasnije

namespace MmsServer.Services
{
    // Definišemo interfejs za naše filtere
    public interface IImageFilter
    {
        string Name { get; }
        // Prima sirove RGB piksele i vraća modifikovane RGB piksele
        byte[] Apply(byte[] rgbPixels, int width, int height, float parameter = 0f);
    }

    public class InvertFilter : IImageFilter
    {
        public string Name => "Invert";

        public byte[] Apply(byte[] rgbPixels, int width, int height, float parameter = 0f)
        {
            byte[] result = new byte[rgbPixels.Length];
            for (int i = 0; i < rgbPixels.Length; i++)
            {
                result[i] = (byte)(255 - rgbPixels[i]);
            }
            return result;
        }
    }

    public class ContrastFilter : IImageFilter
    {
        public string Name => "Contrast";

        public byte[] Apply(byte[] rgbPixels, int width, int height, float parameter = 0f)
        {
            // parameter u opsegu [-100, 100]
            float contrast = parameter;
            float factor = (259f * (contrast + 255f)) / (255f * (259f - contrast));

            byte[] result = new byte[rgbPixels.Length];
            for (int i = 0; i < rgbPixels.Length; i++)
            {
                float color = rgbPixels[i];
                float newValue = factor * (color - 128f) + 128f;
                result[i] = (byte)Math.Clamp(newValue, 0, 255);
            }
            return result;
        }
    }

    public class FlipFilter : IImageFilter
    {
        public string Name => "Flip hor/vert";

        public byte[] Apply(byte[] rgbPixels, int width, int height, float parameter = 0f)
        {
            // parameter: 0 = Horizontal, 1 = Vertical
            byte[] result = new byte[rgbPixels.Length];
            bool horizontal = parameter == 0f;

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int srcIndex = (y * width + x) * 3;
                    int destX = horizontal ? (width - 1 - x) : x;
                    int destY = horizontal ? y : (height - 1 - y);
                    int destIndex = (destY * width + destX) * 3;

                    result[destIndex] = rgbPixels[srcIndex];         // R
                    result[destIndex + 1] = rgbPixels[srcIndex + 1]; // G
                    result[destIndex + 2] = rgbPixels[srcIndex + 2]; // B
                }
            }
            return result;
        }
    }

    public abstract class ConvolutionFilter : IImageFilter
    {
        public abstract string Name { get; }
        protected abstract double[,] Kernel { get; }
        protected abstract double Factor { get; }
        protected abstract double Bias { get; }

        public byte[] Apply(byte[] rgbPixels, int width, int height, float parameter = 0f)
        {
            byte[] result = new byte[rgbPixels.Length];
            Array.Copy(rgbPixels, result, rgbPixels.Length);

            double[,] filter = Kernel;
            int filterWidth = filter.GetLength(1);
            int filterHeight = filter.GetLength(0);
            int filterOffset = (filterWidth - 1) / 2;
            int calcOffset = 0;

            for (int y = filterOffset; y < height - filterOffset; y++)
            {
                for (int x = filterOffset; x < width - filterOffset; x++)
                {
                    double r = 0, g = 0, b = 0;

                    for (int filterY = 0; filterY < filterHeight; filterY++)
                    {
                        for (int filterX = 0; filterX < filterWidth; filterX++)
                        {
                            int imageX = (x - filterOffset + filterX);
                            int imageY = (y - filterOffset + filterY);
                            calcOffset = (imageY * width + imageX) * 3;

                            r += rgbPixels[calcOffset] * filter[filterY, filterX];
                            g += rgbPixels[calcOffset + 1] * filter[filterY, filterX];
                            b += rgbPixels[calcOffset + 2] * filter[filterY, filterX];
                        }
                    }

                    r = Factor * r + Bias;
                    g = Factor * g + Bias;
                    b = Factor * b + Bias;

                    calcOffset = (y * width + x) * 3;
                    result[calcOffset] = (byte)Math.Clamp(r, 0, 255);
                    result[calcOffset + 1] = (byte)Math.Clamp(g, 0, 255);
                    result[calcOffset + 2] = (byte)Math.Clamp(b, 0, 255);
                }
            }
            return result;
        }
    }

    public class GaussianBlurFilter : ConvolutionFilter
    {
        public override string Name => "Gaussian blur";
        protected override double Factor => 1.0 / 16.0;
        protected override double Bias => 0.0;
        protected override double[,] Kernel => new double[,]
        {
            { 1, 2, 1 },
            { 2, 4, 2 },
            { 1, 2, 1 }
        };
    }

    public class EdgeEnhanceFilter : ConvolutionFilter
    {
        public override string Name => "Edge enhance";
        protected override double Factor => 1.0;
        protected override double Bias => 0.0;
        protected override double[,] Kernel => new double[,]
        {
            {  0,  0,  0 },
            { -1,  1,  0 },
            {  0,  0,  0 }
        };
    }

    public class WaterFilter : IImageFilter
    {
        public string Name => "Water";

        public byte[] Apply(byte[] rgbPixels, int width, int height, float parameter = 0f)
        {
            // Water effect uses sine waves for displacement
            float waveValue = parameter > 0 ? parameter : 10f;
            byte[] result = new byte[rgbPixels.Length];

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int newX = (int)(x + waveValue * Math.Sin(2 * Math.PI * y / 64.0));
                    int newY = (int)(y + waveValue * Math.Cos(2 * Math.PI * x / 64.0));

                    newX = Math.Clamp(newX, 0, width - 1);
                    newY = Math.Clamp(newY, 0, height - 1);

                    int srcIndex = (newY * width + newX) * 3;
                    int dstIndex = (y * width + x) * 3;

                    result[dstIndex] = rgbPixels[srcIndex];
                    result[dstIndex + 1] = rgbPixels[srcIndex + 1];
                    result[dstIndex + 2] = rgbPixels[srcIndex + 2];
                }
            }

            return result;
        }
    }

    public class BurkesFilter : IImageFilter
    {
        public string Name => "Burkes";

        public byte[] Apply(byte[] rgbPixels, int width, int height, float parameter = 0f)
        {
            // Burkes dithering
            byte[] result = new byte[rgbPixels.Length];
            Array.Copy(rgbPixels, result, rgbPixels.Length);

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int index = (y * width + x) * 3;
                    byte oldR = result[index];
                    byte oldG = result[index + 1];
                    byte oldB = result[index + 2];

                    byte newR = (byte)(oldR > 127 ? 255 : 0);
                    byte newG = (byte)(oldG > 127 ? 255 : 0);
                    byte newB = (byte)(oldB > 127 ? 255 : 0);

                    result[index] = newR;
                    result[index + 1] = newG;
                    result[index + 2] = newB;

                    int errR = oldR - newR;
                    int errG = oldG - newG;
                    int errB = oldB - newB;

                    DistributeError(result, width, height, x + 1, y, errR, errG, errB, 8);
                    DistributeError(result, width, height, x + 2, y, errR, errG, errB, 4);
                    DistributeError(result, width, height, x - 2, y + 1, errR, errG, errB, 2);
                    DistributeError(result, width, height, x - 1, y + 1, errR, errG, errB, 4);
                    DistributeError(result, width, height, x, y + 1, errR, errG, errB, 8);
                    DistributeError(result, width, height, x + 1, y + 1, errR, errG, errB, 4);
                    DistributeError(result, width, height, x + 2, y + 1, errR, errG, errB, 2);
                }
            }

            return result;
        }

        private void DistributeError(byte[] data, int width, int height, int x, int y, int errR, int errG, int errB, int weight)
        {
            if (x >= 0 && x < width && y >= 0 && y < height)
            {
                int index = (y * width + x) * 3;
                data[index] = (byte)Math.Clamp(data[index] + (errR * weight) / 32, 0, 255);
                data[index + 1] = (byte)Math.Clamp(data[index + 1] + (errG * weight) / 32, 0, 255);
                data[index + 2] = (byte)Math.Clamp(data[index + 2] + (errB * weight) / 32, 0, 255);
            }
        }
    }

    public class KuwaharaFilter : IImageFilter
    {
        public string Name => "Kuwahara";

        public byte[] Apply(byte[] rgbPixels, int width, int height, float parameter = 0f)
        {
            int kernelSize = parameter > 0 ? (int)parameter : 5;
            if (kernelSize % 2 == 0) kernelSize++; // must be odd
            
            byte[] result = new byte[rgbPixels.Length];
            int offset = (kernelSize - 1) / 2;

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int index = (y * width + x) * 3;
                    
                    if (x < offset || x >= width - offset || y < offset || y >= height - offset)
                    {
                        result[index] = rgbPixels[index];
                        result[index + 1] = rgbPixels[index + 1];
                        result[index + 2] = rgbPixels[index + 2];
                        continue;
                    }

                    int[] meansR = new int[4];
                    int[] meansG = new int[4];
                    int[] meansB = new int[4];
                    double[] variances = new double[4];

                    // Top-Left (Region 0)
                    GetRegionStats(rgbPixels, width, x - offset, y - offset, x, y, out meansR[0], out meansG[0], out meansB[0], out variances[0]);
                    // Top-Right (Region 1)
                    GetRegionStats(rgbPixels, width, x, y - offset, x + offset, y, out meansR[1], out meansG[1], out meansB[1], out variances[1]);
                    // Bottom-Left (Region 2)
                    GetRegionStats(rgbPixels, width, x - offset, y, x, y + offset, out meansR[2], out meansG[2], out meansB[2], out variances[2]);
                    // Bottom-Right (Region 3)
                    GetRegionStats(rgbPixels, width, x, y, x + offset, y + offset, out meansR[3], out meansG[3], out meansB[3], out variances[3]);

                    int minIndex = 0;
                    double minVariance = variances[0];

                    for (int i = 1; i < 4; i++)
                    {
                        if (variances[i] < minVariance)
                        {
                            minVariance = variances[i];
                            minIndex = i;
                        }
                    }

                    result[index] = (byte)meansR[minIndex];
                    result[index + 1] = (byte)meansG[minIndex];
                    result[index + 2] = (byte)meansB[minIndex];
                }
            }

            return result;
        }

        private void GetRegionStats(byte[] rgbPixels, int width, int startX, int startY, int endX, int startYMax, out int meanR, out int meanG, out int meanB, out double variance)
        {
            int sumR = 0, sumG = 0, sumB = 0;
            long sumR2 = 0, sumG2 = 0, sumB2 = 0;
            int count = 0;

            for (int y = startY; y <= startYMax; y++)
            {
                for (int x = startX; x <= endX; x++)
                {
                    int index = (y * width + x) * 3;
                    byte r = rgbPixels[index];
                    byte g = rgbPixels[index + 1];
                    byte b = rgbPixels[index + 2];

                    sumR += r;
                    sumG += g;
                    sumB += b;

                    sumR2 += r * r;
                    sumG2 += g * g;
                    sumB2 += b * b;

                    count++;
                }
            }

            meanR = sumR / count;
            meanG = sumG / count;
            meanB = sumB / count;

            double varR = (sumR2 - (double)(sumR * sumR) / count) / count;
            double varG = (sumG2 - (double)(sumG * sumG) / count) / count;
            double varB = (sumB2 - (double)(sumB * sumB) / count) / count;

            variance = varR + varG + varB;
        }
    }
}
