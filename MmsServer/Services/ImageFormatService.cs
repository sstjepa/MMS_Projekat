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
                    cleanRgb[cleanIndex++] = rgbValues[bgrIndex]; // B
                }
            }

            return new SessionImage { RgbPixels = cleanRgb, Width = bitmap.Width, Height = bitmap.Height };
        }

        public static SessionImage GetSessionImageFromMsi(MsiImage msiImage)
        {
            int width = (int)msiImage.Header.Width;
            int height = (int)msiImage.Header.Height;
            int totalPixels = width * height * 3;
            byte[] rgbPixels = new byte[totalPixels];
            
            if (msiImage.Header.Channels == 1)
            {
                int grayLen = width * height;
                byte[] gray = msiImage.Header.Compression == MsiCompression.Huffman
                    ? HuffmanCompression.Decompress(msiImage.PixelData, msiImage.MetaData, grayLen)
                    : msiImage.PixelData;

                for (int p = 0; p < gray.Length; p++)
                {
                    int i = p * 3;
                    rgbPixels[i] = rgbPixels[i + 1] = rgbPixels[i + 2] = gray[p];
                }

                return new SessionImage { RgbPixels = rgbPixels, Width = width, Height = height };
            }

            byte[] decompressedHsv;
            if (msiImage.Header.Compression == MsiCompression.Huffman)
            {
                decompressedHsv = HuffmanCompression.Decompress(msiImage.PixelData, msiImage.MetaData, totalPixels);
            }
            else if (msiImage.Header.Compression == MsiCompression.DownsamplingMpeg2)
            {
                decompressedHsv = Mpeg2DownsamplingCompression.Decompress(msiImage.PixelData, width, height);
            }
            else
            {
                decompressedHsv = msiImage.PixelData;
            }

            for (int i = 0; i < decompressedHsv.Length; i += 3)
            {
                ColorSpaceHelper.HsvToRgb(decompressedHsv[i], decompressedHsv[i + 1], decompressedHsv[i + 2],
                    out byte r, out byte g, out byte b);
                rgbPixels[i] = r;
                rgbPixels[i + 1] = g;
                rgbPixels[i + 2] = b;
            }

            return new SessionImage { RgbPixels = rgbPixels, Width = width, Height = height };
        }

        public static MsiImage ConvertSessionImageToMsi(SessionImage sessionImage, MsiCompression compression,
            int channels = 3)
        {
            if (channels == 1)
            {
                byte[] gray = new byte[sessionImage.Width * sessionImage.Height];
                for (int i = 0, p = 0; i + 2 < sessionImage.RgbPixels.Length; i += 3, p++)
                {
                    gray[p] = (byte)Math.Clamp(
                        0.299 * sessionImage.RgbPixels[i] + 0.587 * sessionImage.RgbPixels[i + 1] +
                        0.114 * sessionImage.RgbPixels[i + 2], 0, 255);
                }

                var grayMeta = Array.Empty<byte>();
                var grayCompression =
                    compression == MsiCompression.DownsamplingMpeg2 ? MsiCompression.None : compression;
                byte[] grayPixels = grayCompression == MsiCompression.Huffman
                    ? HuffmanCompression.Compress(gray, out grayMeta)
                    : gray;

                return BuildMsi(sessionImage.Width, sessionImage.Height, 1, MsiColorSpace.Linear, grayCompression,
                    grayPixels, grayMeta);
            }

            byte[] hsvPixels = new byte[sessionImage.RgbPixels.Length];
            for (int i = 0; i < sessionImage.RgbPixels.Length; i += 3)
            {
                ColorSpaceHelper.RgbToHsv(sessionImage.RgbPixels[i], sessionImage.RgbPixels[i + 1],
                    sessionImage.RgbPixels[i + 2],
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
                finalPixels = Mpeg2DownsamplingCompression.Compress(hsvPixels, sessionImage.Width, sessionImage.Height,
                    out metaData);
            }

            return BuildMsi(sessionImage.Width, sessionImage.Height, 3, MsiColorSpace.Hsv, compression, finalPixels,
                metaData);
        }

        private static MsiImage BuildMsi(int width, int height, byte channels, MsiColorSpace colorSpace,
            MsiCompression compression, byte[] pixels, byte[] metaData)
        {
            var image = new MsiImage();
            image.Header.Width = (uint)width;
            image.Header.Height = (uint)height;
            image.Header.Channels = channels;
            image.Header.ColorSpace = colorSpace;
            image.Header.Compression = compression;

            image.PixelData = pixels;
            image.MetaData = metaData;
            image.Header.MetaLen = (uint)metaData.Length;
            image.Header.PixelLen = (uint)pixels.Length;

            return image;
        }
    }
}