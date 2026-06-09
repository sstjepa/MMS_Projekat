using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using MmsServer.Models;
using MmsShared;

namespace MmsServer.Services
{
    public static class ImageFormatService
    {
        public static SessionImage GetSessionImageFromStandardFormat(Stream stream)
        {
            using var bitmap = new Bitmap(stream);
            Rectangle rect = new Rectangle(0, 0, bitmap.Width, bitmap.Height);
            BitmapData bmpData = bitmap.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb);
            
            int bytes = Math.Abs(bmpData.Stride) * bitmap.Height;
            byte[] rgbValues = new byte[bytes];
            Marshal.Copy(bmpData.Scan0, rgbValues, 0, bytes);
            bitmap.UnlockBits(bmpData);

            byte[] cleanRgb = new byte[bitmap.Width * bitmap.Height * 3];
            int cleanIndex = 0;

            for (int y = 0; y < bitmap.Height; y++)
            {
                int rowOffset = y * bmpData.Stride;
                for (int x = 0; x < bitmap.Width; x++)
                {
                    int bgrIndex = rowOffset + x * 3;
                    cleanRgb[cleanIndex++] = rgbValues[bgrIndex + 2]; // R
                    cleanRgb[cleanIndex++] = rgbValues[bgrIndex + 1]; // G
                    cleanRgb[cleanIndex++] = rgbValues[bgrIndex];     // B
                }
            }

            return new SessionImage { RgbPixels = cleanRgb, Width = bitmap.Width, Height = bitmap.Height };
        }

        public static SessionImage GetSessionImageFromMsi(MsiImage msiImage)
        {
            int totalPixels = (int)(msiImage.Header.Width * msiImage.Header.Height * 3);
            byte[] decompressedHsv;

            if (msiImage.Header.Compression == MsiCompression.Huffman)
            {
                decompressedHsv = HuffmanCompression.Decompress(msiImage.PixelData, msiImage.MetaData, totalPixels);
            }
            else if (msiImage.Header.Compression == MsiCompression.DownsamplingMpeg2)
            {
                decompressedHsv = Mpeg2DownsamplingCompression.Decompress(msiImage.PixelData, (int)msiImage.Header.Width, (int)msiImage.Header.Height);
            }
            else
            {
                decompressedHsv = msiImage.PixelData;
            }

            byte[] rgbPixels = new byte[totalPixels];
            for (int i = 0; i < decompressedHsv.Length; i += 3)
            {
                ColorSpaceHelper.HsvToRgb(decompressedHsv[i], decompressedHsv[i + 1], decompressedHsv[i + 2], 
                                          out byte r, out byte g, out byte b);
                rgbPixels[i] = r;
                rgbPixels[i + 1] = g;
                rgbPixels[i + 2] = b;
            }

            return new SessionImage
            {
                RgbPixels = rgbPixels,
                Width = (int)msiImage.Header.Width,
                Height = (int)msiImage.Header.Height
            };
        }

        public static MsiImage ConvertSessionImageToMsi(SessionImage sessionImage, MsiCompression compression)
        {
            byte[] hsvPixels = new byte[sessionImage.RgbPixels.Length];
            for (int i = 0; i < sessionImage.RgbPixels.Length; i += 3)
            {
                ColorSpaceHelper.RgbToHsv(sessionImage.RgbPixels[i], sessionImage.RgbPixels[i + 1], sessionImage.RgbPixels[i + 2], 
                                          out byte h, out byte s, out byte v);
                hsvPixels[i] = h;
                hsvPixels[i + 1] = s;
                hsvPixels[i + 2] = v;
            }

            byte[] metaData = Array.Empty<byte>();
            byte[] finalPixels = hsvPixels;

            if (compression == MsiCompression.Huffman)
            {
                finalPixels = HuffmanCompression.Compress(hsvPixels, out metaData);
            }
            else if (compression == MsiCompression.DownsamplingMpeg2)
            {
                finalPixels = Mpeg2DownsamplingCompression.Compress(hsvPixels, sessionImage.Width, sessionImage.Height, out metaData);
            }

            var image = new MsiImage();
            image.Header.Width = (uint)sessionImage.Width;
            image.Header.Height = (uint)sessionImage.Height;
            image.Header.Channels = 3;
            image.Header.ColorSpace = MsiColorSpace.Hsv;
            image.Header.Compression = compression;
            
            image.PixelData = finalPixels;
            image.MetaData = metaData;
            image.Header.MetaLen = (uint)metaData.Length;
            image.Header.PixelLen = (uint)finalPixels.Length;

            return image;
        }
    }
}