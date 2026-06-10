namespace MmsShared
{
    public static class ColorSpaceHelper
    {
        // Pretvara R, G, B (0-255) u H, S, V (0-255) gde se H mapira sa 0-360 na 0-255
        public static void RgbToHsv(byte r, byte g, byte b, out byte h, out byte s, out byte v)
        {
            float rf = r / 255f;
            float gf = g / 255f;
            float bf = b / 255f;

            float max = Math.Max(rf, Math.Max(gf, bf));
            float min = Math.Min(rf, Math.Min(gf, bf));
            float delta = max - min;

            float hf = 0;
            if (delta > 0)
            {
                if (max == rf)
                {
                    hf = 60f * (((gf - bf) / delta) % 6f);
                }
                else if (max == gf)
                {
                    hf = 60f * (((bf - rf) / delta) + 2f);
                }
                else if (max == bf)
                {
                    hf = 60f * (((rf - gf) / delta) + 4f);
                }
            }

            if (hf < 0) hf += 360f;

            float sf = (max == 0) ? 0 : (delta / max);
            float vf = max;

            h = (byte)(hf * 255f / 360f);
            s = (byte)(sf * 255f);
            v = (byte)(vf * 255f);
        }

        // Pretvara H, S, V (0-255) u R, G, B (0-255)
        public static void HsvToRgb(byte hByte, byte sByte, byte vByte, out byte r, out byte g, out byte b)
        {
            float hf = hByte * 360f / 255f;
            float sf = sByte / 255f;
            float vf = vByte / 255f;

            float c = vf * sf;
            float x = c * (1 - Math.Abs((hf / 60f) % 2 - 1));
            float m = vf - c;

            float rf = 0, gf = 0, bf = 0;

            if (hf >= 0 && hf < 60)
            {
                rf = c;
                gf = x;
                bf = 0;
            }
            else if (hf >= 60 && hf < 120)
            {
                rf = x;
                gf = c;
                bf = 0;
            }
            else if (hf >= 120 && hf < 180)
            {
                rf = 0;
                gf = c;
                bf = x;
            }
            else if (hf >= 180 && hf < 240)
            {
                rf = 0;
                gf = x;
                bf = c;
            }
            else if (hf >= 240 && hf < 300)
            {
                rf = x;
                gf = 0;
                bf = c;
            }
            else if (hf >= 300 && hf < 360)
            {
                rf = c;
                gf = 0;
                bf = x;
            }

            r = (byte)Math.Clamp((rf + m) * 255f, 0, 255);
            g = (byte)Math.Clamp((gf + m) * 255f, 0, 255);
            b = (byte)Math.Clamp((bf + m) * 255f, 0, 255);
        }
    }
}